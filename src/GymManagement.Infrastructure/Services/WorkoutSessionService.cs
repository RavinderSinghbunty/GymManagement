using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Application.Consistency;
using GymManagement.Application.Workouts;
using GymManagement.Domain;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Workouts;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Infrastructure.Services;

public sealed class WorkoutSessionService : IWorkoutSessionService
{
    private readonly GymDbContext _dbContext;
    private readonly ICurrentMemberDeviceAccessor _currentDevice;
    private readonly IWorkoutConsistencyService _consistencyService;

    public WorkoutSessionService(
        GymDbContext dbContext,
        ICurrentMemberDeviceAccessor currentDevice,
        IWorkoutConsistencyService consistencyService)
    {
        _dbContext = dbContext;
        _currentDevice = currentDevice;
        _consistencyService = consistencyService;
    }

    public async Task<MemberTodayWorkoutResponse> GetTodayAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var today = GymTimeZone.Today();
        var todayNumber = WorkoutAssignmentValidator.TodayDayNumber();
        var weekday = WorkoutPlanValidator.WeekdayName(todayNumber);
        var activeSession = await SessionQuery()
            .FirstOrDefaultAsync(x => x.MemberId == member.Id && x.Status == WorkoutSessionStatus.InProgress, cancellationToken);
        var completedToday = await SessionQuery()
            .FirstOrDefaultAsync(x => x.MemberId == member.Id && x.WorkoutDate == today && x.Status == WorkoutSessionStatus.Completed, cancellationToken);
        var assignment = await LoadAssignmentAsync(member.Id, cancellationToken);

        if (assignment is null)
        {
            var hadAssignment = await _dbContext.MemberWorkoutAssignments.AnyAsync(x => x.MemberId == member.Id, cancellationToken);
            return new MemberTodayWorkoutResponse
            {
                State = hadAssignment ? "AssignmentEnded" : "NoAssignment",
                Message = hadAssignment
                    ? "Your workout assignment has ended. Previous workouts remain available in history."
                    : "You don't have an active workout plan yet.",
                WorkoutDate = today,
                Weekday = weekday,
                CompletedSession = completedToday is null ? null : MapSession(completedToday)
            };
        }

        var mappedAssignment = MapAssignment(assignment);
        if (assignment.StartDate > today)
        {
            return new MemberTodayWorkoutResponse
            {
                State = "NotStarted",
                Message = $"Your workout plan starts on {assignment.StartDate:dd MMM yyyy}.",
                WorkoutDate = today,
                Weekday = weekday,
                Assignment = mappedAssignment,
                PlanName = assignment.WorkoutPlanVersion.Name,
                VersionNumber = assignment.WorkoutPlanVersion.VersionNumber
            };
        }

        if (assignment.PlannedEndDate.HasValue && assignment.PlannedEndDate.Value < today)
        {
            return new MemberTodayWorkoutResponse
            {
                State = "Expired",
                Message = "Your workout assignment has expired. Previous workouts remain available in history.",
                WorkoutDate = today,
                Weekday = weekday,
                Assignment = mappedAssignment,
                PlanName = assignment.WorkoutPlanVersion.Name,
                VersionNumber = assignment.WorkoutPlanVersion.VersionNumber,
                CompletedSession = completedToday is null ? null : MapSession(completedToday)
            };
        }

        var version = await LoadVersionAsync(assignment.WorkoutPlanVersionId, cancellationToken);
        var plan = WorkoutPlanService.MapVersion(version);
        var todayDay = plan.Days.FirstOrDefault(x => x.DayNumber == todayNumber);

        if (activeSession is not null)
        {
            return new MemberTodayWorkoutResponse
            {
                State = "InProgress",
                Message = "A workout is already in progress. Resume it to continue.",
                WorkoutDate = today,
                Weekday = weekday,
                Assignment = mappedAssignment,
                PlanName = assignment.WorkoutPlanVersion.Name,
                VersionNumber = assignment.WorkoutPlanVersion.VersionNumber,
                Today = todayDay,
                ExerciseCount = todayDay?.Exercises.Count ?? 0,
                EstimatedDurationSeconds = WorkoutSessionValidator.EstimateDurationSeconds(todayDay),
                ActiveSession = MapSession(activeSession)
            };
        }

