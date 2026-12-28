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
    public async Task<IActionResult> CheckIn(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _attendanceService.CheckInAsync(cancellationToken));
    }

    [HttpGet("today")]
    public async Task<IActionResult> Today(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _attendanceService.GetTodayAsync(cancellationToken));
    }

    [HttpGet("history")]
    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _attendanceService.GetHistoryAsync(cancellationToken));
    }
}
