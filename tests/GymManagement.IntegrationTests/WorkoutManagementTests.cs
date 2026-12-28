using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Application.Exercises;
using GymManagement.Application.Members;
using GymManagement.Application.Workouts;
using GymManagement.Domain;
using GymManagement.Domain.Enums;

namespace GymManagement.IntegrationTests;

public class WorkoutManagementTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private readonly HttpClient _admin;

    public WorkoutManagementTests(GymManagementApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Exercise_library_supports_create_search_filter_duplicate_and_deactivate()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var created = await CreateExerciseAsync($"Bench {Guid.NewGuid():N}"[..18]);
        Assert.True(created.IsActive);
        Assert.Equal(HttpStatusCode.OK, (await _admin.GetAsync($"/api/v1/admin/exercises/{created.Id}")).StatusCode);

        var listed = await _admin.GetFromJsonAsync<PagedResult<ExerciseResponse>>(
            $"/api/v1/admin/exercises?search={Uri.EscapeDataString(created.Name)}&muscleGroup=Chest&category=Strength&difficulty=Beginner&isActive=true&page=1&pageSize=10",
            JsonOptions);
        Assert.Contains(listed!.Items, x => x.Id == created.Id);

        var duplicate = await _admin.PostAsJsonAsync("/api/v1/admin/exercises", ValidExercise(created.Name.ToUpperInvariant()));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var invalid = await _admin.PostAsJsonAsync("/api/v1/admin/exercises", new ExerciseUpsertRequest
        {
            Name = "A",
            Description = "",
            Instructions = "",
            ImageUrl = "javascript:alert(1)"
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var updated = await _admin.PutAsJsonAsync($"/api/v1/admin/exercises/{created.Id}", ValidExercise(created.Name, "Updated chest press."));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var deactivated = await _admin.PostAsync($"/api/v1/admin/exercises/{created.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        var after = await deactivated.Content.ReadFromJsonAsync<ExerciseResponse>(JsonOptions);
        Assert.False(after?.IsActive);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await _admin.DeleteAsync($"/api/v1/admin/exercises/{created.Id}")).StatusCode);
        Assert.Contains("no-store", deactivated.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Workout_plan_draft_reorder_activation_and_versioning_preserve_assignments()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var first = await CreateExerciseAsync($"Squat {Guid.NewGuid():N}"[..18], MuscleGroup.Quadriceps);
        var second = await CreateExerciseAsync($"Lunge {Guid.NewGuid():N}"[..18], MuscleGroup.Quadriceps);

        var draftResponse = await _admin.PostAsJsonAsync("/api/v1/admin/workout-plans", new WorkoutPlanUpsertRequest
        {
            Name = $"Plan {Guid.NewGuid():N}"[..18],
            Objective = WorkoutObjective.GeneralFitness,
            Difficulty = DifficultyLevel.Beginner,
            DurationWeeks = 4,
            WeeklyFrequency = 3
        });
        Assert.Equal(HttpStatusCode.Created, draftResponse.StatusCode);
        var draft = (await draftResponse.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
        Assert.Equal(WorkoutPlanStatus.Draft, draft.Status);
        Assert.Equal(7, draft.Version.Days.Count);

        var incompleteActivate = await _admin.PostAsync($"/api/v1/admin/workout-plans/{draft.Id}/activate", null);
        Assert.Equal(HttpStatusCode.BadRequest, incompleteActivate.StatusCode);

        var complete = CompletePlan(draft.Name, first.Id, second.Id, reverseOrder: false);
        var updated = await _admin.PutAsJsonAsync($"/api/v1/admin/workout-plans/{draft.Id}", complete);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var saved = (await updated.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
        Assert.Equal(first.Id, saved.Version.Days[0].Exercises[0].ExerciseId);
        Assert.Equal(2, saved.Version.Days[0].Exercises.Count);

        var reordered = CompletePlan(draft.Name, first.Id, second.Id, reverseOrder: true);
        var reorderResponse = await _admin.PutAsJsonAsync($"/api/v1/admin/workout-plans/{draft.Id}", reordered);
        Assert.Equal(HttpStatusCode.OK, reorderResponse.StatusCode);
        var reorderedPlan = (await reorderResponse.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
        Assert.Equal(second.Id, reorderedPlan.Version.Days[0].Exercises[0].ExerciseId);

        var restWithExercise = CompletePlan(draft.Name, first.Id, second.Id, reverseOrder: false);
        restWithExercise.Days[1].Exercises = restWithExercise.Days[0].Exercises;
        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.PutAsJsonAsync($"/api/v1/admin/workout-plans/{draft.Id}", restWithExercise)).StatusCode);

        var invalidSets = CompletePlan(draft.Name, first.Id, second.Id, reverseOrder: false);
        invalidSets.Days[0].Exercises[0].Sets = 0;
        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.PutAsJsonAsync($"/api/v1/admin/workout-plans/{draft.Id}", invalidSets)).StatusCode);

        var activated = await _admin.PostAsync($"/api/v1/admin/workout-plans/{draft.Id}/activate", null);
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        var active = (await activated.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
        Assert.Equal(WorkoutPlanStatus.Active, active.Status);
        Assert.Equal(1, active.CurrentVersionNumber);
        var originalVersionId = active.ActiveVersionId!.Value;
        var originalFirstExercise = active.Version.Days[0].Exercises[0].ExerciseId;

        var member = await CreateMemberAsync("Assigned Workout Member");
        var assign = await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = member.Member.Id,
            WorkoutPlanId = draft.Id,
            StartDate = GymTimeZone.Today()
        });
        Assert.Equal(HttpStatusCode.Created, assign.StatusCode);
        var assignment = (await assign.Content.ReadFromJsonAsync<WorkoutAssignmentResponse>(JsonOptions))!;
        Assert.Equal(originalVersionId, assignment.WorkoutPlanVersionId);

        var editActive = await _admin.PutAsJsonAsync($"/api/v1/admin/workout-plans/{draft.Id}", complete);
        Assert.Equal(HttpStatusCode.Conflict, editActive.StatusCode);

        var versioned = await _admin.PostAsync($"/api/v1/admin/workout-plans/{draft.Id}/versions", null);
        Assert.Equal(HttpStatusCode.OK, versioned.StatusCode);
        var newDraft = (await versioned.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
        Assert.Equal(2, newDraft.CurrentVersionNumber);
        Assert.NotNull(newDraft.DraftVersionId);

        var revised = CompletePlan(draft.Name, first.Id, second.Id, reverseOrder: false);
        revised.Days[0].Title = "Revised Chest";
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync($"/api/v1/admin/workout-plans/{draft.Id}", revised)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync($"/api/v1/admin/workout-plans/{draft.Id}/activate", null)).StatusCode);

        var originalVersion = await _admin.GetFromJsonAsync<WorkoutPlanVersionResponse>(
            $"/api/v1/admin/workout-plans/{draft.Id}/versions/{originalVersionId}",
            JsonOptions);
        Assert.Equal(originalFirstExercise, originalVersion!.Days[0].Exercises[0].ExerciseId);
        Assert.NotEqual("Revised Chest", originalVersion.Days[0].Title);

        var history = await _admin.GetFromJsonAsync<MemberWorkoutAssignmentHistoryResponse>(
            $"/api/v1/admin/workout-assignments/members/{member.Member.Id}",
            JsonOptions);
        Assert.Equal(originalVersionId, history!.Current?.WorkoutPlanVersionId);
        Assert.Equal(1, history.Current?.VersionNumber);

        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync($"/api/v1/admin/exercises/{first.Id}/deactivate", null)).StatusCode);
        var stillReadable = await _admin.GetFromJsonAsync<WorkoutPlanVersionResponse>(
            $"/api/v1/admin/workout-plans/{draft.Id}/versions/{originalVersionId}",
            JsonOptions);
        Assert.Equal(first.Id, stillReadable!.Days[0].Exercises.First(x => x.ExerciseId == first.Id).ExerciseId);
        Assert.False(stillReadable.Days[0].Exercises.First(x => x.ExerciseId == first.Id).ExerciseIsActive);

        var referenced = await _admin.GetFromJsonAsync<ExerciseResponse>($"/api/v1/admin/exercises/{first.Id}", JsonOptions);
        Assert.True(referenced?.IsReferenced);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await _admin.DeleteAsync($"/api/v1/admin/exercises/{first.Id}")).StatusCode);

        var inactiveAdd = CompletePlan($"Inactive {Guid.NewGuid():N}"[..18], first.Id, second.Id, reverseOrder: false);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PostAsJsonAsync("/api/v1/admin/workout-plans", inactiveAdd)).StatusCode);
    }

    [Fact]
    public async Task Assignments_validate_member_plan_dates_history_and_concurrency()
    {
        await AdminAuthTests.LoginAsync(_admin);
        var exercise = await CreateExerciseAsync($"Row {Guid.NewGuid():N}"[..18], MuscleGroup.Back);
        var plan = await CreateActivePlanAsync($"Assign {Guid.NewGuid():N}"[..18], exercise.Id);
        var member = (await CreateMemberAsync("Workout Assign Member")).Member;

        var invalidDates = await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = member.Id,
            WorkoutPlanId = plan.Id,
            StartDate = GymTimeZone.Today(),
            PlannedEndDate = GymTimeZone.Today().AddDays(-1)
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidDates.StatusCode);

        var assigned = await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = member.Id,
            WorkoutPlanId = plan.Id,
            StartDate = GymTimeZone.Today(),
            Notes = "Start gently"
        });
        Assert.Equal(HttpStatusCode.Created, assigned.StatusCode);
        var current = (await assigned.Content.ReadFromJsonAsync<WorkoutAssignmentResponse>(JsonOptions))!;

        var duplicate = await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = member.Id,
            WorkoutPlanId = plan.Id,
            StartDate = GymTimeZone.Today()
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var inactiveMember = (await CreateMemberAsync("Inactive Workout Member")).Member;
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync($"/api/v1/members/{inactiveMember.Id}/deactivate", null)).StatusCode);
        var inactiveAssign = await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = inactiveMember.Id,
            WorkoutPlanId = plan.Id,
            StartDate = GymTimeZone.Today()
        });
        Assert.Equal(HttpStatusCode.Conflict, inactiveAssign.StatusCode);

        var draftPlanResponse = await _admin.PostAsJsonAsync("/api/v1/admin/workout-plans", new WorkoutPlanUpsertRequest
        {
            Name = $"Draft {Guid.NewGuid():N}"[..18],
            Objective = WorkoutObjective.Strength,
            Difficulty = DifficultyLevel.Beginner,
            DurationWeeks = 4,
            WeeklyFrequency = 3
        });
        var draftPlan = (await draftPlanResponse.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = (await CreateMemberAsync("Draft Plan Member")).Member.Id,
            WorkoutPlanId = draftPlan.Id,
            StartDate = GymTimeZone.Today()
        })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync($"/api/v1/admin/workout-plans/{plan.Id}/deactivate", null)).StatusCode);
        var afterDeactivate = await _admin.GetFromJsonAsync<MemberWorkoutAssignmentHistoryResponse>(
            $"/api/v1/admin/workout-assignments/members/{member.Id}",
            JsonOptions);
        Assert.Equal(current.Id, afterDeactivate?.Current?.Id);

        var replacementMember = (await CreateMemberAsync("Replace Workout Member")).Member;
        var replacementPlan = await CreateActivePlanAsync($"Replace {Guid.NewGuid():N}"[..18], exercise.Id);
        var firstAssign = await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = replacementMember.Id,
            WorkoutPlanId = replacementPlan.Id,
            StartDate = GymTimeZone.Today()
        });
        firstAssign.EnsureSuccessStatusCode();
        var replaced = await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = replacementMember.Id,
            WorkoutPlanId = replacementPlan.Id,
            StartDate = GymTimeZone.Today(),
            ReplaceExisting = true
        });
        Assert.Equal(HttpStatusCode.Created, replaced.StatusCode);
        var history = await _admin.GetFromJsonAsync<MemberWorkoutAssignmentHistoryResponse>(
            $"/api/v1/admin/workout-assignments/members/{replacementMember.Id}",
            JsonOptions);
        Assert.Equal(2, history!.History.Count);
        Assert.Equal(WorkoutAssignmentStatus.Active, history.Current?.Status);
        Assert.Contains(history.History, x => x.Status == WorkoutAssignmentStatus.Ended);

        var end = await _admin.PostAsJsonAsync($"/api/v1/admin/workout-assignments/{history.Current!.Id}/end", new EndWorkoutAssignmentRequest
        {
            Notes = "Completed programme"
        });
        Assert.Equal(HttpStatusCode.OK, end.StatusCode);
        var endedHistory = await _admin.GetFromJsonAsync<MemberWorkoutAssignmentHistoryResponse>(
            $"/api/v1/admin/workout-assignments/members/{replacementMember.Id}",
            JsonOptions);
        Assert.Null(endedHistory?.Current);
        Assert.Equal(2, endedHistory?.History.Count);

        var concurrentMember = (await CreateMemberAsync("Concurrent Workout Member")).Member;
        var concurrentPlan = await CreateActivePlanAsync($"Conc {Guid.NewGuid():N}"[..18], exercise.Id);
        var otherAdmin = _factory.CreateClient(new() { HandleCookies = true });
        await AdminAuthTests.LoginAsync(otherAdmin);
        var payload = new AssignWorkoutPlanRequest
        {
            MemberId = concurrentMember.Id,
            WorkoutPlanId = concurrentPlan.Id,
            StartDate = GymTimeZone.Today()
        };
        var results = await Task.WhenAll(
            _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", payload),
            otherAdmin.PostAsJsonAsync("/api/v1/admin/workout-assignments", payload));
        Assert.Equal(1, results.Count(x => x.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, results.Count(x => x.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Security_blocks_anonymous_member_and_cross_member_access()
    {
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/admin/exercises")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/admin/workout-plans")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/admin/workout-assignments")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/member-portal/workout-plan")).StatusCode);

        await AdminAuthTests.LoginAsync(_admin);
        var exercise = await CreateExerciseAsync($"Press {Guid.NewGuid():N}"[..18]);
        var plan = await CreateActivePlanAsync($"Secure {Guid.NewGuid():N}"[..18], exercise.Id);
        var first = await CreateMemberAsync("Workout Security One");
        var second = await CreateMemberAsync("Workout Security Two");
        (await _admin.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = first.Member.Id,
            WorkoutPlanId = plan.Id,
            StartDate = GymTimeZone.Today()
        })).EnsureSuccessStatusCode();

        var memberRole = _factory.CreateClient(new() { HandleCookies = true });
        var memberLogin = await memberRole.PostAsJsonAsync("/api/v1/auth/login", new GymManagement.Application.Auth.LoginRequest
        {
            UserName = "test-member",
            Password = "TestMember#2026"
        });
        Assert.Equal(HttpStatusCode.OK, memberLogin.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberRole.GetAsync("/api/v1/admin/exercises")).StatusCode);

        var firstDevice = await ActivateAsync(first);
        var secondDevice = (await ActivateAsync(second)).Client;
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstDevice.Client.GetAsync("/api/v1/admin/workout-plans")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstDevice.Client.PostAsJsonAsync("/api/v1/admin/workout-assignments", new AssignWorkoutPlanRequest
        {
            MemberId = first.Member.Id,
            WorkoutPlanId = plan.Id,
            StartDate = GymTimeZone.Today()
        })).StatusCode);

        var own = await firstDevice.Client.GetFromJsonAsync<MemberAssignedWorkoutResponse>("/api/v1/member-portal/workout-plan", JsonOptions);
        Assert.Equal(first.Member.Id, own?.Assignment?.MemberId);
        Assert.Contains("no-store", (await firstDevice.Client.GetAsync("/api/v1/member-portal/workout-plan")).Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        var manipulated = await secondDevice.GetFromJsonAsync<MemberAssignedWorkoutResponse>(
            $"/api/v1/member-portal/workout-plan?memberId={first.Member.Id}",
            JsonOptions);
        Assert.Null(manipulated?.Assignment);

        var otherHistory = await firstDevice.Client.GetAsync($"/api/v1/admin/workout-assignments/members/{second.Member.Id}");
        Assert.Equal(HttpStatusCode.Unauthorized, otherHistory.StatusCode);

        var adminMe = await _admin.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, adminMe.StatusCode);
        Assert.Contains("no-store", (await _admin.GetAsync("/api/v1/admin/exercises?page=1&pageSize=10")).Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        var noCsrf = _factory.CreateClient();
        noCsrf.DefaultRequestHeaders.Add("Cookie", firstDevice.Cookie);
        var csrfRejected = await noCsrf.PutAsJsonAsync("/api/v1/member-portal/profile", new GymManagement.Application.MemberPortal.MemberPortalProfileUpdateRequest
        {
            FullName = "Workout Security One",
            MobileNumber = first.Member.MobileNumber
        });
        Assert.Equal(HttpStatusCode.BadRequest, csrfRejected.StatusCode);
    }

    private async Task<ExerciseResponse> CreateExerciseAsync(string name, MuscleGroup muscle = MuscleGroup.Chest)
    {
        var response = await _admin.PostAsJsonAsync("/api/v1/admin/exercises", ValidExercise(name, muscle: muscle));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ExerciseResponse>(JsonOptions))!;
    }

    private async Task<WorkoutPlanDetailsResponse> CreateActivePlanAsync(string name, Guid exerciseId)
    {
        var created = await _admin.PostAsJsonAsync("/api/v1/admin/workout-plans", CompletePlan(name, exerciseId, exerciseId, reverseOrder: false));
        created.EnsureSuccessStatusCode();
        var plan = (await created.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
        var activated = await _admin.PostAsync($"/api/v1/admin/workout-plans/{plan.Id}/activate", null);
        activated.EnsureSuccessStatusCode();
        return (await activated.Content.ReadFromJsonAsync<WorkoutPlanDetailsResponse>(JsonOptions))!;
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
        var response = await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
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

    private static ExerciseUpsertRequest ValidExercise(string name, string? description = null, MuscleGroup muscle = MuscleGroup.Chest) => new()
    {
        Name = name,
        Description = description ?? "A controlled gym exercise.",
        PrimaryMuscleGroup = muscle,
        Category = ExerciseCategory.Strength,
        Equipment = EquipmentType.Barbell,
        Difficulty = DifficultyLevel.Beginner,
        Instructions = "Move with control and keep a stable posture."
    };

    private static WorkoutPlanUpsertRequest CompletePlan(string name, Guid firstExerciseId, Guid secondExerciseId, bool reverseOrder)
    {
        var first = new WorkoutDayExerciseUpsertRequest
        {
            ExerciseId = reverseOrder ? secondExerciseId : firstExerciseId,
            DisplayOrder = 1,
            Sets = 3,
            TargetType = ExerciseTargetType.Repetitions,
            TargetRepetitions = 12,
            RestSeconds = 60
        };
        var second = new WorkoutDayExerciseUpsertRequest
        {
            ExerciseId = reverseOrder ? firstExerciseId : secondExerciseId,
            DisplayOrder = 2,
            Sets = 3,
            TargetType = ExerciseTargetType.Duration,
            TargetDurationSeconds = 30,
            RestSeconds = 45
        };

        return new WorkoutPlanUpsertRequest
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
                Title = day == 1 ? "Chest and legs" : "Rest",
                DayType = day == 1 ? WorkoutDayType.Training : WorkoutDayType.Rest,
                Exercises = day == 1 ? [first, second] : []
            }).ToArray()
        };
    }

    private static string UniqueMobile()
    {
        var suffix = Random.Shared.Next(100000000, 999999999);
        return $"8{suffix}";
    }

    private sealed record ActivatedDevice(HttpClient Client, string Cookie);
}
