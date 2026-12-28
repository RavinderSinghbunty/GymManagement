using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Attendance;
using GymManagement.Application.Members;
using GymManagement.Application.MembershipPlans;
using GymManagement.Application.Subscriptions;
using GymManagement.Domain;
using GymManagement.Domain.Enums;

namespace GymManagement.IntegrationTests;

public class AttendanceTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private readonly HttpClient _admin;

    public AttendanceTests(GymManagementApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Member_attendance_requires_activation_and_cannot_access_admin_apis()
    {
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/member-attendance/today")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/attendance")).StatusCode);

        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var device = await ActivateAsync(setup);

        Assert.Equal(HttpStatusCode.Unauthorized, (await device.Client.GetAsync("/api/v1/attendance")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await device.Client.GetAsync("/api/v1/members")).StatusCode);

        var me = await device.Client.GetAsync("/api/v1/member-device/me");
        var json = await me.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.DoesNotContain("pin", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(setup.Pin, json);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/api/v1/member-attendance/check-in", null)).StatusCode);
    }

    [Fact]
    public async Task Check_in_requires_csrf_and_rejects_inactive_or_expired_members()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var unauthenticatedCsrfClient = _factory.CreateClient(new() { HandleCookies = true });
        var activate = await unauthenticatedCsrfClient.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = setup.MobileNumber,
            Pin = setup.Pin,
            DeviceName = "CSRF phone"
        });
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await unauthenticatedCsrfClient.PostAsync("/api/v1/member-attendance/check-in", null)).StatusCode);

        var expired = await CreateEligibleMemberAsync(GymTimeZone.Today().AddDays(-20), durationDays: 5);
        var expiredDevice = await ActivateAsync(expired);
        var expiredCheckIn = await expiredDevice.Client.PostAsync("/api/v1/member-attendance/check-in", null);
        Assert.Equal(HttpStatusCode.Conflict, expiredCheckIn.StatusCode);
        Assert.Contains("expired", await expiredCheckIn.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        var expiredToday = await expiredDevice.Client.GetFromJsonAsync<MemberAttendanceTodayResponse>("/api/v1/member-attendance/today", JsonOptions);
        Assert.False(expiredToday?.CheckedIn);

        var inactive = await CreateEligibleMemberAsync();
        var inactiveDevice = await ActivateAsync(inactive);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync($"/api/v1/members/{inactive.MemberId}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await inactiveDevice.Client.PostAsync("/api/v1/member-attendance/check-in", null)).StatusCode);

        var inactiveActivate = await _factory.CreateClient().PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = inactive.MobileNumber,
            Pin = inactive.Pin
        });
        Assert.Equal(HttpStatusCode.Conflict, inactiveActivate.StatusCode);
        Assert.Contains("inactive", await inactiveActivate.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Activation_rejects_unknown_mobiles_and_wrong_pins_without_revealing_membership()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var client = _factory.CreateClient();

        var unknown = await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = UniqueMobile(),
            Pin = "123456"
        });
        var wrongPin = await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = setup.MobileNumber,
            Pin = "000000"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPin.StatusCode);
        var unknownBody = await unknown.Content.ReadAsStringAsync();
        var wrongPinBody = await wrongPin.Content.ReadAsStringAsync();
        Assert.Equal(unknownBody, wrongPinBody);
        Assert.Contains("mobile number or PIN is incorrect", unknownBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Activation_rejects_invalid_mobile_numbers_and_member_code_credentials()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var client = _factory.CreateClient();

        var invalid = await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = "12345",
            Pin = setup.Pin
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var memberCodeOnly = await client.PostAsJsonAsync("/api/v1/member-device/activate", new
        {
            memberCode = setup.MemberCode,
            pin = setup.Pin
        });
        Assert.Equal(HttpStatusCode.BadRequest, memberCodeOnly.StatusCode);

        var memberCodeAsMobile = await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = setup.MemberCode,
            Pin = setup.Pin
        });
        Assert.Equal(HttpStatusCode.BadRequest, memberCodeAsMobile.StatusCode);
    }

    [Fact]
    public async Task Activation_normalizes_mobile_numbers_and_keeps_remembered_device_attendance()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var client = _factory.CreateClient(new() { HandleCookies = true });
        var formatted = $"+91 {setup.MobileNumber[..5]} {setup.MobileNumber[5..]}";
        var response = await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = formatted,
            Pin = setup.Pin,
            DeviceName = "Normalized phone"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<MemberDeviceSessionResponse>(JsonOptions);
        Assert.Equal(setup.MemberCode, session?.MemberCode);

        await MemberDeviceTestHelper.AttachCsrfAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/member-device/me")).StatusCode);
        var today = await client.GetFromJsonAsync<MemberAttendanceTodayResponse>("/api/v1/member-attendance/today", JsonOptions);
        Assert.False(today?.CheckedIn);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/v1/member-attendance/check-in", null)).StatusCode);
    }

    [Fact]
    public async Task Mobile_number_changes_revoke_remembered_devices()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var device = await ActivateAsync(setup);
        var updatedMobile = UniqueMobile();
        var update = await _admin.PutAsJsonAsync($"/api/v1/members/{setup.MemberId}", new MemberUpsertRequest
        {
            FullName = "Attendance Member",
            MobileNumber = $"+91{updatedMobile}",
            JoiningDate = new DateOnly(2026, 4, 1),
            AccountStatus = MemberAccountStatus.Active
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var details = await update.Content.ReadFromJsonAsync<MemberDetailsResponse>(JsonOptions);
        Assert.Equal(updatedMobile, details?.MobileNumber);
        Assert.Equal(setup.MemberCode, details?.MemberCode);
        Assert.NotEmpty(details!.Devices);
        Assert.All(details.Devices, item => Assert.True(item.IsRevoked));

        Assert.Equal(HttpStatusCode.Unauthorized, (await device.Client.GetAsync("/api/v1/member-device/me")).StatusCode);

        var oldMobile = await _factory.CreateClient().PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = setup.MobileNumber,
            Pin = setup.Pin
        });
        Assert.Equal(HttpStatusCode.Unauthorized, oldMobile.StatusCode);

        var reactivated = await ActivateAsync(setup with { MobileNumber = updatedMobile });
        Assert.Equal(HttpStatusCode.OK, (await reactivated.Client.GetAsync("/api/v1/member-device/me")).StatusCode);
    }

    [Fact]
    public async Task Successful_activation_check_in_and_duplicate_prevention_work()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var device = await ActivateAsync(setup);

        await MemberDeviceTestHelper.AttachCsrfAsync(device.Client);
        var checkIn = await device.Client.PostAsync("/api/v1/member-attendance/check-in", null);
        Assert.Equal(HttpStatusCode.OK, checkIn.StatusCode);
        var record = await checkIn.Content.ReadFromJsonAsync<AttendanceRecordResponse>(JsonOptions);
        Assert.Equal(AttendanceMethod.Qr, record?.Method);
        Assert.Equal(GymTimeZone.Today(), record?.AttendanceDate);

        var duplicate = await device.Client.PostAsync("/api/v1/member-attendance/check-in", null);
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        var duplicateRecord = await duplicate.Content.ReadFromJsonAsync<AttendanceRecordResponse>(JsonOptions);
        Assert.Equal(record?.Id, duplicateRecord?.Id);
        Assert.Equal(record?.CheckInAtUtc, duplicateRecord?.CheckInAtUtc);

        var today = await device.Client.GetFromJsonAsync<MemberAttendanceTodayResponse>("/api/v1/member-attendance/today", JsonOptions);
        Assert.True(today?.CheckedIn);
        Assert.Equal(record?.Id, today?.Record?.Id);
        Assert.Equal(GymTimeZone.Today(), today?.Record?.AttendanceDate);
    }

    [Fact]
    public async Task Concurrent_check_ins_record_attendance_once()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var device = await ActivateAsync(setup);
        var first = _factory.CreateClient();
        var second = _factory.CreateClient();
        var csrfClient = _factory.CreateClient();
        csrfClient.DefaultRequestHeaders.Add("Cookie", device.Cookie);
        var csrf = await MemberDeviceTestHelper.GetCsrfAsync(csrfClient);
        var cookie = string.IsNullOrWhiteSpace(csrf.Cookie) ? device.Cookie : $"{device.Cookie}; {csrf.Cookie}";
        first.DefaultRequestHeaders.Add("Cookie", cookie);
        first.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.Token);
        second.DefaultRequestHeaders.Add("Cookie", cookie);
        second.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.Token);

        var results = await Task.WhenAll(
            first.PostAsync("/api/v1/member-attendance/check-in", null),
            second.PostAsync("/api/v1/member-attendance/check-in", null));

        Assert.All(results, result => Assert.Equal(HttpStatusCode.OK, result.StatusCode));
        var records = await Task.WhenAll(results.Select(result => result.Content.ReadFromJsonAsync<AttendanceRecordResponse>(JsonOptions)));
        Assert.Equal(records[0]?.Id, records[1]?.Id);
        var history = await device.Client.GetFromJsonAsync<AttendanceRecordResponse[]>("/api/v1/member-attendance/history", JsonOptions);
        Assert.Single(history!);
    }

    [Fact]
    public async Task Pin_lockout_device_limit_revocation_reset_and_logout_are_enforced()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var client = _factory.CreateClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var failed = await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
            {
                MobileNumber = setup.MobileNumber,
                Pin = "000000"
            });
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        var locked = await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = setup.MobileNumber,
            Pin = setup.Pin
        });
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);

        var unlocked = await CreateEligibleMemberAsync();
        var first = await ActivateAsync(unlocked);
        var second = await ActivateAsync(unlocked);
        var third = await _factory.CreateClient().PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = unlocked.MobileNumber,
            Pin = unlocked.Pin
        });
        Assert.Equal(HttpStatusCode.Conflict, third.StatusCode);

        var details = await _admin.GetFromJsonAsync<MemberDetailsResponse>($"/api/v1/members/{unlocked.MemberId}", JsonOptions);
        var activeDevice = details!.Devices.First(x => !x.IsRevoked);
        var revoke = await _admin.PostAsync($"/api/v1/members/{unlocked.MemberId}/devices/{activeDevice.Id}/revoke", null);
        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);

        var revokedClient = activeDevice.Id == first.DeviceId ? first.Client : second.Client;
        Assert.Equal(HttpStatusCode.Unauthorized, (await revokedClient.PostAsync("/api/v1/member-attendance/check-in", null)).StatusCode);

        var remaining = await CreateEligibleMemberAsync();
        var remainingDevice = await ActivateAsync(remaining);
        var reset = await _admin.PostAsync($"/api/v1/members/{remaining.MemberId}/reset-pin", null);
        var resetPin = await reset.Content.ReadFromJsonAsync<PinResetResponse>(JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, (await remainingDevice.Client.GetAsync("/api/v1/member-device/me")).StatusCode);
        var oldPin = await _factory.CreateClient().PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = remaining.MobileNumber,
            Pin = remaining.Pin
        });
        Assert.Equal(HttpStatusCode.Unauthorized, oldPin.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(resetPin?.InitialPin));

        var logoutMember = await CreateEligibleMemberAsync();
        var logoutDevice = await ActivateAsync(logoutMember);
        await MemberDeviceTestHelper.AttachCsrfAsync(logoutDevice.Client);
        Assert.Equal(HttpStatusCode.NoContent, (await logoutDevice.Client.PostAsync("/api/v1/member-device/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await logoutDevice.Client.GetAsync("/api/v1/member-device/me")).StatusCode);
    }

    [Fact]
    public async Task Eligibility_rules_and_admin_corrections_are_applied()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var today = GymTimeZone.Today();

        var inactive = await CreateEligibleMemberAsync();
        await _admin.PostAsync($"/api/v1/members/{inactive.MemberId}/deactivate", null);
        var inactiveManual = await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = inactive.MemberId });
        Assert.Equal(HttpStatusCode.Conflict, inactiveManual.StatusCode);

        var noPlanMember = await CreateMemberAsync();
        var noPlan = await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = noPlanMember.MemberId });
        Assert.Equal(HttpStatusCode.Conflict, noPlan.StatusCode);

        var expired = await CreateEligibleMemberAsync(today.AddDays(-20), durationDays: 5);
        var expiredRejected = await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = expired.MemberId });
        Assert.Equal(HttpStatusCode.Conflict, expiredRejected.StatusCode);

        var settings = await _admin.GetFromJsonAsync<AttendanceSettingsResponse>("/api/v1/admin/attendance/settings", JsonOptions);
        settings!.AllowExpiredMembership = true;
        try
        {
            var updated = await _admin.PutAsJsonAsync("/api/v1/admin/attendance/settings", settings);
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
            var expiredAllowed = await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = expired.MemberId });
            Assert.Equal(HttpStatusCode.OK, expiredAllowed.StatusCode);
        }
        finally
        {
            settings.AllowExpiredMembership = false;
            await _admin.PutAsJsonAsync("/api/v1/admin/attendance/settings", settings);
        }

        var cancelled = await CreateEligibleMemberAsync();
        await _admin.PostAsync($"/api/v1/subscriptions/{cancelled.SubscriptionId}/cancel", null);
        var cancelledRejected = await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = cancelled.MemberId });
        Assert.Equal(HttpStatusCode.Conflict, cancelledRejected.StatusCode);

        var manualMember = await CreateEligibleMemberAsync(today.AddDays(-2));
        var previousDayUtc = GymTimeZone.LocalDateEndExclusiveUtc(today.AddDays(-1)).AddMinutes(-1);
        var manual = await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest
        {
            MemberId = manualMember.MemberId,
            CheckInAtUtc = previousDayUtc
        });
        Assert.Equal(HttpStatusCode.OK, manual.StatusCode);
        var manualRecord = await manual.Content.ReadFromJsonAsync<AttendanceRecordResponse>(JsonOptions);
        Assert.Equal(today.AddDays(-1), manualRecord?.AttendanceDate);
        Assert.Equal(AttendanceMethod.Manual, manualRecord?.Method);

        var corrected = await _admin.PostAsJsonAsync($"/api/v1/attendance/{manualRecord!.Id}/correct", new CorrectAttendanceRequest
        {
            CheckInAtUtc = GymTimeZone.LocalDateStartUtc(today).AddHours(8),
            Reason = "Front desk entered the wrong day"
        });
        Assert.Equal(HttpStatusCode.OK, corrected.StatusCode);
        var correctedRecord = await corrected.Content.ReadFromJsonAsync<AttendanceRecordResponse>(JsonOptions);
        Assert.True(correctedRecord?.IsCorrected);
        Assert.Equal(today.AddDays(-1), correctedRecord?.OriginalAttendanceDate);
        Assert.Equal(today, correctedRecord?.AttendanceDate);
        Assert.Equal("Front desk entered the wrong day", correctedRecord?.CorrectionReason);

        var summary = await _admin.GetFromJsonAsync<AttendanceSummaryResponse>($"/api/v1/attendance/summary?date={today:yyyy-MM-dd}", JsonOptions);
        Assert.True(summary?.CheckInCount >= 1);

        var qr = await _admin.GetFromJsonAsync<AttendanceQrResponse>("/api/v1/admin/attendance/qr", JsonOptions);
        Assert.Contains("/member/attendance", qr!.AttendanceUrl);
        Assert.DoesNotContain(manualMember.MemberCode, qr.AttendanceUrl);
    }

    private async Task<ActivatedDevice> ActivateAsync(MemberSetup setup)
    {
        var client = _factory.CreateClient(new() { HandleCookies = true });
        var response = await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = setup.MobileNumber,
            Pin = setup.Pin,
            DeviceName = "Test phone"
        });
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new HttpRequestException($"Activation failed: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        }

        var cookie = response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.First(x => x.StartsWith("GymManagement.Device=", StringComparison.Ordinal)).Split(';')[0]
            : throw new InvalidOperationException("Device cookie was not issued.");
        var session = await response.Content.ReadFromJsonAsync<MemberDeviceSessionResponse>(JsonOptions);
        Assert.Equal(setup.MemberCode, session?.MemberCode);
        await MemberDeviceTestHelper.AttachCsrfAsync(client);
        return new ActivatedDevice(client, cookie, Guid.Empty);
    }

    private async Task<MemberSetup> CreateEligibleMemberAsync(DateOnly? startDate = null, int durationDays = 30)
    {
        var member = await CreateMemberAsync();
        var planResponse = await _admin.PostAsJsonAsync("/api/v1/membership-plans", new MembershipPlanUpsertRequest
        {
            Name = $"Att {Guid.NewGuid():N}"[..18],
            DurationValue = durationDays,
            DurationUnit = DurationUnit.Days,
            Price = 900m,
            Status = MembershipPlanStatus.Active
        });
        planResponse.EnsureSuccessStatusCode();
        var plan = (await planResponse.Content.ReadFromJsonAsync<MembershipPlanResponse>(JsonOptions))!;
        var assign = await _admin.PostAsJsonAsync($"/api/v1/members/{member.MemberId}/subscriptions", new AssignSubscriptionRequest
        {
            MembershipPlanId = plan.Id,
            StartDate = startDate ?? GymTimeZone.Today()
        });
        assign.EnsureSuccessStatusCode();
        var subscription = (await assign.Content.ReadFromJsonAsync<MemberSubscriptionResponse>(JsonOptions))!;
        return member with { SubscriptionId = subscription.Id };
    }

    private async Task<MemberSetup> CreateMemberAsync()
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/members", new MemberUpsertRequest
        {
            FullName = "Attendance Member",
            MobileNumber = UniqueMobile(),
            JoiningDate = new DateOnly(2026, 4, 1),
            AccountStatus = MemberAccountStatus.Active
        });
        response.EnsureSuccessStatusCode();
        var created = (await response.Content.ReadFromJsonAsync<MemberCreatedResponse>(JsonOptions))!;
        return new MemberSetup(created.Member.Id, created.Member.MemberCode, created.InitialPin, created.Member.MobileNumber, Guid.Empty);
    }

    private static string UniqueMobile()
    {
        var suffix = Random.Shared.Next(100000000, 999999999);
        return $"6{suffix}";
    }

    private sealed record MemberSetup(Guid MemberId, string MemberCode, string Pin, string MobileNumber, Guid SubscriptionId);

    private sealed record ActivatedDevice(HttpClient Client, string Cookie, Guid DeviceId);
}
