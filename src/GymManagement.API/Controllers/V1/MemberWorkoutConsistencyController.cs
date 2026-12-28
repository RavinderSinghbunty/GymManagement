using GymManagement.API.Filters;
using GymManagement.Application.Consistency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Route("api/v1/member-portal/consistency")]
[Authorize(Policy = "MemberDevice")]
public sealed class MemberWorkoutConsistencyController : ControllerBase
{
    private readonly IWorkoutConsistencyService _consistencyService;

    public MemberWorkoutConsistencyController(IWorkoutConsistencyService consistencyService)
    {
        _consistencyService = consistencyService;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.GetDashboardAsync(cancellationToken));
    }

    [HttpGet("goal")]
    public async Task<IActionResult> Goal(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.GetWeeklyGoalAsync(cancellationToken));
    }

    [HttpPut("goal")]
    [ValidateMemberAntiforgery]
    public async Task<IActionResult> UpdateGoal([FromBody] UpdateWeeklyWorkoutGoalRequest request, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.UpdateWeeklyGoalAsync(request, cancellationToken));
    }

    [HttpGet("calendar")]
    public async Task<IActionResult> Calendar([FromQuery] WorkoutConsistencyMonthQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.GetCalendarAsync(query, cancellationToken));
    }

    [HttpGet("achievements")]
    public async Task<IActionResult> Achievements(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.GetAchievementsAsync(cancellationToken));
    }

    [HttpGet("insights")]
    public async Task<IActionResult> Insights([FromQuery] WorkoutConsistencyMonthQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.GetInsightsAsync(query, cancellationToken));
    }

    [HttpGet("streaks")]
    public async Task<IActionResult> Streaks(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.GetStreaksAsync(cancellationToken));
    }

    private void DisableCaching()
    {
        Response.Headers.CacheControl = "no-store";
    }
}
