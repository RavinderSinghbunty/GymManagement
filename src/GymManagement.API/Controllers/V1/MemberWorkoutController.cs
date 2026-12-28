using GymManagement.API.Filters;
using GymManagement.Application.Common;
using GymManagement.Application.Workouts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Route("api/v1/member-portal/workouts")]
[Authorize(Policy = "MemberDevice")]
public sealed class MemberWorkoutController : ControllerBase
{
    private readonly IWorkoutSessionService _workoutSessionService;

    public MemberWorkoutController(IWorkoutSessionService workoutSessionService)
    {
        _workoutSessionService = workoutSessionService;
    }

    [HttpGet("today")]
    [ProducesResponseType<MemberTodayWorkoutResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Today(CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutSessionService.GetTodayAsync(cancellationToken));
    }

    [HttpGet("sessions/active")]
    [ProducesResponseType<WorkoutSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Active(CancellationToken cancellationToken)
    {
        DisableCaching();
        var session = await _workoutSessionService.GetActiveAsync(cancellationToken);
        return session is null
            ? new ContentResult { Content = "null", ContentType = "application/json", StatusCode = StatusCodes.Status200OK }
            : Ok(session);
    }

    [HttpPost("sessions")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<WorkoutSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Start([FromBody] StartWorkoutSessionRequest? request, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutSessionService.StartOrResumeAsync(request ?? new StartWorkoutSessionRequest(), cancellationToken));
    }

    [HttpGet("sessions/{sessionId:guid}")]
    [ProducesResponseType<WorkoutSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Session(Guid sessionId, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutSessionService.GetSessionAsync(sessionId, cancellationToken));
    }

    [HttpPut("sessions/{sessionId:guid}/exercises/{sessionExerciseId:guid}/sets/{setNumber:int}")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<WorkoutSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordSet(
        Guid sessionId,
        Guid sessionExerciseId,
        int setNumber,
        [FromBody] RecordWorkoutSetRequest request,
        CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutSessionService.RecordSetAsync(sessionId, sessionExerciseId, setNumber, request, cancellationToken));
    }

    [HttpPost("sessions/{sessionId:guid}/exercises/{sessionExerciseId:guid}/complete")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<WorkoutSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CompleteExercise(Guid sessionId, Guid sessionExerciseId, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutSessionService.CompleteExerciseAsync(sessionId, sessionExerciseId, cancellationToken));
    }

    [HttpPost("sessions/{sessionId:guid}/exercises/{sessionExerciseId:guid}/skip")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<WorkoutSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SkipExercise(
        Guid sessionId,
        Guid sessionExerciseId,
        [FromBody] SkipWorkoutExerciseRequest? request,
        CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutSessionService.SkipExerciseAsync(sessionId, sessionExerciseId, request ?? new SkipWorkoutExerciseRequest(), cancellationToken));
    }

    [HttpPost("sessions/{sessionId:guid}/abandon")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<WorkoutSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Abandon(Guid sessionId, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutSessionService.AbandonAsync(sessionId, cancellationToken));
    }

    [HttpPost("sessions/{sessionId:guid}/finish")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<WorkoutSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Finish(Guid sessionId, [FromBody] FinishWorkoutSessionRequest? request, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutSessionService.FinishAsync(sessionId, request ?? new FinishWorkoutSessionRequest(), cancellationToken));
    }

    [HttpGet("history")]
    [ProducesResponseType<PagedResult<WorkoutHistoryItemResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> History([FromQuery] WorkoutHistoryQuery query, CancellationToken cancellationToken)
    {
        DisableCaching();
        return Ok(await _workoutSessionService.GetHistoryAsync(query, cancellationToken));
    }

    private void DisableCaching()
    {
        Response.Headers.CacheControl = "no-store";
    }
}
