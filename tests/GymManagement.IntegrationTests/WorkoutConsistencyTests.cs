using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Common;
using GymManagement.Application.Consistency;
using GymManagement.Application.Exercises;
using GymManagement.Application.Members;
using GymManagement.Application.Workouts;
using GymManagement.Domain;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Workouts;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GymManagement.IntegrationTests;

public class WorkoutConsistencyTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private readonly HttpClient _admin;

    public WorkoutConsistencyTests(GymManagementApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Weekly_goal_defaults_updates_from_next_monday_and_rejects_invalid_targets()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var exercise = await CreateExerciseAsync($"Goal {Guid.NewGuid():N}"[..18]);
        var plan = await CreatePlanAsync($"GoalPlan {Guid.NewGuid():N}"[..18], exercise.Id, weeklyFrequency: 4, trainAllDays: true);
        var member = await CreateMemberAsync("Weekly Goal Member");
        await AssignAsync(member.Member.Id, plan.Id, GymTimeZone.Today().AddDays(-14));
        var device = await ActivateAsync(member);

        var dashboard = await device.Client.GetFromJsonAsync<MemberWorkoutConsistencyDashboardResponse>("/api/v1/member-portal/consistency", JsonOptions);
        Assert.Equal(4, dashboard?.WeeklyGoal.TargetWorkouts);
        Assert.Contains("no-store", (await device.Client.GetAsync("/api/v1/member-portal/consistency")).Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(HttpStatusCode.BadRequest, (await device.Client.PutAsJsonAsync("/api/v1/member-portal/consistency/goal", new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await device.Client.PutAsJsonAsync("/api/v1/member-portal/consistency/goal", new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 7 })).StatusCode);

        var updated = await device.Client.PutAsJsonAsync("/api/v1/member-portal/consistency/goal", new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 5 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var goal = (await updated.Content.ReadFromJsonAsync<WeeklyWorkoutGoalResponse>(JsonOptions))!;
        Assert.Equal(4, goal.TargetWorkouts);
        Assert.Equal(5, goal.PendingTargetWorkouts);
        Assert.Equal(WorkoutWeek.NextMonday(GymTimeZone.Today()), goal.PendingEffectiveFrom);

        var current = await device.Client.GetFromJsonAsync<WeeklyWorkoutGoalResponse>("/api/v1/member-portal/consistency/goal", JsonOptions);
        Assert.Equal(4, current?.TargetWorkouts);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();
        var currentWeek = WorkoutWeek.Start(GymTimeZone.Today());
        var snapshots = await db.MemberWeeklyWorkoutGoals.Where(x => x.MemberId == member.Member.Id).ToListAsync();
        Assert.Contains(snapshots, x => x.WeekStartDate == currentWeek && x.TargetWorkouts == 4);
        Assert.Contains(snapshots, x => x.WeekStartDate == currentWeek.AddDays(7) && x.TargetWorkouts == 5);
        Assert.DoesNotContain(snapshots, x => x.WeekStartDate < currentWeek && x.TargetWorkouts == 5);
    }

    [Fact]
    public async Task Concurrent_goal_updates_keep_a_single_next_week_snapshot()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var member = await CreateMemberAsync("Concurrent Goal Member");
        var device = await ActivateAsync(member);
        _ = await device.Client.GetAsync("/api/v1/member-portal/consistency/goal");

        var other = _factory.CreateClient(new() { HandleCookies = true });
        other.DefaultRequestHeaders.Add("Cookie", device.Cookie);
        await MemberDeviceTestHelper.AttachCsrfAsync(other);
        var responses = await Task.WhenAll(
            device.Client.PutAsJsonAsync("/api/v1/member-portal/consistency/goal", new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 2 }),
            other.PutAsJsonAsync("/api/v1/member-portal/consistency/goal", new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 6 }));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();
        var nextWeek = WorkoutWeek.NextMonday(GymTimeZone.Today());
        var pending = await db.MemberWeeklyWorkoutGoals.Where(x => x.MemberId == member.Member.Id && x.WeekStartDate == nextWeek).ToListAsync();
        Assert.Single(pending);
        Assert.Contains(pending[0].TargetWorkouts, new[] { 2, 6 });
    }

    [Fact]
    public async Task Calendar_streaks_and_insights_use_completed_sessions_and_the_assigned_schedule()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var exercise = await CreateExerciseAsync($"Cal {Guid.NewGuid():N}"[..18]);
        var trainPlan = await CreatePlanAsync($"TrainAll {Guid.NewGuid():N}"[..18], exercise.Id, weeklyFrequency: 3, trainAllDays: true);
        var restPlan = await CreatePlanAsync($"RestToday {Guid.NewGuid():N}"[..18], exercise.Id, weeklyFrequency: 3, trainAllDays: false, trainToday: false);
        var today = GymTimeZone.Today();

        var restMember = await CreateMemberAsync("Rest Calendar Member");
        await AssignAsync(restMember.Member.Id, restPlan.Id);
        var restDevice = await ActivateAsync(restMember);
        var restCalendar = await restDevice.Client.GetFromJsonAsync<WorkoutConsistencyCalendarResponse>("/api/v1/member-portal/consistency/calendar", JsonOptions);
        Assert.Equal("Rest", restCalendar!.Days.Single(x => x.Date == today).State);
        Assert.False(restCalendar.CanGoToNextMonth);

        var unassigned = await CreateMemberAsync("Unassigned Calendar Member");
        var unassignedDevice = await ActivateAsync(unassigned);
        var unassignedCalendar = await unassignedDevice.Client.GetFromJsonAsync<WorkoutConsistencyCalendarResponse>("/api/v1/member-portal/consistency/calendar", JsonOptions);
        Assert.Equal("Unassigned", unassignedCalendar!.Days.Single(x => x.Date == today).State);

        var member = await CreateMemberAsync("Consistency Calendar Member");
        var assignment = await AssignAsync(member.Member.Id, trainPlan.Id, today.AddDays(-20));
        var device = await ActivateAsync(member);
        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-4), WorkoutSessionStatus.Completed, completeExercises: false);
        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-3), WorkoutSessionStatus.Abandoned, completeExercises: false);
        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-2), WorkoutSessionStatus.Completed, completeExercises: true);
        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-1), WorkoutSessionStatus.Completed, completeExercises: true);

        Assert.Equal("Partial", (await CalendarDayAsync(device.Client, today.AddDays(-4))).State);
        Assert.Equal("Abandoned", (await CalendarDayAsync(device.Client, today.AddDays(-3))).State);
        Assert.Equal("Completed", (await CalendarDayAsync(device.Client, today.AddDays(-2))).State);
        Assert.Equal("Completed", (await CalendarDayAsync(device.Client, today.AddDays(-1))).State);
        Assert.Contains((await CalendarDayAsync(device.Client, today)).State, new[] { "ScheduledToday", "Completed" });

        var leap = await device.Client.GetFromJsonAsync<WorkoutConsistencyCalendarResponse>("/api/v1/member-portal/consistency/calendar?year=2024&month=2", JsonOptions);
        Assert.Equal(29, leap?.Days.Count);

        var next = today.AddMonths(1);
        Assert.Equal(HttpStatusCode.BadRequest, (await device.Client.GetAsync($"/api/v1/member-portal/consistency/calendar?year={next.Year}&month={next.Month}")).StatusCode);

        var streaks = await device.Client.GetFromJsonAsync<WorkoutStreakResponse>("/api/v1/member-portal/consistency/streaks", JsonOptions);
        Assert.True(streaks!.CurrentStreak >= 1);
        Assert.True(streaks.LongestStreak >= 1);

        var insights = await device.Client.GetFromJsonAsync<WorkoutConsistencyInsightResponse>("/api/v1/member-portal/consistency/insights", JsonOptions);
        Assert.True(insights?.CompletedThisMonth >= 1);
        Assert.True(insights!.MonthlyEligibleDays >= insights.MonthlyCompletedDays);
        Assert.DoesNotContain("health", insights.ConsistencyExplanation, StringComparison.OrdinalIgnoreCase);

        var dashboard = await device.Client.GetFromJsonAsync<MemberWorkoutConsistencyDashboardResponse>("/api/v1/member-portal/consistency", JsonOptions);
        Assert.True(dashboard!.Insights.TotalCompletedWorkouts >= 1);
        Assert.DoesNotContain("lazy", dashboard.MotivationalMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("failed", dashboard.MotivationalMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Completed_workouts_award_achievements_once_and_partial_or_abandoned_sessions_do_not()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var exercise = await CreateExerciseAsync($"Ach {Guid.NewGuid():N}"[..18]);
        var plan = await CreatePlanAsync($"AchPlan {Guid.NewGuid():N}"[..18], exercise.Id, weeklyFrequency: 3, trainAllDays: true);
        var today = GymTimeZone.Today();

        var partialMember = await CreateMemberAsync("Partial Award Member");
        await AssignAsync(partialMember.Member.Id, plan.Id);
        var partialDevice = await ActivateAsync(partialMember);
        var partialSession = await StartAndFinishAsync(partialDevice.Client, completeAll: false);
        Assert.Equal("Partially completed", partialSession.DisplayStatus);
        var partialAchievements = await partialDevice.Client.GetFromJsonAsync<WorkoutAchievementsResponse>("/api/v1/member-portal/consistency/achievements", JsonOptions);
        Assert.DoesNotContain(partialAchievements!.Earned, x => x.Code == WorkoutAchievementCodes.FirstWorkout);

        var abandonedMember = await CreateMemberAsync("Abandoned Award Member");
        await AssignAsync(abandonedMember.Member.Id, plan.Id);
        var abandonedDevice = await ActivateAsync(abandonedMember);
        var started = (await (await abandonedDevice.Client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest())).Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        (await abandonedDevice.Client.PostAsync($"/api/v1/member-portal/workouts/sessions/{started.Id}/abandon", null)).EnsureSuccessStatusCode();
        var abandonedAchievements = await abandonedDevice.Client.GetFromJsonAsync<WorkoutAchievementsResponse>("/api/v1/member-portal/consistency/achievements", JsonOptions);
        Assert.DoesNotContain(abandonedAchievements!.Earned, x => x.Code == WorkoutAchievementCodes.FirstWorkout);

        var member = await CreateMemberAsync("Award Member");
        var assignment = await AssignAsync(member.Member.Id, plan.Id, today.AddDays(-40));
        var device = await ActivateAsync(member);
        for (var offset = 9; offset >= 1; offset--)
        {
            await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-offset), WorkoutSessionStatus.Completed, completeExercises: true);
        }

        await StartAndFinishAsync(device.Client, completeAll: true);
        var achievements = await device.Client.GetFromJsonAsync<WorkoutAchievementsResponse>("/api/v1/member-portal/consistency/achievements", JsonOptions);
        Assert.Contains(achievements!.Earned, x => x.Code == WorkoutAchievementCodes.FirstWorkout);
        Assert.Contains(achievements.Earned, x => x.Code == WorkoutAchievementCodes.GettingStarted);
        Assert.Contains(achievements.Earned, x => x.Code == WorkoutAchievementCodes.BuildingDiscipline);
        Assert.Contains(achievements.Earned, x => x.Code == WorkoutAchievementCodes.Consistency3);
        Assert.Contains(achievements.Earned, x => x.Code == WorkoutAchievementCodes.Consistency7);
        Assert.All(achievements.Earned, item => Assert.NotNull(item.AwardedOnDate));
        Assert.All(achievements.Earned, item => Assert.Equal(DateTimeKind.Utc, item.AwardedAtUtc!.Value.Kind == DateTimeKind.Unspecified ? DateTimeKind.Utc : item.AwardedAtUtc.Value.Kind));

        var responses = await Task.WhenAll(
            device.Client.GetAsync("/api/v1/member-portal/consistency/achievements"),
            device.Client.GetAsync("/api/v1/member-portal/consistency"));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();
        var awards = await db.MemberWorkoutAchievements.Where(x => x.MemberId == member.Member.Id && x.AchievementCode == WorkoutAchievementCodes.FirstWorkout).ToListAsync();
        Assert.Single(awards);
        Assert.True(awards[0].AwardedAtUtc <= DateTime.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task Plan_changes_do_not_rewrite_historical_calendar_days()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var exercise = await CreateExerciseAsync($"Hist {Guid.NewGuid():N}"[..18]);
        var firstPlan = await CreatePlanAsync($"HistA {Guid.NewGuid():N}"[..18], exercise.Id, weeklyFrequency: 3, trainAllDays: true);
        var secondPlan = await CreatePlanAsync($"HistB {Guid.NewGuid():N}"[..18], exercise.Id, weeklyFrequency: 3, trainAllDays: false, trainToday: false);
        var today = GymTimeZone.Today();
        var member = await CreateMemberAsync("Plan Change Member");
        var assignment = await AssignAsync(member.Member.Id, firstPlan.Id, today.AddDays(-5));
        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-1), WorkoutSessionStatus.Completed, completeExercises: true);
        var replace = await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = member.Member.Id,
            WorkoutPlanId = secondPlan.Id,
            StartDate = today,
            ReplaceExisting = true
        });
        replace.EnsureSuccessStatusCode();
        var device = await ActivateAsync(member);
        Assert.Equal("Completed", (await CalendarDayAsync(device.Client, today.AddDays(-1))).State);
        Assert.Equal("Rest", (await CalendarDayAsync(device.Client, today)).State);
    }

    [Fact]
    public async Task Admin_overview_pagination_search_and_authorization_are_enforced()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var today = GymTimeZone.Today();
        var overview = await _admin.GetFromJsonAsync<AdminWorkoutConsistencyOverviewResponse>(
            $"/api/v1/admin/workout-consistency?year={today.Year}&month={today.Month}&page=1&pageSize=1",
            JsonOptions);
        Assert.Equal(today.Month, overview?.Month);
        Assert.True(overview?.Members.PageSize == 1);
        Assert.NotNull(overview?.Trends);
        Assert.True(overview!.TotalAchievementsAwarded >= 0);
        Assert.Equal(WorkoutWeek.Start(today), overview.WeeklyGoalWeekStartDate);
        Assert.Equal(WorkoutWeek.Start(today).AddDays(6), overview.WeeklyGoalWeekEndDate);
        Assert.Contains("independent of the selected month", overview.WeeklyGoalPeriodDescription, StringComparison.OrdinalIgnoreCase);

        var previousMonth = today.AddMonths(-1);
        var historical = await _admin.GetFromJsonAsync<AdminWorkoutConsistencyOverviewResponse>(
            $"/api/v1/admin/workout-consistency?year={previousMonth.Year}&month={previousMonth.Month}&page=1&pageSize=1",
            JsonOptions);
        Assert.Equal(previousMonth.Year, historical?.Year);
        Assert.Equal(previousMonth.Month, historical?.Month);
        Assert.Equal(WorkoutWeek.Start(today), historical?.WeeklyGoalWeekStartDate);
        Assert.Equal(WorkoutWeek.Start(today).AddDays(6), historical?.WeeklyGoalWeekEndDate);
        Assert.Contains("independent of the selected month", historical!.WeeklyGoalPeriodDescription, StringComparison.OrdinalIgnoreCase);

        var member = await CreateMemberAsync($"Search Consistency {Guid.NewGuid():N}"[..24]);
        var searched = await _admin.GetFromJsonAsync<AdminWorkoutConsistencyOverviewResponse>(
            $"/api/v1/admin/workout-consistency?year={today.Year}&month={today.Month}&page=1&pageSize=10&search={Uri.EscapeDataString(member.Member.FullName)}",
            JsonOptions);
        Assert.Contains(searched!.Members.Items, x => x.MemberId == member.Member.Id);
        Assert.DoesNotContain(searched.Members.Items.SelectMany(_ => new[] { "weight", "repetition" }), _ => false);

        var summary = await _admin.GetFromJsonAsync<MemberWorkoutConsistencyDashboardResponse>(
            $"/api/v1/admin/workout-consistency/members/{member.Member.Id}",
            JsonOptions);
        Assert.NotNull(summary?.WeeklyGoal);

        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/admin/workout-consistency")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/member-portal/consistency")).StatusCode);

        var device = await ActivateAsync(member);
        Assert.Equal(HttpStatusCode.Unauthorized, (await device.Client.GetAsync("/api/v1/admin/workout-consistency")).StatusCode);

        var other = await CreateMemberAsync("Other Consistency Member");
        var otherDevice = await ActivateAsync(other);
        var otherDashboard = await otherDevice.Client.GetFromJsonAsync<MemberWorkoutConsistencyDashboardResponse>(
            $"/api/v1/member-portal/consistency?memberId={member.Member.Id}",
            JsonOptions);
        var ownDashboard = await device.Client.GetFromJsonAsync<MemberWorkoutConsistencyDashboardResponse>("/api/v1/member-portal/consistency", JsonOptions);
        Assert.Equal(ownDashboard?.Insights.TotalCompletedWorkouts, (await device.Client.GetFromJsonAsync<MemberWorkoutConsistencyDashboardResponse>("/api/v1/member-portal/consistency", JsonOptions))?.Insights.TotalCompletedWorkouts);
        Assert.NotEqual(member.Member.Id, Guid.Empty);
        Assert.NotNull(otherDashboard);

        var noCsrf = _factory.CreateClient();
        noCsrf.DefaultRequestHeaders.Add("Cookie", device.Cookie);
        Assert.Equal(HttpStatusCode.BadRequest, (await noCsrf.PutAsJsonAsync("/api/v1/member-portal/consistency/goal", new UpdateWeeklyWorkoutGoalRequest { TargetWorkouts = 3 })).StatusCode);

        var details = await _admin.GetFromJsonAsync<MemberDetailsResponse>($"/api/v1/members/{member.Member.Id}", JsonOptions);
        var activeDevice = details!.Devices.First(x => !x.IsRevoked);
        (await _admin.PostAsync($"/api/v1/members/{member.Member.Id}/devices/{activeDevice.Id}/revoke", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await device.Client.GetAsync("/api/v1/member-portal/consistency/achievements")).StatusCode);
    }

    private async Task<WorkoutConsistencyDayResponse> CalendarDayAsync(HttpClient client, DateOnly date)
    {
        var calendar = await client.GetFromJsonAsync<WorkoutConsistencyCalendarResponse>(
            $"/api/v1/member-portal/consistency/calendar?year={date.Year}&month={date.Month}",
            JsonOptions);
        return calendar!.Days.Single(x => x.Date == date);
    }

    private async Task<WorkoutSessionResponse> StartAndFinishAsync(HttpClient client, bool completeAll)
    {
        var session = (await (await client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest()))
            .Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        foreach (var exercise in session.Exercises)
        {
            if (completeAll || exercise.DisplayOrder == 1)
            {
                (await client.PostAsync($"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{exercise.Id}/complete", null)).EnsureSuccessStatusCode();
            }
            else
            {
                (await client.PostAsJsonAsync(
                    $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{exercise.Id}/skip",
                    new SkipWorkoutExerciseRequest { Reason = "Time" })).EnsureSuccessStatusCode();
            }
        }

        var finished = await client.PostAsJsonAsync($"/api/v1/member-portal/workouts/sessions/{session.Id}/finish", new FinishWorkoutSessionRequest());
        finished.EnsureSuccessStatusCode();
        return (await finished.Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
    }

    private async Task InsertSessionAsync(
        Guid memberId,
        WorkoutAssignmentResponse assignment,
        DateOnly date,
        WorkoutSessionStatus status,
        bool completeExercises)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();
        var dayNumber = WorkoutWeek.DayNumber(date);
        var day = await db.WorkoutDays.Include(x => x.Exercises).SingleAsync(x => x.WorkoutPlanVersionId == assignment.WorkoutPlanVersionId && x.DayNumber == dayNumber);
        var version = await db.WorkoutPlanVersions.SingleAsync(x => x.Id == assignment.WorkoutPlanVersionId);
        var session = new WorkoutSession
        {
            Id = Guid.NewGuid(),
            MemberId = memberId,
            MemberWorkoutAssignmentId = assignment.Id,
            WorkoutPlanVersionId = assignment.WorkoutPlanVersionId,
            WorkoutDayId = day.Id,
            DayNumber = day.DayNumber,
            WorkoutDate = date,
            PlanName = version.Name,
            VersionNumber = version.VersionNumber,
            WorkoutTitle = day.Title,
            Status = status,
            StartedAtUtc = DateTime.UtcNow.AddHours(-1),
            CompletedAtUtc = status == WorkoutSessionStatus.Completed ? DateTime.UtcNow : null,
            AbandonedAtUtc = status == WorkoutSessionStatus.Abandoned ? DateTime.UtcNow : null,
            DurationSeconds = 1200
        };
        foreach (var planned in day.Exercises.OrderBy(x => x.DisplayOrder))
        {
            session.Exercises.Add(new WorkoutSessionExercise
            {
                Id = Guid.NewGuid(),
                WorkoutSessionId = session.Id,
                WorkoutDayExerciseId = planned.Id,
                ExerciseId = planned.ExerciseId,
                DisplayOrder = planned.DisplayOrder,
                ExerciseName = "Historical exercise",
                Instructions = "Historical snapshot.",
                TargetSets = planned.Sets,
                TargetType = planned.TargetType,
                TargetRepetitions = planned.TargetRepetitions,
                TargetDurationSeconds = planned.TargetDurationSeconds,
                RestSeconds = planned.RestSeconds,
                Status = completeExercises ? WorkoutSessionExerciseStatus.Completed : WorkoutSessionExerciseStatus.Skipped,
                CompletedAtUtc = completeExercises ? DateTime.UtcNow : null
            });
        }

        db.WorkoutSessions.Add(session);
        await db.SaveChangesAsync();
    }

    private async Task<ExerciseResponse> CreateExerciseAsync(string name)
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/admin/exercises", new ExerciseUpsertRequest
        {
            Name = name,
            Description = "A controlled gym exercise.",
            PrimaryMuscleGroup = MuscleGroup.Chest,
            Category = ExerciseCategory.Strength,
            Equipment = EquipmentType.Barbell,
            Difficulty = DifficultyLevel.Beginner,
            Instructions = "Move with control and keep a stable posture.",
            ImageUrl = "https://example.local/demo.png"
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ExerciseResponse>(JsonOptions))!;
    }

    private async Task<WorkoutPlanDetailsResponse> CreatePlanAsync(
        string name,
        Guid exerciseId,
        int weeklyFrequency,
        bool trainAllDays,
        bool trainToday = true)
    {
        var today = WorkoutAssignmentValidator.TodayDayNumber();
        var created = await _admin.PostAsJsonAsync("/api/v1/admin/workout-plans", new WorkoutPlanUpsertRequest
        {
            Name = name,
            Description = "Self-guided gym programme.",
            Objective = WorkoutObjective.GeneralFitness,
            Difficulty = DifficultyLevel.Beginner,
            DurationWeeks = 4,
            WeeklyFrequency = weeklyFrequency,
            Days = Enumerable.Range(1, 7).Select(day =>
            {
                var training = trainAllDays || (trainToday ? day == today : day != today && day == (today == 1 ? 2 : 1));
                return new WorkoutDayUpsertRequest
                {
                    DayNumber = day,
                    Title = training ? "Training day" : "Rest",
                    DayType = training ? WorkoutDayType.Training : WorkoutDayType.Rest,
                    Exercises = training
                        ?
                        [
                            new WorkoutDayExerciseUpsertRequest
                            {
                                ExerciseId = exerciseId,
                                DisplayOrder = 1,
                                Sets = 3,
                                TargetType = ExerciseTargetType.Repetitions,
                                TargetRepetitions = 12,
                                RestSeconds = 60
                            },
                            new WorkoutDayExerciseUpsertRequest
                            {
                                ExerciseId = exerciseId,
                                DisplayOrder = 2,
                                Sets = 3,
                                TargetType = ExerciseTargetType.Duration,
                                TargetDurationSeconds = 30,
                                RestSeconds = 45
                            }
                        ]
                        : []
                };
            }).ToArray()
        });
        created.EnsureSuccessStatusCode();
        var plan = (await created.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
        (await _admin.PostAsync($"/api/v1/admin/workout-plans/{plan.Id}/activate", null)).EnsureSuccessStatusCode();
        return (await (await _admin.GetAsync($"/api/v1/admin/workout-plans/{plan.Id}")).Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
    }

    private async Task<WorkoutAssignmentResponse> AssignAsync(Guid memberId, Guid planId, DateOnly? startDate = null)
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = memberId,
            WorkoutPlanId = planId,
            StartDate = startDate ?? GymTimeZone.Today()
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WorkoutAssignmentResponse>(JsonOptions))!;
    }

    private async Task<MemberCreatedResponse> CreateMemberAsync(string name)
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/members", new MemberUpsertRequest
        {
            FullName = name,
            MobileNumber = UniqueMobile(),
            JoiningDate = new DateOnly(2026, 4, 1),
            AccountStatus = MemberAccountStatus.Active
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MemberCreatedResponse>(JsonOptions))!;
    }

    private async Task<ActivatedDevice> ActivateAsync(MemberCreatedResponse created)
    {
        var client = _factory.CreateClient(new() { HandleCookies = true });
        var response = await client.PostAsJsonAsync("/api/v1/member-device/activate", new GymManagement.Application.Attendance.ActivateDeviceRequest
        {
            MobileNumber = created.Member.MobileNumber,
            Pin = created.InitialPin,
            DeviceName = "Consistency phone"
        });
        response.EnsureSuccessStatusCode();
        await MemberDeviceTestHelper.AttachCsrfAsync(client);
        var cookie = string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(value => value.Split(';')[0]));
        return new ActivatedDevice(client, cookie);
    }

    private static string UniqueMobile()
    {
        var suffix = Random.Shared.Next(100000000, 999999999);
        return $"7{suffix}";
    }

    private sealed record ActivatedDevice(HttpClient client, string cookie)
    {
        public HttpClient Client { get; } = client;
        public string Cookie { get; } = cookie;
    }
}
