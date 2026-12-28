using GymManagement.Application.Common;
using GymManagement.Application.Subscriptions;
using GymManagement.Domain;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Memberships;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class SubscriptionService : ISubscriptionService
{
    private readonly GymDbContext _dbContext;

    public SubscriptionService(GymDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<MemberSubscriptionHistoryResponse> ListForMemberAsync(Guid memberId, CancellationToken cancellationToken)
    {
        await EnsureMemberExistsAsync(memberId, cancellationToken);
        var today = GymTimeZone.Today();
        var subscriptions = await LoadMemberSubscriptionsAsync(memberId, cancellationToken);
        var mapped = subscriptions.Select(x => Map(x, today)).ToList();

        return new MemberSubscriptionHistoryResponse
        {
            Current = mapped.FirstOrDefault(x => x.Status == SubscriptionStatus.Active)
                ?? mapped.FirstOrDefault(x => x.Status == SubscriptionStatus.Scheduled),
            Subscriptions = mapped
        };
    }

    public async Task<MemberSubscriptionResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var subscription = await LoadSubscriptionAsync(id, cancellationToken);
        return Map(subscription, GymTimeZone.Today());
    }

    public async Task<MemberSubscriptionResponse> AssignAsync(Guid memberId, AssignSubscriptionRequest request, CancellationToken cancellationToken)
    {
        SubscriptionValidator.ValidateAssign(request);
        return await ExecuteLockedAsync(memberId, async () =>
        {
            var member = await LoadMemberForUpdateAsync(memberId, cancellationToken);
            EnsureMemberCanReceiveSubscription(member);
            var plan = await LoadAssignablePlanAsync(request.MembershipPlanId, cancellationToken);
            var endDate = SubscriptionCalendar.CalculateEndDate(request.StartDate, plan.DurationValue, plan.DurationUnit);
            await EnsureNoOverlapAsync(memberId, request.StartDate, endDate, cancellationToken);

            var subscription = CreateSubscription(member, plan, request.StartDate, endDate, previousSubscriptionId: null);
            _dbContext.MemberSubscriptions.Add(subscription);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return await GetAsync(subscription.Id, cancellationToken);
        }, cancellationToken);
    }

    public async Task<MemberSubscriptionResponse> RenewAsync(Guid subscriptionId, RenewSubscriptionRequest request, CancellationToken cancellationToken)
    {
        SubscriptionValidator.ValidateRenew(request);
        var existing = await _dbContext.MemberSubscriptions.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == subscriptionId, cancellationToken)
            ?? throw new NotFoundException("The subscription was not found.");

        return await ExecuteLockedAsync(existing.MemberId, async () =>
        {
            var previous = await _dbContext.MemberSubscriptions
                .Include(x => x.Member)
                .Include(x => x.NextSubscription)
                .FirstOrDefaultAsync(x => x.Id == subscriptionId, cancellationToken)
                ?? throw new NotFoundException("The subscription was not found.");

            var today = GymTimeZone.Today();
            var previousStatus = SubscriptionCalendar.ResolveStatus(previous.StartDate, previous.EndDate, previous.Status, today);
            if (previousStatus == SubscriptionStatus.Cancelled)
            {
                throw new ConflictException("A cancelled subscription cannot be renewed.");
            }

            if (previous.NextSubscription is not null)
            {
                throw new ConflictException("This subscription already has a renewal.");
            }

            EnsureMemberCanReceiveSubscription(previous.Member);
            var plan = await LoadAssignablePlanAsync(request.MembershipPlanId, cancellationToken);
            var startDate = ResolveRenewalStartDate(previous, previousStatus, request.StartDate, today);
            var endDate = SubscriptionCalendar.CalculateEndDate(startDate, plan.DurationValue, plan.DurationUnit);
            await EnsureNoOverlapAsync(previous.MemberId, startDate, endDate, cancellationToken);

            var renewal = CreateSubscription(previous.Member, plan, startDate, endDate, previous.Id);
            _dbContext.MemberSubscriptions.Add(renewal);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException("This subscription already has a renewal.");
            }

            return await GetAsync(renewal.Id, cancellationToken);
        }, cancellationToken);
    }

    public async Task<MemberSubscriptionResponse> CancelAsync(Guid subscriptionId, CancellationToken cancellationToken)
    {
        var existing = await _dbContext.MemberSubscriptions.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == subscriptionId, cancellationToken)
            ?? throw new NotFoundException("The subscription was not found.");

        return await ExecuteLockedAsync(existing.MemberId, async () =>
        {
            var subscription = await _dbContext.MemberSubscriptions
                .Include(x => x.Member)
                .Include(x => x.NextSubscription)
                .FirstOrDefaultAsync(x => x.Id == subscriptionId, cancellationToken)
                ?? throw new NotFoundException("The subscription was not found.");

            var today = GymTimeZone.Today();
            var status = SubscriptionCalendar.ResolveStatus(subscription.StartDate, subscription.EndDate, subscription.Status, today);
            if (status == SubscriptionStatus.Cancelled)
            {
                throw new ConflictException("The subscription is already cancelled.");
            }

            if (status == SubscriptionStatus.Expired)
            {
                throw new ConflictException("An expired subscription cannot be cancelled.");
            }

            subscription.Status = SubscriptionStatus.Cancelled;
            subscription.CancelledAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
            return await GetAsync(subscription.Id, cancellationToken);
        }, cancellationToken);
    }

    private async Task<T> ExecuteLockedAsync<T>(Guid memberId, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        var strategy = _dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM dbo.Members WITH (UPDLOCK, ROWLOCK) WHERE Id = {memberId}",
                cancellationToken);
            var result = await action();
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }

    private async Task EnsureMemberExistsAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Members.AnyAsync(x => x.Id == memberId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundException("The member was not found.");
        }
    }

    private async Task<Member> LoadMemberForUpdateAsync(Guid memberId, CancellationToken cancellationToken)
    {
        return await _dbContext.Members.FirstOrDefaultAsync(x => x.Id == memberId, cancellationToken)
            ?? throw new NotFoundException("The member was not found.");
    }

    private async Task<MembershipPlan> LoadAssignablePlanAsync(Guid planId, CancellationToken cancellationToken)
    {
        var plan = await _dbContext.MembershipPlans.FirstOrDefaultAsync(x => x.Id == planId, cancellationToken)
            ?? throw new NotFoundException("The membership plan was not found.");

        if (plan.Status != MembershipPlanStatus.Active)
        {
            throw new ConflictException("Only an active membership plan can be assigned.");
        }

        return plan;
    }

    private async Task EnsureNoOverlapAsync(
        Guid memberId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        var overlaps = await _dbContext.MemberSubscriptions.AnyAsync(
            x => x.MemberId == memberId &&
                 x.Status != SubscriptionStatus.Cancelled &&
                 x.StartDate <= endDate &&
                 startDate <= x.EndDate,
            cancellationToken);

        if (overlaps)
        {
            throw new ConflictException("The member already has a subscription that overlaps these dates.");
        }
    }

    private async Task<List<MemberSubscription>> LoadMemberSubscriptionsAsync(Guid memberId, CancellationToken cancellationToken)
    {
        return await _dbContext.MemberSubscriptions
            .AsNoTracking()
            .Include(x => x.Member)
            .Include(x => x.NextSubscription)
            .Where(x => x.MemberId == memberId)
            .OrderByDescending(x => x.StartDate)
            .ThenByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    private async Task<MemberSubscription> LoadSubscriptionAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _dbContext.MemberSubscriptions
            .AsNoTracking()
            .Include(x => x.Member)
            .Include(x => x.NextSubscription)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The subscription was not found.");
    }

    private static void EnsureMemberCanReceiveSubscription(Member member)
    {
        if (member.AccountStatus != MemberAccountStatus.Active)
        {
            throw new ConflictException("Reactivate the member before assigning a subscription.");
        }
    }

    private static DateOnly ResolveRenewalStartDate(
        MemberSubscription previous,
        SubscriptionStatus previousStatus,
        DateOnly? requestedStartDate,
        DateOnly today)
    {
        if (previousStatus is SubscriptionStatus.Active or SubscriptionStatus.Scheduled)
        {
            return previous.EndDate.AddDays(1);
        }

        return requestedStartDate ?? today;
    }

    private static MemberSubscription CreateSubscription(
        Member member,
        MembershipPlan plan,
        DateOnly startDate,
        DateOnly endDate,
        Guid? previousSubscriptionId)
    {
        var today = GymTimeZone.Today();
        return new MemberSubscription
        {
            Id = Guid.NewGuid(),
            MemberId = member.Id,
            MembershipPlanId = plan.Id,
            PreviousSubscriptionId = previousSubscriptionId,
            PlanName = plan.Name,
            StartDate = startDate,
            EndDate = endDate,
            AgreedPrice = plan.Price,
            DurationValue = plan.DurationValue,
            DurationUnit = plan.DurationUnit,
            Status = SubscriptionCalendar.ResolveStatus(startDate, endDate, SubscriptionStatus.Scheduled, today),
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    private static MemberSubscriptionResponse Map(MemberSubscription subscription, DateOnly today) => new()
    {
        Id = subscription.Id,
        MemberId = subscription.MemberId,
        MemberCode = subscription.Member.MemberCode,
        MemberName = subscription.Member.FullName,
        MembershipPlanId = subscription.MembershipPlanId,
        PreviousSubscriptionId = subscription.PreviousSubscriptionId,
        NextSubscriptionId = subscription.NextSubscription?.Id,
        PlanName = subscription.PlanName,
        StartDate = subscription.StartDate,
        EndDate = subscription.EndDate,
        AgreedPrice = subscription.AgreedPrice,
        DurationValue = subscription.DurationValue,
        DurationUnit = subscription.DurationUnit,
        Status = SubscriptionCalendar.ResolveStatus(subscription.StartDate, subscription.EndDate, subscription.Status, today),
        CreatedAtUtc = subscription.CreatedAtUtc,
        CancelledAtUtc = subscription.CancelledAtUtc
    };
}
