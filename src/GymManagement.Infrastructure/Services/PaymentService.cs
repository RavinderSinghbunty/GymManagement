using GymManagement.Application.Common;
using GymManagement.Application.Payments;
using GymManagement.Domain;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Memberships;
using GymManagement.Domain.Payments;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GymManagement.Infrastructure.Services;

public sealed class PaymentService : IPaymentService
{
    private readonly GymDbContext _dbContext;
    private readonly ICurrentAdminAccessor _currentAdmin;
    private readonly IConfiguration _configuration;

    public PaymentService(GymDbContext dbContext, ICurrentAdminAccessor currentAdmin, IConfiguration configuration)
    {
        _dbContext = dbContext;
        _currentAdmin = currentAdmin;
        _configuration = configuration;
    }

    public async Task<PagedResult<PaymentResponse>> ListAsync(PaymentListQuery query, CancellationToken cancellationToken)
    {
        PaymentValidator.ValidateList(query);
        var payments = PaymentQuery();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            payments = payments.Where(x =>
                x.ReceiptNumber.Contains(search) ||
                x.Member.FullName.Contains(search) ||
                x.Member.MemberCode.Contains(search) ||
                (x.TransactionReference != null && x.TransactionReference.Contains(search)));
        }

        if (query.MemberId.HasValue)
        {
            payments = payments.Where(x => x.MemberId == query.MemberId.Value);
        }

        if (query.SubscriptionId.HasValue)
        {
            payments = payments.Where(x => x.SubscriptionId == query.SubscriptionId.Value);
        }

        if (query.Method.HasValue)
        {
            payments = payments.Where(x => x.Method == query.Method.Value);
        }

        if (query.From.HasValue)
        {
            var fromUtc = GymTimeZone.LocalDateStartUtc(query.From.Value);
            payments = payments.Where(x => x.PaidAtUtc >= fromUtc);
        }

        if (query.To.HasValue)
        {
            var toUtc = GymTimeZone.LocalDateEndExclusiveUtc(query.To.Value);
            payments = payments.Where(x => x.PaidAtUtc < toUtc);
        }

