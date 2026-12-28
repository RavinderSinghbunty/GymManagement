namespace GymManagement.Application.Dashboard;

public sealed class MembershipSummaryResponse
{
    public int TotalActiveMembers { get; set; }
    public int CurrentlyActiveSubscriptions { get; set; }
    public int ExpiredSubscriptions { get; set; }
    public int SubscriptionsExpiringWithin7Days { get; set; }
}

public interface IDashboardService
{
    Task<MembershipSummaryResponse> GetMembershipSummaryAsync(CancellationToken cancellationToken);
}
