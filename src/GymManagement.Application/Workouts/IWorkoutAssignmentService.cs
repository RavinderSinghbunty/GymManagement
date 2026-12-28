using GymManagement.Application.Common;

namespace GymManagement.Application.Workouts;

public interface IWorkoutAssignmentService
{
    Task<PagedResult<WorkoutAssignmentResponse>> ListAsync(WorkoutAssignmentListQuery query, CancellationToken cancellationToken);
    Task<WorkoutAssignmentResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<MemberWorkoutAssignmentHistoryResponse> GetMemberHistoryAsync(Guid memberId, CancellationToken cancellationToken);
    Task<WorkoutAssignmentResponse> AssignAsync(AssignWorkoutPlanRequest request, CancellationToken cancellationToken);
    Task<WorkoutAssignmentResponse> EndAsync(Guid id, EndWorkoutAssignmentRequest request, CancellationToken cancellationToken);
    Task<MemberAssignedWorkoutResponse> GetCurrentForAuthenticatedMemberAsync(CancellationToken cancellationToken);
}
