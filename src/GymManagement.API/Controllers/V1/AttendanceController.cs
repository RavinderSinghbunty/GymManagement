using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
public sealed class AttendanceController : ControllerBase
{
    private readonly IAttendanceService _attendanceService;

    public AttendanceController(IAttendanceService attendanceService)
    {
        _attendanceService = attendanceService;
    }

    [HttpGet("api/v1/attendance")]
    [ProducesResponseType<PagedResult<AttendanceRecordResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] AttendanceListQuery query, CancellationToken cancellationToken)
    {
        return Ok(await _attendanceService.ListAsync(query, cancellationToken));
    }

    [HttpGet("api/v1/attendance/summary")]
    [ProducesResponseType<AttendanceSummaryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary([FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        return Ok(await _attendanceService.GetSummaryAsync(date, cancellationToken));
    }

    [HttpPost("api/v1/attendance/manual")]
    [ProducesResponseType<AttendanceRecordResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Manual([FromBody] ManualAttendanceRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _attendanceService.RecordManualAsync(request, cancellationToken));
    }

    [HttpPost("api/v1/attendance/{id:guid}/correct")]
    [ProducesResponseType<AttendanceRecordResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Correct(Guid id, [FromBody] CorrectAttendanceRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _attendanceService.CorrectAsync(id, request, cancellationToken));
    }

    [HttpGet("api/v1/members/{memberId:guid}/attendance")]
    [ProducesResponseType<IReadOnlyList<AttendanceRecordResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListForMember(Guid memberId, CancellationToken cancellationToken)
    {
        return Ok(await _attendanceService.ListForMemberAsync(memberId, cancellationToken));
    }

    [HttpGet("api/v1/admin/attendance/qr")]
    [ProducesResponseType<AttendanceQrResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Qr(CancellationToken cancellationToken)
    {
        return Ok(await _attendanceService.GetQrAsync(cancellationToken));
    }

    [HttpGet("api/v1/admin/attendance/settings")]
    [ProducesResponseType<AttendanceSettingsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Settings(CancellationToken cancellationToken)
    {
        return Ok(await _attendanceService.GetSettingsAsync(cancellationToken));
    }

    [HttpPut("api/v1/admin/attendance/settings")]
    [ProducesResponseType<AttendanceSettingsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSettings([FromBody] AttendanceSettingsUpdateRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _attendanceService.UpdateSettingsAsync(request, cancellationToken));
    }
}
