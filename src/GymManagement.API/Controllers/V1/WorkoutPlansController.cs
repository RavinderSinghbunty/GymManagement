using GymManagement.Application.Workouts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/workout-plans")]
public sealed class WorkoutPlansController : ControllerBase
{
    private readonly IWorkoutPlanService _workoutPlanService;

    public WorkoutPlansController(IWorkoutPlanService workoutPlanService)
    {
        _workoutPlanService = workoutPlanService;
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] WorkoutPlanListQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutPlanService.ListAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutPlanService.GetAsync(id, cancellationToken));
    }

    [HttpGet("{id:guid}/versions/{versionId:guid}")]
    public async Task<IActionResult> GetVersion(Guid id, Guid versionId, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutPlanService.GetVersionAsync(id, versionId, cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] WorkoutPlanUpsertRequest request, CancellationToken cancellationToken)
    {
        DisableCaching();
        var created = await _workoutPlanService.CreateDraftAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] WorkoutPlanUpsertRequest request, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutPlanService.UpdateDraftAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/versions")]
    public async Task<IActionResult> CreateVersion(Guid id, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutPlanService.CreateVersionAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutPlanService.ActivateAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutPlanService.DeactivateAsync(id, cancellationToken));
    }

    private void DisableCaching() => Response.Headers.CacheControl = "no-store";
}
