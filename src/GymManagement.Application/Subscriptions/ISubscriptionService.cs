namespace GymManagement.Application.Subscriptions;

public interface ISubscriptionService
{
    Task<MemberSubscriptionHistoryResponse> ListForMemberAsync(Guid memberId, CancellationToken cancellationToken);
    Task<MemberSubscriptionResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<MemberSubscriptionResponse> AssignAsync(Guid memberId, AssignSubscriptionRequest request, CancellationToken cancellationToken);
    Task<MemberSubscriptionResponse> RenewAsync(Guid subscriptionId, RenewSubscriptionRequest request, CancellationToken cancellationToken);
    Task<MemberSubscriptionResponse> CancelAsync(Guid subscriptionId, CancellationToken cancellationToken);
}
