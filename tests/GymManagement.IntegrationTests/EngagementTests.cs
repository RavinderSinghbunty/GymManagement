using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Attendance;
using GymManagement.Application.Engagement;
using GymManagement.Application.Members;
using GymManagement.Application.MembershipPlans;
using GymManagement.Application.Subscriptions;
using GymManagement.Domain;
using GymManagement.Domain.Engagement;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GymManagement.IntegrationTests;

public class EngagementTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private readonly HttpClient _admin;

    public EngagementTests(GymManagementApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Calendar_groups_gym_local_dates_and_rejects_future_months()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync(GymTimeZone.Today().AddDays(-40));
        var device = (await ActivateAsync(setup)).Client;
        var today = GymTimeZone.Today();
        var eveningUtc = GymTimeZone.LocalDateEndExclusiveUtc(today.AddDays(-1)).AddMinutes(-30);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest
        {
            MemberId = setup.MemberId,
            CheckInAtUtc = eveningUtc
        })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest
        {
            MemberId = setup.MemberId
        })).StatusCode);

        var calendar = await device.GetFromJsonAsync<MemberCalendarResponse>("/api/v1/member-portal/attendance/calendar", JsonOptions);
        Assert.Equal(today.Year, calendar?.Year);
        Assert.Equal(today.Month, calendar?.Month);
        Assert.Contains(calendar!.Days, x => x.Date == today && x.Attended);
        Assert.True(calendar.AttendanceCount >= 1);
        Assert.False(calendar.CanGoToNextMonth);

        var yesterday = today.AddDays(-1);
        var yesterdayCalendar = yesterday.Month == today.Month
            ? calendar
            : await device.GetFromJsonAsync<MemberCalendarResponse>(
                $"/api/v1/member-portal/attendance/calendar?year={yesterday.Year}&month={yesterday.Month}",
                JsonOptions);
        var yesterdayDay = yesterdayCalendar!.Days.Single(x => x.Date == yesterday);
        Assert.True(yesterdayDay.Attended);
        Assert.Equal(yesterday, GymTimeZone.ToLocalDate(yesterdayDay.CheckInAtUtc!.Value));

        var leap = await device.GetFromJsonAsync<MemberCalendarResponse>("/api/v1/member-portal/attendance/calendar?year=2024&month=2", JsonOptions);
        Assert.Equal(29, leap?.Days.Count);
        Assert.Equal(0, leap?.AttendanceCount);

        var next = today.AddMonths(1);
        Assert.Equal(HttpStatusCode.BadRequest, (await device.GetAsync($"/api/v1/member-portal/attendance/calendar?year={next.Year}&month={next.Month}")).StatusCode);

        var duplicate = await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = setup.MemberId });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var afterDuplicate = await device.GetFromJsonAsync<MemberCalendarResponse>("/api/v1/member-portal/attendance/calendar", JsonOptions);
        Assert.Equal(calendar.AttendanceCount, afterDuplicate?.AttendanceCount);
    }

    [Fact]
    public async Task Empty_month_and_member_ownership_are_enforced()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var first = await CreateEligibleMemberAsync();
        var second = await CreateEligibleMemberAsync();
        var firstDevice = (await ActivateAsync(first)).Client;
        var secondDevice = (await ActivateAsync(second)).Client;

        var empty = await firstDevice.GetFromJsonAsync<MemberCalendarResponse>("/api/v1/member-portal/attendance/calendar", JsonOptions);
        Assert.Equal(0, empty?.AttendanceCount);

        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = second.MemberId })).StatusCode);
        var manipulated = await firstDevice.GetFromJsonAsync<MemberEngagementSummaryResponse>(
            $"/api/v1/member-portal/engagement?memberId={second.MemberId}",
            JsonOptions);
        Assert.Equal(0, manipulated?.CurrentMonthAttendanceCount);
        var secondSummary = await secondDevice.GetFromJsonAsync<MemberEngagementSummaryResponse>("/api/v1/member-portal/engagement", JsonOptions);
        Assert.Equal(1, secondSummary?.CurrentMonthAttendanceCount);

        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/member-portal/engagement")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstDevice.GetAsync("/api/v1/admin/engagement")).StatusCode);

        var details = await _admin.GetFromJsonAsync<MemberDetailsResponse>($"/api/v1/members/{first.MemberId}", JsonOptions);
        var activeDevice = details!.Devices.First(x => !x.IsRevoked);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PostAsync($"/api/v1/members/{first.MemberId}/devices/{activeDevice.Id}/revoke", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstDevice.GetAsync("/api/v1/member-portal/engagement")).StatusCode);
    }

    [Fact]
    public async Task Streaks_goals_and_achievements_are_awarded_from_attendance()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var today = GymTimeZone.Today();
        var setup = await CreateEligibleMemberAsync(today.AddDays(-20));
        var device = (await ActivateAsync(setup)).Client;

        for (var offset = 2; offset >= 1; offset--)
        {
            var checkIn = GymTimeZone.LocalDateEndExclusiveUtc(today.AddDays(-offset)).AddMinutes(-10);
            Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest
            {
                MemberId = setup.MemberId,
                CheckInAtUtc = checkIn
            })).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = setup.MemberId })).StatusCode);
        var summary = await device.GetFromJsonAsync<MemberEngagementSummaryResponse>("/api/v1/member-portal/engagement", JsonOptions);
        Assert.Equal(3, summary?.CurrentStreak);
        Assert.True(summary?.LongestStreak >= 3);
        Assert.Equal(12, summary?.MonthlyGoal.TargetDays);
        Assert.False(summary?.MonthlyGoal.IsComplete);
        Assert.True(summary?.MonthlyGoal.RemainingDays > 0);

        var achievements = await device.GetFromJsonAsync<MemberAchievementsResponse>("/api/v1/member-portal/engagement/achievements", JsonOptions);
        Assert.Contains(achievements!.Earned, x => x.Code == AchievementCodes.FirstVisit);
        Assert.Contains(achievements.Earned, x => x.Code == AchievementCodes.Streak3);
        Assert.Contains(achievements.Upcoming, x => x.Code == AchievementCodes.Streak7);
        Assert.All(achievements.Earned, x => Assert.True(x.AwardedOnDate.HasValue));
    }

    [Fact]
    public async Task Every_defined_milestone_can_be_awarded_from_valid_attendance_dates()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync(GymTimeZone.Today().AddDays(-120));
        var device = (await ActivateAsync(setup)).Client;
        var today = GymTimeZone.Today();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();
            for (var offset = 99; offset >= 0; offset--)
            {
                var date = today.AddDays(-offset);
                db.AttendanceRecords.Add(new AttendanceRecord
                {
                    Id = Guid.NewGuid(),
                    MemberId = setup.MemberId,
                    CheckInAtUtc = GymTimeZone.LocalDateStartUtc(date).AddHours(6),
                    AttendanceDate = date,
                    Method = AttendanceMethod.Manual,
                    RecordedAtUtc = DateTime.UtcNow,
                    OriginalCheckInAtUtc = GymTimeZone.LocalDateStartUtc(date).AddHours(6),
                    OriginalAttendanceDate = date,
                    OriginalMethod = AttendanceMethod.Manual
                });
            }

            await db.SaveChangesAsync();
        }

        var achievements = await device.GetFromJsonAsync<MemberAchievementsResponse>("/api/v1/member-portal/engagement/achievements", JsonOptions);
        foreach (var code in AchievementCatalog.All.Select(x => x.Code))
        {
            Assert.Contains(achievements!.Earned, x => x.Code == code);
        }
    }

    [Fact]
    public async Task Achievements_are_awarded_once_and_can_be_retried()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var device = (await ActivateAsync(setup)).Client;
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = setup.MemberId })).StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();
            var awards = await db.MemberAchievements.Where(x => x.MemberId == setup.MemberId).ToListAsync();
            Assert.Contains(awards, x => x.AchievementCode == AchievementCodes.FirstVisit);
            db.MemberAchievements.RemoveRange(awards);
            await db.SaveChangesAsync();
        }

        var responses = await Task.WhenAll(
            device.GetAsync("/api/v1/member-portal/engagement/achievements"),
            device.GetAsync("/api/v1/member-portal/engagement/achievements"));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();
            var awards = await db.MemberAchievements.Where(x => x.MemberId == setup.MemberId && x.AchievementCode == AchievementCodes.FirstVisit).ToListAsync();
            Assert.Single(awards);
        }
    }

    [Fact]
    public async Task Monthly_goal_snapshot_does_not_change_the_current_month()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var setup = await CreateEligibleMemberAsync();
        var device = (await ActivateAsync(setup)).Client;
        var original = await device.GetFromJsonAsync<MemberGoalProgressResponse>("/api/v1/member-portal/engagement/goal", JsonOptions);
        Assert.Equal(12, original?.TargetDays);

        var settings = await _admin.GetFromJsonAsync<AttendanceSettingsResponse>("/api/v1/admin/attendance/settings", JsonOptions);
        var previous = settings!.MonthlyAttendanceGoalDays;
        settings.MonthlyAttendanceGoalDays = 20;
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync("/api/v1/admin/attendance/settings", settings)).StatusCode);
            var current = await device.GetFromJsonAsync<MemberGoalProgressResponse>("/api/v1/member-portal/engagement/goal", JsonOptions);
            Assert.Equal(original?.TargetDays, current?.TargetDays);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();
            var stored = await db.GymSettings.SingleAsync(x => x.Id == 1);
            Assert.Equal(20, stored.MonthlyAttendanceGoalDays);
            var today = GymTimeZone.Today();
            var snapshot = await db.MonthlyAttendanceGoals.SingleAsync(x => x.Year == today.Year && x.Month == today.Month);
            Assert.Equal(original?.TargetDays, snapshot.TargetDays);
        }
        finally
        {
            settings.MonthlyAttendanceGoalDays = previous;
            await _admin.PutAsJsonAsync("/api/v1/admin/attendance/settings", settings);
        }
    }

    [Fact]
    public async Task Admin_engagement_overview_requires_admin_and_supports_month_selection()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var today = GymTimeZone.Today();
        var overview = await _admin.GetFromJsonAsync<AdminEngagementOverviewResponse>(
            $"/api/v1/admin/engagement?year={today.Year}&month={today.Month}&page=1&pageSize=10",
            JsonOptions);
        Assert.Equal(today.Month, overview?.Month);
        Assert.True(overview?.TargetDays >= 1);
        Assert.NotNull(overview?.TopAttendanceMembers);
        Assert.NotNull(overview?.HighestStreakMembers);

        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/admin/engagement")).StatusCode);
        var me = await _admin.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    private async Task<ActivatedDevice> ActivateAsync(MemberSetup setup)
    {
        var client = _factory.CreateClient(new() { HandleCookies = true });
        var response = await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = setup.MobileNumber,
            Pin = setup.Pin,
            DeviceName = "Engagement phone"
        });
        response.EnsureSuccessStatusCode();
        await MemberDeviceTestHelper.AttachCsrfAsync(client);
        return new ActivatedDevice(client);
    }

    private async Task<MemberSetup> CreateEligibleMemberAsync(DateOnly? startDate = null)
    {
        var memberResponse = await _admin.PostAsJsonAsync("/api/v1/members", new MemberUpsertRequest
        {
            FullName = "Engagement Member",
            MobileNumber = UniqueMobile(),
            JoiningDate = new DateOnly(2026, 4, 1),
            AccountStatus = MemberAccountStatus.Active
        });
        memberResponse.EnsureSuccessStatusCode();
        var created = (await memberResponse.Content.ReadFromJsonAsync<MemberCreatedResponse>(JsonOptions))!;
        var planResponse = await _admin.PostAsJsonAsync("/api/v1/membership-plans", new MembershipPlanUpsertRequest
        {
            Name = $"Eng {Guid.NewGuid():N}"[..18],
            DurationValue = 60,
            DurationUnit = DurationUnit.Days,
            Price = 900m,
            Status = MembershipPlanStatus.Active
        });
        planResponse.EnsureSuccessStatusCode();
        var plan = (await planResponse.Content.ReadFromJsonAsync<MembershipPlanResponse>(JsonOptions))!;
        var assign = await _admin.PostAsJsonAsync($"/api/v1/members/{created.Member.Id}/subscriptions", new AssignSubscriptionRequest
        {
            MembershipPlanId = plan.Id,
            StartDate = startDate ?? GymTimeZone.Today().AddDays(-5)
        });
        assign.EnsureSuccessStatusCode();
        return new MemberSetup(created.Member.Id, created.InitialPin, created.Member.MobileNumber);
    }

    private static string UniqueMobile()
    {
        var suffix = Random.Shared.Next(100000000, 999999999);
        return $"7{suffix}";
    }

    private sealed record MemberSetup(Guid MemberId, string Pin, string MobileNumber);

    private sealed record ActivatedDevice(HttpClient Client);
}
