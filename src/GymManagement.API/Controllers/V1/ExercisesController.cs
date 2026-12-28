using GymManagement.Application.Common;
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
    [ProducesResponseType<PagedResult<ExerciseResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] ExerciseListQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _exerciseService.ListAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ExerciseResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _exerciseService.GetAsync(id, cancellationToken));
    }

    [HttpPost]
    [ProducesResponseType<ExerciseResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] ExerciseUpsertRequest request, CancellationToken cancellationToken)
    {
        DisableCaching();
        var created = await _exerciseService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<ExerciseResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] ExerciseUpsertRequest request, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _exerciseService.UpdateAsync(id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType<ExerciseResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _exerciseService.SetActiveAsync(id, true, cancellationToken));
    }

    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType<ExerciseResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _exerciseService.SetActiveAsync(id, false, cancellationToken));
    }

    private void DisableCaching() => Response.Headers.CacheControl = "no-store";
}
