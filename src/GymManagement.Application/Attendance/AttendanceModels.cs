using GymManagement.Domain.Enums;

namespace GymManagement.Application.Attendance;

public sealed class ActivateDeviceRequest
{
    public string MobileNumber { get; set; } = string.Empty;
    public string Pin { get; set; } = string.Empty;
    public string? DeviceName { get; set; }
}

public sealed class MemberDeviceSessionResponse
{
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public MemberAccountStatus AccountStatus { get; set; }
    public string MembershipStatus { get; set; } = string.Empty;
    public bool CheckedInToday { get; set; }
    public DateTime? TodayCheckInAtUtc { get; set; }
    public bool CanCheckIn { get; set; }
    public string? CheckInBlockedReason { get; set; }
}

public sealed class MemberAttendanceTodayResponse
{
    public bool CheckedIn { get; set; }
    public AttendanceRecordResponse? Record { get; set; }
}

public sealed class AttendanceListQuery
{
    public string? Search { get; set; }
    public DateOnly? Date { get; set; }
    public Guid? MemberId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed class ManualAttendanceRequest
{
    public Guid MemberId { get; set; }
    public DateTime? CheckInAtUtc { get; set; }
}

public sealed class CorrectAttendanceRequest
{
    public DateTime CheckInAtUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public sealed class AttendanceRecordResponse
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public DateTime CheckInAtUtc { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public AttendanceMethod Method { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public bool IsCorrected { get; set; }
    public DateTime OriginalCheckInAtUtc { get; set; }
    public DateOnly OriginalAttendanceDate { get; set; }
    public AttendanceMethod OriginalMethod { get; set; }
    public DateTime? CorrectedAtUtc { get; set; }
    public string? CorrectedByUserName { get; set; }
    public string? CorrectionReason { get; set; }
}

public sealed class AttendanceSummaryResponse
{
    public DateOnly Date { get; set; }
    public int CheckInCount { get; set; }
}

public sealed class AttendanceQrResponse
{
    public string GymName { get; set; } = string.Empty;
    public string AttendanceUrl { get; set; } = string.Empty;
}

public sealed class AttendanceSettingsResponse
{
    public string GymName { get; set; } = string.Empty;
    public string AttendanceUrl { get; set; } = string.Empty;
    public bool AllowExpiredMembership { get; set; }
    public int MaxActiveDevices { get; set; }
    public int MonthlyAttendanceGoalDays { get; set; }
}

public sealed class AttendanceSettingsUpdateRequest
{
    public string GymName { get; set; } = string.Empty;
    public string AttendanceUrl { get; set; } = string.Empty;
    public bool AllowExpiredMembership { get; set; }
    public int MaxActiveDevices { get; set; } = 2;
    public int MonthlyAttendanceGoalDays { get; set; } = 12;
}

public sealed class DeviceActivationResult
{
    public required MemberDeviceSessionResponse Session { get; init; }
    public required Guid DeviceId { get; init; }
    public required string DeviceToken { get; init; }
}
