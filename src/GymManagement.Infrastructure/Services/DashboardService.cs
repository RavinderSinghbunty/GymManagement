using GymManagement.Application.Dashboard;
using GymManagement.Domain;
using GymManagement.Domain.Enums;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly GymDbContext _dbContext;

    public DashboardService(GymDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<MembershipSummaryResponse> GetMembershipSummaryAsync(CancellationToken cancellationToken)
    {
        var today = GymTimeZone.Today();
        var expiringUntil = today.AddDays(7);

        var totalActiveMembers = await _dbContext.Members
            .CountAsync(x => x.AccountStatus == MemberAccountStatus.Active, cancellationToken);

        var subscriptions = _dbContext.MemberSubscriptions.AsNoTracking()
            .Where(x => x.Status != SubscriptionStatus.Cancelled);

        var currentlyActive = await subscriptions.CountAsync(
            x => x.StartDate <= today && x.EndDate >= today,
            cancellationToken);

        var expired = await subscriptions.CountAsync(x => x.EndDate < today, cancellationToken);

        var expiringSoon = await subscriptions.CountAsync(
            x => x.StartDate <= today && x.EndDate >= today && x.EndDate <= expiringUntil,
            cancellationToken);

        return new MembershipSummaryResponse
        {
            TotalActiveMembers = totalActiveMembers,
            CurrentlyActiveSubscriptions = currentlyActive,
            ExpiredSubscriptions = expired,
            SubscriptionsExpiringWithin7Days = expiringSoon
        };
    }
}
