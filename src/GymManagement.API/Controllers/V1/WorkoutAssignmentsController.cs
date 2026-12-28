using GymManagement.Application.Common;
using GymManagement.Application.Workouts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/workout-assignments")]
public sealed class WorkoutAssignmentsController : ControllerBase
{
    private readonly IWorkoutAssignmentService _assignmentService;

    public WorkoutAssignmentsController(IWorkoutAssignmentService assignmentService)
    {
        _assignmentService = assignmentService;
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<WorkoutAssignmentResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] WorkoutAssignmentListQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _assignmentService.ListAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<WorkoutAssignmentResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _assignmentService.GetAsync(id, cancellationToken));
    }

    [HttpGet("members/{memberId:guid}")]
    [ProducesResponseType<MemberWorkoutAssignmentHistoryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MemberHistory(Guid memberId, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _assignmentService.GetMemberHistoryAsync(memberId, cancellationToken));
    }

    [HttpPost]
    [ProducesResponseType<WorkoutAssignmentResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Assign([FromBody] AssignWorkoutPlanRequest request, CancellationToken cancellationToken)
    {
        DisableCaching();
        var created = await _assignmentService.AssignAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPost("{id:guid}/end")]
    [ProducesResponseType<WorkoutAssignmentResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> End(Guid id, [FromBody] EndWorkoutAssignmentRequest? request, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _assignmentService.EndAsync(id, request ?? new EndWorkoutAssignmentRequest(), cancellationToken));
    }

    private void DisableCaching() => Response.Headers.CacheControl = "no-store";
}
