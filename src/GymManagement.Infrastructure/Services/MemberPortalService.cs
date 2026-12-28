using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Application.MemberPortal;
using GymManagement.Application.Payments;
using GymManagement.Application.Subscriptions;
using GymManagement.Domain;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Members;
using GymManagement.Domain.Memberships;
using GymManagement.Infrastructure.Identity;
using GymManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class MemberPortalService : IMemberPortalService
{
    private readonly GymDbContext _dbContext;
    private readonly ICurrentMemberDeviceAccessor _currentDevice;
    private readonly IPaymentService _paymentService;
    private readonly ISubscriptionService _subscriptionService;
    private readonly UserManager<ApplicationUser> _userManager;

    public MemberPortalService(
        GymDbContext dbContext,
        ICurrentMemberDeviceAccessor currentDevice,
        IPaymentService paymentService,
        ISubscriptionService subscriptionService,
        UserManager<ApplicationUser> userManager)
    {
        _dbContext = dbContext;
        _currentDevice = currentDevice;
        _paymentService = paymentService;
        _subscriptionService = subscriptionService;
        _userManager = userManager;
    }

    public async Task<MemberPortalDashboardResponse> GetDashboardAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var membership = await _subscriptionService.ListForMemberAsync(member.Id, cancellationToken);
        var fees = await _paymentService.GetMemberSummaryAsync(member.Id, cancellationToken);
        var today = GymTimeZone.Today();
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var latestAttendance = await _dbContext.AttendanceRecords.AsNoTracking()
            .Where(x => x.MemberId == member.Id)
            .OrderByDescending(x => x.AttendanceDate)
            .Select(x => (DateOnly?)x.AttendanceDate)
            .FirstOrDefaultAsync(cancellationToken);
        var monthCount = await _dbContext.AttendanceRecords.CountAsync(
            x => x.MemberId == member.Id && x.AttendanceDate >= monthStart && x.AttendanceDate <= today,
            cancellationToken);

        var current = membership.Current;
        var expired = membership.Subscriptions
            .Where(x => x.Status == SubscriptionStatus.Expired)
            .OrderByDescending(x => x.EndDate)
            .FirstOrDefault();
        var display = current ?? expired;
        return new MemberPortalDashboardResponse
        {
            FullName = member.FullName,
            MemberCode = member.MemberCode,
            AccountStatus = member.AccountStatus,
            CurrentPlanName = display?.PlanName,
            MembershipStartDate = display?.StartDate,
            MembershipEndDate = display?.EndDate,
            MembershipStatus = display?.Status.ToString() ?? "None",
            OutstandingAmount = fees.OutstandingAmount,
            TotalReceived = fees.TotalReceived,
            LatestAttendanceDate = latestAttendance,
            CurrentMonthAttendanceCount = monthCount,
            MembershipMessage = current is null
                ? expired is null
                    ? "No current subscription is assigned."
                    : "Your membership has expired. Payment history remains available."
                : current.Status == SubscriptionStatus.Scheduled
                    ? "Your membership is scheduled and has not started yet."
                    : null
        };
    }

    public async Task<MemberPortalProfileResponse> GetProfileAsync(CancellationToken cancellationToken)
    {
        return MapProfile(await LoadActiveMemberAsync(cancellationToken));
    }

    public async Task<MemberPortalProfileResponse> UpdateProfileAsync(
        MemberPortalProfileUpdateRequest request,
        CancellationToken cancellationToken)
    {
        MemberPortalValidator.ValidateProfile(request);
        var member = await LoadActiveMemberAsync(cancellationToken, tracking: true);
        var mobile = MobileNumber.Normalize(request.MobileNumber);
        var duplicate = await _dbContext.Members.AnyAsync(
            x => x.MobileNumber == mobile && x.Id != member.Id,
            cancellationToken);
        if (duplicate)
        {
            throw new ConflictException("A member with this mobile number already exists.");
        }

        var mobileChanged = !string.Equals(member.MobileNumber, mobile, StringComparison.Ordinal);
        member.FullName = request.FullName.Trim();
        member.MobileNumber = mobile;
        member.Email = NormalizeOptional(request.Email);
        member.DateOfBirth = request.DateOfBirth;
        member.Gender = request.Gender ?? Gender.Unspecified;
        member.Address = NormalizeOptional(request.Address);
        member.EmergencyContactName = NormalizeOptional(request.EmergencyContactName);
        member.EmergencyContactPhone = string.IsNullOrWhiteSpace(request.EmergencyContactPhone)
            ? null
            : MobileNumber.Normalize(request.EmergencyContactPhone);
        member.UpdatedAtUtc = DateTime.UtcNow;
        if (mobileChanged)
        {
            member.MustActivateDevice = true;
            foreach (var device in member.Devices.Where(x => x.RevokedAtUtc is null))
            {
                device.RevokedAtUtc = DateTime.UtcNow;
            }

            await _dbContext.RevokeQrCredentialAsync(member.Id, cancellationToken);
        }

        var user = await _userManager.FindByIdAsync(member.UserId);
        if (user is not null)
        {
            user.PhoneNumber = mobile;
            user.Email = member.Email;
            await _userManager.UpdateAsync(user);
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("A member with this mobile number already exists.");
        }

        return MapProfile(member);
    }

    public async Task<MemberPortalMembershipResponse> GetMembershipAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var history = await _subscriptionService.ListForMemberAsync(member.Id, cancellationToken);
        var fees = await _paymentService.GetMemberSummaryAsync(member.Id, cancellationToken);
        var feeLookup = fees.Subscriptions.ToDictionary(x => x.SubscriptionId);
        var today = GymTimeZone.Today();

        return new MemberPortalMembershipResponse
        {
            Current = history.Current,
            Message = history.Current is null
                ? history.Subscriptions.Any(x => x.Status == SubscriptionStatus.Expired)
                    ? "Your membership has expired. Payment history remains available."
                    : history.Subscriptions.Count == 0
                        ? "No current subscription is assigned."
                        : "No active subscription exists."
                : history.Current.Status == SubscriptionStatus.Scheduled
                    ? "Your membership is scheduled and has not started yet."
                    : null,
            Subscriptions = history.Subscriptions.Select(subscription =>
            {
                feeLookup.TryGetValue(subscription.Id, out var fee);
                return new MemberPortalSubscriptionResponse
                {
                    Id = subscription.Id,
                    PlanName = subscription.PlanName,
                    StartDate = subscription.StartDate,
                    EndDate = subscription.EndDate,
                    Status = SubscriptionCalendar.ResolveStatus(subscription.StartDate, subscription.EndDate, subscription.Status, today),
                    AgreedPrice = subscription.AgreedPrice,
                    PaymentStatus = fee?.PaymentStatus ?? FeePaymentStatus.Unpaid,
                    OutstandingAmount = fee?.OutstandingAmount ?? subscription.AgreedPrice,
                    TotalReceived = fee?.TotalReceived ?? 0
                };
            }).ToArray()
        };
    }

    public async Task<MemberPortalPaymentsResponse> GetPaymentsAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var summary = await _paymentService.GetMemberSummaryAsync(member.Id, cancellationToken);
        var paymentIds = summary.Payments.Select(x => x.Id).ToArray();
        var refunds = await _dbContext.PaymentRefunds.AsNoTracking()
            .Where(x => paymentIds.Contains(x.PaymentId))
            .OrderBy(x => x.RefundedAtUtc)
            .ToListAsync(cancellationToken);
        var refundsByPayment = refunds.GroupBy(x => x.PaymentId).ToDictionary(x => x.Key, x => x.ToArray());
        var payments = summary.Payments.Select(payment => new MemberPortalPaymentResponse
        {
            Id = payment.Id,
            ReceiptNumber = payment.ReceiptNumber,
            PlanName = payment.PlanName,
            Amount = payment.Amount,
            Method = payment.Method,
            PaidAtUtc = payment.PaidAtUtc,
            TransactionReference = payment.TransactionReference,
            IsReversed = payment.IsReversed,
            RefundedAmount = payment.RefundedAmount,
            NetAmount = payment.NetAmount,
            Reversal = payment.Reversal is null
                ? null
                : new MemberPortalReversalResponse
                {
                    Reason = payment.Reversal.Reason,
                    ReversedAtUtc = payment.Reversal.ReversedAtUtc
                },
            Refunds = refundsByPayment.TryGetValue(payment.Id, out var paymentRefunds)
                ? paymentRefunds.Select(refund => new MemberPortalRefundResponse
                {
                    Id = refund.Id,
                    Amount = refund.Amount,
                    Method = refund.Method,
                    RefundedAtUtc = refund.RefundedAtUtc,
                    Reason = refund.Reason
                }).ToArray()
                : []
        }).ToArray();

        return new MemberPortalPaymentsResponse
        {
            OutstandingAmount = summary.OutstandingAmount,
            TotalReceived = summary.TotalReceived,
            TotalRefunded = summary.TotalRefunded,
            Subscriptions = summary.Subscriptions,
            Payments = payments
        };
    }

    public async Task<PaymentReceiptResponse> GetReceiptAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var payment = await _dbContext.Payments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == paymentId, cancellationToken)
            ?? throw new NotFoundException("The payment was not found.");
        if (payment.MemberId != member.Id)
        {
            throw new NotFoundException("The payment was not found.");
        }

        return await _paymentService.GetReceiptAsync(paymentId, cancellationToken);
    }

    public async Task<MemberPortalAttendanceResponse> GetAttendanceAsync(
        MemberPortalAttendanceQuery query,
        CancellationToken cancellationToken)
    {
        MemberPortalValidator.ValidateAttendance(query);
        var member = await LoadActiveMemberAsync(cancellationToken);
        var today = GymTimeZone.Today();
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var records = _dbContext.AttendanceRecords.AsNoTracking()
            .Include(x => x.Member)
            .Where(x => x.MemberId == member.Id);

        if (query.From.HasValue)
        {
            records = records.Where(x => x.AttendanceDate >= query.From.Value);
        }

        if (query.To.HasValue)
        {
            records = records.Where(x => x.AttendanceDate <= query.To.Value);
        }

        var totalCount = await records.CountAsync(cancellationToken);
        var items = await records
            .OrderByDescending(x => x.AttendanceDate)
            .ThenByDescending(x => x.CheckInAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);
        var todayRecord = await _dbContext.AttendanceRecords.AsNoTracking()
            .FirstOrDefaultAsync(x => x.MemberId == member.Id && x.AttendanceDate == today, cancellationToken);
        var monthCount = await _dbContext.AttendanceRecords.CountAsync(
            x => x.MemberId == member.Id && x.AttendanceDate >= monthStart && x.AttendanceDate <= today,
            cancellationToken);

        return new MemberPortalAttendanceResponse
        {
            CheckedInToday = todayRecord is not null,
            TodayCheckInAtUtc = todayRecord?.CheckInAtUtc,
            CurrentMonthAttendanceCount = monthCount,
            History = new PagedResult<AttendanceRecordResponse>
            {
                Items = items.Select(record => new AttendanceRecordResponse
                {
                    Id = record.Id,
                    MemberId = record.MemberId,
                    MemberCode = record.Member.MemberCode,
                    MemberName = record.Member.FullName,
                    CheckInAtUtc = record.CheckInAtUtc,
                    AttendanceDate = record.AttendanceDate,
                    Method = record.Method,
                    RecordedAtUtc = record.RecordedAtUtc,
                    IsCorrected = record.CorrectedAtUtc.HasValue,
                    OriginalCheckInAtUtc = record.OriginalCheckInAtUtc,
                    OriginalAttendanceDate = record.OriginalAttendanceDate,
                    OriginalMethod = record.OriginalMethod,
                    CorrectedAtUtc = record.CorrectedAtUtc,
                    CorrectedByUserName = null,
                    CorrectionReason = record.CorrectionReason
                }).ToArray(),
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            }
        };
    }

    public async Task<IReadOnlyList<MemberPortalDeviceResponse>> GetDevicesAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var devices = await _dbContext.MemberDevices.AsNoTracking()
            .Where(x => x.MemberId == member.Id)
            .OrderByDescending(x => x.LastSeenAtUtc)
            .ToListAsync(cancellationToken);

        return devices.Select(device => new MemberPortalDeviceResponse
        {
            Id = device.Id,
            DeviceName = device.DeviceName,
            CreatedAtUtc = device.CreatedAtUtc,
            LastSeenAtUtc = device.LastSeenAtUtc,
            IsCurrent = device.Id == _currentDevice.DeviceId,
            IsRevoked = device.RevokedAtUtc.HasValue
        }).ToArray();
    }

    public async Task RevokeDeviceAsync(Guid deviceId, CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        if (deviceId == _currentDevice.DeviceId)
        {
            throw new ConflictException("Use logout to sign out of the current device.");
        }

        var device = await _dbContext.MemberDevices
            .FirstOrDefaultAsync(x => x.Id == deviceId && x.MemberId == member.Id, cancellationToken)
            ?? throw new NotFoundException("The device was not found.");

        if (device.RevokedAtUtc is null)
        {
            device.RevokedAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<Domain.Entities.Member> LoadActiveMemberAsync(CancellationToken cancellationToken, bool tracking = false)
    {
        var query = tracking ? _dbContext.Members.Include(x => x.Devices) : _dbContext.Members.AsNoTracking();
        var member = await query.FirstOrDefaultAsync(x => x.Id == _currentDevice.MemberId, cancellationToken)
            ?? throw new UnauthorizedAppException("Device activation is required.");
        if (member.AccountStatus != MemberAccountStatus.Active)
        {
            throw new UnauthorizedAppException("This member account is inactive.");
        }

        var deviceActive = await _dbContext.MemberDevices.AnyAsync(
            x => x.Id == _currentDevice.DeviceId && x.MemberId == member.Id && x.RevokedAtUtc == null,
            cancellationToken);
        if (!deviceActive)
        {
            throw new UnauthorizedAppException("Device activation is required.");
        }

        return member;
    }

    private static MemberPortalProfileResponse MapProfile(Domain.Entities.Member member) => new()
    {
        FullName = member.FullName,
        MemberCode = member.MemberCode,
        MobileNumber = member.MobileNumber,
        Email = member.Email,
        DateOfBirth = member.DateOfBirth,
        Gender = member.Gender,
        Address = member.Address,
        EmergencyContactName = member.EmergencyContactName,
        EmergencyContactPhone = member.EmergencyContactPhone,
        JoiningDate = member.JoiningDate,
        AccountStatus = member.AccountStatus
    };

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
