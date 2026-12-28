using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Common;
using GymManagement.Application.Exercises;
using GymManagement.Application.Members;
using GymManagement.Application.Performance;
using GymManagement.Application.Workouts;
using GymManagement.Domain;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Workouts;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GymManagement.IntegrationTests;

public class WorkoutPerformanceTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private readonly HttpClient _admin;

    public WorkoutPerformanceTests(GymManagementApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Performance_endpoints_enforce_member_ownership_and_no_store()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var exercise = await CreateExerciseAsync($"Own {Guid.NewGuid():N}"[..16]);
        var plan = await CreatePlanAsync($"OwnPlan {Guid.NewGuid():N}"[..16], exercise.Id);
        var first = await CreateMemberAsync("Performance Owner");
        var second = await CreateMemberAsync("Performance Other");
        await AssignAsync(first.Member.Id, plan.Id);
        await AssignAsync(second.Member.Id, plan.Id);
        var owner = await ActivateAsync(first);
        var other = await ActivateAsync(second);
        await CompleteTodayAsync(owner.Client, weight: 40m, reps: 8);

        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/member-portal/performance/exercises")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/v1/member-portal/performance/exercises/{exercise.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/member-portal/performance/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _admin.GetAsync("/api/v1/member-portal/performance/exercises")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _admin.GetAsync($"/api/v1/member-portal/performance/exercises/{exercise.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _admin.GetAsync("/api/v1/member-portal/performance/summary")).StatusCode);

        var ownList = await owner.Client.GetAsync($"/api/v1/member-portal/performance/exercises?memberId={second.Member.Id}");
        Assert.Equal(HttpStatusCode.OK, ownList.StatusCode);
        Assert.Contains("no-store", ownList.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        var listed = await ownList.Content.ReadFromJsonAsync<PagedResult<WorkoutPerformanceExerciseListItemResponse>>(JsonOptions);
        Assert.Contains(listed!.Items, x => x.ExerciseId == exercise.Id);

        var otherList = await other.Client.GetFromJsonAsync<PagedResult<WorkoutPerformanceExerciseListItemResponse>>(
            "/api/v1/member-portal/performance/exercises",
            JsonOptions);
        Assert.DoesNotContain(otherList!.Items, x => x.ExerciseId == exercise.Id);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await other.Client.GetAsync($"/api/v1/member-portal/performance/exercises/{exercise.Id}")).StatusCode);

        var detail = await owner.Client.GetAsync($"/api/v1/member-portal/performance/exercises/{exercise.Id}?memberId={second.Member.Id}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Contains("no-store", detail.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        var summary = await owner.Client.GetAsync("/api/v1/member-portal/performance/summary");
        Assert.Equal(HttpStatusCode.OK, summary.StatusCode);
        Assert.Contains("no-store", summary.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Only_fully_completed_qualifying_sets_contribute_to_performance()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var exercise = await CreateExerciseAsync($"Qual {Guid.NewGuid():N}"[..16]);
        var plan = await CreatePlanAsync($"QualPlan {Guid.NewGuid():N}"[..16], exercise.Id);
        var member = await CreateMemberAsync("Performance Qualifier");
        var assignment = await AssignAsync(member.Member.Id, plan.Id, GymTimeZone.Today().AddDays(-20));
        var device = await ActivateAsync(member);
        var today = GymTimeZone.Today();

        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-7), WorkoutSessionStatus.Completed, ExerciseMode.Completed, weight: 0m, reps: 6, setCompleted: true);
        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-6), WorkoutSessionStatus.Completed, ExerciseMode.Completed, weight: 55m, reps: 5, setCompleted: true);
        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-5), WorkoutSessionStatus.Completed, ExerciseMode.Partial, weight: 90m, reps: 12, setCompleted: true);
        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-4), WorkoutSessionStatus.Abandoned, ExerciseMode.Completed, weight: 80m, reps: 10, setCompleted: true);
        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-3), WorkoutSessionStatus.InProgress, ExerciseMode.Completed, weight: 70m, reps: 10, setCompleted: true);
        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-2), WorkoutSessionStatus.Completed, ExerciseMode.Skipped, weight: 60m, reps: 10, setCompleted: true);
        await InsertSessionAsync(member.Member.Id, assignment, today.AddDays(-1), WorkoutSessionStatus.Completed, ExerciseMode.Completed, weight: 35m, reps: 9, setCompleted: false);
        await InsertSessionAsync(member.Member.Id, assignment, today, WorkoutSessionStatus.Completed, ExerciseMode.Completed, weight: null, reps: 11, setCompleted: true);

        var detail = await device.Client.GetFromJsonAsync<WorkoutPerformanceDetailResponse>(
            $"/api/v1/member-portal/performance/exercises/{exercise.Id}?range=all",
            JsonOptions);
        Assert.NotNull(detail);
        var weight = detail!.Series
            .Single(x => x.TargetType == ExerciseTargetType.Repetitions)
            .Records.Single(x => x.MeasurementType == Domain.Workouts.WorkoutPerformanceMetric.Weight);
        Assert.Equal(55m, weight.Value);
        Assert.Equal(today.AddDays(-6), weight.WorkoutDate);
        Assert.DoesNotContain(detail.History.Items, x => x.WorkoutDate == today.AddDays(-5));
        Assert.DoesNotContain(detail.History.Items, x => x.WorkoutDate == today.AddDays(-4));
        Assert.DoesNotContain(detail.History.Items, x => x.WorkoutDate == today.AddDays(-3));
        Assert.DoesNotContain(detail.History.Items, x => x.WorkoutDate == today.AddDays(-2));
        Assert.DoesNotContain(detail.History.Items, x => x.WorkoutDate == today.AddDays(-1));
        Assert.Contains(detail.History.Items, x => x.WorkoutDate == today && x.Sets.All(set => set.WeightKg == null));
        Assert.Contains(detail.History.Items, x => x.WorkoutDate == today.AddDays(-7) && x.Sets.Any(set => set.WeightKg == 0m));
        Assert.Contains(detail.Series.SelectMany(x => x.ChartPoints), x => x.Metric == Domain.Workouts.WorkoutPerformanceMetric.Weight && x.WorkoutDate == today.AddDays(-7) && x.Value == 0m);
        Assert.DoesNotContain(detail.Series.SelectMany(x => x.ChartPoints), x => x.Metric == Domain.Workouts.WorkoutPerformanceMetric.Weight && x.WorkoutDate == today);

        var todayOnly = await device.Client.GetFromJsonAsync<WorkoutPerformanceDetailResponse>(
            $"/api/v1/member-portal/performance/exercises/{exercise.Id}?from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}",
            JsonOptions);
        var filteredWeight = todayOnly!.Series
            .Single(x => x.TargetType == ExerciseTargetType.Repetitions)
            .Records.Single(x => x.MeasurementType == Domain.Workouts.WorkoutPerformanceMetric.Weight);
        Assert.Equal(55m, filteredWeight.Value);
        Assert.Equal(today.AddDays(-6), filteredWeight.WorkoutDate);
        Assert.All(todayOnly.History.Items, item => Assert.Equal(today, item.WorkoutDate));
        Assert.All(todayOnly.Series.SelectMany(x => x.ChartPoints), point => Assert.Equal(today, point.WorkoutDate));
    }

    [Fact]
    public async Task Snapshot_names_plan_versions_pagination_and_date_filters_are_preserved()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var exercise = await CreateExerciseAsync($"Snap {Guid.NewGuid():N}"[..16]);
        var plan = await CreatePlanAsync($"SnapPlan {Guid.NewGuid():N}"[..16], exercise.Id, targetReps: 12);
        var member = await CreateMemberAsync("Performance Snapshot");
        var assignment = await AssignAsync(member.Member.Id, plan.Id, GymTimeZone.Today().AddDays(-40));
        var device = await ActivateAsync(member);
        var today = GymTimeZone.Today();

        await InsertSessionAsync(
            member.Member.Id,
            assignment,
            today.AddDays(-10),
            WorkoutSessionStatus.Completed,
            ExerciseMode.Completed,
            weight: 30m,
            reps: 10,
            setCompleted: true,
            exerciseName: exercise.Name,
            targetReps: 12,
            versionNumber: 1);

        var renamed = await _admin.PutAsJsonAsync($"/api/v1/admin/exercises/{exercise.Id}", ValidExercise($"Renamed {Guid.NewGuid():N}"[..16]));
        renamed.EnsureSuccessStatusCode();

        (await _admin.PostAsync($"/api/v1/admin/workout-plans/{plan.Id}/versions", null)).EnsureSuccessStatusCode();
        var revised = PlanRequest(plan.Name, exercise.Id, targetReps: 8);
        (await _admin.PutAsJsonAsync($"/api/v1/admin/workout-plans/{plan.Id}", revised)).EnsureSuccessStatusCode();
        (await _admin.PostAsync($"/api/v1/admin/workout-plans/{plan.Id}/activate", null)).EnsureSuccessStatusCode();
        await AssignAsync(member.Member.Id, plan.Id, today, replaceExisting: true);
        await CompleteTodayAsync(device.Client, weight: 32.5m, reps: 8);

        var detail = await device.Client.GetFromJsonAsync<WorkoutPerformanceDetailResponse>(
            $"/api/v1/member-portal/performance/exercises/{exercise.Id}?range=all&page=1&pageSize=1",
            JsonOptions);
        Assert.Equal(4, detail!.History.TotalCount);
        Assert.Single(detail.History.Items);
        Assert.Equal(today, detail.History.Items[0].WorkoutDate);
        Assert.Equal(2, detail.History.Items[0].VersionNumber);

        var allHistory = await device.Client.GetFromJsonAsync<WorkoutPerformanceDetailResponse>(
            $"/api/v1/member-portal/performance/exercises/{exercise.Id}?range=all&page=1&pageSize=10",
            JsonOptions);
        var older = allHistory!.History.Items.Single(x => x.WorkoutDate == today.AddDays(-10) && x.TargetType == ExerciseTargetType.Repetitions);
        Assert.Equal(exercise.Name, older.ExerciseName);
        Assert.Equal(12, older.TargetRepetitions);
        Assert.Equal(1, older.VersionNumber);
        var latestReps = allHistory.History.Items.Single(x => x.WorkoutDate == today && x.TargetType == ExerciseTargetType.Repetitions);
        Assert.Equal(8, latestReps.TargetRepetitions);
        Assert.Equal(2, latestReps.VersionNumber);

        var recent = await device.Client.GetFromJsonAsync<WorkoutPerformanceDetailResponse>(
            $"/api/v1/member-portal/performance/exercises/{exercise.Id}?from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}",
            JsonOptions);
        Assert.Equal(2, recent!.History.Items.Count);
        Assert.All(recent.History.Items, item => Assert.Equal(today, item.WorkoutDate));
        Assert.All(recent.Series.SelectMany(x => x.ChartPoints), point => Assert.Equal(today, point.WorkoutDate));

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await device.Client.GetAsync($"/api/v1/member-portal/performance/exercises/{exercise.Id}?range=14d")).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await device.Client.GetAsync("/api/v1/member-portal/performance/exercises?pageSize=100")).StatusCode);

        var listed = await device.Client.GetFromJsonAsync<PagedResult<WorkoutPerformanceExerciseListItemResponse>>(
            "/api/v1/member-portal/performance/exercises",
            JsonOptions);
        var picker = listed!.Items.Single(x => x.ExerciseId == exercise.Id);
        Assert.Equal(ExerciseTargetType.Repetitions, picker.LastHighlight?.TargetType);
        Assert.Equal(allHistory.DisplayName, picker.DisplayName);

        var summary = await device.Client.GetFromJsonAsync<WorkoutPerformanceSummaryResponse>(
            "/api/v1/member-portal/performance/summary",
            JsonOptions);
        Assert.Contains(summary!.RecentlyPerformedExercises, x => x.ExerciseId == exercise.Id);
        Assert.Equal(ExerciseTargetType.Repetitions, summary.RecentlyPerformedExercises.Single(x => x.ExerciseId == exercise.Id).LastHighlight?.TargetType);
        Assert.NotEmpty(summary.PersonalRecords);
    }

    private async Task CompleteTodayAsync(HttpClient client, decimal? weight, int reps)
    {
        var session = (await (await client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest()))
            .Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        foreach (var exercise in session.Exercises)
        {
            for (var setNumber = 1; setNumber <= exercise.TargetSets; setNumber++)
            {
                var payload = exercise.TargetType == ExerciseTargetType.Duration
                    ? new RecordWorkoutSetRequest { ActualDurationSeconds = 30, WeightKg = weight, IsCompleted = true }
                    : new RecordWorkoutSetRequest { ActualRepetitions = reps, WeightKg = weight, IsCompleted = true };
                (await client.PutAsJsonAsync(
                    $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{exercise.Id}/sets/{setNumber}",
                    payload)).EnsureSuccessStatusCode();
            }

            (await client.PostAsync($"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{exercise.Id}/complete", null))
                .EnsureSuccessStatusCode();
        }

        (await client.PostAsJsonAsync($"/api/v1/member-portal/workouts/sessions/{session.Id}/finish", new FinishWorkoutSessionRequest()))
            .EnsureSuccessStatusCode();
    }

    private async Task InsertSessionAsync(
        Guid memberId,
        WorkoutAssignmentResponse assignment,
        DateOnly date,
        WorkoutSessionStatus status,
        ExerciseMode mode,
        decimal? weight,
        int reps,
        bool setCompleted,
        string? exerciseName = null,
        int? targetReps = null,
        int? versionNumber = null)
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
            VersionNumber = versionNumber ?? version.VersionNumber,
            WorkoutTitle = day.Title,
            Status = status,
            StartedAtUtc = DateTime.UtcNow.AddHours(-1),
            CompletedAtUtc = status == WorkoutSessionStatus.Completed ? DateTime.UtcNow : null,
            AbandonedAtUtc = status == WorkoutSessionStatus.Abandoned ? DateTime.UtcNow : null,
            DurationSeconds = status == WorkoutSessionStatus.InProgress ? null : 1200
        };

        foreach (var planned in day.Exercises.OrderBy(x => x.DisplayOrder))
        {
            var exerciseStatus = mode switch
            {
                ExerciseMode.Skipped => WorkoutSessionExerciseStatus.Skipped,
                ExerciseMode.Partial when planned.DisplayOrder > 1 => WorkoutSessionExerciseStatus.Pending,
                _ => WorkoutSessionExerciseStatus.Completed
            };
            var sessionExercise = new WorkoutSessionExercise
            {
                Id = Guid.NewGuid(),
                WorkoutSessionId = session.Id,
                WorkoutDayExerciseId = planned.Id,
                ExerciseId = planned.ExerciseId,
                DisplayOrder = planned.DisplayOrder,
                ExerciseName = exerciseName ?? "Historical exercise",
                Instructions = "Historical snapshot.",
                TargetSets = planned.Sets,
                TargetType = planned.TargetType,
                TargetRepetitions = targetReps ?? planned.TargetRepetitions,
                TargetDurationSeconds = planned.TargetDurationSeconds,
                RestSeconds = planned.RestSeconds,
                Status = exerciseStatus,
                CompletedAtUtc = exerciseStatus == WorkoutSessionExerciseStatus.Pending ? null : DateTime.UtcNow
            };
            if (exerciseStatus == WorkoutSessionExerciseStatus.Completed)
            {
                sessionExercise.Sets.Add(new WorkoutSetLog
                {
                    Id = Guid.NewGuid(),
                    WorkoutSessionExerciseId = sessionExercise.Id,
                    SetNumber = 1,
                    TargetType = planned.TargetType,
                    ActualRepetitions = planned.TargetType == ExerciseTargetType.Repetitions ? reps : null,
                    ActualDurationSeconds = planned.TargetType == ExerciseTargetType.Duration ? 30 : null,
                    WeightKg = weight,
                    IsCompleted = setCompleted,
                    RecordedAtUtc = DateTime.UtcNow,
                    UpdatedAtUtc = DateTime.UtcNow
                });
            }

            session.Exercises.Add(sessionExercise);
        }

        db.WorkoutSessions.Add(session);
        await db.SaveChangesAsync();
    }

    private async Task<ExerciseResponse> CreateExerciseAsync(string name)
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/admin/exercises", ValidExercise(name));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ExerciseResponse>(JsonOptions))!;
    }

    private async Task<WorkoutPlanDetailsResponse> CreatePlanAsync(string name, Guid exerciseId, int targetReps = 12)
    {
        var created = await _admin.PostAsJsonAsync("/api/v1/admin/workout-plans", PlanRequest(name, exerciseId, targetReps));
        created.EnsureSuccessStatusCode();
        var plan = (await created.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
        (await _admin.PostAsync($"/api/v1/admin/workout-plans/{plan.Id}/activate", null)).EnsureSuccessStatusCode();
        return (await (await _admin.GetAsync($"/api/v1/admin/workout-plans/{plan.Id}")).Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
    }

    private static WorkoutPlanUpsertRequest PlanRequest(string name, Guid exerciseId, int targetReps) => new()
    {
        Name = name,
        Description = "Self-guided gym programme.",
        Objective = WorkoutObjective.GeneralFitness,
        Difficulty = DifficultyLevel.Beginner,
        DurationWeeks = 4,
        WeeklyFrequency = 3,
        Days = Enumerable.Range(1, 7).Select(day => new WorkoutDayUpsertRequest
        {
            DayNumber = day,
            Title = "Training day",
            DayType = WorkoutDayType.Training,
            Exercises =
            [
                new WorkoutDayExerciseUpsertRequest
                {
                    ExerciseId = exerciseId,
                    DisplayOrder = 1,
                    Sets = 2,
                    TargetType = ExerciseTargetType.Repetitions,
                    TargetRepetitions = targetReps,
                    RestSeconds = 60
                },
                new WorkoutDayExerciseUpsertRequest
                {
                    ExerciseId = exerciseId,
                    DisplayOrder = 2,
                    Sets = 2,
                    TargetType = ExerciseTargetType.Duration,
                    TargetDurationSeconds = 30,
                    RestSeconds = 45
                }
            ]
        }).ToArray()
    };

    private async Task<WorkoutAssignmentResponse> AssignAsync(Guid memberId, Guid planId, DateOnly? startDate = null, bool replaceExisting = false)
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = memberId,
            WorkoutPlanId = planId,
            StartDate = startDate ?? GymTimeZone.Today(),
            ReplaceExisting = replaceExisting
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WorkoutAssignmentResponse>(JsonOptions))!;
    }

    private async Task<MemberCreatedResponse> CreateMemberAsync(string name)
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/members", new MemberUpsertRequest
        {
            FullName = name,
            MobileNumber = $"7{Random.Shared.Next(100000000, 999999999)}",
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
            DeviceName = "Performance phone"
        });
        response.EnsureSuccessStatusCode();
        await MemberDeviceTestHelper.AttachCsrfAsync(client);
        return new ActivatedDevice(client);
    }

    private static ExerciseUpsertRequest ValidExercise(string name) => new()
    {
        Name = name,
        Description = "A controlled gym exercise.",
        PrimaryMuscleGroup = MuscleGroup.Chest,
        Category = ExerciseCategory.Strength,
        Equipment = EquipmentType.Barbell,
        Difficulty = DifficultyLevel.Beginner,
        Instructions = "Move with control and keep a stable posture.",
        ImageUrl = "https://example.local/demo.png"
    };

    private enum ExerciseMode
    {
        Completed,
        Partial,
        Skipped
    }

    private sealed record ActivatedDevice(HttpClient Client);
}
