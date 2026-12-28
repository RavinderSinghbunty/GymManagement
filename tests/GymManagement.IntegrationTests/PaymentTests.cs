using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Auth;
using GymManagement.Application.Members;
using GymManagement.Application.MembershipPlans;
using GymManagement.Application.Payments;
using GymManagement.Application.Subscriptions;
using GymManagement.Domain;
using GymManagement.Domain.Enums;

namespace GymManagement.IntegrationTests;

public class PaymentTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private readonly HttpClient _client;

    public PaymentTests(GymManagementApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Payment_endpoints_reject_anonymous_and_member_access()
    {
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/dashboard/financial-summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/reports/collections")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/reports/outstanding-balances")).StatusCode);

        var memberClient = _factory.CreateClient(new() { HandleCookies = true });
        var login = await memberClient.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            UserName = "test-member",
            Password = "TestMember#2026"
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.GetAsync("/api/v1/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.GetAsync("/api/v1/reports/collections")).StatusCode);
    }

    [Fact]
    public async Task Admin_can_record_partial_and_full_payments_with_derived_status()
    {
        await AdminAuthTests.LoginAsync(_client);
        var setup = await CreatePayableSubscriptionAsync(3000m);

        var first = await RecordAsync(setup.SubscriptionId, 1000m, PaymentMethod.Cash);
        Assert.StartsWith("RCP-", first.ReceiptNumber);
        Assert.False(string.IsNullOrWhiteSpace(first.RecordedByUserName));

        var afterPartial = await GetSummaryAsync(setup.SubscriptionId);
        Assert.Equal(FeePaymentStatus.PartiallyPaid, afterPartial.PaymentStatus);
        Assert.Equal(2000m, afterPartial.OutstandingAmount);

        await RecordAsync(setup.SubscriptionId, 1000m, PaymentMethod.Upi, "UPI-1");
        await RecordAsync(setup.SubscriptionId, 1000m, PaymentMethod.BankTransfer, "BANK-1");

        var paid = await GetSummaryAsync(setup.SubscriptionId);
        Assert.Equal(FeePaymentStatus.Paid, paid.PaymentStatus);
        Assert.Equal(0m, paid.OutstandingAmount);
        Assert.Equal(3000m, paid.TotalReceived);

        var overpay = await _client.PostAsJsonAsync($"/api/v1/subscriptions/{setup.SubscriptionId}/payments", NewPayment(1m));
        Assert.Equal(HttpStatusCode.Conflict, overpay.StatusCode);

        var receipt = await _client.GetAsync($"/api/v1/payments/{first.Id}/receipt");
        var receiptJson = await receipt.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        Assert.Contains(first.ReceiptNumber, receiptJson);
        Assert.DoesNotContain("password", receiptJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("idempotencyKey", receiptJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("recordedByUserId", receiptJson, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Full_refund_clears_net_received_and_restores_outstanding()
    {
        await AdminAuthTests.LoginAsync(_client);
        var setup = await CreatePayableSubscriptionAsync(1000m);
        var payment = await RecordAsync(setup.SubscriptionId, 1000m, PaymentMethod.Cash);

        var refund = await _client.PostAsJsonAsync($"/api/v1/payments/{payment.Id}/refunds", new RecordRefundRequest
        {
            Amount = 1000m,
            Method = PaymentMethod.Cash,
            Reason = "Full refund after cancellation request"
        });
        Assert.Equal(HttpStatusCode.OK, refund.StatusCode);

        var summary = await GetSummaryAsync(setup.SubscriptionId);
        Assert.Equal(FeePaymentStatus.Unpaid, summary.PaymentStatus);
        Assert.Equal(0m, summary.TotalReceived);
        Assert.Equal(1000m, summary.TotalRefunded);
        Assert.Equal(1000m, summary.OutstandingAmount);
    }

    [Fact]
    public async Task Collection_reports_respect_gym_timezone_date_boundaries()
    {
        await AdminAuthTests.LoginAsync(_client);
        var today = GymTimeZone.Today();
        var previousDay = today.AddDays(-1);
        var setup = await CreatePayableSubscriptionAsync(2000m);

        var previousDayPayment = await RecordAsync(
            setup.SubscriptionId,
            400m,
            PaymentMethod.Cash,
            paidAtUtc: GymTimeZone.LocalDateEndExclusiveUtc(previousDay).AddMinutes(-1));
        var todayPayment = await RecordAsync(
            setup.SubscriptionId,
            500m,
            PaymentMethod.Upi,
            paidAtUtc: GymTimeZone.LocalDateStartUtc(today).AddMinutes(1));

        var previous = await _client.GetFromJsonAsync<CollectionReportResponse>(
            $"/api/v1/reports/collections?from={previousDay:yyyy-MM-dd}&to={previousDay:yyyy-MM-dd}",
            JsonOptions);
        var current = await _client.GetFromJsonAsync<CollectionReportResponse>(
            $"/api/v1/reports/collections?from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}",
            JsonOptions);

        Assert.Contains(previous!.Daily, item => item.Period == previousDay.ToString("yyyy-MM-dd") && item.Amount >= 400m);
        Assert.DoesNotContain(previous.Daily, item => item.Period == today.ToString("yyyy-MM-dd"));
        Assert.Contains(current!.Daily, item => item.Period == today.ToString("yyyy-MM-dd") && item.Amount >= 500m);
        Assert.Equal(400m, previousDayPayment.Amount);
        Assert.Equal(500m, todayPayment.Amount);

        var monthly = await _client.GetFromJsonAsync<CollectionReportResponse>(
            $"/api/v1/reports/collections?from={new DateOnly(today.Year, today.Month, 1):yyyy-MM-dd}&to={today:yyyy-MM-dd}",
            JsonOptions);
        Assert.Contains(monthly!.Monthly, item => item.Period == today.ToString("yyyy-MM"));
    }

    [Fact]
    public async Task Duplicate_submission_returns_the_original_payment()
    {
        await AdminAuthTests.LoginAsync(_client);
        var setup = await CreatePayableSubscriptionAsync(1500m);
        var key = Guid.NewGuid().ToString("N");
        var first = await RecordAsync(setup.SubscriptionId, 500m, PaymentMethod.Cash, idempotencyKey: key);
        var second = await RecordAsync(setup.SubscriptionId, 500m, PaymentMethod.Cash, idempotencyKey: key);
        Assert.Equal(first.Id, second.Id);

        var history = await _client.GetFromJsonAsync<MemberFeeSummaryResponse>($"/api/v1/members/{setup.MemberId}/payments", JsonOptions);
        Assert.Single(history!.Payments);
    }

    [Fact]
    public async Task Cancelled_subscription_rejects_payment_and_expired_subscription_accepts_it()
    {
        await AdminAuthTests.LoginAsync(_client);
        var today = GymTimeZone.Today();
        var cancelledSetup = await CreatePayableSubscriptionAsync(800m, today);
        var cancel = await _client.PostAsync($"/api/v1/subscriptions/{cancelledSetup.SubscriptionId}/cancel", null);
        cancel.EnsureSuccessStatusCode();
        var blocked = await _client.PostAsJsonAsync($"/api/v1/subscriptions/{cancelledSetup.SubscriptionId}/payments", NewPayment(100m));
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);

        var expiredSetup = await CreatePayableSubscriptionAsync(800m, today.AddDays(-20), durationDays: 5);
        var expiredPayment = await RecordAsync(expiredSetup.SubscriptionId, 300m, PaymentMethod.Cash);
        Assert.Equal(300m, expiredPayment.Amount);
    }

    [Fact]
    public async Task Refunds_and_reversals_update_net_collections_and_outstanding()
    {
        await AdminAuthTests.LoginAsync(_client);
        var setup = await CreatePayableSubscriptionAsync(2000m);
        var payment = await RecordAsync(setup.SubscriptionId, 2000m, PaymentMethod.Upi);

        var partial = await _client.PostAsJsonAsync($"/api/v1/payments/{payment.Id}/refunds", new RecordRefundRequest
        {
            Amount = 500m,
            Method = PaymentMethod.Upi,
            Reason = "Partial goodwill refund"
        });
        Assert.Equal(HttpStatusCode.OK, partial.StatusCode);

        var afterPartial = await GetSummaryAsync(setup.SubscriptionId);
        Assert.Equal(1500m, afterPartial.TotalReceived);
        Assert.Equal(500m, afterPartial.OutstandingAmount);
        Assert.Equal(FeePaymentStatus.PartiallyPaid, afterPartial.PaymentStatus);

        var second = await _client.PostAsJsonAsync($"/api/v1/payments/{payment.Id}/refunds", new RecordRefundRequest
        {
            Amount = 1500m,
            Method = PaymentMethod.Cash,
            Reason = "Remaining refund"
        });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var overRefund = await _client.PostAsJsonAsync($"/api/v1/payments/{payment.Id}/refunds", new RecordRefundRequest
        {
            Amount = 1m,
            Method = PaymentMethod.Cash,
            Reason = "Too much"
        });
        Assert.Equal(HttpStatusCode.Conflict, overRefund.StatusCode);

        var reverseBlocked = await _client.PostAsJsonAsync($"/api/v1/payments/{payment.Id}/reverse", new ReversePaymentRequest
        {
            Reason = "Cannot reverse refunded payment"
        });
        Assert.Equal(HttpStatusCode.Conflict, reverseBlocked.StatusCode);

        var other = await CreatePayableSubscriptionAsync(900m);
        var reversible = await RecordAsync(other.SubscriptionId, 900m, PaymentMethod.Cash);
        var reversed = await _client.PostAsJsonAsync($"/api/v1/payments/{reversible.Id}/reverse", new ReversePaymentRequest
        {
            Reason = "Recorded against the wrong member"
        });
        Assert.Equal(HttpStatusCode.OK, reversed.StatusCode);
        var reversedPayment = await reversed.Content.ReadFromJsonAsync<PaymentResponse>(JsonOptions);
        Assert.True(reversedPayment?.IsReversed);
        Assert.Equal(0m, reversedPayment?.NetAmount);

        var afterReverse = await GetSummaryAsync(other.SubscriptionId);
        Assert.Equal(FeePaymentStatus.Unpaid, afterReverse.PaymentStatus);
        Assert.Equal(900m, afterReverse.OutstandingAmount);
    }

    [Fact]
    public async Task Concurrent_payments_and_refunds_cannot_exceed_limits()
    {
        await AdminAuthTests.LoginAsync(_client);
        var setup = await CreatePayableSubscriptionAsync(1000m);
        var firstClient = _factory.CreateClient(new() { HandleCookies = true });
        var secondClient = _factory.CreateClient(new() { HandleCookies = true });
        await AdminAuthTests.LoginAsync(firstClient);
        await AdminAuthTests.LoginAsync(secondClient);

        var paymentTasks = new[]
        {
            firstClient.PostAsJsonAsync($"/api/v1/subscriptions/{setup.SubscriptionId}/payments", NewPayment(700m)),
            secondClient.PostAsJsonAsync($"/api/v1/subscriptions/{setup.SubscriptionId}/payments", NewPayment(700m))
        };
        var paymentResults = await Task.WhenAll(paymentTasks);
        Assert.Equal(1, paymentResults.Count(x => x.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, paymentResults.Count(x => x.StatusCode == HttpStatusCode.Conflict));

        var summary = await GetSummaryAsync(setup.SubscriptionId);
        Assert.Equal(700m, summary.TotalReceived);

        var payments = await _client.GetFromJsonAsync<SubscriptionPaymentsResponse>(
            $"/api/v1/subscriptions/{setup.SubscriptionId}/payments",
            JsonOptions);
        var paymentId = payments!.Payments[0].Id;

        var refundTasks = new[]
        {
            firstClient.PostAsJsonAsync($"/api/v1/payments/{paymentId}/refunds", new RecordRefundRequest { Amount = 500m, Method = PaymentMethod.Cash, Reason = "Concurrent refund A" }),
            secondClient.PostAsJsonAsync($"/api/v1/payments/{paymentId}/refunds", new RecordRefundRequest { Amount = 500m, Method = PaymentMethod.Cash, Reason = "Concurrent refund B" })
        };
        var refundResults = await Task.WhenAll(refundTasks);
        Assert.Equal(1, refundResults.Count(x => x.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, refundResults.Count(x => x.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Reports_use_gym_local_dates_and_net_collections()
    {
        await AdminAuthTests.LoginAsync(_client);
        var today = GymTimeZone.Today();
        var setup = await CreatePayableSubscriptionAsync(1200m);
        var payment = await RecordAsync(setup.SubscriptionId, 400m, PaymentMethod.Cash);

        var collections = await _client.GetFromJsonAsync<CollectionReportResponse>(
            $"/api/v1/reports/collections?from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}",
            JsonOptions);
        Assert.NotNull(collections);
        Assert.True(collections.TotalNetCollected >= 400m);
        Assert.Contains(collections.ByMethod, item => item.Method == PaymentMethod.Cash && item.Amount >= 400m);
        Assert.Contains(collections.Daily, item => item.Period == today.ToString("yyyy-MM-dd"));

        var outstanding = await _client.GetFromJsonAsync<OutstandingBalanceResponse[]>("/api/v1/reports/outstanding-balances", JsonOptions);
        Assert.Contains(outstanding!, item => item.SubscriptionId == setup.SubscriptionId && item.OutstandingAmount == 800m);

        var financial = await _client.GetFromJsonAsync<FinancialSummaryResponse>("/api/v1/dashboard/financial-summary", JsonOptions);
        Assert.NotNull(financial);
        Assert.True(financial.CollectedToday >= 400m);
        Assert.True(financial.MembersWithOutstandingBalances >= 1);

        await _client.PostAsJsonAsync($"/api/v1/payments/{payment.Id}/reverse", new ReversePaymentRequest { Reason = "Test reversal for report" });
        var after = await _client.GetFromJsonAsync<CollectionReportResponse>(
            $"/api/v1/reports/collections?from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}",
            JsonOptions);
        Assert.True(after!.TotalNetCollected <= collections.TotalNetCollected - 400m);
    }

    private async Task<(Guid MemberId, Guid SubscriptionId)> CreatePayableSubscriptionAsync(
        decimal price,
        DateOnly? startDate = null,
        int durationDays = 30)
    {
        var planResponse = await _client.PostAsJsonAsync("/api/v1/membership-plans", new MembershipPlanUpsertRequest
        {
            Name = $"Pay {Guid.NewGuid():N}"[..18],
            DurationValue = durationDays,
            DurationUnit = DurationUnit.Days,
            Price = price,
            Status = MembershipPlanStatus.Active
        });
        planResponse.EnsureSuccessStatusCode();
        var plan = (await planResponse.Content.ReadFromJsonAsync<MembershipPlanResponse>(JsonOptions))!;

        var memberResponse = await _client.PostAsJsonAsync("/api/v1/members", new MemberUpsertRequest
        {
            FullName = "Payment Member",
            MobileNumber = UniqueMobile(),
            JoiningDate = new DateOnly(2026, 4, 1),
            AccountStatus = MemberAccountStatus.Active
        });
        memberResponse.EnsureSuccessStatusCode();
        var member = (await memberResponse.Content.ReadFromJsonAsync<MemberCreatedResponse>(JsonOptions))!.Member;

        var assign = await _client.PostAsJsonAsync($"/api/v1/members/{member.Id}/subscriptions", new AssignSubscriptionRequest
        {
            MembershipPlanId = plan.Id,
            StartDate = startDate ?? GymTimeZone.Today()
        });
        assign.EnsureSuccessStatusCode();
        var subscription = (await assign.Content.ReadFromJsonAsync<MemberSubscriptionResponse>(JsonOptions))!;
        return (member.Id, subscription.Id);
    }

    private async Task<PaymentResponse> RecordAsync(
        Guid subscriptionId,
        decimal amount,
        PaymentMethod method,
        string? reference = null,
        string? idempotencyKey = null,
        DateTime? paidAtUtc = null)
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/subscriptions/{subscriptionId}/payments",
            NewPayment(amount, method, reference, idempotencyKey, paidAtUtc));
        if (response.StatusCode != HttpStatusCode.Created)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException($"Payment failed: {(int)response.StatusCode} {body}");
        }
        return (await response.Content.ReadFromJsonAsync<PaymentResponse>(JsonOptions))!;
    }

    private async Task<SubscriptionFeeSummaryResponse> GetSummaryAsync(Guid subscriptionId)
    {
        var payload = await _client.GetFromJsonAsync<SubscriptionPaymentsResponse>(
            $"/api/v1/subscriptions/{subscriptionId}/payments",
            JsonOptions);
        return payload!.Summary;
    }

    private static RecordPaymentRequest NewPayment(
        decimal amount,
        PaymentMethod method = PaymentMethod.Cash,
        string? reference = null,
        string? idempotencyKey = null,
        DateTime? paidAtUtc = null) => new()
    {
        Amount = amount,
        Method = method,
        TransactionReference = reference,
        IdempotencyKey = idempotencyKey ?? Guid.NewGuid().ToString("N"),
        PaidAtUtc = paidAtUtc
    };

    private static string UniqueMobile()
    {
        var suffix = Random.Shared.Next(100000000, 999999999);
        return $"7{suffix}";
    }

    private sealed class SubscriptionPaymentsResponse
    {
        public SubscriptionFeeSummaryResponse Summary { get; set; } = null!;
        public List<PaymentResponse> Payments { get; set; } = [];
    }
}
