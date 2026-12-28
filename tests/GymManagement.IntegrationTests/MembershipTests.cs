using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Common;
using GymManagement.Application.Dashboard;
using GymManagement.Application.Members;
using GymManagement.Application.MembershipPlans;
using GymManagement.Application.Subscriptions;
using GymManagement.Domain;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Memberships;

namespace GymManagement.IntegrationTests;

public class MembershipTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private readonly HttpClient _client;

    public MembershipTests(GymManagementApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Membership_endpoints_require_admin_authentication()
    {
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/membership-plans")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/dashboard/membership-summary")).StatusCode);
    }

    [Fact]
    public async Task Admin_can_create_update_and_deactivate_plans()
    {
        await AdminAuthTests.LoginAsync(_client);
        var created = await CreatePlanAsync($"Plan {Guid.NewGuid():N}"[..20], 1, DurationUnit.Months, 1500m);

        var update = await _client.PutAsJsonAsync($"/api/v1/membership-plans/{created.Id}", new MembershipPlanUpsertRequest
        {
            Name = created.Name,
            Description = "Updated monthly plan",
            DurationValue = 2,
            DurationUnit = DurationUnit.Months,
            Price = 2800m,
            Status = MembershipPlanStatus.Active
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var deactivate = await _client.PostAsync($"/api/v1/membership-plans/{created.Id}/deactivate", null);
        var deactivated = await deactivate.Content.ReadFromJsonAsync<MembershipPlanResponse>(JsonOptions);
        Assert.Equal(MembershipPlanStatus.Inactive, deactivated?.Status);

        var activate = await _client.PostAsync($"/api/v1/membership-plans/{created.Id}/activate", null);
        var activated = await activate.Content.ReadFromJsonAsync<MembershipPlanResponse>(JsonOptions);
        Assert.Equal(MembershipPlanStatus.Active, activated?.Status);
    }

    [Fact]
    public async Task Invalid_plan_duration_and_price_are_rejected()
    {
        await AdminAuthTests.LoginAsync(_client);
        var response = await _client.PostAsJsonAsync("/api/v1/membership-plans", new MembershipPlanUpsertRequest
        {
            Name = "Invalid Plan",
            DurationValue = 0,
            DurationUnit = DurationUnit.Days,
            Price = -10m,
            Status = MembershipPlanStatus.Active
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Inactive_plan_cannot_be_assigned_and_snapshots_survive_plan_edits()
    {
        await AdminAuthTests.LoginAsync(_client);
        var member = await CreateMemberAsync("Snapshot Member");
        var plan = await CreatePlanAsync($"Snap {Guid.NewGuid():N}"[..18], 30, DurationUnit.Days, 999.50m);
        var today = GymTimeZone.Today();

        var assigned = await AssignAsync(member.Id, plan.Id, today);
        Assert.Equal(999.50m, assigned.AgreedPrice);
        Assert.Equal(plan.Name, assigned.PlanName);
        Assert.Equal(SubscriptionCalendar.CalculateEndDate(today, 30, DurationUnit.Days), assigned.EndDate);

        var update = await _client.PutAsJsonAsync($"/api/v1/membership-plans/{plan.Id}", new MembershipPlanUpsertRequest
        {
            Name = plan.Name,
            DurationValue = 60,
            DurationUnit = DurationUnit.Days,
            Price = 1999m,
            Status = MembershipPlanStatus.Active
        });
        update.EnsureSuccessStatusCode();

        var details = await _client.GetFromJsonAsync<MemberSubscriptionResponse>($"/api/v1/subscriptions/{assigned.Id}", JsonOptions);
        Assert.Equal(999.50m, details?.AgreedPrice);
        Assert.Equal(30, details?.DurationValue);
        Assert.Equal(plan.Name, details?.PlanName);

        await _client.PostAsync($"/api/v1/membership-plans/{plan.Id}/deactivate", null);
        var otherMember = await CreateMemberAsync("Inactive Plan Member");
        var blocked = await _client.PostAsJsonAsync($"/api/v1/members/{otherMember.Id}/subscriptions", new AssignSubscriptionRequest
        {
            MembershipPlanId = plan.Id,
            StartDate = today
        });
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
    }

    [Fact]
    public async Task Subscription_status_renewal_overlap_and_history_rules_are_enforced()
    {
        await AdminAuthTests.LoginAsync(_client);
        var today = GymTimeZone.Today();
        var plan = await CreatePlanAsync($"Rule {Guid.NewGuid():N}"[..18], 10, DurationUnit.Days, 500m);

        var activeMember = await CreateMemberAsync("Active Sub Member");
        var active = await AssignAsync(activeMember.Id, plan.Id, today);
        Assert.Equal(SubscriptionStatus.Active, active.Status);

        var scheduledMember = await CreateMemberAsync("Scheduled Sub Member");
        var scheduled = await AssignAsync(scheduledMember.Id, plan.Id, today.AddDays(3));
        Assert.Equal(SubscriptionStatus.Scheduled, scheduled.Status);

        var expiredMember = await CreateMemberAsync("Expired Sub Member");
        var expired = await AssignAsync(expiredMember.Id, plan.Id, today.AddDays(-20));
        Assert.Equal(SubscriptionStatus.Expired, expired.Status);

        var overlap = await _client.PostAsJsonAsync($"/api/v1/members/{activeMember.Id}/subscriptions", new AssignSubscriptionRequest
        {
            MembershipPlanId = plan.Id,
            StartDate = today.AddDays(2)
        });
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);

        var advance = await _client.PostAsJsonAsync($"/api/v1/subscriptions/{active.Id}/renew", new RenewSubscriptionRequest
        {
            MembershipPlanId = plan.Id
        });
        Assert.Equal(HttpStatusCode.Created, advance.StatusCode);
        var renewedActive = await advance.Content.ReadFromJsonAsync<MemberSubscriptionResponse>(JsonOptions);
        Assert.Equal(active.EndDate.AddDays(1), renewedActive?.StartDate);
        Assert.Equal(active.Id, renewedActive?.PreviousSubscriptionId);

        var original = await _client.GetFromJsonAsync<MemberSubscriptionResponse>($"/api/v1/subscriptions/{active.Id}", JsonOptions);
        Assert.Equal(SubscriptionStatus.Active, original?.Status);
        Assert.Equal(renewedActive?.Id, original?.NextSubscriptionId);

        var branch = await _client.PostAsJsonAsync($"/api/v1/subscriptions/{active.Id}/renew", new RenewSubscriptionRequest
        {
            MembershipPlanId = plan.Id
        });
        Assert.Equal(HttpStatusCode.Conflict, branch.StatusCode);

        var expiredRenewal = await _client.PostAsJsonAsync($"/api/v1/subscriptions/{expired.Id}/renew", new RenewSubscriptionRequest
        {
            MembershipPlanId = plan.Id,
            StartDate = today
        });
        Assert.Equal(HttpStatusCode.Created, expiredRenewal.StatusCode);
        var history = await _client.GetFromJsonAsync<MemberSubscriptionHistoryResponse>(
            $"/api/v1/members/{expiredMember.Id}/subscriptions",
            JsonOptions);
        Assert.Equal(2, history?.Subscriptions.Count);
        Assert.Contains(history!.Subscriptions, item => item.Id == expired.Id && item.Status == SubscriptionStatus.Expired);

        var cancel = await _client.PostAsync($"/api/v1/subscriptions/{scheduled.Id}/cancel", null);
        var cancelled = await cancel.Content.ReadFromJsonAsync<MemberSubscriptionResponse>(JsonOptions);
        Assert.Equal(SubscriptionStatus.Cancelled, cancelled?.Status);
    }

    [Fact]
    public async Task Inactive_member_cannot_receive_a_subscription_and_history_is_preserved()
    {
        await AdminAuthTests.LoginAsync(_client);
        var today = GymTimeZone.Today();
        var plan = await CreatePlanAsync($"Hold {Guid.NewGuid():N}"[..18], 15, DurationUnit.Days, 750m);
        var member = await CreateMemberAsync("Inactive Account Member");
        var subscription = await AssignAsync(member.Id, plan.Id, today);

        var deactivate = await _client.PostAsync($"/api/v1/members/{member.Id}/deactivate", null);
        deactivate.EnsureSuccessStatusCode();

        var blocked = await _client.PostAsJsonAsync($"/api/v1/members/{member.Id}/subscriptions", new AssignSubscriptionRequest
        {
            MembershipPlanId = plan.Id,
            StartDate = today.AddDays(20)
        });
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);

        var history = await _client.GetFromJsonAsync<MemberSubscriptionHistoryResponse>(
            $"/api/v1/members/{member.Id}/subscriptions",
            JsonOptions);
        Assert.Contains(history!.Subscriptions, item => item.Id == subscription.Id);
    }

    [Fact]
    public async Task Dashboard_returns_server_side_membership_counts()
    {
        await AdminAuthTests.LoginAsync(_client);
        var before = await _client.GetFromJsonAsync<MembershipSummaryResponse>("/api/v1/dashboard/membership-summary", JsonOptions);
        Assert.NotNull(before);

        var today = GymTimeZone.Today();
        var plan = await CreatePlanAsync($"Dash {Guid.NewGuid():N}"[..18], 5, DurationUnit.Days, 300m);
        var member = await CreateMemberAsync("Dashboard Member");
        await AssignAsync(member.Id, plan.Id, today);

        var after = await _client.GetFromJsonAsync<MembershipSummaryResponse>("/api/v1/dashboard/membership-summary", JsonOptions);
        Assert.NotNull(after);
        Assert.Equal(before.TotalActiveMembers + 1, after.TotalActiveMembers);
        Assert.Equal(before.CurrentlyActiveSubscriptions + 1, after.CurrentlyActiveSubscriptions);
        Assert.True(after.SubscriptionsExpiringWithin7Days >= before.SubscriptionsExpiringWithin7Days + 1);
    }

    private async Task<MembershipPlanResponse> CreatePlanAsync(string name, int duration, DurationUnit unit, decimal price)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/membership-plans", new MembershipPlanUpsertRequest
        {
            Name = name,
            DurationValue = duration,
            DurationUnit = unit,
            Price = price,
            Status = MembershipPlanStatus.Active
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MembershipPlanResponse>(JsonOptions))!;
    }

    private async Task<MemberDetailsResponse> CreateMemberAsync(string name)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/members", new MemberUpsertRequest
        {
            FullName = name,
            MobileNumber = UniqueMobile(),
            JoiningDate = new DateOnly(2026, 4, 1),
            AccountStatus = MemberAccountStatus.Active
        });
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<MemberCreatedResponse>(JsonOptions);
        return created!.Member;
    }

    private async Task<MemberSubscriptionResponse> AssignAsync(Guid memberId, Guid planId, DateOnly startDate)
    {
        var response = await _client.PostAsJsonAsync($"/api/v1/members/{memberId}/subscriptions", new AssignSubscriptionRequest
        {
            MembershipPlanId = planId,
            StartDate = startDate
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MemberSubscriptionResponse>(JsonOptions))!;
    }

    private static string UniqueMobile()
    {
        var suffix = Random.Shared.Next(100000000, 999999999);
        return $"8{suffix}";
    }
}
