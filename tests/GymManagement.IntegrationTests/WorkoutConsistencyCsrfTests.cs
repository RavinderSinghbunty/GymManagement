using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Consistency;
using GymManagement.Application.Members;
using GymManagement.Domain.Enums;

namespace GymManagement.IntegrationTests;

public class WorkoutConsistencyCsrfTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private readonly HttpClient _admin;

    public WorkoutConsistencyCsrfTests(GymManagementApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Goal_updates_require_a_matching_csrf_cookie_and_header()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var member = await CreateMemberAsync();
        var activated = await ActivateWithoutCsrfAsync(member);

        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync(
            "/api/v1/member-portal/consistency/goal",
            new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 3 })).StatusCode);

        var noCookieNoHeader = _factory.CreateClient();
        noCookieNoHeader.DefaultRequestHeaders.Add("Cookie", activated.DeviceCookie);
        Assert.Equal(HttpStatusCode.BadRequest, (await noCookieNoHeader.PutAsJsonAsync(
            "/api/v1/member-portal/consistency/goal",
            new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 3 })).StatusCode);

        var csrfClient = _factory.CreateClient(new() { HandleCookies = true });
        csrfClient.DefaultRequestHeaders.Add("Cookie", activated.DeviceCookie);
        var csrf = await MemberDeviceTestHelper.GetCsrfAsync(csrfClient);
        Assert.False(string.IsNullOrWhiteSpace(csrf.Token));
        Assert.Contains("GymManagement.Csrf", csrf.Cookie, StringComparison.OrdinalIgnoreCase);

        var cookieOnly = _factory.CreateClient();
        cookieOnly.DefaultRequestHeaders.Add("Cookie", $"{activated.DeviceCookie}; {csrf.Cookie}");
        var cookieOnlyResponse = await cookieOnly.PutAsJsonAsync(
            "/api/v1/member-portal/consistency/goal",
            new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 4 });
        Assert.Equal(HttpStatusCode.BadRequest, cookieOnlyResponse.StatusCode);
        Assert.Contains(
            "could not be verified",
            await cookieOnlyResponse.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);

        var headerOnly = _factory.CreateClient();
        headerOnly.DefaultRequestHeaders.Add("Cookie", activated.DeviceCookie);
        headerOnly.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.Token);
        Assert.Equal(HttpStatusCode.BadRequest, (await headerOnly.PutAsJsonAsync(
            "/api/v1/member-portal/consistency/goal",
            new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 4 })).StatusCode);

        var mismatched = _factory.CreateClient();
        mismatched.DefaultRequestHeaders.Add("Cookie", $"{activated.DeviceCookie}; {csrf.Cookie}");
        mismatched.DefaultRequestHeaders.Add("X-CSRF-TOKEN", "mismatched-token");
        Assert.Equal(HttpStatusCode.BadRequest, (await mismatched.PutAsJsonAsync(
            "/api/v1/member-portal/consistency/goal",
            new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 4 })).StatusCode);

        var beforeValid = _factory.CreateClient();
        beforeValid.DefaultRequestHeaders.Add("Cookie", activated.DeviceCookie);
        var unchangedGoal = await beforeValid.GetFromJsonAsync<WeeklyWorkoutGoalResponse>(
            "/api/v1/member-portal/consistency/goal",
            JsonOptions);
        Assert.Null(unchangedGoal?.PendingTargetWorkouts);

        var valid = _factory.CreateClient();
        valid.DefaultRequestHeaders.Add("Cookie", $"{activated.DeviceCookie}; {csrf.Cookie}");
        valid.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.Token);
        var accepted = await valid.PutAsJsonAsync(
            "/api/v1/member-portal/consistency/goal",
            new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 5 });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var goal = await accepted.Content.ReadFromJsonAsync<WeeklyWorkoutGoalResponse>(JsonOptions);
        Assert.Equal(5, goal?.PendingTargetWorkouts);

        var unchanged = _factory.CreateClient();
        unchanged.DefaultRequestHeaders.Add("Cookie", activated.DeviceCookie);
        var currentGoal = await unchanged.GetFromJsonAsync<WeeklyWorkoutGoalResponse>(
            "/api/v1/member-portal/consistency/goal",
            JsonOptions);
        Assert.Equal(5, currentGoal?.PendingTargetWorkouts);

        var authenticatedGet = _factory.CreateClient();
        authenticatedGet.DefaultRequestHeaders.Add("Cookie", activated.DeviceCookie);
        Assert.Equal(HttpStatusCode.OK, (await authenticatedGet.GetAsync("/api/v1/member-portal/consistency/goal")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/member-portal/consistency/goal")).StatusCode);
    }

    private async Task<MemberCreatedResponse> CreateMemberAsync()
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/members", new MemberUpsertRequest
        {
            FullName = $"CSRF Consistency {Guid.NewGuid():N}"[..24],
            MobileNumber = $"7{Random.Shared.Next(100000000, 999999999)}",
            JoiningDate = new DateOnly(2026, 4, 1),
            AccountStatus = MemberAccountStatus.Active
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MemberCreatedResponse>(JsonOptions))!;
    }

    private async Task<ActivatedDevice> ActivateWithoutCsrfAsync(MemberCreatedResponse created)
    {
        var client = _factory.CreateClient(new() { HandleCookies = true });
        var response = await client.PostAsJsonAsync("/api/v1/member-device/activate", new GymManagement.Application.Attendance.ActivateDeviceRequest
        {
            MobileNumber = created.Member.MobileNumber,
            Pin = created.InitialPin,
            DeviceName = "CSRF phone"
        });
        response.EnsureSuccessStatusCode();
        var cookie = string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(value => value.Split(';')[0]));
        return new ActivatedDevice(cookie);
    }

    private sealed record ActivatedDevice(string DeviceCookie);
}