        if (completedToday is not null)
        {
            return new MemberTodayWorkoutResponse
            {
                State = "CompletedToday",
                Message = "Today's workout is already complete. Great work showing up.",
                WorkoutDate = today,
                Weekday = weekday,
                Assignment = mappedAssignment,
                PlanName = assignment.WorkoutPlanVersion.Name,
                VersionNumber = assignment.WorkoutPlanVersion.VersionNumber,
                Today = todayDay,
                ExerciseCount = todayDay?.Exercises.Count ?? 0,
                EstimatedDurationSeconds = WorkoutSessionValidator.EstimateDurationSeconds(todayDay),
                CompletedSession = MapSession(completedToday)
            };
        }

        if (todayDay is null || todayDay.DayType == WorkoutDayType.Rest)
        {
            return new MemberTodayWorkoutResponse
            {
                State = "RestDay",
                Message = "Today is your recovery day. Rest is an important part of consistent training.",
                WorkoutDate = today,
                Weekday = weekday,
                Assignment = mappedAssignment,
                PlanName = assignment.WorkoutPlanVersion.Name,
                VersionNumber = assignment.WorkoutPlanVersion.VersionNumber,
                Today = todayDay
            };
        }

        return new MemberTodayWorkoutResponse
        {
            State = "TrainingDay",
            Message = "Today's workout is ready when you are.",
            WorkoutDate = today,
            Weekday = weekday,
            Assignment = mappedAssignment,
            PlanName = assignment.WorkoutPlanVersion.Name,
            VersionNumber = assignment.WorkoutPlanVersion.VersionNumber,
            Today = todayDay,
            ExerciseCount = todayDay.Exercises.Count,
            EstimatedDurationSeconds = WorkoutSessionValidator.EstimateDurationSeconds(todayDay),
            CanStart = true
        };
    }

    public async Task<WorkoutSessionResponse?> GetActiveAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var session = await SessionQuery()
            .FirstOrDefaultAsync(x => x.MemberId == member.Id && x.Status == WorkoutSessionStatus.InProgress, cancellationToken);
        return session is null ? null : MapSession(session);
    }

    public async Task<WorkoutSessionResponse> StartOrResumeAsync(StartWorkoutSessionRequest request, CancellationToken cancellationToken)
    {
        WorkoutSessionValidator.ValidateStart(request);
        var member = await LoadActiveMemberAsync(cancellationToken);
        var requestId = string.IsNullOrWhiteSpace(request.RequestId) ? null : request.RequestId.Trim();

        return await ExecuteLockedAsync(member.Id, async () =>
        {
            var existing = await SessionQuery(tracking: true)
                .FirstOrDefaultAsync(x => x.MemberId == member.Id && x.Status == WorkoutSessionStatus.InProgress, cancellationToken);
            if (existing is not null)
            {
                return MapSession(existing);
            }

            if (requestId is not null)
            {
                var replay = await SessionQuery()
                    .FirstOrDefaultAsync(x => x.MemberId == member.Id && x.StartRequestId == requestId, cancellationToken);
                if (replay is not null)
                {
                    return MapSession(replay);
                }
            }

            var today = GymTimeZone.Today();
            var completedToday = await _dbContext.WorkoutSessions.AnyAsync(
                x => x.MemberId == member.Id && x.WorkoutDate == today && x.Status == WorkoutSessionStatus.Completed,
                cancellationToken);
            if (completedToday)
            {
                throw new ConflictException("Today's workout is already complete.");
            }

            var assignment = await LoadAssignmentForUpdateAsync(member.Id, cancellationToken)
                ?? throw new ConflictException("You don't have an active workout plan yet.");
            EnsureAssignmentCanStart(assignment, today);

            var todayNumber = WorkoutAssignmentValidator.TodayDayNumber();
            var version = await LoadVersionAsync(assignment.WorkoutPlanVersionId, cancellationToken);
            var day = version.Days.FirstOrDefault(x => x.DayNumber == todayNumber)
                ?? throw new ConflictException("Today's workout could not be found on the assigned plan.");
            if (day.DayType != WorkoutDayType.Training || day.Exercises.Count == 0)
            {
                throw new ConflictException("Today is a rest day. An ordinary training session cannot be started.");
            }

            var session = new WorkoutSession
            {
                Id = Guid.NewGuid(),
                MemberId = member.Id,
                MemberWorkoutAssignmentId = assignment.Id,
                WorkoutPlanVersionId = assignment.WorkoutPlanVersionId,
                WorkoutDayId = day.Id,
                DayNumber = day.DayNumber,
                WorkoutDate = today,
                PlanName = version.Name,
                VersionNumber = version.VersionNumber,
                WorkoutTitle = day.Title,
                Status = WorkoutSessionStatus.InProgress,
                StartedAtUtc = DateTime.UtcNow,
                StartRequestId = requestId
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
                    ExerciseName = planned.Exercise.Name,
                    Instructions = planned.Exercise.Instructions,
                    ExerciseInstructions = planned.Instructions,
                    SafetyNotes = planned.Exercise.SafetyNotes,
                    ImageUrl = planned.Exercise.ImageUrl,
                    VideoUrl = planned.Exercise.VideoUrl,
                    TargetSets = planned.Sets,
                    TargetType = planned.TargetType,
                    TargetRepetitions = planned.TargetRepetitions,
                    TargetDurationSeconds = planned.TargetDurationSeconds,
                    RestSeconds = planned.RestSeconds,
                    WeightGuidance = planned.WeightGuidance,
                    Status = WorkoutSessionExerciseStatus.Pending
                });
            }

            _dbContext.WorkoutSessions.Add(session);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                var resumed = await SessionQuery()
                    .FirstOrDefaultAsync(x => x.MemberId == member.Id && x.Status == WorkoutSessionStatus.InProgress, cancellationToken);
                if (resumed is not null)
                {
                    return MapSession(resumed);
                }

                throw new ConflictException("A workout session could not be started. Refresh and try again.");
            }

            return MapSession(await LoadOwnedSessionAsync(member.Id, session.Id, cancellationToken));
        }, cancellationToken);
    }

    public async Task<WorkoutSessionResponse> GetSessionAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        return MapSession(await LoadOwnedSessionAsync(member.Id, sessionId, cancellationToken));
    }

    public async Task<WorkoutSessionResponse> RecordSetAsync(
        Guid sessionId,
        Guid sessionExerciseId,
        int setNumber,
        RecordWorkoutSetRequest request,
        CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        return await ExecuteLockedAsync(member.Id, async () =>
        {
            var session = await LoadOwnedSessionForUpdateAsync(member.Id, sessionId, cancellationToken);
            EnsureMutable(session);
            var exercise = RequireExercise(session, sessionExerciseId);
            if (exercise.Status != WorkoutSessionExerciseStatus.Pending)
            {
                throw new ConflictException("This exercise is no longer open for set updates.");
            }

            WorkoutSessionValidator.ValidateSet(request, exercise.TargetType, setNumber, exercise.TargetSets);
            var now = DateTime.UtcNow;
            var existing = exercise.Sets.FirstOrDefault(x => x.SetNumber == setNumber);
            if (existing is null)
            {
                var log = new WorkoutSetLog
                {
                    Id = Guid.NewGuid(),
                    WorkoutSessionExerciseId = exercise.Id,
                    SetNumber = setNumber,
                    TargetType = exercise.TargetType,
                    ActualRepetitions = request.ActualRepetitions,
                    ActualDurationSeconds = request.ActualDurationSeconds,
                    WeightKg = request.WeightKg,
                    IsCompleted = request.IsCompleted,
                    Notes = TrimToNull(request.Notes),
                    RecordedAtUtc = now,
                    UpdatedAtUtc = now
                };
                _dbContext.WorkoutSetLogs.Add(log);
            }
            else
            {
                if (request.ExpectedUpdatedAtUtc.HasValue &&
                    Truncate(existing.UpdatedAtUtc) != Truncate(request.ExpectedUpdatedAtUtc.Value))
                {
                    throw new ConflictException("This set was updated on another request. Refresh and try again.");
                }

                existing.ActualRepetitions = request.ActualRepetitions;
                existing.ActualDurationSeconds = request.ActualDurationSeconds;
                existing.WeightKg = request.WeightKg;
                existing.IsCompleted = request.IsCompleted;
                existing.Notes = TrimToNull(request.Notes);
                existing.UpdatedAtUtc = now;
            }

            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new ConflictException("This set could not be saved because it already exists. Refresh and try again.");
            }

            return MapSession(await LoadOwnedSessionAsync(member.Id, session.Id, cancellationToken));
        }, cancellationToken);
    }

    public async Task<WorkoutSessionResponse> CompleteExerciseAsync(Guid sessionId, Guid sessionExerciseId, CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        return await ExecuteLockedAsync(member.Id, async () =>
        {
            var session = await LoadOwnedSessionForUpdateAsync(member.Id, sessionId, cancellationToken);
            EnsureMutable(session);
            var exercise = RequireExercise(session, sessionExerciseId);
            if (exercise.Status == WorkoutSessionExerciseStatus.Completed)
            {
                return MapSession(session);
            }

            if (exercise.Status == WorkoutSessionExerciseStatus.Skipped)
            {
                throw new ConflictException("A skipped exercise cannot be marked complete.");
            }

            exercise.Status = WorkoutSessionExerciseStatus.Completed;
            exercise.CompletedAtUtc = DateTime.UtcNow;
            exercise.SkipReason = null;
            await _dbContext.SaveChangesAsync(cancellationToken);
            return MapSession(session);
        }, cancellationToken);
    }

    public async Task<WorkoutSessionResponse> SkipExerciseAsync(
        Guid sessionId,
        Guid sessionExerciseId,
        SkipWorkoutExerciseRequest request,
        CancellationToken cancellationToken)
    {
        WorkoutSessionValidator.ValidateSkip(request);
        var member = await LoadActiveMemberAsync(cancellationToken);
        return await ExecuteLockedAsync(member.Id, async () =>
        {
            var session = await LoadOwnedSessionForUpdateAsync(member.Id, sessionId, cancellationToken);
            EnsureMutable(session);
            var exercise = RequireExercise(session, sessionExerciseId);
            if (exercise.Status == WorkoutSessionExerciseStatus.Skipped)
            {
                return MapSession(session);
            }

            if (exercise.Status == WorkoutSessionExerciseStatus.Completed)
            {
                throw new ConflictException("A completed exercise cannot be skipped.");
            }

            exercise.Status = WorkoutSessionExerciseStatus.Skipped;
            exercise.SkipReason = TrimToNull(request.Reason);
            exercise.CompletedAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
            return MapSession(session);
        }, cancellationToken);
    }

    public async Task<WorkoutSessionResponse> AbandonAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        return await ExecuteLockedAsync(member.Id, async () =>
        {
            var session = await LoadOwnedSessionForUpdateAsync(member.Id, sessionId, cancellationToken);
            if (session.Status == WorkoutSessionStatus.Abandoned)
            {
                return MapSession(session);
            }

            if (session.Status == WorkoutSessionStatus.Completed)
            {
                throw new ConflictException("A completed workout cannot be abandoned.");
            }

            var now = DateTime.UtcNow;
            session.Status = WorkoutSessionStatus.Abandoned;
            session.AbandonedAtUtc = now;
            session.DurationSeconds = ComputeDuration(session.StartedAtUtc, now);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("This workout was updated on another request. Refresh and try again.");
            }

            return MapSession(session);
        }, cancellationToken);
    }

    public async Task<WorkoutSessionResponse> FinishAsync(Guid sessionId, FinishWorkoutSessionRequest request, CancellationToken cancellationToken)
    {
        WorkoutSessionValidator.ValidateFinish(request);
        var member = await LoadActiveMemberAsync(cancellationToken);
        var mapped = await ExecuteLockedAsync(member.Id, async () =>
        {
            var session = await LoadOwnedSessionForUpdateAsync(member.Id, sessionId, cancellationToken);
            if (session.Status == WorkoutSessionStatus.Completed)
            {
                return MapSession(session);
            }

            if (session.Status != WorkoutSessionStatus.InProgress)
            {
                throw new ConflictException("Only an in-progress workout can be finished.");
            }

            var now = DateTime.UtcNow;
            var duration = ComputeDuration(session.StartedAtUtc, now);
            session.Status = WorkoutSessionStatus.Completed;
            session.CompletedAtUtc = now;
            session.DurationSeconds = duration;
            session.Notes = TrimToNull(request.Notes);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("This workout was updated on another request. Refresh and try again.");
            }
            catch (DbUpdateException)
            {
                throw new ConflictException("Today's workout is already complete.");
            }

            return MapSession(session);
        }, cancellationToken);

        if (mapped.Status == WorkoutSessionStatus.Completed && mapped.IncompleteExerciseCount == 0 && mapped.SkippedExerciseCount == 0)
        {
            await _consistencyService.TryReconcileAchievementsAsync(member.Id, cancellationToken);
        }

        return mapped;
    }

    public async Task<PagedResult<WorkoutHistoryItemResponse>> GetHistoryAsync(WorkoutHistoryQuery query, CancellationToken cancellationToken)
    {
        WorkoutSessionValidator.ValidateHistory(query);
        var member = await LoadActiveMemberAsync(cancellationToken);
        var sessions = _dbContext.WorkoutSessions.AsNoTracking()
            .Where(x => x.MemberId == member.Id);
        if (query.From.HasValue)
        {
            sessions = sessions.Where(x => x.WorkoutDate >= query.From.Value);
        }

        if (query.To.HasValue)
        {
            sessions = sessions.Where(x => x.WorkoutDate <= query.To.Value);
        }

        var totalCount = await sessions.CountAsync(cancellationToken);
        var items = await sessions
            .OrderByDescending(x => x.WorkoutDate)
            .ThenByDescending(x => x.StartedAtUtc)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new
            {
                x.Id,
                x.WorkoutDate,
                x.PlanName,
                x.VersionNumber,
                x.WorkoutTitle,
                x.Status,
                x.DurationSeconds,
                CompletedExerciseCount = x.Exercises.Count(exercise => exercise.Status == WorkoutSessionExerciseStatus.Completed),
                IncompleteExerciseCount = x.Exercises.Count(exercise => exercise.Status == WorkoutSessionExerciseStatus.Pending),
                SkippedExerciseCount = x.Exercises.Count(exercise => exercise.Status == WorkoutSessionExerciseStatus.Skipped),
                CompletedSetCount = x.Exercises.SelectMany(exercise => exercise.Sets).Count(set => set.IsCompleted)
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<WorkoutHistoryItemResponse>
        {
            Items = items.Select(x => new WorkoutHistoryItemResponse
            {
                Id = x.Id,
                WorkoutDate = x.WorkoutDate,
                PlanName = x.PlanName,
                VersionNumber = x.VersionNumber,
                WorkoutTitle = x.WorkoutTitle,
                Status = x.Status,
                DisplayStatus = DisplayStatus(x.Status, x.IncompleteExerciseCount, x.SkippedExerciseCount),
                DurationSeconds = x.DurationSeconds,
                CompletedExerciseCount = x.CompletedExerciseCount,
                CompletedSetCount = x.CompletedSetCount
            }).ToArray(),
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount
        };
    }

    private IQueryable<WorkoutSession> SessionQuery(bool tracking = false)
    {
        var query = tracking ? _dbContext.WorkoutSessions.AsQueryable() : _dbContext.WorkoutSessions.AsNoTracking();
        return query
            .Include(x => x.Exercises)
            .ThenInclude(x => x.Sets);
    }

    private async Task<WorkoutSession> LoadOwnedSessionAsync(Guid memberId, Guid sessionId, CancellationToken cancellationToken) =>
        await SessionQuery().FirstOrDefaultAsync(x => x.Id == sessionId && x.MemberId == memberId, cancellationToken)
        ?? throw new NotFoundException("The workout session was not found.");

    private async Task<WorkoutSession> LoadOwnedSessionForUpdateAsync(Guid memberId, Guid sessionId, CancellationToken cancellationToken) =>
        await SessionQuery(tracking: true).FirstOrDefaultAsync(x => x.Id == sessionId && x.MemberId == memberId, cancellationToken)
        ?? throw new NotFoundException("The workout session was not found.");

    private async Task<MemberWorkoutAssignment?> LoadAssignmentAsync(Guid memberId, CancellationToken cancellationToken) =>
        await _dbContext.MemberWorkoutAssignments.AsNoTracking()
            .Include(x => x.Member)
            .Include(x => x.WorkoutPlan)
            .Include(x => x.WorkoutPlanVersion)
            .FirstOrDefaultAsync(x => x.MemberId == memberId && x.Status == WorkoutAssignmentStatus.Active, cancellationToken);

    private async Task<MemberWorkoutAssignment?> LoadAssignmentForUpdateAsync(Guid memberId, CancellationToken cancellationToken) =>
        await _dbContext.MemberWorkoutAssignments
            .Include(x => x.WorkoutPlanVersion)
            .FirstOrDefaultAsync(x => x.MemberId == memberId && x.Status == WorkoutAssignmentStatus.Active, cancellationToken);

    private async Task<WorkoutPlanVersion> LoadVersionAsync(Guid versionId, CancellationToken cancellationToken) =>
        await _dbContext.WorkoutPlanVersions.AsNoTracking()
            .Include(x => x.Days)
            .ThenInclude(x => x.Exercises)
            .ThenInclude(x => x.Exercise)
            .FirstAsync(x => x.Id == versionId, cancellationToken);

    private async Task<Member> LoadActiveMemberAsync(CancellationToken cancellationToken)
    {
        var member = await _dbContext.Members.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == _currentDevice.MemberId, cancellationToken)
            ?? throw new UnauthorizedAppException("Device activation is required.");
        if (member.AccountStatus != MemberAccountStatus.Active)
        {
            throw new UnauthorizedAppException("This member account is inactive.");
        }

        var deviceActive = await _dbContext.MemberDevices.AnyAsync(
            x => x.Id == _currentDevice.DeviceId && x.MemberId == member.Id && x.RevokedAtUtc == null,
            cancellationToken);
        if (!deviceActive)
        {
            throw new UnauthorizedAppException("Device activation is required.");
        }

        return member;
    }

    private async Task<T> ExecuteLockedAsync<T>(Guid memberId, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        var strategy = _dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM dbo.Members WITH (UPDLOCK, ROWLOCK) WHERE Id = {memberId}",
                cancellationToken);
            var result = await action();
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }

    private static void EnsureAssignmentCanStart(MemberWorkoutAssignment assignment, DateOnly today)
    {
        if (assignment.StartDate > today)
        {
            throw new ConflictException("Your workout plan has not started yet.");
        }

        if (assignment.PlannedEndDate.HasValue && assignment.PlannedEndDate.Value < today)
        {
            throw new ConflictException("Your workout assignment has expired.");
        }
    }

    private static void EnsureMutable(WorkoutSession session)
    {
        if (session.Status != WorkoutSessionStatus.InProgress)
        {
            throw new ConflictException("A completed or abandoned workout cannot be changed.");
        }
    }

    private static WorkoutSessionExercise RequireExercise(WorkoutSession session, Guid sessionExerciseId) =>
        session.Exercises.FirstOrDefault(x => x.Id == sessionExerciseId)
        ?? throw new NotFoundException("The exercise was not found in this workout.");

    private static int ComputeDuration(DateTime startedAtUtc, DateTime endedAtUtc)
    {
        var seconds = (int)Math.Round((endedAtUtc - startedAtUtc).TotalSeconds);
        if (seconds < 0)
        {
            throw new AppValidationException(
                "The workout duration is invalid.",
                new Dictionary<string, string[]> { ["duration"] = ["Workout duration cannot be negative."] });
        }

        if (seconds > WorkoutLimits.MaxSessionDurationSeconds)
        {
            throw new AppValidationException(
                "The workout duration is invalid.",
                new Dictionary<string, string[]> { ["duration"] = ["Workout duration is unreasonably long."] });
        }

        return seconds;
    }

    private static DateTime Truncate(DateTime value) =>
        new(value.Ticks - (value.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);

    private static string? TrimToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string DisplayStatus(WorkoutSessionStatus status, int incompleteCount, int skippedCount) =>
        status switch
        {
            WorkoutSessionStatus.Abandoned => "Abandoned",
            WorkoutSessionStatus.InProgress => "In progress",
            WorkoutSessionStatus.Completed when incompleteCount > 0 || skippedCount > 0 => "Partially completed",
            WorkoutSessionStatus.Completed => "Completed",
            _ => status.ToString()
        };

    private static WorkoutAssignmentResponse MapAssignment(MemberWorkoutAssignment assignment) => new()
    {
        Id = assignment.Id,
        MemberId = assignment.MemberId,
        MemberCode = assignment.Member.MemberCode,
        MemberName = assignment.Member.FullName,
        WorkoutPlanId = assignment.WorkoutPlanId,
        WorkoutPlanVersionId = assignment.WorkoutPlanVersionId,
        PlanName = assignment.WorkoutPlanVersion.Name,
        VersionNumber = assignment.WorkoutPlanVersion.VersionNumber,
        StartDate = assignment.StartDate,
        PlannedEndDate = assignment.PlannedEndDate,
        Status = assignment.Status,
        Notes = assignment.Notes,
        CreatedAtUtc = assignment.CreatedAtUtc,
        EndedAtUtc = assignment.EndedAtUtc
    };

    private static WorkoutSessionResponse MapSession(WorkoutSession session)
    {
        var exercises = session.Exercises.OrderBy(x => x.DisplayOrder).Select(MapExercise).ToArray();
        var incomplete = exercises.Count(x => x.Status == WorkoutSessionExerciseStatus.Pending);
        return new WorkoutSessionResponse
        {
            Id = session.Id,
            MemberId = session.MemberId,
            AssignmentId = session.MemberWorkoutAssignmentId,
            WorkoutPlanVersionId = session.WorkoutPlanVersionId,
            PlanName = session.PlanName,
            VersionNumber = session.VersionNumber,
            DayNumber = session.DayNumber,
            Weekday = WorkoutPlanValidator.WeekdayName(session.DayNumber),
            WorkoutTitle = session.WorkoutTitle,
            WorkoutDate = session.WorkoutDate,
            Status = session.Status,
            DisplayStatus = DisplayStatus(session.Status, incomplete, exercises.Count(x => x.Status == WorkoutSessionExerciseStatus.Skipped)),
            StartedAtUtc = session.StartedAtUtc,
            CompletedAtUtc = session.CompletedAtUtc,
            AbandonedAtUtc = session.AbandonedAtUtc,
            DurationSeconds = session.DurationSeconds,
            Notes = session.Notes,
            CompletedExerciseCount = exercises.Count(x => x.Status == WorkoutSessionExerciseStatus.Completed),
            SkippedExerciseCount = exercises.Count(x => x.Status == WorkoutSessionExerciseStatus.Skipped),
            IncompleteExerciseCount = incomplete,
            CompletedSetCount = exercises.SelectMany(x => x.Sets).Count(x => x.IsCompleted),
            Exercises = exercises
        };
    }

    private static WorkoutSessionExerciseResponse MapExercise(WorkoutSessionExercise exercise) => new()
    {
        Id = exercise.Id,
        WorkoutDayExerciseId = exercise.WorkoutDayExerciseId,
        ExerciseId = exercise.ExerciseId,
        DisplayOrder = exercise.DisplayOrder,
        ExerciseName = exercise.ExerciseName,
        Instructions = exercise.Instructions,
        ExerciseInstructions = exercise.ExerciseInstructions,
        SafetyNotes = exercise.SafetyNotes,
        ImageUrl = exercise.ImageUrl,
        VideoUrl = exercise.VideoUrl,
        TargetSets = exercise.TargetSets,
        TargetType = exercise.TargetType,
        TargetRepetitions = exercise.TargetRepetitions,
        TargetDurationSeconds = exercise.TargetDurationSeconds,
        RestSeconds = exercise.RestSeconds,
        WeightGuidance = exercise.WeightGuidance,
        Status = exercise.Status,
        SkipReason = exercise.SkipReason,
        CompletedAtUtc = exercise.CompletedAtUtc,
        Sets = exercise.Sets.OrderBy(x => x.SetNumber).Select(set => new WorkoutSetLogResponse
        {
            Id = set.Id,
            SetNumber = set.SetNumber,
            TargetType = set.TargetType,
            ActualRepetitions = set.ActualRepetitions,
            ActualDurationSeconds = set.ActualDurationSeconds,
            WeightKg = set.WeightKg,
            IsCompleted = set.IsCompleted,
            Notes = set.Notes,
            RecordedAtUtc = set.RecordedAtUtc,
            UpdatedAtUtc = set.UpdatedAtUtc
        }).ToArray()
    };
}
