using GymManagement.Application.Common;
using GymManagement.Application.Performance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Route("api/v1/member-portal/performance")]
[Authorize(Policy = "MemberDevice")]
public sealed class MemberWorkoutPerformanceController : ControllerBase
{
    private readonly IWorkoutPerformanceService _performanceService;

    public MemberWorkoutPerformanceController(IWorkoutPerformanceService performanceService)
    {
        _performanceService = performanceService;
    }

    [HttpGet("exercises")]
    [ProducesResponseType<PagedResult<WorkoutPerformanceExerciseListItemResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Exercises([FromQuery] WorkoutPerformanceExerciseListQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _performanceService.GetExercisesAsync(query, cancellationToken));
    }

    [HttpGet("exercises/{exerciseId:guid}")]
    [ProducesResponseType<WorkoutPerformanceDetailResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Exercise(
        Guid exerciseId,
        [FromQuery] WorkoutPerformanceDetailQuery query,
        CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _performanceService.GetExerciseAsync(exerciseId, query, cancellationToken));
    }

    [HttpGet("summary")]
    [ProducesResponseType<WorkoutPerformanceSummaryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _performanceService.GetSummaryAsync(cancellationToken));
    }

    private void DisableCaching()
    {
        Response.Headers.CacheControl = "no-store";
    }
}
