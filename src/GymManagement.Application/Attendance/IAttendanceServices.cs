using GymManagement.Application.Common;

namespace GymManagement.Application.Attendance;

public interface IMemberDeviceService
{
    Task<DeviceActivationResult> ActivateAsync(ActivateDeviceRequest request, CancellationToken cancellationToken);
    Task LogoutAsync(CancellationToken cancellationToken);
    Task<MemberDeviceSessionResponse> GetCurrentAsync(CancellationToken cancellationToken);
}

public interface IAttendanceService
{
    Task<AttendanceRecordResponse> CheckInAsync(CancellationToken cancellationToken);
    Task<KioskCheckInResponse> CheckInAtKioskAsync(KioskCheckInRequest request, CancellationToken cancellationToken);
    Task<MemberAttendanceTodayResponse> GetTodayAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AttendanceRecordResponse>> GetHistoryAsync(CancellationToken cancellationToken);
    Task<PagedResult<AttendanceRecordResponse>> ListAsync(AttendanceListQuery query, CancellationToken cancellationToken);
    Task<AttendanceSummaryResponse> GetSummaryAsync(DateOnly? date, CancellationToken cancellationToken);
    Task<AttendanceRecordResponse> RecordManualAsync(ManualAttendanceRequest request, CancellationToken cancellationToken);
    Task<AttendanceRecordResponse> CorrectAsync(Guid id, CorrectAttendanceRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<AttendanceRecordResponse>> ListForMemberAsync(Guid memberId, CancellationToken cancellationToken);
    Task<AttendanceQrResponse> GetQrAsync(CancellationToken cancellationToken);
    Task<AttendanceSettingsResponse> GetSettingsAsync(CancellationToken cancellationToken);
    Task<AttendanceSettingsResponse> UpdateSettingsAsync(AttendanceSettingsUpdateRequest request, CancellationToken cancellationToken);
}
