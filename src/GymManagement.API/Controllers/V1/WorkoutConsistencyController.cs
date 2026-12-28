using GymManagement.Application.Consistency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/workout-consistency")]
public sealed class WorkoutConsistencyController : ControllerBase
{
    private readonly IWorkoutConsistencyService _consistencyService;

    public WorkoutConsistencyController(IWorkoutConsistencyService consistencyService)
    {
        _consistencyService = consistencyService;
    }

    [HttpGet]
    [ProducesResponseType<AdminWorkoutConsistencyOverviewResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Overview([FromQuery] AdminWorkoutConsistencyQuery query, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _consistencyService.GetAdminOverviewAsync(query, cancellationToken));
    }

    [HttpGet("members/{memberId:guid}")]
    [ProducesResponseType<MemberWorkoutConsistencyDashboardResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MemberSummary(Guid memberId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _consistencyService.GetAdminMemberSummaryAsync(memberId, cancellationToken));
    }
}
