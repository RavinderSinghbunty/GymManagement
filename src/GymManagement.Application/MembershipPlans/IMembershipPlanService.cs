using GymManagement.Application.Common;
using GymManagement.Domain.Enums;

namespace GymManagement.Application.MembershipPlans;

public interface IMembershipPlanService
{
    Task<PagedResult<MembershipPlanResponse>> ListAsync(MembershipPlanListQuery query, CancellationToken cancellationToken);
    Task<MembershipPlanResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<MembershipPlanResponse> CreateAsync(MembershipPlanUpsertRequest request, CancellationToken cancellationToken);
    Task<MembershipPlanResponse> UpdateAsync(Guid id, MembershipPlanUpsertRequest request, CancellationToken cancellationToken);
    Task<MembershipPlanResponse> SetStatusAsync(Guid id, MembershipPlanStatus status, CancellationToken cancellationToken);
}
