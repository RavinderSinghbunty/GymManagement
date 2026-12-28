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
    [ProducesResponseType<MemberWorkoutConsistencyDashboardResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.GetDashboardAsync(cancellationToken));
    }

    [HttpGet("goal")]
    [ProducesResponseType<WeeklyWorkoutGoalResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Goal(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.GetWeeklyGoalAsync(cancellationToken));
    }

    [HttpPut("goal")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<WeeklyWorkoutGoalResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateGoal([FromBody] UpdateWeeklyWorkoutGoalRequest request, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.UpdateWeeklyGoalAsync(request, cancellationToken));
    }

    [HttpGet("calendar")]
    [ProducesResponseType<WorkoutConsistencyCalendarResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Calendar([FromQuery] WorkoutConsistencyMonthQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.GetCalendarAsync(query, cancellationToken));
    }

    [HttpGet("achievements")]
    [ProducesResponseType<WorkoutAchievementsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Achievements(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.GetAchievementsAsync(cancellationToken));
    }

    [HttpGet("insights")]
    [ProducesResponseType<WorkoutConsistencyInsightResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Insights([FromQuery] WorkoutConsistencyMonthQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _consistencyService.GetInsightsAsync(query, cancellationToken));
    }

    [HttpGet("streaks")]
    [ProducesResponseType<WorkoutStreakResponse>(StatusCodes.Status200OK)]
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
