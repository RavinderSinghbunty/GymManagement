using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Domain;
using GymManagement.Domain.Attendance;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Members;
using GymManagement.Domain.Memberships;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class MemberDeviceService : IMemberDeviceService
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly string DummyPinHash = new PinHasher().Hash("000000");

    private readonly GymDbContext _dbContext;
    private readonly PinHasher _pinHasher;
    private readonly GymSettingsStore _settingsStore;
    private readonly ICurrentMemberDeviceAccessor _currentDevice;

    public MemberDeviceService(
        GymDbContext dbContext,
        PinHasher pinHasher,
        GymSettingsStore settingsStore,
        ICurrentMemberDeviceAccessor currentDevice)
    {
        _dbContext = dbContext;
        _pinHasher = pinHasher;
        _settingsStore = settingsStore;
        _currentDevice = currentDevice;
    }

    public async Task<DeviceActivationResult> ActivateAsync(ActivateDeviceRequest request, CancellationToken cancellationToken)
    {
        AttendanceValidator.ValidateActivate(request);
        var mobile = MobileNumber.Normalize(request.MobileNumber);
        var pin = request.Pin.Trim();
        var member = await _dbContext.Members
            .Include(x => x.Devices)
            .Include(x => x.Subscriptions)
            .FirstOrDefaultAsync(x => x.MobileNumber == mobile, cancellationToken);

        var pinValid = _pinHasher.Verify(member?.PinHash ?? DummyPinHash, pin);
        var locked = member?.PinLockoutEndUtc is { } lockoutEnd && lockoutEnd > DateTime.UtcNow;
        if (member is null || !pinValid || locked)
        {
            if (member is not null && !locked)
            {
                member.PinFailedAttemptCount++;
                if (member.PinFailedAttemptCount >= MaxFailedAttempts)
                {
                    member.PinLockoutEndUtc = DateTime.UtcNow.Add(LockoutDuration);
                    member.PinFailedAttemptCount = 0;
                }

                member.UpdatedAtUtc = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            throw new UnauthorizedAppException("The mobile number or PIN is incorrect.");
        }

        if (member.AccountStatus != MemberAccountStatus.Active)
        {
            throw new ConflictException("This member account is inactive.");
        }

        var settings = await _settingsStore.GetAsync(cancellationToken);
        var activeDevices = member.Devices.Count(x => x.RevokedAtUtc is null);
        if (activeDevices >= settings.MaxActiveDevices)
        {
            throw new ConflictException("This member already has the maximum number of active devices. Ask the gym admin to revoke a device.");
        }

        var now = DateTime.UtcNow;
        var token = DeviceTokenHasher.CreateToken();
        var device = new MemberDevice
        {
            Id = Guid.NewGuid(),
            MemberId = member.Id,
            DeviceName = string.IsNullOrWhiteSpace(request.DeviceName) ? "Member phone" : request.DeviceName.Trim(),
            DeviceTokenHash = DeviceTokenHasher.Hash(token),
            CreatedAtUtc = now,
            LastSeenAtUtc = now
        };

        member.PinFailedAttemptCount = 0;
        member.PinLockoutEndUtc = null;
        member.MustActivateDevice = false;
        member.UpdatedAtUtc = now;
        _dbContext.MemberDevices.Add(device);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new DeviceActivationResult
        {
            DeviceId = device.Id,
            DeviceToken = token,
            Session = await BuildSessionAsync(member, cancellationToken)
        };
    }

    public async Task LogoutAsync(CancellationToken cancellationToken)
    {
        var device = await _dbContext.MemberDevices
            .FirstOrDefaultAsync(x => x.Id == _currentDevice.DeviceId, cancellationToken);
        if (device is not null && device.RevokedAtUtc is null)
        {
            device.RevokedAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<MemberDeviceSessionResponse> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var device = await _dbContext.MemberDevices
            .Include(x => x.Member)
            .ThenInclude(x => x.Subscriptions)
            .FirstOrDefaultAsync(x => x.Id == _currentDevice.DeviceId, cancellationToken)
            ?? throw new UnauthorizedAppException("Device activation is required.");

        if (device.RevokedAtUtc is not null ||
            device.MemberId != _currentDevice.MemberId ||
            device.Member.AccountStatus != MemberAccountStatus.Active)
        {
            throw new UnauthorizedAppException("Device activation is required.");
        }

        device.LastSeenAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return await BuildSessionAsync(device.Member, cancellationToken);
    }

    private async Task<MemberDeviceSessionResponse> BuildSessionAsync(Member member, CancellationToken cancellationToken)
    {
        var today = GymTimeZone.Today();
        var settings = await _settingsStore.GetAsync(cancellationToken);
        var eligibility = AttendanceEligibility.Evaluate(
            member.AccountStatus,
            member.Subscriptions.Select(x => (x.StartDate, x.EndDate, x.Status)),
            today,
            settings.AllowExpiredMembership);
        var todayRecord = await _dbContext.AttendanceRecords.AsNoTracking()
            .FirstOrDefaultAsync(x => x.MemberId == member.Id && x.AttendanceDate == today, cancellationToken);
        var membershipStatus = ResolveMembershipStatus(member, today);

        return new MemberDeviceSessionResponse
        {
            MemberCode = member.MemberCode,
            FullName = member.FullName,
            AccountStatus = member.AccountStatus,
            MembershipStatus = membershipStatus,
            CheckedInToday = todayRecord is not null,
            TodayCheckInAtUtc = todayRecord?.CheckInAtUtc,
            CanCheckIn = eligibility.IsAllowed && todayRecord is null,
            CheckInBlockedReason = todayRecord is not null
                ? "Attendance is already recorded for today."
                : eligibility.Reason
        };
    }

    private static string ResolveMembershipStatus(Member member, DateOnly today)
    {
        var statuses = member.Subscriptions
            .Select(x => SubscriptionCalendar.ResolveStatus(x.StartDate, x.EndDate, x.Status, today))
            .ToArray();
        if (statuses.Contains(SubscriptionStatus.Active))
        {
            return nameof(SubscriptionStatus.Active);
        }

        if (statuses.Contains(SubscriptionStatus.Scheduled))
        {
            return nameof(SubscriptionStatus.Scheduled);
        }

        if (statuses.Contains(SubscriptionStatus.Expired))
        {
            return nameof(SubscriptionStatus.Expired);
        }

        if (statuses.Contains(SubscriptionStatus.Cancelled))
        {
            return nameof(SubscriptionStatus.Cancelled);
        }

        return "None";
    }
}