        var totalCount = await payments.CountAsync(cancellationToken);
        var items = await payments
            .OrderByDescending(x => x.PaidAtUtc)
            .ThenByDescending(x => x.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<PaymentResponse>
        {
            Items = items.Select(Map).ToArray(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<PaymentResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        return Map(await LoadPaymentAsync(id, cancellationToken));
    }

    public async Task<PaymentResponse> RecordAsync(Guid subscriptionId, RecordPaymentRequest request, CancellationToken cancellationToken)
    {
        PaymentValidator.ValidateRecord(request);
        var existing = await _dbContext.Payments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey.Trim(), cancellationToken);
        if (existing is not null)
        {
            if (existing.SubscriptionId != subscriptionId || existing.Amount != request.Amount)
            {
                throw new ConflictException("This payment submission key has already been used.");
            }

            return await GetAsync(existing.Id, cancellationToken);
        }

        var subscription = await _dbContext.MemberSubscriptions.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == subscriptionId, cancellationToken)
            ?? throw new NotFoundException("The subscription was not found.");

        return await ExecuteInTransactionAsync(
            async () =>
            {
                await LockSubscriptionAsync(subscriptionId, cancellationToken);
                var duplicate = await _dbContext.Payments
                    .FirstOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey.Trim(), cancellationToken);
                if (duplicate is not null)
                {
                    if (duplicate.SubscriptionId != subscriptionId || duplicate.Amount != request.Amount)
                    {
                        throw new ConflictException("This payment submission key has already been used.");
                    }

                    return await GetAsync(duplicate.Id, cancellationToken);
                }

                var current = await _dbContext.MemberSubscriptions
                    .Include(x => x.Member)
                    .FirstAsync(x => x.Id == subscriptionId, cancellationToken);

                var today = GymTimeZone.Today();
                var status = SubscriptionCalendar.ResolveStatus(current.StartDate, current.EndDate, current.Status, today);
                if (status == SubscriptionStatus.Cancelled)
                {
                    throw new ConflictException("Payments cannot be recorded against a cancelled subscription.");
                }

                var summary = await ComputeSubscriptionTotalsAsync(current.Id, current.AgreedPrice, cancellationToken);
                if (request.Amount > summary.Outstanding)
                {
                    throw new ConflictException("The payment amount exceeds the outstanding balance.");
                }

                var now = DateTime.UtcNow;
                var payment = new Payment
                {
                    Id = Guid.NewGuid(),
                    ReceiptNumber = await AllocateReceiptNumberAsync(cancellationToken),
                    MemberId = current.MemberId,
                    SubscriptionId = current.Id,
                    Amount = decimal.Round(request.Amount, 2),
                    Method = request.Method,
                    PaidAtUtc = ToUtc(request.PaidAtUtc, now),
                    TransactionReference = NormalizeOptional(request.TransactionReference),
                    Notes = NormalizeOptional(request.Notes),
                    RecordedByUserId = _currentAdmin.UserId,
                    RecordedByUserName = _currentAdmin.UserName,
                    IdempotencyKey = request.IdempotencyKey.Trim(),
                    CreatedAtUtc = now
                };

                _dbContext.Payments.Add(payment);
                try
                {
                    await _dbContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException)
                {
                    _dbContext.ChangeTracker.Clear();
                    var raced = await _dbContext.Payments.AsNoTracking()
                        .FirstOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey.Trim(), cancellationToken);
                    if (raced is not null)
                    {
                        return await GetAsync(raced.Id, cancellationToken);
                    }

                    throw new ConflictException("The payment could not be recorded because a duplicate receipt or submission was detected.");
                }

                return await GetAsync(payment.Id, cancellationToken);
            },
            cancellationToken);
    }

    public async Task<MemberFeeSummaryResponse> GetMemberSummaryAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members.AsNoTracking().FirstOrDefaultAsync(x => x.Id == memberId, cancellationToken)
            ?? throw new NotFoundException("The member was not found.");

        var subscriptions = await _dbContext.MemberSubscriptions.AsNoTracking()
            .Where(x => x.MemberId == memberId)
            .OrderByDescending(x => x.StartDate)
            .ToListAsync(cancellationToken);

        var totalsBySubscription = await LoadSubscriptionTotalsAsync(subscriptions.Select(x => x.Id), cancellationToken);
        var summaries = subscriptions
            .Select(subscription => MapSubscriptionSummary(subscription, member, totalsBySubscription.GetValueOrDefault(subscription.Id)))
            .ToList();

        var payments = await PaymentQuery()
            .Where(x => x.MemberId == memberId)
            .OrderByDescending(x => x.PaidAtUtc)
            .ToListAsync(cancellationToken);

        return new MemberFeeSummaryResponse
        {
            MemberId = memberId,
            TotalCharges = summaries.Where(x => x.SubscriptionStatus != SubscriptionStatus.Cancelled).Sum(x => x.AgreedPrice),
            TotalReceived = summaries.Sum(x => x.TotalReceived),
            TotalRefunded = summaries.Sum(x => x.TotalRefunded),
            OutstandingAmount = summaries.Where(x => x.SubscriptionStatus != SubscriptionStatus.Cancelled).Sum(x => x.OutstandingAmount),
            Subscriptions = summaries,
            Payments = payments.Select(Map).ToArray()
        };
    }

    public async Task<SubscriptionFeeSummaryResponse> GetSubscriptionSummaryAsync(Guid subscriptionId, CancellationToken cancellationToken)
    {
        var subscription = await _dbContext.MemberSubscriptions.AsNoTracking()
            .Include(x => x.Member)
            .FirstOrDefaultAsync(x => x.Id == subscriptionId, cancellationToken)
            ?? throw new NotFoundException("The subscription was not found.");

        return await MapSubscriptionSummaryAsync(subscription, subscription.Member, cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentResponse>> ListForSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.MemberSubscriptions.AnyAsync(x => x.Id == subscriptionId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundException("The subscription was not found.");
        }

        var payments = await PaymentQuery()
            .Where(x => x.SubscriptionId == subscriptionId)
            .OrderByDescending(x => x.PaidAtUtc)
            .ToListAsync(cancellationToken);
        return payments.Select(Map).ToArray();
    }

    public async Task<PaymentRefundResponse> RecordRefundAsync(Guid paymentId, RecordRefundRequest request, CancellationToken cancellationToken)
    {
        PaymentValidator.ValidateRefund(request);
        var paymentMeta = await _dbContext.Payments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == paymentId, cancellationToken)
            ?? throw new NotFoundException("The payment was not found.");

        return await ExecuteInTransactionAsync(
            async () =>
            {
                await LockSubscriptionAsync(paymentMeta.SubscriptionId, cancellationToken);
                await LockPaymentAsync(paymentId, cancellationToken);
                var payment = await _dbContext.Payments
                    .Include(x => x.Reversal)
                    .Include(x => x.Refunds)
                    .FirstOrDefaultAsync(x => x.Id == paymentId, cancellationToken)
                    ?? throw new NotFoundException("The payment was not found.");

                if (payment.Reversal is not null)
                {
                    throw new ConflictException("A reversed payment cannot be refunded.");
                }

                var refunded = payment.Refunds.Sum(x => x.Amount);
                var refundable = FeeCalculator.RefundableAmount(payment.Amount, refunded, false);
                if (request.Amount > refundable)
                {
                    throw new ConflictException("The refund amount exceeds the refundable balance.");
                }

                var now = DateTime.UtcNow;
                var refund = new PaymentRefund
                {
                    Id = Guid.NewGuid(),
                    PaymentId = payment.Id,
                    Amount = decimal.Round(request.Amount, 2),
                    Method = request.Method,
                    RefundedAtUtc = ToUtc(request.RefundedAtUtc, now),
                    Reason = request.Reason.Trim(),
                    RecordedByUserId = _currentAdmin.UserId,
                    RecordedByUserName = _currentAdmin.UserName,
                    CreatedAtUtc = now
                };

                _dbContext.PaymentRefunds.Add(refund);
                await _dbContext.SaveChangesAsync(cancellationToken);
                return MapRefund(refund);
            },
            cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentRefundResponse>> ListRefundsAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Payments.AnyAsync(x => x.Id == paymentId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundException("The payment was not found.");
        }

        var refunds = await _dbContext.PaymentRefunds.AsNoTracking()
            .Where(x => x.PaymentId == paymentId)
            .OrderByDescending(x => x.RefundedAtUtc)
            .ToListAsync(cancellationToken);
        return refunds.Select(MapRefund).ToArray();
    }

    public async Task<PaymentResponse> ReverseAsync(Guid paymentId, ReversePaymentRequest request, CancellationToken cancellationToken)
    {
        PaymentValidator.ValidateReversal(request);
        var paymentMeta = await _dbContext.Payments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == paymentId, cancellationToken)
            ?? throw new NotFoundException("The payment was not found.");

        return await ExecuteInTransactionAsync(
            async () =>
            {
                await LockSubscriptionAsync(paymentMeta.SubscriptionId, cancellationToken);
                await LockPaymentAsync(paymentId, cancellationToken);
                var payment = await _dbContext.Payments
                    .Include(x => x.Reversal)
                    .Include(x => x.Refunds)
                    .FirstOrDefaultAsync(x => x.Id == paymentId, cancellationToken)
                    ?? throw new NotFoundException("The payment was not found.");

                if (payment.Reversal is not null)
                {
                    throw new ConflictException("The payment has already been reversed.");
                }

                if (payment.Refunds.Count > 0)
                {
                    throw new ConflictException("A payment with refunds cannot be reversed.");
                }

                _dbContext.PaymentReversals.Add(new PaymentReversal
                {
                    Id = Guid.NewGuid(),
                    PaymentId = payment.Id,
                    Reason = request.Reason.Trim(),
                    ReversedByUserId = _currentAdmin.UserId,
                    ReversedByUserName = _currentAdmin.UserName,
                    ReversedAtUtc = DateTime.UtcNow
                });
                await _dbContext.SaveChangesAsync(cancellationToken);
                return await GetAsync(payment.Id, cancellationToken);
            },
            cancellationToken);
    }

    public async Task<PaymentReceiptResponse> GetReceiptAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await LoadPaymentAsync(paymentId, cancellationToken);
        var outstanding = await ComputeOutstandingAfterPaymentAsync(payment, cancellationToken);
        return new PaymentReceiptResponse
        {
            GymName = _configuration["Gym:Name"] ?? "Gym Management Portal",
            ReceiptNumber = payment.ReceiptNumber,
            MemberName = payment.Member.FullName,
            MemberCode = payment.Member.MemberCode,
            PlanName = payment.Subscription.PlanName,
            SubscriptionStartDate = payment.Subscription.StartDate,
            SubscriptionEndDate = payment.Subscription.EndDate,
            Amount = payment.Amount,
            Method = payment.Method,
            PaidAtUtc = payment.PaidAtUtc,
            TransactionReference = payment.TransactionReference,
            OutstandingBalanceAfterPayment = outstanding,
            IsReversed = payment.Reversal is not null
        };
    }

    public async Task<FinancialSummaryResponse> GetFinancialSummaryAsync(CancellationToken cancellationToken)
    {
        var today = GymTimeZone.Today();
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var collectedToday = await NetCollectedAsync(today, today, cancellationToken);
        var collectedThisMonth = await NetCollectedAsync(monthStart, today, cancellationToken);
        var outstanding = await GetOutstandingBalancesAsync(cancellationToken);

        return new FinancialSummaryResponse
        {
            CollectedToday = collectedToday,
            CollectedThisMonth = collectedThisMonth,
            TotalOutstanding = outstanding.Sum(x => x.OutstandingAmount),
            MembersWithOutstandingBalances = outstanding.Select(x => x.MemberId).Distinct().Count()
        };
    }

    public async Task<CollectionReportResponse> GetCollectionReportAsync(CollectionReportQuery query, CancellationToken cancellationToken)
    {
        var today = GymTimeZone.Today();
        var from = query.From ?? new DateOnly(today.Year, today.Month, 1);
        var to = query.To ?? today;
        if (from > to)
        {
            throw new AppValidationException(
                "The collection report query is invalid.",
                new Dictionary<string, string[]> { ["from"] = ["From date cannot be after to date."] });
        }

        var fromUtc = GymTimeZone.LocalDateStartUtc(from);
        var toUtc = GymTimeZone.LocalDateEndExclusiveUtc(to);

        var payments = await _dbContext.Payments.AsNoTracking()
            .Where(x => x.Reversal == null && x.PaidAtUtc >= fromUtc && x.PaidAtUtc < toUtc)
            .Select(x => new { x.PaidAtUtc, x.Amount, x.Method })
            .ToListAsync(cancellationToken);

        var refunds = await _dbContext.PaymentRefunds.AsNoTracking()
            .Where(x => x.Payment.Reversal == null && x.RefundedAtUtc >= fromUtc && x.RefundedAtUtc < toUtc)
            .Select(x => new { x.RefundedAtUtc, x.Amount, x.Method })
            .ToListAsync(cancellationToken);

        var daily = new Dictionary<DateOnly, decimal>();
        var monthly = new Dictionary<string, decimal>();
        var byMethod = new Dictionary<PaymentMethod, decimal>
        {
            [PaymentMethod.Cash] = 0,
            [PaymentMethod.Upi] = 0,
            [PaymentMethod.BankTransfer] = 0
        };

        foreach (var payment in payments)
        {
            AddCollection(daily, monthly, byMethod, GymTimeZone.ToLocalDate(payment.PaidAtUtc), payment.Method, payment.Amount);
        }

        foreach (var refund in refunds)
        {
            AddCollection(daily, monthly, byMethod, GymTimeZone.ToLocalDate(refund.RefundedAtUtc), refund.Method, -refund.Amount);
        }

        return new CollectionReportResponse
        {
            From = from,
            To = to,
            TotalNetCollected = payments.Sum(x => x.Amount) - refunds.Sum(x => x.Amount),
            Daily = daily.OrderBy(x => x.Key).Select(x => new CollectionPeriodTotal { Period = x.Key.ToString("yyyy-MM-dd"), Amount = x.Value }).ToArray(),
            Monthly = monthly.OrderBy(x => x.Key).Select(x => new CollectionPeriodTotal { Period = x.Key, Amount = x.Value }).ToArray(),
            ByMethod = byMethod.Select(x => new CollectionMethodTotal { Method = x.Key, Amount = x.Value }).ToArray()
        };
    }

    public async Task<IReadOnlyList<OutstandingBalanceResponse>> GetOutstandingBalancesAsync(CancellationToken cancellationToken)
    {
        var today = GymTimeZone.Today();
        var subscriptions = await _dbContext.MemberSubscriptions.AsNoTracking()
            .Include(x => x.Member)
            .Where(x => x.Status != SubscriptionStatus.Cancelled)
            .ToListAsync(cancellationToken);
        var totalsBySubscription = await LoadSubscriptionTotalsAsync(subscriptions.Select(x => x.Id), cancellationToken);

        var results = new List<OutstandingBalanceResponse>();
        foreach (var subscription in subscriptions)
        {
            var status = SubscriptionCalendar.ResolveStatus(subscription.StartDate, subscription.EndDate, subscription.Status, today);
            if (status == SubscriptionStatus.Cancelled)
            {
                continue;
            }

            var totals = totalsBySubscription.GetValueOrDefault(subscription.Id);
            var received = totals.Received;
            var refunded = totals.Refunded;
            var net = FeeCalculator.NetReceived(received, refunded);
            var outstanding = FeeCalculator.Outstanding(subscription.AgreedPrice, net);
            if (outstanding <= 0)
            {
                continue;
            }

            results.Add(new OutstandingBalanceResponse
            {
                MemberId = subscription.MemberId,
                MemberCode = subscription.Member.MemberCode,
                MemberName = subscription.Member.FullName,
                SubscriptionId = subscription.Id,
                PlanName = subscription.PlanName,
                AgreedPrice = subscription.AgreedPrice,
                TotalReceived = net,
                OutstandingAmount = outstanding,
                PaymentStatus = FeeCalculator.ResolveStatus(subscription.AgreedPrice, net)
            });
        }

        return results
            .OrderBy(x => x.MemberName)
            .ThenBy(x => x.PlanName)
            .ToArray();
    }

    private IQueryable<Payment> PaymentQuery() =>
        _dbContext.Payments.AsNoTracking()
            .Include(x => x.Member)
            .Include(x => x.Subscription)
            .Include(x => x.Reversal)
            .Include(x => x.Refunds);

    private async Task<Payment> LoadPaymentAsync(Guid id, CancellationToken cancellationToken)
    {
        return await PaymentQuery().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("The payment was not found.");
    }

    private async Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        var strategy = _dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            var result = await action();
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }

    private Task LockSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken) =>
        _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM dbo.MemberSubscriptions WITH (UPDLOCK, ROWLOCK) WHERE Id = {subscriptionId}",
            cancellationToken);

    private Task LockPaymentAsync(Guid paymentId, CancellationToken cancellationToken) =>
        _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM dbo.Payments WITH (UPDLOCK, ROWLOCK) WHERE Id = {paymentId}",
            cancellationToken);

    private async Task<string> AllocateReceiptNumberAsync(CancellationToken cancellationToken)
    {
        var year = GymTimeZone.Today().Year;
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM dbo.PaymentReceiptSequences WITH (UPDLOCK, HOLDLOCK) WHERE [Year] = {year}",
            cancellationToken);
        var sequence = await _dbContext.PaymentReceiptSequences.FirstOrDefaultAsync(x => x.Year == year, cancellationToken);
        if (sequence is null)
        {
            sequence = new PaymentReceiptSequence { Year = year, LastValue = 0 };
            _dbContext.PaymentReceiptSequences.Add(sequence);
        }

        sequence.LastValue++;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return ReceiptNumber.Format(year, sequence.LastValue);
    }

    private async Task<(decimal Received, decimal Refunded, decimal NetReceived, decimal Outstanding, FeePaymentStatus Status)> ComputeSubscriptionTotalsAsync(
        Guid subscriptionId,
        decimal agreedPrice,
        CancellationToken cancellationToken)
    {
        var totals = (await LoadSubscriptionTotalsAsync([subscriptionId], cancellationToken)).GetValueOrDefault(subscriptionId);
        var net = FeeCalculator.NetReceived(totals.Received, totals.Refunded);
        return (totals.Received, totals.Refunded, net, FeeCalculator.Outstanding(agreedPrice, net), FeeCalculator.ResolveStatus(agreedPrice, net));
    }

    private async Task<Dictionary<Guid, (decimal Received, decimal Refunded)>> LoadSubscriptionTotalsAsync(
        IEnumerable<Guid> subscriptionIds,
        CancellationToken cancellationToken)
    {
        var ids = subscriptionIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return [];
        }

        var payments = await _dbContext.Payments.AsNoTracking()
            .Where(x => ids.Contains(x.SubscriptionId) && x.Reversal == null)
            .Select(x => new { x.SubscriptionId, x.Amount, Refunded = x.Refunds.Sum(refund => refund.Amount) })
            .ToListAsync(cancellationToken);

        return payments
            .GroupBy(x => x.SubscriptionId)
            .ToDictionary(
                group => group.Key,
                group => (group.Sum(x => x.Amount), group.Sum(x => x.Refunded)));
    }

    private async Task<decimal> ComputeOutstandingAfterPaymentAsync(Payment payment, CancellationToken cancellationToken)
    {
        var payments = await _dbContext.Payments.AsNoTracking()
            .Include(x => x.Reversal)
            .Include(x => x.Refunds)
            .Where(x => x.SubscriptionId == payment.SubscriptionId)
            .ToListAsync(cancellationToken);

        var included = payments.Where(x =>
            x.Reversal is null &&
            (x.PaidAtUtc < payment.PaidAtUtc || (x.PaidAtUtc == payment.PaidAtUtc && x.CreatedAtUtc <= payment.CreatedAtUtc)));

        var received = included.Sum(x => x.Amount);
        var refunded = included.SelectMany(x => x.Refunds).Where(x => x.CreatedAtUtc <= payment.CreatedAtUtc).Sum(x => x.Amount);
        return FeeCalculator.Outstanding(payment.Subscription.AgreedPrice, FeeCalculator.NetReceived(received, refunded));
    }

    private async Task<SubscriptionFeeSummaryResponse> MapSubscriptionSummaryAsync(
        MemberSubscription subscription,
        Member member,
        CancellationToken cancellationToken)
    {
        var totals = await ComputeSubscriptionTotalsAsync(subscription.Id, subscription.AgreedPrice, cancellationToken);
        return MapSubscriptionSummary(subscription, member, (totals.Received, totals.Refunded));
    }

    private static SubscriptionFeeSummaryResponse MapSubscriptionSummary(
        MemberSubscription subscription,
        Member member,
        (decimal Received, decimal Refunded) totals)
    {
        var today = GymTimeZone.Today();
        var status = SubscriptionCalendar.ResolveStatus(subscription.StartDate, subscription.EndDate, subscription.Status, today);
        var net = FeeCalculator.NetReceived(totals.Received, totals.Refunded);
        var outstanding = FeeCalculator.Outstanding(subscription.AgreedPrice, net);
        return new SubscriptionFeeSummaryResponse
        {
            SubscriptionId = subscription.Id,
            MemberId = member.Id,
            MemberCode = member.MemberCode,
            MemberName = member.FullName,
            PlanName = subscription.PlanName,
            StartDate = subscription.StartDate,
            EndDate = subscription.EndDate,
            SubscriptionStatus = status,
            AgreedPrice = subscription.AgreedPrice,
            TotalReceived = net,
            TotalRefunded = totals.Refunded,
            OutstandingAmount = status == SubscriptionStatus.Cancelled ? 0 : outstanding,
            PaymentStatus = FeeCalculator.ResolveStatus(subscription.AgreedPrice, net),
            CanRecordPayment = status != SubscriptionStatus.Cancelled && outstanding > 0
        };
    }

    private async Task<decimal> NetCollectedAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var fromUtc = GymTimeZone.LocalDateStartUtc(from);
        var toUtc = GymTimeZone.LocalDateEndExclusiveUtc(to);
        var payments = await _dbContext.Payments.AsNoTracking()
            .Where(x => x.Reversal == null && x.PaidAtUtc >= fromUtc && x.PaidAtUtc < toUtc)
            .SumAsync(x => x.Amount, cancellationToken);
        var refunds = await _dbContext.PaymentRefunds.AsNoTracking()
            .Where(x => x.Payment.Reversal == null && x.RefundedAtUtc >= fromUtc && x.RefundedAtUtc < toUtc)
            .SumAsync(x => x.Amount, cancellationToken);
        return payments - refunds;
    }

    private static void AddCollection(
        IDictionary<DateOnly, decimal> daily,
        IDictionary<string, decimal> monthly,
        IDictionary<PaymentMethod, decimal> byMethod,
        DateOnly localDate,
        PaymentMethod method,
        decimal amount)
    {
        daily[localDate] = (daily.TryGetValue(localDate, out var dayTotal) ? dayTotal : 0) + amount;
        var month = localDate.ToString("yyyy-MM");
        monthly[month] = (monthly.TryGetValue(month, out var monthTotal) ? monthTotal : 0) + amount;
        byMethod[method] = (byMethod.TryGetValue(method, out var methodTotal) ? methodTotal : 0) + amount;
    }

    private static PaymentResponse Map(Payment payment)
    {
        var refunded = payment.Refunds.Sum(x => x.Amount);
        var reversed = payment.Reversal is not null;
        return new PaymentResponse
        {
            Id = payment.Id,
            ReceiptNumber = payment.ReceiptNumber,
            MemberId = payment.MemberId,
            MemberCode = payment.Member.MemberCode,
            MemberName = payment.Member.FullName,
            SubscriptionId = payment.SubscriptionId,
            PlanName = payment.Subscription.PlanName,
            SubscriptionStartDate = payment.Subscription.StartDate,
            SubscriptionEndDate = payment.Subscription.EndDate,
            Amount = payment.Amount,
            Method = payment.Method,
            PaidAtUtc = payment.PaidAtUtc,
            TransactionReference = payment.TransactionReference,
            Notes = payment.Notes,
            RecordedByUserName = payment.RecordedByUserName,
            CreatedAtUtc = payment.CreatedAtUtc,
            IsReversed = reversed,
            RefundedAmount = refunded,
            NetAmount = reversed ? 0 : payment.Amount - refunded,
            Reversal = payment.Reversal is null
                ? null
                : new PaymentReversalResponse
                {
                    Id = payment.Reversal.Id,
                    PaymentId = payment.Reversal.PaymentId,
                    Reason = payment.Reversal.Reason,
                    ReversedByUserName = payment.Reversal.ReversedByUserName,
                    ReversedAtUtc = payment.Reversal.ReversedAtUtc
                }
        };
    }

    private static PaymentRefundResponse MapRefund(PaymentRefund refund) => new()
    {
        Id = refund.Id,
        PaymentId = refund.PaymentId,
        Amount = refund.Amount,
        Method = refund.Method,
        RefundedAtUtc = refund.RefundedAtUtc,
        Reason = refund.Reason,
        RecordedByUserName = refund.RecordedByUserName,
        CreatedAtUtc = refund.CreatedAtUtc
    };

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateTime ToUtc(DateTime? value, DateTime fallback)
    {
        if (!value.HasValue)
        {
            return fallback;
        }

        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }
}
