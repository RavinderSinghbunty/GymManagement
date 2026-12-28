using GymManagement.Application.Common;

namespace GymManagement.Application.Workouts;

public interface IWorkoutPlanService
{
    Task<PagedResult<WorkoutPlanListItemResponse>> ListAsync(WorkoutPlanListQuery query, CancellationToken cancellationToken);
    Task<WorkoutPlanDetailsResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<WorkoutPlanVersionResponse> GetVersionAsync(Guid planId, Guid versionId, CancellationToken cancellationToken);
    Task<WorkoutPlanDetailsResponse> CreateDraftAsync(WorkoutPlanUpsertRequest request, CancellationToken cancellationToken);
    Task<WorkoutPlanDetailsResponse> UpdateDraftAsync(Guid id, WorkoutPlanUpsertRequest request, CancellationToken cancellationToken);
    Task<WorkoutPlanDetailsResponse> CreateVersionAsync(Guid id, CancellationToken cancellationToken);
    Task<WorkoutPlanDetailsResponse> ActivateAsync(Guid id, CancellationToken cancellationToken);
    Task<WorkoutPlanDetailsResponse> DeactivateAsync(Guid id, CancellationToken cancellationToken);
}
