using GymManagement.Application.Common;

namespace GymManagement.Application.Performance;

public interface IWorkoutPerformanceService
{
    Task<PagedResult<WorkoutPerformanceExerciseListItemResponse>> GetExercisesAsync(
        WorkoutPerformanceExerciseListQuery query,
        CancellationToken cancellationToken);

    Task<WorkoutPerformanceDetailResponse> GetExerciseAsync(
        Guid exerciseId,
        WorkoutPerformanceDetailQuery query,
        CancellationToken cancellationToken);

    Task<WorkoutPerformanceSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken);
}
