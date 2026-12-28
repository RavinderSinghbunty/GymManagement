using GymManagement.API.Filters;
using GymManagement.Application.Attendance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Policy = "MemberDevice")]
[Route("api/v1/member-attendance")]
public sealed class MemberAttendanceController : ControllerBase
{
    private readonly IAttendanceService _attendanceService;

    public MemberAttendanceController(IAttendanceService attendanceService)
    {
        _attendanceService = attendanceService;
    }

    [HttpPost("check-in")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<AttendanceRecordResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckIn(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _attendanceService.CheckInAsync(cancellationToken));
    }

    [HttpGet("today")]
    [ProducesResponseType<MemberAttendanceTodayResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Today(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _attendanceService.GetTodayAsync(cancellationToken));
    }

    [HttpGet("history")]
    [ProducesResponseType<IReadOnlyList<AttendanceRecordResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _attendanceService.GetHistoryAsync(cancellationToken));
    }
}
