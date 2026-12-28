using GymManagement.Application.Exercises;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/exercises")]
public sealed class ExercisesController : ControllerBase
{
    private readonly IExerciseService _exerciseService;

    public ExercisesController(IExerciseService exerciseService)
    {
        _exerciseService = exerciseService;
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] ExerciseListQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _exerciseService.ListAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _exerciseService.GetAsync(id, cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ExerciseUpsertRequest request, CancellationToken cancellationToken)
    {
        DisableCaching();
        var created = await _exerciseService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] ExerciseUpsertRequest request, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _exerciseService.UpdateAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _exerciseService.SetActiveAsync(id, true, cancellationToken));
    }

    [HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _exerciseService.SetActiveAsync(id, false, cancellationToken));
    }

    private void DisableCaching() => Response.Headers.CacheControl = "no-store";
}
