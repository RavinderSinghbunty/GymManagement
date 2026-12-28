using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Attendance;
using GymManagement.Application.MemberPortal;
using GymManagement.Application.Members;
using GymManagement.Application.MembershipPlans;
using GymManagement.Application.Payments;
using GymManagement.Application.Subscriptions;
using GymManagement.Domain;
using GymManagement.Domain.Enums;

namespace GymManagement.IntegrationTests;

public class MemberPortalTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private readonly HttpClient _admin;

    public MemberPortalTests(GymManagementApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Anonymous_revoked_and_inactive_members_cannot_use_the_portal()
    {
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/member-portal/dashboard")).StatusCode);

        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var device = (await ActivateAsync(setup)).Client;
        Assert.Equal(HttpStatusCode.OK, (await device.GetAsync("/api/v1/member-portal/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await device.GetAsync("/api/v1/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await device.GetAsync("/api/v1/payments")).StatusCode);

        var details = await _admin.GetFromJsonAsync<MemberDetailsResponse>($"/api/v1/members/{setup.MemberId}", JsonOptions);
        var activeDevice = details!.Devices.First(x => !x.IsRevoked);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PostAsync($"/api/v1/members/{setup.MemberId}/devices/{activeDevice.Id}/revoke", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await device.GetAsync("/api/v1/member-portal/dashboard")).StatusCode);

        var inactive = await CreateEligibleMemberAsync();
        var inactiveDevice = (await ActivateAsync(inactive)).Client;
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync($"/api/v1/members/{inactive.MemberId}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await inactiveDevice.GetAsync("/api/v1/member-portal/profile")).StatusCode);
    }

    [Fact]
    public async Task Member_can_view_own_profile_and_cannot_read_another_member()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var first = await CreateEligibleMemberAsync();
        var second = await CreateEligibleMemberAsync();
        var firstDevice = (await ActivateAsync(first)).Client;
        var secondDevice = (await ActivateAsync(second)).Client;

        var profile = await firstDevice.GetFromJsonAsync<MemberPortalProfileResponse>("/api/v1/member-portal/profile", JsonOptions);
        Assert.Equal(first.MemberCode, profile?.MemberCode);
        Assert.NotEqual(second.MemberCode, profile?.MemberCode);

        var json = await (await firstDevice.GetAsync("/api/v1/member-portal/profile")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("pin", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(first.Pin, json);

        var otherPayments = await secondDevice.GetFromJsonAsync<MemberPortalPaymentsResponse>("/api/v1/member-portal/payments", JsonOptions);
        Assert.Empty(otherPayments!.Payments);
        Assert.Equal(HttpStatusCode.NotFound, (await firstDevice.GetAsync($"/api/v1/member-portal/payments/{Guid.NewGuid()}/receipt")).StatusCode);

        var manipulatedProfile = await firstDevice.GetFromJsonAsync<MemberPortalProfileResponse>(
            $"/api/v1/member-portal/profile?memberId={second.MemberId}&id={second.MemberId}",
            JsonOptions);
        Assert.Equal(first.MemberCode, manipulatedProfile?.MemberCode);

        var dashboardResponse = await firstDevice.GetAsync($"/api/v1/member-portal/dashboard?memberId={second.MemberId}");
        Assert.Equal(HttpStatusCode.OK, dashboardResponse.StatusCode);
        Assert.Contains("no-store", dashboardResponse.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        var dashboard = await dashboardResponse.Content.ReadFromJsonAsync<MemberPortalDashboardResponse>(JsonOptions);
        Assert.Equal(first.MemberCode, dashboard?.MemberCode);
        Assert.NotEqual(second.MemberCode, dashboard?.MemberCode);

        var membership = await firstDevice.GetFromJsonAsync<MemberPortalMembershipResponse>(
            $"/api/v1/member-portal/membership?memberId={second.MemberId}",
            JsonOptions);
        Assert.Contains(membership!.Subscriptions, x => x.Id == first.SubscriptionId);
        Assert.DoesNotContain(membership.Subscriptions, x => x.Id == second.SubscriptionId);

        var attendance = await firstDevice.GetFromJsonAsync<MemberPortalAttendanceResponse>(
            $"/api/v1/member-portal/attendance?memberId={second.MemberId}",
            JsonOptions);
        Assert.DoesNotContain(attendance!.History.Items, x => x.MemberId == second.MemberId);

        Assert.Equal(HttpStatusCode.Unauthorized, (await firstDevice.GetAsync("/api/v1/dashboard/membership-summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstDevice.GetAsync($"/api/v1/members/{second.MemberId}/subscriptions")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstDevice.PostAsJsonAsync($"/api/v1/members/{first.MemberId}/subscriptions", new AssignSubscriptionRequest
        {
            MembershipPlanId = Guid.NewGuid(),
            StartDate = GymTimeZone.Today()
        })).StatusCode);
    }

    [Fact]
    public async Task Profile_updates_allow_personal_fields_and_reject_restricted_or_duplicate_values()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var first = await CreateEligibleMemberAsync();
        var second = await CreateEligibleMemberAsync();
        var activated = await ActivateAsync(first);
        var device = activated.Client;
        var original = await device.GetFromJsonAsync<MemberPortalProfileResponse>("/api/v1/member-portal/profile", JsonOptions);

        var update = await device.PutAsJsonAsync("/api/v1/member-portal/profile", new MemberPortalProfileUpdateRequest
        {
            FullName = "Updated Portal Member",
            MobileNumber = first.MobileNumber,
            Email = "portal@local.test",
            DateOfBirth = new DateOnly(1994, 5, 12),
            Gender = Gender.Female,
            Address = "12 Lake Road"
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var saved = await update.Content.ReadFromJsonAsync<MemberPortalProfileResponse>(JsonOptions);
        Assert.Equal("Updated Portal Member", saved?.FullName);
        Assert.Equal(first.MobileNumber, saved?.MobileNumber);
        Assert.Equal(original?.MemberCode, saved?.MemberCode);
        Assert.Equal(original?.JoiningDate, saved?.JoiningDate);
        Assert.Equal(MemberAccountStatus.Active, saved?.AccountStatus);

        var restricted = await device.PutAsync("/api/v1/member-portal/profile", new StringContent(
            $$"""{"fullName":"Updated Portal Member","mobileNumber":"{{first.MobileNumber}}","memberCode":"HACKED","accountStatus":"Inactive","joiningDate":"2020-01-01"}""",
            Encoding.UTF8,
            "application/json"));
        Assert.Equal(HttpStatusCode.OK, restricted.StatusCode);
        var afterRestricted = await restricted.Content.ReadFromJsonAsync<MemberPortalProfileResponse>(JsonOptions);
        Assert.Equal(original?.MemberCode, afterRestricted?.MemberCode);
        Assert.Equal(MemberAccountStatus.Active, afterRestricted?.AccountStatus);
        Assert.Equal(original?.JoiningDate, afterRestricted?.JoiningDate);

        var duplicate = await device.PutAsJsonAsync("/api/v1/member-portal/profile", new MemberPortalProfileUpdateRequest
        {
            FullName = "Updated Portal Member",
            MobileNumber = $"+91{second.MobileNumber}"
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var invalid = await device.PutAsJsonAsync("/api/v1/member-portal/profile", new MemberPortalProfileUpdateRequest
        {
            FullName = "A",
            MobileNumber = "123"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var noCsrf = _factory.CreateClient();
        noCsrf.DefaultRequestHeaders.Add("Cookie", activated.Cookie);
        var rejected = await noCsrf.PutAsJsonAsync("/api/v1/member-portal/profile", new MemberPortalProfileUpdateRequest
        {
            FullName = "Updated Portal Member",
            MobileNumber = first.MobileNumber
        });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        var updatedMobile = UniqueMobile();
        var mobileChange = await device.PutAsJsonAsync("/api/v1/member-portal/profile", new MemberPortalProfileUpdateRequest
        {
            FullName = "Updated Portal Member",
            MobileNumber = $"+91 {updatedMobile}"
        });
        Assert.Equal(HttpStatusCode.OK, mobileChange.StatusCode);
        var changed = await mobileChange.Content.ReadFromJsonAsync<MemberPortalProfileResponse>(JsonOptions);
        Assert.Equal(updatedMobile, changed?.MobileNumber);
        Assert.Equal(original?.MemberCode, changed?.MemberCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await device.GetAsync("/api/v1/member-portal/profile")).StatusCode);

        var reactivated = (await ActivateAsync(first with { MobileNumber = updatedMobile })).Client;
        var afterReactivation = await reactivated.GetFromJsonAsync<MemberPortalProfileResponse>("/api/v1/member-portal/profile", JsonOptions);
        Assert.Equal(updatedMobile, afterReactivation?.MobileNumber);
        Assert.Equal(original?.MemberCode, afterReactivation?.MemberCode);
    }

    [Fact]
    public async Task Membership_payments_receipts_refunds_and_expired_history_are_owned_by_the_session()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var owner = await CreateEligibleMemberAsync();
        var other = await CreateEligibleMemberAsync();
        var ownerDevice = (await ActivateAsync(owner)).Client;
        var otherDevice = (await ActivateAsync(other)).Client;

        var paymentResponse = await _admin.PostAsJsonAsync($"/api/v1/subscriptions/{owner.SubscriptionId}/payments", new RecordPaymentRequest
        {
            Amount = 400m,
            Method = PaymentMethod.Upi,
            TransactionReference = "UPI-PORTAL",
            IdempotencyKey = Guid.NewGuid().ToString("N")
        });
        paymentResponse.EnsureSuccessStatusCode();
        var payment = (await paymentResponse.Content.ReadFromJsonAsync<PaymentResponse>(JsonOptions))!;

        var refund = await _admin.PostAsJsonAsync($"/api/v1/payments/{payment.Id}/refunds", new RecordRefundRequest
        {
            Amount = 100m,
            Method = PaymentMethod.Upi,
            Reason = "Partial refund"
        });
        Assert.Equal(HttpStatusCode.OK, refund.StatusCode);

        var secondPaymentResponse = await _admin.PostAsJsonAsync($"/api/v1/subscriptions/{owner.SubscriptionId}/payments", new RecordPaymentRequest
        {
            Amount = 200m,
            Method = PaymentMethod.Cash,
            IdempotencyKey = Guid.NewGuid().ToString("N")
        });
        secondPaymentResponse.EnsureSuccessStatusCode();
        var secondPayment = (await secondPaymentResponse.Content.ReadFromJsonAsync<PaymentResponse>(JsonOptions))!;
        var reverse = await _admin.PostAsJsonAsync($"/api/v1/payments/{secondPayment.Id}/reverse", new ReversePaymentRequest
        {
            Reason = "Entered twice"
        });
        Assert.Equal(HttpStatusCode.OK, reverse.StatusCode);

        var membership = await ownerDevice.GetFromJsonAsync<MemberPortalMembershipResponse>("/api/v1/member-portal/membership", JsonOptions);
        Assert.Contains(membership!.Subscriptions, x => x.Id == owner.SubscriptionId);
        Assert.True(membership.Subscriptions.Single(x => x.Id == owner.SubscriptionId).OutstandingAmount > 0);

        var payments = await ownerDevice.GetFromJsonAsync<MemberPortalPaymentsResponse>("/api/v1/member-portal/payments", JsonOptions);
        Assert.Contains(payments!.Payments, x => x.Id == payment.Id && x.Refunds.Count == 1);
        Assert.Contains(payments.Payments, x => x.Id == secondPayment.Id && x.IsReversed);
        var paymentsJson = await (await ownerDevice.GetAsync("/api/v1/member-portal/payments")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("recordedByUserName", paymentsJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(GymManagementApiFactory.AdminUserName, paymentsJson, StringComparison.OrdinalIgnoreCase);

        var receipt = await ownerDevice.GetAsync($"/api/v1/member-portal/payments/{payment.Id}/receipt");
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherDevice.GetAsync($"/api/v1/member-portal/payments/{payment.Id}/receipt")).StatusCode);

        var expired = await CreateEligibleMemberAsync(GymTimeZone.Today().AddDays(-20), durationDays: 5);
        var expiredPayment = await _admin.PostAsJsonAsync($"/api/v1/subscriptions/{expired.SubscriptionId}/payments", new RecordPaymentRequest
        {
            Amount = 100m,
            Method = PaymentMethod.Cash,
            IdempotencyKey = Guid.NewGuid().ToString("N")
        });
        expiredPayment.EnsureSuccessStatusCode();
        var expiredRecorded = (await expiredPayment.Content.ReadFromJsonAsync<PaymentResponse>(JsonOptions))!;
        var expiredDevice = (await ActivateAsync(expired)).Client;
        var expiredDashboard = await expiredDevice.GetFromJsonAsync<MemberPortalDashboardResponse>("/api/v1/member-portal/dashboard", JsonOptions);
        Assert.Equal("Expired", expiredDashboard?.MembershipStatus);
        Assert.Contains("expired", expiredDashboard?.MembershipMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, (await expiredDevice.GetAsync("/api/v1/member-portal/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await expiredDevice.GetAsync($"/api/v1/member-portal/payments/{expiredRecorded.Id}/receipt")).StatusCode);
    }

    [Fact]
    public async Task Attendance_history_monthly_count_and_member_qr_remain_available()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync(GymTimeZone.Today().AddDays(-2));
        var device = (await ActivateAsync(setup)).Client;
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = setup.MemberId })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await device.PostAsync("/api/v1/member-attendance/check-in", null)).StatusCode);

        var previousDayUtc = GymTimeZone.LocalDateEndExclusiveUtc(GymTimeZone.Today().AddDays(-1)).AddMinutes(-1);
        var manual = await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest
        {
            MemberId = setup.MemberId,
            CheckInAtUtc = previousDayUtc
        });
        Assert.Equal(HttpStatusCode.OK, manual.StatusCode);

        var attendance = await device.GetFromJsonAsync<MemberPortalAttendanceResponse>("/api/v1/member-portal/attendance?page=1&pageSize=10", JsonOptions);
        Assert.True(attendance?.CheckedInToday);
        Assert.True(attendance?.CurrentMonthAttendanceCount >= 1);
        Assert.True(attendance?.History.TotalCount >= 2);

        var other = await CreateEligibleMemberAsync();
        var otherDevice = (await ActivateAsync(other)).Client;
        var otherAttendance = await otherDevice.GetFromJsonAsync<MemberPortalAttendanceResponse>("/api/v1/member-portal/attendance", JsonOptions);
        Assert.Equal(0, otherAttendance?.History.TotalCount);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await device.PostAsync("/api/v1/member-portal/attendance", null)).StatusCode);
    }

    [Fact]
    public async Task Member_can_revoke_own_other_device_but_not_another_members_device()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var owner = await CreateEligibleMemberAsync();
        var other = await CreateEligibleMemberAsync();
        var current = (await ActivateAsync(owner)).Client;
        var second = (await ActivateAsync(owner)).Client;
        var otherDevice = (await ActivateAsync(other)).Client;

        var devicesResponse = await current.GetAsync("/api/v1/member-portal/devices");
        var devicesJson = await devicesResponse.Content.ReadAsStringAsync();
        var devices = JsonSerializer.Deserialize<List<MemberPortalDeviceResponse>>(devicesJson, JsonOptions);
        Assert.NotNull(devices);
        Assert.Contains(devices, x => x.IsCurrent);
        Assert.DoesNotContain("token", devicesJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", devicesJson, StringComparison.OrdinalIgnoreCase);
        var otherOwnDevice = devices.First(x => !x.IsCurrent && !x.IsRevoked);

        var revokeOwn = await current.PostAsync($"/api/v1/member-portal/devices/{otherOwnDevice.Id}/revoke", null);
        Assert.Equal(HttpStatusCode.NoContent, revokeOwn.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/v1/member-portal/devices")).StatusCode);

        var otherDevices = await otherDevice.GetFromJsonAsync<List<MemberPortalDeviceResponse>>("/api/v1/member-portal/devices", JsonOptions);
        Assert.NotNull(otherDevices);
        var foreignId = otherDevices.Single(x => x.IsCurrent).Id;
        Assert.Equal(HttpStatusCode.NotFound, (await current.PostAsync($"/api/v1/member-portal/devices/{foreignId}/revoke", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await otherDevice.GetAsync("/api/v1/member-portal/devices")).StatusCode);

        var currentId = devices.Single(x => x.IsCurrent).Id;
        Assert.Equal(HttpStatusCode.Conflict, (await current.PostAsync($"/api/v1/member-portal/devices/{currentId}/revoke", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await current.PostAsync("/api/v1/member-device/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await current.GetAsync("/api/v1/member-portal/dashboard")).StatusCode);
    }

    private async Task<ActivatedDevice> ActivateAsync(MemberSetup setup)
    {
        var client = _factory.CreateClient(new() { HandleCookies = true });
        var response = await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = setup.MobileNumber,
            Pin = setup.Pin,
            DeviceName = "Portal phone"
        });
        response.EnsureSuccessStatusCode();
        var cookie = response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.First(x => x.StartsWith("GymManagement.Device=", StringComparison.Ordinal)).Split(';')[0]
            : throw new InvalidOperationException("Device cookie was not issued.");
        await MemberDeviceTestHelper.AttachCsrfAsync(client);
        return new ActivatedDevice(client, cookie);
    }

    private async Task<MemberSetup> CreateEligibleMemberAsync(DateOnly? startDate = null, int durationDays = 30)
    {
        var memberResponse = await _admin.PostAsJsonAsync("/api/v1/members", new MemberUpsertRequest
        {
            FullName = "Portal Member",
            MobileNumber = UniqueMobile(),
            JoiningDate = new DateOnly(2026, 4, 1),
            AccountStatus = MemberAccountStatus.Active
        });
        memberResponse.EnsureSuccessStatusCode();
        var created = (await memberResponse.Content.ReadFromJsonAsync<MemberCreatedResponse>(JsonOptions))!;
        var planResponse = await _admin.PostAsJsonAsync("/api/v1/membership-plans", new MembershipPlanUpsertRequest
        {
            Name = $"Port {Guid.NewGuid():N}"[..18],
            DurationValue = durationDays,
            DurationUnit = DurationUnit.Days,
            Price = 900m,
            Status = MembershipPlanStatus.Active
        });
        planResponse.EnsureSuccessStatusCode();
        var plan = (await planResponse.Content.ReadFromJsonAsync<MembershipPlanResponse>(JsonOptions))!;
        var assign = await _admin.PostAsJsonAsync($"/api/v1/members/{created.Member.Id}/subscriptions", new AssignSubscriptionRequest
        {
            MembershipPlanId = plan.Id,
            StartDate = startDate ?? GymTimeZone.Today()
        });
        assign.EnsureSuccessStatusCode();
        var subscription = (await assign.Content.ReadFromJsonAsync<MemberSubscriptionResponse>(JsonOptions))!;
        return new MemberSetup(created.Member.Id, created.Member.MemberCode, created.InitialPin, created.Member.MobileNumber, subscription.Id);
    }

    private static string UniqueMobile()
    {
        var suffix = Random.Shared.Next(100000000, 999999999);
        return $"8{suffix}";
    }

    private sealed record MemberSetup(Guid MemberId, string MemberCode, string Pin, string MobileNumber, Guid SubscriptionId);

    private sealed record ActivatedDevice(HttpClient Client, string Cookie);
}
