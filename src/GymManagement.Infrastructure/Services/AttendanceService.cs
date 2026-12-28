using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Application.Engagement;
using GymManagement.Application.Payments;
using GymManagement.Domain;
using GymManagement.Domain.Attendance;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class AttendanceService : IAttendanceService
{
    private readonly GymDbContext _dbContext;
    private readonly GymSettingsStore _settingsStore;
    private readonly ICurrentMemberDeviceAccessor _currentDevice;
    private readonly ICurrentAdminAccessor _currentAdmin;
    private readonly IEngagementService _engagementService;

    public AttendanceService(
        GymDbContext dbContext,
        GymSettingsStore settingsStore,
        ICurrentMemberDeviceAccessor currentDevice,
        ICurrentAdminAccessor currentAdmin,
        IEngagementService engagementService)
    {
        _dbContext = dbContext;
        _settingsStore = settingsStore;
        _currentDevice = currentDevice;
        _currentAdmin = currentAdmin;
        _engagementService = engagementService;
    }

    public async Task<AttendanceRecordResponse> CheckInAsync(CancellationToken cancellationToken)
    {
        var device = await LoadActiveDeviceAsync(cancellationToken);
        return await RecordAsync(
            device.Member,
            device.Id,
            AttendanceMethod.Qr,
            DateTime.UtcNow,
            cancellationToken);
    }

    public async Task<MemberAttendanceTodayResponse> GetTodayAsync(CancellationToken cancellationToken)
    {
        await LoadActiveDeviceAsync(cancellationToken);
        var today = GymTimeZone.Today();
        var record = await AttendanceQuery()
            .FirstOrDefaultAsync(
                x => x.MemberId == _currentDevice.MemberId && x.AttendanceDate == today,
                cancellationToken);

        return new MemberAttendanceTodayResponse
        {
            CheckedIn = record is not null,
            Record = record is null ? null : Map(record)
        };
    }

    public async Task<IReadOnlyList<AttendanceRecordResponse>> GetHistoryAsync(CancellationToken cancellationToken)
    {
        await LoadActiveDeviceAsync(cancellationToken);
        var records = await AttendanceQuery()
            .Where(x => x.MemberId == _currentDevice.MemberId)
            .OrderByDescending(x => x.AttendanceDate)
            .ThenByDescending(x => x.CheckInAtUtc)
            .Take(30)
            .ToListAsync(cancellationToken);
        return records.Select(Map).ToArray();
    }

    public async Task<PagedResult<AttendanceRecordResponse>> ListAsync(AttendanceListQuery query, CancellationToken cancellationToken)
    {
        AttendanceValidator.ValidateList(query);
        var records = AttendanceQuery();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            records = records.Where(x => x.Member.FullName.Contains(search) || x.Member.MemberCode.Contains(search));
        }

        if (query.Date.HasValue)
        {
            records = records.Where(x => x.AttendanceDate == query.Date.Value);
        }

        if (query.MemberId.HasValue)
        {
            records = records.Where(x => x.MemberId == query.MemberId.Value);
        }

        var totalCount = await records.CountAsync(cancellationToken);
        var items = await records
            .OrderByDescending(x => x.AttendanceDate)
            .ThenByDescending(x => x.CheckInAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<AttendanceRecordResponse>
        {
            Items = items.Select(Map).ToArray(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<AttendanceSummaryResponse> GetSummaryAsync(DateOnly? date, CancellationToken cancellationToken)
    {
        var attendanceDate = date ?? GymTimeZone.Today();
        var count = await _dbContext.AttendanceRecords.CountAsync(x => x.AttendanceDate == attendanceDate, cancellationToken);
        return new AttendanceSummaryResponse
        {
            Date = attendanceDate,
            CheckInCount = count
        };
    }

    public async Task<AttendanceRecordResponse> RecordManualAsync(ManualAttendanceRequest request, CancellationToken cancellationToken)
    {
        AttendanceValidator.ValidateManual(request);
        var member = await _dbContext.Members
            .Include(x => x.Subscriptions)
            .FirstOrDefaultAsync(x => x.Id == request.MemberId, cancellationToken)
            ?? throw new NotFoundException("The member was not found.");

        return await RecordAsync(
            member,
            deviceId: null,
            AttendanceMethod.Manual,
            ToUtc(request.CheckInAtUtc, DateTime.UtcNow),
            cancellationToken);
    }

    public async Task<AttendanceRecordResponse> CorrectAsync(Guid id, CorrectAttendanceRequest request, CancellationToken cancellationToken)
    {
        AttendanceValidator.ValidateCorrection(request);
        var record = await _dbContext.AttendanceRecords
            .Include(x => x.Member)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The attendance record was not found.");

        var checkInAtUtc = ToUtc(request.CheckInAtUtc, request.CheckInAtUtc);
        var attendanceDate = GymTimeZone.ToLocalDate(checkInAtUtc);
        var duplicate = await _dbContext.AttendanceRecords.AnyAsync(
            x => x.MemberId == record.MemberId && x.AttendanceDate == attendanceDate && x.Id != record.Id,
            cancellationToken);
        if (duplicate)
        {
            throw new ConflictException("The member already has attendance recorded for that gym day.");
        }

        record.CheckInAtUtc = checkInAtUtc;
        record.AttendanceDate = attendanceDate;
        record.CorrectedAtUtc = DateTime.UtcNow;
        record.CorrectedByUserId = _currentAdmin.UserId;
        record.CorrectedByUserName = _currentAdmin.UserName;
        record.CorrectionReason = request.Reason.Trim();
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _engagementService.TryAwardAfterAttendanceAsync(record.MemberId, cancellationToken);
        return Map(record);
    }

    public async Task<IReadOnlyList<AttendanceRecordResponse>> ListForMemberAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Members.AnyAsync(x => x.Id == memberId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundException("The member was not found.");
        }

        var records = await AttendanceQuery()
            .Where(x => x.MemberId == memberId)
            .OrderByDescending(x => x.AttendanceDate)
            .ThenByDescending(x => x.CheckInAtUtc)
            .ToListAsync(cancellationToken);
        return records.Select(Map).ToArray();
    }

    public async Task<AttendanceQrResponse> GetQrAsync(CancellationToken cancellationToken)
    {
        var settings = await _settingsStore.GetAsync(cancellationToken);
        return new AttendanceQrResponse
        {
            GymName = settings.GymName,
            AttendanceUrl = settings.AttendanceUrl
        };
    }

    public async Task<AttendanceSettingsResponse> GetSettingsAsync(CancellationToken cancellationToken)
    {
        return MapSettings(await _settingsStore.GetAsync(cancellationToken));
    }

    public async Task<AttendanceSettingsResponse> UpdateSettingsAsync(
        AttendanceSettingsUpdateRequest request,
        CancellationToken cancellationToken)
    {
        AttendanceValidator.ValidateSettings(request);
        var settings = await _settingsStore.GetAsync(cancellationToken);
        settings.GymName = request.GymName.Trim();
        settings.AttendanceUrl = request.AttendanceUrl.Trim();
        settings.AllowExpiredMembership = request.AllowExpiredMembership;
        settings.MaxActiveDevices = request.MaxActiveDevices;
        if (settings.MonthlyAttendanceGoalDays != request.MonthlyAttendanceGoalDays)
        {
            var today = GymTimeZone.Today();
            var currentGoal = await _dbContext.MonthlyAttendanceGoals
                .FirstOrDefaultAsync(x => x.Year == today.Year && x.Month == today.Month, cancellationToken);
            if (currentGoal is null)
            {
                _dbContext.MonthlyAttendanceGoals.Add(new GymManagement.Domain.Entities.MonthlyAttendanceGoal
                {
                    Id = Guid.NewGuid(),
                    Year = today.Year,
                    Month = today.Month,
                    TargetDays = settings.MonthlyAttendanceGoalDays,
                    CreatedAtUtc = DateTime.UtcNow
                });
            }
        }

        settings.MonthlyAttendanceGoalDays = request.MonthlyAttendanceGoalDays;
        settings.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapSettings(settings);
    }

    private async Task<AttendanceRecordResponse> RecordAsync(
        Member member,
        Guid? deviceId,
        AttendanceMethod method,
        DateTime checkInAtUtc,
        CancellationToken cancellationToken)
    {
        var settings = await _settingsStore.GetAsync(cancellationToken);
        var attendanceDate = GymTimeZone.ToLocalDate(checkInAtUtc);

        var response = await ExecuteLockedAsync(member.Id, async () =>
        {
            var current = await _dbContext.Members
                .Include(x => x.Subscriptions)
                .FirstAsync(x => x.Id == member.Id, cancellationToken);

            if (deviceId.HasValue)
            {
                var device = await _dbContext.MemberDevices
                    .FirstOrDefaultAsync(x => x.Id == deviceId.Value, cancellationToken);
                if (device is null || device.RevokedAtUtc is not null || device.MemberId != current.Id)
                {
                    throw new UnauthorizedAppException("Device activation is required.");
                }

                device.LastSeenAtUtc = DateTime.UtcNow;
            }

            var eligibility = AttendanceEligibility.Evaluate(
                current.AccountStatus,
                current.Subscriptions.Select(x => (x.StartDate, x.EndDate, x.Status)),
                attendanceDate,
                settings.AllowExpiredMembership);
            if (!eligibility.IsAllowed)
            {
                throw new ConflictException(eligibility.Reason ?? "Attendance is not allowed.");
            }

            var existing = await _dbContext.AttendanceRecords
                .FirstOrDefaultAsync(x => x.MemberId == current.Id && x.AttendanceDate == attendanceDate, cancellationToken);
            if (existing is not null)
            {
                if (method == AttendanceMethod.Qr)
                {
                    existing.Member = current;
                    return Map(existing);
                }

                throw new ConflictException("Attendance is already recorded for this gym day.");
            }

            var now = DateTime.UtcNow;
            var record = new AttendanceRecord
            {
                Id = Guid.NewGuid(),
                MemberId = current.Id,
                MemberDeviceId = deviceId,
                CheckInAtUtc = checkInAtUtc,
                AttendanceDate = attendanceDate,
                Method = method,
                RecordedAtUtc = now,
                OriginalCheckInAtUtc = checkInAtUtc,
                OriginalAttendanceDate = attendanceDate,
                OriginalMethod = method
            };

            _dbContext.AttendanceRecords.Add(record);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                if (method == AttendanceMethod.Qr)
                {
                    var recorded = await _dbContext.AttendanceRecords
                        .FirstOrDefaultAsync(x => x.MemberId == current.Id && x.AttendanceDate == attendanceDate, cancellationToken);
                    if (recorded is not null)
                    {
                        recorded.Member = current;
                        return Map(recorded);
                    }
                }

                throw new ConflictException("Attendance is already recorded for this gym day.");
            }

            record.Member = current;
            return Map(record);
        }, cancellationToken);

        await _engagementService.TryAwardAfterAttendanceAsync(member.Id, cancellationToken);
        return response;
    }

    private async Task<MemberDevice> LoadActiveDeviceAsync(CancellationToken cancellationToken)
    {
        var device = await _dbContext.MemberDevices
            .Include(x => x.Member)
            .ThenInclude(x => x.Subscriptions)
            .FirstOrDefaultAsync(x => x.Id == _currentDevice.DeviceId, cancellationToken);

        if (device is null ||
            device.RevokedAtUtc is not null ||
            device.MemberId != _currentDevice.MemberId ||
            device.Member.AccountStatus != MemberAccountStatus.Active)
        {
            throw new UnauthorizedAppException("Device activation is required.");
        }

        return device;
    }

    private IQueryable<AttendanceRecord> AttendanceQuery() =>
        _dbContext.AttendanceRecords.AsNoTracking().Include(x => x.Member);

    private async Task<T> ExecuteLockedAsync<T>(Guid memberId, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        var strategy = _dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM dbo.Members WITH (UPDLOCK, ROWLOCK) WHERE Id = {memberId}",
                cancellationToken);
            var result = await action();
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }

    private static AttendanceRecordResponse Map(AttendanceRecord record) => new()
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
        CorrectedByUserName = record.CorrectedByUserName,
        CorrectionReason = record.CorrectionReason
    };

    private static AttendanceSettingsResponse MapSettings(GymSettings settings) => new()
    {
        GymName = settings.GymName,
        AttendanceUrl = settings.AttendanceUrl,
        AllowExpiredMembership = settings.AllowExpiredMembership,
        MaxActiveDevices = settings.MaxActiveDevices,
        MonthlyAttendanceGoalDays = settings.MonthlyAttendanceGoalDays
    };

    private static DateTime ToUtc(DateTime? value, DateTime fallback)
    {
        if (!value.HasValue)
        {
            return fallback;
        }

        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }
}
