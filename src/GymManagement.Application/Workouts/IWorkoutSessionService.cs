using GymManagement.Application.Common;

namespace GymManagement.Application.Workouts;

public interface IWorkoutSessionService
{
    Task<MemberTodayWorkoutResponse> GetTodayAsync(CancellationToken cancellationToken);
    Task<WorkoutSessionResponse?> GetActiveAsync(CancellationToken cancellationToken);
    Task<WorkoutSessionResponse> StartOrResumeAsync(StartWorkoutSessionRequest request, CancellationToken cancellationToken);
    Task<WorkoutSessionResponse> GetSessionAsync(Guid sessionId, CancellationToken cancellationToken);
    Task<WorkoutSessionResponse> RecordSetAsync(Guid sessionId, Guid sessionExerciseId, int setNumber, RecordWorkoutSetRequest request, CancellationToken cancellationToken);
    Task<WorkoutSessionResponse> CompleteExerciseAsync(Guid sessionId, Guid sessionExerciseId, CancellationToken cancellationToken);
    Task<WorkoutSessionResponse> SkipExerciseAsync(Guid sessionId, Guid sessionExerciseId, SkipWorkoutExerciseRequest request, CancellationToken cancellationToken);
    Task<WorkoutSessionResponse> AbandonAsync(Guid sessionId, CancellationToken cancellationToken);
    Task<WorkoutSessionResponse> FinishAsync(Guid sessionId, FinishWorkoutSessionRequest request, CancellationToken cancellationToken);
    Task<PagedResult<WorkoutHistoryItemResponse>> GetHistoryAsync(WorkoutHistoryQuery query, CancellationToken cancellationToken);
}
