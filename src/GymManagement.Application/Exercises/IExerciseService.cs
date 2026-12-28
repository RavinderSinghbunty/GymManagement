using GymManagement.Application.Common;

namespace GymManagement.Application.Exercises;

public interface IExerciseService
{
    Task<PagedResult<ExerciseResponse>> ListAsync(ExerciseListQuery query, CancellationToken cancellationToken);
    Task<ExerciseResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<ExerciseResponse> CreateAsync(ExerciseUpsertRequest request, CancellationToken cancellationToken);
    Task<ExerciseResponse> UpdateAsync(Guid id, ExerciseUpsertRequest request, CancellationToken cancellationToken);
    Task<ExerciseResponse> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken);
}
