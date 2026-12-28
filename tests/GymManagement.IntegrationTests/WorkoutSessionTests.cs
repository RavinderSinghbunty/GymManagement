using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Common;
using GymManagement.Application.Exercises;
using GymManagement.Application.Members;
using GymManagement.Application.Workouts;
using GymManagement.Domain;
using GymManagement.Domain.Enums;

namespace GymManagement.IntegrationTests;

public class WorkoutSessionTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private readonly HttpClient _admin;

    public WorkoutSessionTests(GymManagementApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Today_workout_resolves_assignment_weekday_and_empty_states()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/member-portal/workouts/today")).StatusCode);

        var unassigned = await CreateMemberAsync("No Workout Member");
        var unassignedDevice = await ActivateAsync(unassigned);
        var empty = await unassignedDevice.Client.GetFromJsonAsync<MemberTodayWorkoutResponse>("/api/v1/member-portal/workouts/today", JsonOptions);
        Assert.Equal("NoAssignment", empty?.State);
        Assert.Contains("don't have an active workout plan", empty?.Message ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("no-store", (await unassignedDevice.Client.GetAsync("/api/v1/member-portal/workouts/today")).Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        var exercise = await CreateExerciseAsync($"Today {Guid.NewGuid():N}"[..18]);
        var restPlan = await CreatePlanAsync($"Rest {Guid.NewGuid():N}"[..18], exercise.Id, trainToday: false);
        var restMember = await CreateMemberAsync("Rest Day Member");
        await AssignAsync(restMember.Member.Id, restPlan.Id);
        var restDevice = await ActivateAsync(restMember);
        var rest = await restDevice.Client.GetFromJsonAsync<MemberTodayWorkoutResponse>("/api/v1/member-portal/workouts/today", JsonOptions);
        Assert.Equal("RestDay", rest?.State);
        Assert.Equal(GymTimeZone.Today(), rest?.WorkoutDate);
        Assert.Equal(WorkoutAssignmentValidator.TodayDayNumber(), rest?.Today?.DayNumber);
        Assert.False(rest?.CanStart);
        Assert.Equal(HttpStatusCode.Conflict, (await restDevice.Client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest())).StatusCode);

        var trainPlan = await CreatePlanAsync($"Train {Guid.NewGuid():N}"[..18], exercise.Id, trainToday: true);
        var trainMember = await CreateMemberAsync("Train Day Member");
        await AssignAsync(trainMember.Member.Id, trainPlan.Id);
        var trainDevice = await ActivateAsync(trainMember);
        var today = await trainDevice.Client.GetFromJsonAsync<MemberTodayWorkoutResponse>("/api/v1/member-portal/workouts/today", JsonOptions);
        Assert.Equal("TrainingDay", today?.State);
        Assert.True(today?.CanStart);
        Assert.Equal(trainPlan.ActiveVersionId, today?.Assignment?.WorkoutPlanVersionId);
        Assert.Equal(2, today?.ExerciseCount);
        Assert.NotNull(today?.Today?.Exercises[0].ImageUrl is null ? today?.Today : today?.Today);

        var futureMember = await CreateMemberAsync("Future Plan Member");
        await AssignAsync(futureMember.Member.Id, trainPlan.Id, GymTimeZone.Today().AddDays(1));
        var futureToday = await (await ActivateAsync(futureMember)).Client.GetFromJsonAsync<MemberTodayWorkoutResponse>("/api/v1/member-portal/workouts/today", JsonOptions);
        Assert.Equal("NotStarted", futureToday?.State);

        var expiredMember = await CreateMemberAsync("Expired Plan Member");
        (await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = expiredMember.Member.Id,
            WorkoutPlanId = trainPlan.Id,
            StartDate = GymTimeZone.Today().AddDays(-10),
            PlannedEndDate = GymTimeZone.Today().AddDays(-1)
        })).EnsureSuccessStatusCode();
        var expiredDevice = await ActivateAsync(expiredMember);
        var expired = await expiredDevice.Client.GetFromJsonAsync<MemberTodayWorkoutResponse>("/api/v1/member-portal/workouts/today", JsonOptions);
        Assert.Equal("Expired", expired?.State);
        Assert.Equal(HttpStatusCode.Conflict, (await expiredDevice.Client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new { })).StatusCode);

        var endedMember = await CreateMemberAsync("Ended Plan Member");
        var endedAssign = await AssignAsync(endedMember.Member.Id, trainPlan.Id);
        (await _admin.PostAsJsonAsync($"/api/v1/admin/workout-assignments/{endedAssign.Id}/end", new EndWorkoutAssignmentRequest())).EnsureSuccessStatusCode();
        var ended = await (await ActivateAsync(endedMember)).Client.GetFromJsonAsync<MemberTodayWorkoutResponse>("/api/v1/member-portal/workouts/today", JsonOptions);
        Assert.Equal("AssignmentEnded", ended?.State);
    }

    [Fact]
    public async Task Session_start_is_idempotent_resumable_and_rejects_invalid_states()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var exercise = await CreateExerciseAsync($"Start {Guid.NewGuid():N}"[..18]);
        var plan = await CreatePlanAsync($"StartPlan {Guid.NewGuid():N}"[..18], exercise.Id, trainToday: true);
        var member = await CreateMemberAsync("Session Start Member");
        await AssignAsync(member.Member.Id, plan.Id);
        var device = await ActivateAsync(member);

        var first = await device.Client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest { RequestId = "start-1" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var session = (await first.Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        Assert.Equal(WorkoutSessionStatus.InProgress, session.Status);
        Assert.Equal(GymTimeZone.Today(), session.WorkoutDate);
        Assert.Equal(2, session.Exercises.Count);
        Assert.Equal(3, session.Exercises[0].TargetSets);
        Assert.Equal(12, session.Exercises[0].TargetRepetitions);

        var duplicate = await device.Client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest { RequestId = "start-1" });
        var resumed = (await duplicate.Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        Assert.Equal(session.Id, resumed.Id);

        var active = await device.Client.GetFromJsonAsync<WorkoutSessionResponse>("/api/v1/member-portal/workouts/sessions/active", JsonOptions);
        Assert.Equal(session.Id, active?.Id);

        var today = await device.Client.GetFromJsonAsync<MemberTodayWorkoutResponse>("/api/v1/member-portal/workouts/today", JsonOptions);
        Assert.Equal("InProgress", today?.State);
        Assert.Equal(session.Id, today?.ActiveSession?.Id);

        var other = _factory.CreateClient(new() { HandleCookies = true });
        other.DefaultRequestHeaders.Add("Cookie", device.Cookie);
        await MemberDeviceTestHelper.AttachCsrfAsync(other);
        var concurrent = await Task.WhenAll(
            device.Client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest { RequestId = "start-a" }),
            other.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest { RequestId = "start-b" }));
        Assert.All(concurrent, result => Assert.Equal(HttpStatusCode.OK, result.StatusCode));
        var concurrentSessions = await Task.WhenAll(concurrent.Select(result => result.Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions)));
        Assert.All(concurrentSessions, item => Assert.Equal(session.Id, item?.Id));

        var inactiveMember = await CreateMemberAsync("Inactive Session Member");
        await AssignAsync(inactiveMember.Member.Id, plan.Id);
        var inactiveDevice = await ActivateAsync(inactiveMember);
        (await _admin.PostAsync($"/api/v1/members/{inactiveMember.Member.Id}/deactivate", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await inactiveDevice.Client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new { })).StatusCode);
    }

    [Fact]
    public async Task Sets_completion_history_and_immutability_follow_session_rules()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var press = await CreateExerciseAsync($"Press {Guid.NewGuid():N}"[..18]);
        var plank = await CreateExerciseAsync($"Plank {Guid.NewGuid():N}"[..18], MuscleGroup.Core);
        var plan = await CreatePlanAsync($"Exec {Guid.NewGuid():N}"[..18], press.Id, trainToday: true, secondExerciseId: plank.Id);
        var member = await CreateMemberAsync("Execution Member");
        await AssignAsync(member.Member.Id, plan.Id);
        var device = await ActivateAsync(member);
        var session = (await (await device.Client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest { RequestId = "exec-1" }))
            .Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        var reps = session.Exercises[0];
        var duration = session.Exercises[1];

        var recorded = await device.Client.PutAsJsonAsync(
            $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{reps.Id}/sets/1",
            new RecordWorkoutSetRequest { ActualRepetitions = 10, WeightKg = 20.5m, IsCompleted = true });
        Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);
        var afterSet = (await recorded.Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        Assert.Equal(10, afterSet.Exercises[0].Sets[0].ActualRepetitions);
        Assert.Equal(20.5m, afterSet.Exercises[0].Sets[0].WeightKg);
        Assert.Equal(12, afterSet.Exercises[0].TargetRepetitions);

        var durationSet = await device.Client.PutAsJsonAsync(
            $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{duration.Id}/sets/1",
            new RecordWorkoutSetRequest { ActualDurationSeconds = 25, IsCompleted = true });
        Assert.Equal(HttpStatusCode.OK, durationSet.StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await device.Client.PutAsJsonAsync(
            $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{reps.Id}/sets/1",
            new RecordWorkoutSetRequest { ActualRepetitions = -2, IsCompleted = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await device.Client.PutAsJsonAsync(
            $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{reps.Id}/sets/1",
            new RecordWorkoutSetRequest { ActualRepetitions = 10, WeightKg = 900, IsCompleted = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await device.Client.PutAsJsonAsync(
            $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{reps.Id}/sets/9",
            new RecordWorkoutSetRequest { ActualRepetitions = 10, IsCompleted = true })).StatusCode);

        var conflict = await device.Client.PutAsJsonAsync(
            $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{reps.Id}/sets/1",
            new RecordWorkoutSetRequest
            {
                ActualRepetitions = 11,
                WeightKg = 20.5m,
                IsCompleted = true,
                ExpectedUpdatedAtUtc = afterSet.Exercises[0].Sets[0].UpdatedAtUtc.AddMinutes(-1)
            });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        var foreignExercise = await device.Client.PutAsJsonAsync(
            $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{Guid.NewGuid()}/sets/1",
            new RecordWorkoutSetRequest { ActualRepetitions = 8, IsCompleted = true });
        Assert.Equal(HttpStatusCode.NotFound, foreignExercise.StatusCode);

        var completed = await device.Client.PostAsync($"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{reps.Id}/complete", null);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        var completedAgain = await device.Client.PostAsync($"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{reps.Id}/complete", null);
        Assert.Equal(HttpStatusCode.OK, completedAgain.StatusCode);

        var skipped = await device.Client.PostAsJsonAsync(
            $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{duration.Id}/skip",
            new SkipWorkoutExerciseRequest { Reason = "Equipment busy" });
        var skippedSession = (await skipped.Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        Assert.Equal(WorkoutSessionExerciseStatus.Skipped, skippedSession.Exercises[1].Status);
        Assert.Equal(1, skippedSession.CompletedExerciseCount);
        Assert.Equal(1, skippedSession.SkippedExerciseCount);

        var finished = await device.Client.PostAsJsonAsync($"/api/v1/member-portal/workouts/sessions/{session.Id}/finish", new FinishWorkoutSessionRequest { Notes = "Felt steady" });
        var summary = (await finished.Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        Assert.Equal(WorkoutSessionStatus.Completed, summary.Status);
        Assert.Equal("Partially completed", summary.DisplayStatus);
        Assert.True(summary.DurationSeconds >= 0);
        Assert.Equal("Felt steady", summary.Notes);

        var finishAgain = await device.Client.PostAsJsonAsync($"/api/v1/member-portal/workouts/sessions/{session.Id}/finish", new FinishWorkoutSessionRequest());
        Assert.Equal(HttpStatusCode.OK, finishAgain.StatusCode);

        Assert.Equal(HttpStatusCode.Conflict, (await device.Client.PutAsJsonAsync(
            $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{reps.Id}/sets/2",
            new RecordWorkoutSetRequest { ActualRepetitions = 8, IsCompleted = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await device.Client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest())).StatusCode);

        var today = await device.Client.GetFromJsonAsync<MemberTodayWorkoutResponse>("/api/v1/member-portal/workouts/today", JsonOptions);
        Assert.Equal("CompletedToday", today?.State);

        var history = await device.Client.GetFromJsonAsync<PagedResult<WorkoutHistoryItemResponse>>(
            $"/api/v1/member-portal/workouts/history?from={GymTimeZone.Today():yyyy-MM-dd}&to={GymTimeZone.Today():yyyy-MM-dd}&page=1&pageSize=10",
            JsonOptions);
        Assert.Contains(history!.Items, x => x.Id == session.Id && x.DisplayStatus == "Partially completed");

        var renamed = await _admin.PutAsJsonAsync($"/api/v1/admin/exercises/{press.Id}", ValidExercise($"Renamed {Guid.NewGuid():N}"[..18]));
        renamed.EnsureSuccessStatusCode();
        var historical = await device.Client.GetFromJsonAsync<WorkoutSessionResponse>($"/api/v1/member-portal/workouts/sessions/{session.Id}", JsonOptions);
        Assert.Equal(press.Name, historical?.Exercises[0].ExerciseName);
        Assert.Equal(12, historical?.Exercises[0].TargetRepetitions);
        Assert.Equal(10, historical?.Exercises[0].Sets[0].ActualRepetitions);
    }

    [Fact]
    public async Task Recovery_history_and_security_protect_member_sessions()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var exercise = await CreateExerciseAsync($"Safe {Guid.NewGuid():N}"[..18]);
        var plan = await CreatePlanAsync($"SafePlan {Guid.NewGuid():N}"[..18], exercise.Id, trainToday: true);
        var first = await CreateMemberAsync("Secure Session One");
        var second = await CreateMemberAsync("Secure Session Two");
        await AssignAsync(first.Member.Id, plan.Id);
        await AssignAsync(second.Member.Id, plan.Id);
        var firstDevice = await ActivateAsync(first);
        var secondDevice = await ActivateAsync(second);

        var session = (await (await firstDevice.Client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest { RequestId = "secure-1" }))
            .Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        await firstDevice.Client.PutAsJsonAsync(
            $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{session.Exercises[0].Id}/sets/1",
            new RecordWorkoutSetRequest { ActualRepetitions = 9, IsCompleted = true });

        var restored = await firstDevice.Client.GetFromJsonAsync<WorkoutSessionResponse>($"/api/v1/member-portal/workouts/sessions/{session.Id}", JsonOptions);
        Assert.Equal(9, restored?.Exercises[0].Sets[0].ActualRepetitions);
        Assert.Equal(WorkoutSessionStatus.InProgress, restored?.Status);

        Assert.Equal(HttpStatusCode.NotFound, (await secondDevice.Client.GetAsync($"/api/v1/member-portal/workouts/sessions/{session.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await secondDevice.Client.PutAsJsonAsync(
            $"/api/v1/member-portal/workouts/sessions/{session.Id}/exercises/{session.Exercises[0].Id}/sets/1",
            new RecordWorkoutSetRequest { ActualRepetitions = 1, IsCompleted = true })).StatusCode);

        var manipulated = await secondDevice.Client.GetFromJsonAsync<MemberTodayWorkoutResponse>(
            $"/api/v1/member-portal/workouts/today?memberId={first.Member.Id}",
            JsonOptions);
        Assert.NotEqual(first.Member.Id, manipulated?.Assignment?.MemberId);

        var abandoned = await firstDevice.Client.PostAsync($"/api/v1/member-portal/workouts/sessions/{session.Id}/abandon", null);
        var abandonedSession = (await abandoned.Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        Assert.Equal(WorkoutSessionStatus.Abandoned, abandonedSession.Status);
        Assert.Equal(9, abandonedSession.Exercises[0].Sets[0].ActualRepetitions);

        var restarted = await firstDevice.Client.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new StartWorkoutSessionRequest { RequestId = "secure-2" });
        var next = (await restarted.Content.ReadFromJsonAsync<WorkoutSessionResponse>(JsonOptions))!;
        Assert.NotEqual(session.Id, next.Id);

        var history = await firstDevice.Client.GetFromJsonAsync<PagedResult<WorkoutHistoryItemResponse>>("/api/v1/member-portal/workouts/history?page=1&pageSize=10", JsonOptions);
        Assert.True(history!.Items.Count >= 2);
        Assert.Equal(history.Items.OrderByDescending(x => x.WorkoutDate).Select(x => x.Id), history.Items.Select(x => x.Id));
        Assert.DoesNotContain((await secondDevice.Client.GetFromJsonAsync<PagedResult<WorkoutHistoryItemResponse>>("/api/v1/member-portal/workouts/history?page=1&pageSize=10", JsonOptions))!.Items, x => x.Id == session.Id);

        var noCsrf = _factory.CreateClient();
        noCsrf.DefaultRequestHeaders.Add("Cookie", firstDevice.Cookie);
        Assert.Equal(HttpStatusCode.BadRequest, (await noCsrf.PostAsJsonAsync("/api/v1/member-portal/workouts/sessions", new { })).StatusCode);

        var memberRole = _factory.CreateClient(new() { HandleCookies = true });
        (await memberRole.PostAsJsonAsync("/api/v1/auth/login", new GymManagement.Application.Auth.LoginRequest
        {
            UserName = "test-member",
            Password = "TestMember#2026"
        })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await memberRole.GetAsync("/api/v1/admin/workout-plans")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstDevice.Client.GetAsync("/api/v1/admin/workout-plans")).StatusCode);

        var details = await _admin.GetFromJsonAsync<MemberDetailsResponse>($"/api/v1/members/{first.Member.Id}", JsonOptions);
        var activeDevice = details!.Devices.First(x => !x.IsRevoked);
        (await _admin.PostAsync($"/api/v1/members/{first.Member.Id}/devices/{activeDevice.Id}/revoke", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstDevice.Client.GetAsync("/api/v1/member-portal/workouts/today")).StatusCode);
    }

    private async Task<ExerciseResponse> CreateExerciseAsync(string name, MuscleGroup muscle = MuscleGroup.Chest)
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/admin/exercises", ValidExercise(name, muscle));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ExerciseResponse>(JsonOptions))!;
    }

    private async Task<WorkoutPlanDetailsResponse> CreatePlanAsync(string name, Guid exerciseId, bool trainToday, Guid? secondExerciseId = null)
    {
        var today = WorkoutAssignmentValidator.TodayDayNumber();
        var trainingDay = trainToday ? today : today == 1 ? 2 : 1;
        var first = new WorkoutDayExerciseUpsertRequest
        {
            ExerciseId = exerciseId,
            DisplayOrder = 1,
            Sets = 3,
            TargetType = ExerciseTargetType.Repetitions,
            TargetRepetitions = 12,
            RestSeconds = 60
        };
        var second = new WorkoutDayExerciseUpsertRequest
        {
            ExerciseId = secondExerciseId ?? exerciseId,
            DisplayOrder = 2,
            Sets = 3,
            TargetType = ExerciseTargetType.Duration,
            TargetDurationSeconds = 30,
            RestSeconds = 45
        };
        var created = await _admin.PostAsJsonAsync("/api/v1/admin/workout-plans", new WorkoutPlanUpsertRequest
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
                Title = day == trainingDay ? "Training day" : "Rest",
                DayType = day == trainingDay ? WorkoutDayType.Training : WorkoutDayType.Rest,
                Exercises = day == trainingDay ? [first, second] : []
            }).ToArray()
        });
        created.EnsureSuccessStatusCode();
        var plan = (await created.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
        var activated = await _admin.PostAsync($"/api/v1/admin/workout-plans/{plan.Id}/activate", null);
        activated.EnsureSuccessStatusCode();
        return (await activated.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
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
            DeviceName = "Workout phone"
        });
        response.EnsureSuccessStatusCode();
        await MemberDeviceTestHelper.AttachCsrfAsync(client);
        var cookie = string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(value => value.Split(';')[0]));
        return new ActivatedDevice(client, cookie);
    }

    private static ExerciseUpsertRequest ValidExercise(string name, MuscleGroup muscle = MuscleGroup.Chest) => new()
    {
        Name = name,
        Description = "A controlled gym exercise.",
        PrimaryMuscleGroup = muscle,
        Category = ExerciseCategory.Strength,
        Equipment = EquipmentType.Barbell,
        Difficulty = DifficultyLevel.Beginner,
        Instructions = "Move with control and keep a stable posture.",
        ImageUrl = "https://example.local/demo.png"
    };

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
