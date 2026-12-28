using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Application.Consistency;
using GymManagement.Application.Engagement;
using GymManagement.Domain;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Workouts;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GymManagement.Infrastructure.Services;

public sealed class WorkoutConsistencyService : IWorkoutConsistencyService
{
    private readonly GymDbContext _dbContext;
    private readonly ICurrentMemberDeviceAccessor _currentDevice;
    private readonly ILogger<WorkoutConsistencyService> _logger;

    public WorkoutConsistencyService(
        GymDbContext dbContext,
        ICurrentMemberDeviceAccessor currentDevice,
        ILogger<WorkoutConsistencyService> logger)
    {
        _dbContext = dbContext;
        _currentDevice = currentDevice;
        _logger = logger;
    }

    public async Task<MemberWorkoutConsistencyDashboardResponse> GetDashboardAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        return await BuildDashboardAsync(member.Id, persist: true, cancellationToken);
    }

    public async Task<WeeklyWorkoutGoalResponse> GetWeeklyGoalAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var snapshot = await LoadMemberSnapshotAsync(member.Id, cancellationToken);
        return await BuildWeeklyGoalAsync(member.Id, snapshot, persist: true, cancellationToken);
    }

    public async Task<WeeklyWorkoutGoalResponse> UpdateWeeklyGoalAsync(UpdateWeeklyWorkoutGoalRequest request, CancellationToken cancellationToken)
    {
        WorkoutConsistencyValidator.ValidateGoal(request);
        var member = await LoadActiveMemberAsync(cancellationToken);
        var today = GymTimeZone.Today();
        var currentWeek = WorkoutWeek.Start(today);
        await EnsureWeekSnapshotAsync(member.Id, currentWeek, cancellationToken);
        var nextWeek = WorkoutWeek.NextMonday(today);
        var pending = await _dbContext.MemberWeeklyWorkoutGoals
            .FirstOrDefaultAsync(x => x.MemberId == member.Id && x.WeekStartDate == nextWeek, cancellationToken);
        var now = DateTime.UtcNow;
        if (pending is null)
        {
            _dbContext.MemberWeeklyWorkoutGoals.Add(new MemberWeeklyWorkoutGoal
            {
                Id = Guid.NewGuid(),
                MemberId = member.Id,
                WeekStartDate = nextWeek,
                TargetWorkouts = request.TargetWorkouts,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
        }
        else
        {
            pending.TargetWorkouts = request.TargetWorkouts;
            pending.UpdatedAtUtc = now;
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            _dbContext.ChangeTracker.Clear();
            var existing = await _dbContext.MemberWeeklyWorkoutGoals
                .FirstAsync(x => x.MemberId == member.Id && x.WeekStartDate == nextWeek, cancellationToken);
            existing.TargetWorkouts = request.TargetWorkouts;
            existing.UpdatedAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var snapshot = await LoadMemberSnapshotAsync(member.Id, cancellationToken);
        return await BuildWeeklyGoalAsync(member.Id, snapshot, persist: true, cancellationToken);
    }

    public async Task<WorkoutConsistencyCalendarResponse> GetCalendarAsync(WorkoutConsistencyMonthQuery query, CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var (year, month) = EngagementValidator.ResolveMonth(query.Year, query.Month, allowFuture: false);
        var snapshot = await LoadMemberSnapshotAsync(member.Id, cancellationToken);
        var calendar = BuildCalendar(snapshot, year, month);
        await ApplyMonthSetCountsAsync(member.Id, calendar, cancellationToken);
        return calendar;
    }

    public async Task<WorkoutAchievementsResponse> GetAchievementsAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var newlyAwarded = await ReconcileAchievementsAsync(member.Id, cancellationToken);
        var snapshot = await LoadMemberSnapshotAsync(member.Id, cancellationToken);
        return BuildAchievements(snapshot, newlyAwarded);
    }

    public async Task<WorkoutConsistencyInsightResponse> GetInsightsAsync(WorkoutConsistencyMonthQuery query, CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var (year, month) = EngagementValidator.ResolveMonth(query.Year, query.Month, allowFuture: false);
        var snapshot = await LoadMemberSnapshotAsync(member.Id, cancellationToken);
        var insights = BuildInsights(snapshot, year, month);
        insights.WeeksMeetingGoal = await CountWeeksMeetingGoalAsync(member.Id, snapshot, year, month, cancellationToken);
        return insights;
    }

    public async Task<WorkoutStreakResponse> GetStreaksAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var snapshot = await LoadMemberSnapshotAsync(member.Id, cancellationToken);
        return new WorkoutStreakResponse
        {
            CurrentStreak = WorkoutConsistencyCalculator.CurrentStreak(snapshot.CompletedDates, snapshot.Schedule, snapshot.Today),
            LongestStreak = WorkoutConsistencyCalculator.LongestStreak(snapshot.CompletedDates, snapshot.ScheduleDays, snapshot.Today)
        };
    }

    public async Task TryReconcileAchievementsAsync(Guid memberId, CancellationToken cancellationToken)
    {
        try
        {
            await ReconcileAchievementsAsync(memberId, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Workout achievement reconciliation failed for member {MemberId}.", memberId);
        }
    }

    public async Task<AdminWorkoutConsistencyOverviewResponse> GetAdminOverviewAsync(AdminWorkoutConsistencyQuery query, CancellationToken cancellationToken)
    {
        WorkoutConsistencyValidator.ValidateAdminQuery(query);
        var (year, month) = EngagementValidator.ResolveMonth(query.Year, query.Month, allowFuture: false);
        var today = GymTimeZone.Today();
        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        if (monthEnd > today)
        {
            monthEnd = today;
        }

        var weekStart = WorkoutWeek.Start(today);
        var weekEnd = weekStart.AddDays(6);
        var completedMonth = await FullyCompletedSessions()
            .Where(x => x.WorkoutDate >= monthStart && x.WorkoutDate <= monthEnd)
            .Select(x => new { x.MemberId, x.WorkoutDate })
            .ToListAsync(cancellationToken);
        var completedWeek = await FullyCompletedSessions()
            .Where(x => x.WorkoutDate >= weekStart && x.WorkoutDate <= weekEnd)
            .Select(x => new { x.MemberId, x.WorkoutDate })
            .ToListAsync(cancellationToken);

        var membersQuery = _dbContext.Members.AsNoTracking().Where(x => x.AccountStatus == MemberAccountStatus.Active);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            membersQuery = membersQuery.Where(x => x.FullName.Contains(search) || x.MemberCode.Contains(search));
        }

        var totalMembers = await membersQuery.CountAsync(cancellationToken);
        var pageMembers = await membersQuery
            .OrderBy(x => x.FullName)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new { x.Id, x.MemberCode, x.FullName })
            .ToListAsync(cancellationToken);

        var activeMemberCount = await _dbContext.Members.CountAsync(x => x.AccountStatus == MemberAccountStatus.Active, cancellationToken);
        var monthCounts = completedMonth.GroupBy(x => x.MemberId).ToDictionary(x => x.Key, x => x.Select(item => item.WorkoutDate).Distinct().Count());
        var weekCounts = completedWeek.GroupBy(x => x.MemberId).ToDictionary(x => x.Key, x => x.Select(item => item.WorkoutDate).Distinct().Count());
        var weekGoals = await _dbContext.MemberWeeklyWorkoutGoals.AsNoTracking()
            .Where(x => x.WeekStartDate == weekStart)
            .ToDictionaryAsync(x => x.MemberId, x => x.TargetWorkouts, cancellationToken);
        var achievementCounts = await _dbContext.MemberWorkoutAchievements.AsNoTracking()
            .GroupBy(x => x.MemberId)
            .Select(x => new { MemberId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.MemberId, x => x.Count, cancellationToken);

        var activeIds = await _dbContext.Members.AsNoTracking()
            .Where(x => x.AccountStatus == MemberAccountStatus.Active)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        var snapshots = await LoadMemberSnapshotsAsync(activeIds, cancellationToken);
        var pageItems = pageMembers.Select(member =>
        {
            var snapshot = snapshots[member.Id];
            var target = weekGoals.GetValueOrDefault(member.Id, WorkoutConsistencyCalculator.ResolveDefaultTarget(snapshot.CurrentFrequency));
            var completedThisWeek = weekCounts.GetValueOrDefault(member.Id);
            return new AdminWorkoutConsistencyMemberResponse
            {
                MemberId = member.Id,
                MemberCode = member.MemberCode,
                FullName = member.FullName,
                CompletedThisMonth = monthCounts.GetValueOrDefault(member.Id),
                WeeklyTarget = target,
                CompletedThisWeek = completedThisWeek,
                WeeklyGoalMet = completedThisWeek >= target,
                CurrentStreak = WorkoutConsistencyCalculator.CurrentStreak(snapshot.CompletedDates, snapshot.Schedule, today),
                AchievementCount = achievementCounts.GetValueOrDefault(member.Id)
            };
        }).ToArray();

        var membersMeetingGoal = 0;
        var membersMaintainingStreak = 0;
        foreach (var memberId in activeIds)
        {
            var snapshot = snapshots[memberId];
            var target = weekGoals.GetValueOrDefault(memberId, WorkoutConsistencyCalculator.ResolveDefaultTarget(snapshot.CurrentFrequency));
            if (WorkoutConsistencyCalculator.CurrentStreak(snapshot.CompletedDates, snapshot.Schedule, today) > 0)
            {
                membersMaintainingStreak++;
            }

            if (weekCounts.GetValueOrDefault(memberId) >= target)
            {
                membersMeetingGoal++;
            }
        }

        var totalCompletedThisMonth = completedMonth.Select(x => (x.MemberId, x.WorkoutDate)).Distinct().Count();
        var trends = Enumerable.Range(0, monthEnd.DayNumber - monthStart.DayNumber + 1)
            .Select(offset =>
            {
                var date = monthStart.AddDays(offset);
                return new AdminWorkoutConsistencyTrendPoint
                {
                    Date = date,
                    CompletedWorkouts = completedMonth.Where(x => x.WorkoutDate == date).Select(x => x.MemberId).Distinct().Count()
                };
            })
            .ToArray();

        return new AdminWorkoutConsistencyOverviewResponse
        {
            Year = year,
            Month = month,
            CompletedWorkoutsThisMonth = totalCompletedThisMonth,
            MembersMeetingWeeklyGoal = membersMeetingGoal,
            WeeklyGoalWeekStartDate = weekStart,
            WeeklyGoalWeekEndDate = weekEnd,
            WeeklyGoalPeriodDescription =
                $"Current gym week {weekStart:yyyy-MM-dd} to {weekEnd:yyyy-MM-dd}. This weekly-goal statistic is independent of the selected month.",
            AverageCompletedWorkoutsPerActiveMember = activeMemberCount == 0
                ? 0
                : Math.Round((decimal)totalCompletedThisMonth / activeMemberCount, 2),
            MembersMaintainingStreak = membersMaintainingStreak,
            TotalAchievementsAwarded = await _dbContext.MemberWorkoutAchievements.CountAsync(cancellationToken),
            Trends = trends,
            Members = new PagedResult<AdminWorkoutConsistencyMemberResponse>
            {
                Items = pageItems,
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalMembers
            }
        };
    }

    public async Task<MemberWorkoutConsistencyDashboardResponse> GetAdminMemberSummaryAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Members.AnyAsync(x => x.Id == memberId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundException("The member was not found.");
        }

        return await BuildDashboardAsync(memberId, persist: false, cancellationToken);
    }

    private async Task<MemberWorkoutConsistencyDashboardResponse> BuildDashboardAsync(
        Guid memberId,
        bool persist,
        CancellationToken cancellationToken)
    {
        var newlyAwarded = persist
            ? await ReconcileAchievementsAsync(memberId, cancellationToken)
            : Array.Empty<string>();
        var snapshot = await LoadMemberSnapshotAsync(memberId, cancellationToken);
        var weekly = await BuildWeeklyGoalAsync(memberId, snapshot, persist, cancellationToken);
        var insights = BuildInsights(snapshot, snapshot.Today.Year, snapshot.Today.Month);
        var recentWeeks = await BuildRecentWeeksAsync(memberId, snapshot, cancellationToken);
        insights.WeeksMeetingGoal = await CountWeeksMeetingGoalAsync(memberId, snapshot, snapshot.Today.Year, snapshot.Today.Month, cancellationToken);
        var achievements = BuildAchievements(snapshot, newlyAwarded);
        var todaySchedule = snapshot.Schedule.GetValueOrDefault(snapshot.Today);
        var todaySession = snapshot.SessionsByDate.GetValueOrDefault(snapshot.Today);
        var (todayState, todayFocus, nextAction) = BuildTodayFocus(todaySchedule, todaySession, weekly);

        return new MemberWorkoutConsistencyDashboardResponse
        {
            TodayFocus = todayFocus,
            TodayState = todayState,
            NextAction = nextAction,
            MotivationalMessage = BuildMotivation(weekly, todayState),
            WeeklyGoal = weekly,
            Streaks = new WorkoutStreakResponse
            {
                CurrentStreak = WorkoutConsistencyCalculator.CurrentStreak(snapshot.CompletedDates, snapshot.Schedule, snapshot.Today),
                LongestStreak = WorkoutConsistencyCalculator.LongestStreak(snapshot.CompletedDates, snapshot.ScheduleDays, snapshot.Today)
            },
            Insights = insights,
            RecentWeeks = recentWeeks,
            RecentAchievements = achievements.Earned.OrderByDescending(x => x.AwardedAtUtc).Take(3).ToArray(),
            NextMilestone = achievements.NextMilestone,
            NewlyAwardedCodes = newlyAwarded
        };
    }

    private async Task<WeeklyWorkoutGoalResponse> BuildWeeklyGoalAsync(
        Guid memberId,
        MemberConsistencySnapshot snapshot,
        bool persist,
        CancellationToken cancellationToken)
    {
        var weekStart = WorkoutWeek.Start(snapshot.Today);
        MemberWeeklyWorkoutGoal goal;
        if (persist)
        {
            goal = await EnsureWeekSnapshotAsync(memberId, weekStart, cancellationToken);
        }
        else
        {
            goal = await _dbContext.MemberWeeklyWorkoutGoals.AsNoTracking()
                .FirstOrDefaultAsync(x => x.MemberId == memberId && x.WeekStartDate == weekStart, cancellationToken)
                ?? new MemberWeeklyWorkoutGoal
                {
                    TargetWorkouts = WorkoutConsistencyCalculator.ResolveDefaultTarget(snapshot.CurrentFrequency)
                };
        }
        var completed = snapshot.CompletedDates.Count(date => date >= weekStart && date <= weekStart.AddDays(6));
        var remaining = Math.Max(goal.TargetWorkouts - completed, 0);
        var pending = await _dbContext.MemberWeeklyWorkoutGoals.AsNoTracking()
            .FirstOrDefaultAsync(x => x.MemberId == memberId && x.WeekStartDate == weekStart.AddDays(7), cancellationToken);
        return new WeeklyWorkoutGoalResponse
        {
            WeekStartDate = weekStart,
            WeekEndDate = weekStart.AddDays(6),
            TargetWorkouts = goal.TargetWorkouts,
            CompletedWorkouts = completed,
            RemainingWorkouts = remaining,
            ProgressPercent = goal.TargetWorkouts == 0 ? 0 : Math.Min(100, (int)Math.Round(completed * 100d / goal.TargetWorkouts)),
            GoalMet = completed >= goal.TargetWorkouts,
            PendingTargetWorkouts = pending?.TargetWorkouts,
            PendingEffectiveFrom = pending is null ? null : pending.WeekStartDate
        };
    }

    private async Task<MemberWeeklyWorkoutGoal> EnsureWeekSnapshotAsync(Guid memberId, DateOnly weekStart, CancellationToken cancellationToken)
    {
        var existing = await _dbContext.MemberWeeklyWorkoutGoals
            .FirstOrDefaultAsync(x => x.MemberId == memberId && x.WeekStartDate == weekStart, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var previous = await _dbContext.MemberWeeklyWorkoutGoals.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.WeekStartDate < weekStart)
            .OrderByDescending(x => x.WeekStartDate)
            .FirstOrDefaultAsync(cancellationToken);
        var frequency = await CurrentPlanFrequencyAsync(memberId, cancellationToken);
        var target = previous?.TargetWorkouts ?? WorkoutConsistencyCalculator.ResolveDefaultTarget(frequency);
        var now = DateTime.UtcNow;
        var created = new MemberWeeklyWorkoutGoal
        {
            Id = Guid.NewGuid(),
            MemberId = memberId,
            WeekStartDate = weekStart,
            TargetWorkouts = target,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        _dbContext.MemberWeeklyWorkoutGoals.Add(created);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return created;
        }
        catch (DbUpdateException)
        {
            _dbContext.Entry(created).State = EntityState.Detached;
            return await _dbContext.MemberWeeklyWorkoutGoals
                .FirstAsync(x => x.MemberId == memberId && x.WeekStartDate == weekStart, cancellationToken);
        }
    }

    private async Task<IReadOnlyList<string>> ReconcileAchievementsAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var snapshot = await LoadMemberSnapshotAsync(memberId, cancellationToken);
        var earned = await _dbContext.MemberWorkoutAchievements
            .Where(x => x.MemberId == memberId)
            .Select(x => x.AchievementCode)
            .ToListAsync(cancellationToken);
        var earnedSet = earned.ToHashSet(StringComparer.Ordinal);
        var awarded = new List<string>();
        var completedCount = snapshot.CompletedDates.Count;
        var orderedDates = snapshot.CompletedDates.OrderBy(x => x).ToArray();

        foreach (var definition in WorkoutAchievementCatalog.All)
        {
            if (earnedSet.Contains(definition.Code))
            {
                continue;
            }

            DateOnly? awardedOn = null;
            if (definition.RequiredCompletedWorkouts is int required && completedCount >= required)
            {
                awardedOn = orderedDates[required - 1];
            }
            else if (definition.RequiredStreak is int streak)
            {
                awardedOn = WorkoutConsistencyCalculator.FirstDateReachingStreak(
                    snapshot.CompletedDates,
                    snapshot.ScheduleDays,
                    streak,
                    snapshot.Today);
            }

            if (awardedOn is null)
            {
                continue;
            }

            var award = new MemberWorkoutAchievement
            {
                Id = Guid.NewGuid(),
                MemberId = memberId,
                AchievementCode = definition.Code,
                AwardedOnDate = awardedOn.Value,
                AwardedAtUtc = DateTime.UtcNow
            };
            _dbContext.MemberWorkoutAchievements.Add(award);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
                awarded.Add(definition.Code);
                earnedSet.Add(definition.Code);
            }
            catch (DbUpdateException)
            {
                _dbContext.Entry(award).State = EntityState.Detached;
            }
        }

        return awarded;
    }

    private async Task<MemberConsistencySnapshot> LoadMemberSnapshotAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var snapshots = await LoadMemberSnapshotsAsync([memberId], cancellationToken);
        return snapshots[memberId];
    }

    private async Task<Dictionary<Guid, MemberConsistencySnapshot>> LoadMemberSnapshotsAsync(
        IReadOnlyCollection<Guid> memberIds,
        CancellationToken cancellationToken)
    {
        var today = GymTimeZone.Today();
        var ids = memberIds.Distinct().ToArray();
        var result = new Dictionary<Guid, MemberConsistencySnapshot>();
        if (ids.Length == 0)
        {
            return result;
        }

        var assignments = await _dbContext.MemberWorkoutAssignments.AsNoTracking()
            .Where(x => ids.Contains(x.MemberId))
            .Select(x => new
            {
                x.MemberId,
                Window = new AssignmentWindow(
                    x.Id,
                    x.WorkoutPlanVersionId,
                    x.StartDate,
                    x.PlannedEndDate,
                    x.EndedAtUtc,
                    x.CreatedAtUtc,
                    x.WorkoutPlanVersion.WeeklyFrequency)
            })
            .ToListAsync(cancellationToken);
        var versionIds = assignments.Select(x => x.Window.VersionId).Distinct().ToArray();
        var days = versionIds.Length == 0
            ? []
            : await _dbContext.WorkoutDays.AsNoTracking()
                .Where(x => versionIds.Contains(x.WorkoutPlanVersionId))
                .Select(x => new { x.WorkoutPlanVersionId, x.DayNumber, x.DayType, x.Title })
                .ToListAsync(cancellationToken);
        var dayLookup = days.ToDictionary(x => (x.WorkoutPlanVersionId, x.DayNumber));

        var sessions = await _dbContext.WorkoutSessions.AsNoTracking()
            .Where(x => ids.Contains(x.MemberId))
            .Select(x => new
            {
                x.MemberId,
                Session = new SessionDay(
                    x.Id,
                    x.WorkoutDate,
                    x.Status,
                    x.WorkoutTitle,
                    x.CompletedAtUtc,
                    x.Exercises.Count(exercise => exercise.Status == WorkoutSessionExerciseStatus.Completed),
                    x.Exercises.Count(exercise => exercise.Status != WorkoutSessionExerciseStatus.Completed),
                    0)
            })
            .ToListAsync(cancellationToken);
        var achievements = await _dbContext.MemberWorkoutAchievements.AsNoTracking()
            .Where(x => ids.Contains(x.MemberId))
            .ToListAsync(cancellationToken);

        foreach (var memberId in ids)
        {
            var memberAssignments = assignments.Where(x => x.MemberId == memberId).Select(x => x.Window).ToArray();
            var memberSessions = sessions.Where(x => x.MemberId == memberId).Select(x => x.Session).ToArray();
            var firstDate = memberAssignments.Length == 0
                ? today
                : memberAssignments.Min(x => x.StartDate);
            if (memberSessions.Length > 0)
            {
                var firstSession = memberSessions.Min(x => x.Date);
                if (firstSession < firstDate)
                {
                    firstDate = firstSession;
                }
            }

            var scheduleDays = new List<WorkoutScheduleDay>();
            var schedule = new Dictionary<DateOnly, WorkoutScheduleDay>();
            var titles = new Dictionary<DateOnly, string>();
            for (var date = firstDate; date <= today.AddDays(31); date = date.AddDays(1))
            {
                var assignment = ResolveAssignment(memberAssignments, date);
                var hasAssignment = assignment is not null;
                var isTraining = false;
                if (assignment is not null && dayLookup.TryGetValue((assignment.VersionId, WorkoutWeek.DayNumber(date)), out var day))
                {
                    isTraining = day.DayType == WorkoutDayType.Training;
                    titles[date] = day.Title;
                }

                var item = new WorkoutScheduleDay(date, hasAssignment, isTraining);
                scheduleDays.Add(item);
                schedule[date] = item;
            }

            var sessionsByDate = memberSessions
                .GroupBy(x => x.Date)
                .ToDictionary(x => x.Key, x => PreferSession(x));
            var completedDates = sessionsByDate
                .Where(x => x.Value.IsFullyCompleted)
                .Select(x => x.Key)
                .ToHashSet();
            var current = ResolveAssignment(memberAssignments, today);
            result[memberId] = new MemberConsistencySnapshot(
                today,
                schedule,
                scheduleDays,
                titles,
                sessionsByDate,
                completedDates,
                current?.WeeklyFrequency,
                achievements.Where(x => x.MemberId == memberId).ToArray());
        }

        return result;
    }

    private WorkoutConsistencyCalendarResponse BuildCalendar(MemberConsistencySnapshot snapshot, int year, int month)
    {
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var days = new List<WorkoutConsistencyDayResponse>();
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            snapshot.Schedule.TryGetValue(date, out var schedule);
            snapshot.SessionsByDate.TryGetValue(date, out var session);
            snapshot.Titles.TryGetValue(date, out var title);
            days.Add(new WorkoutConsistencyDayResponse
            {
                Date = date,
                State = ResolveDayState(date, snapshot.Today, schedule, session),
                IsToday = date == snapshot.Today,
                IsFuture = date > snapshot.Today,
                WorkoutTitle = session?.Title ?? title,
                SessionStatus = session?.DisplayStatus,
                CompletedAtUtc = session?.CompletedAtUtc,
                CompletedExerciseCount = session?.CompletedExercises ?? 0,
                CompletedSetCount = session?.CompletedSets ?? 0,
                SessionId = session?.Id
            });
        }

        var currentMonth = new DateOnly(snapshot.Today.Year, snapshot.Today.Month, 1);
        return new WorkoutConsistencyCalendarResponse
        {
            Year = year,
            Month = month,
            Today = snapshot.Today,
            CanGoToNextMonth = start < currentMonth,
            CompletedCount = days.Count(x => x.State == "Completed"),
            Days = days
        };
    }

    private async Task ApplyMonthSetCountsAsync(
        Guid memberId,
        WorkoutConsistencyCalendarResponse calendar,
        CancellationToken cancellationToken)
    {
        var start = new DateOnly(calendar.Year, calendar.Month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var setCounts = await _dbContext.WorkoutSessions.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.WorkoutDate >= start && x.WorkoutDate <= end)
            .Select(x => new
            {
                x.Id,
                CompletedSets = x.Exercises.SelectMany(exercise => exercise.Sets).Count(set => set.IsCompleted)
            })
            .ToDictionaryAsync(x => x.Id, x => x.CompletedSets, cancellationToken);

        foreach (var day in calendar.Days)
        {
            if (day.SessionId is Guid sessionId && setCounts.TryGetValue(sessionId, out var completedSets))
            {
                day.CompletedSetCount = completedSets;
            }
        }
    }

    private static WorkoutConsistencyInsightResponse BuildInsights(MemberConsistencySnapshot snapshot, int year, int month)
    {
        var weekStart = WorkoutWeek.Start(snapshot.Today);
        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var monthSchedule = snapshot.ScheduleDays.Where(x => x.Date >= monthStart && x.Date <= monthEnd);
        var consistency = WorkoutConsistencyCalculator.Consistency(snapshot.CompletedDates, monthSchedule, snapshot.Today);
        return new WorkoutConsistencyInsightResponse
        {
            CompletedThisWeek = snapshot.CompletedDates.Count(date => date >= weekStart && date <= weekStart.AddDays(6)),
            CompletedThisMonth = snapshot.CompletedDates.Count(date => date >= monthStart && date <= monthEnd),
            TotalCompletedWorkouts = snapshot.CompletedDates.Count,
            WeeksMeetingGoal = 0,
            MonthlyEligibleDays = consistency.Eligible,
            MonthlyCompletedDays = consistency.Completed,
            MonthlyConsistencyPercent = consistency.Percent
        };
    }

    private async Task<IReadOnlyList<WeeklyGoalHistoryItemResponse>> BuildRecentWeeksAsync(
        Guid memberId,
        MemberConsistencySnapshot snapshot,
        CancellationToken cancellationToken)
    {
        var currentWeek = WorkoutWeek.Start(snapshot.Today);
        var history = new List<WeeklyGoalHistoryItemResponse>();
        for (var offset = 0; offset < 6; offset++)
        {
            var weekStart = currentWeek.AddDays(-7 * offset);
            var goal = await _dbContext.MemberWeeklyWorkoutGoals.AsNoTracking()
                .FirstOrDefaultAsync(x => x.MemberId == memberId && x.WeekStartDate == weekStart, cancellationToken);
            if (goal is null && offset > 0)
            {
                continue;
            }

            var target = goal?.TargetWorkouts ?? WorkoutConsistencyCalculator.ResolveDefaultTarget(snapshot.CurrentFrequency);
            var completed = snapshot.CompletedDates.Count(date => date >= weekStart && date <= weekStart.AddDays(6));
            history.Add(new WeeklyGoalHistoryItemResponse
            {
                WeekStartDate = weekStart,
                TargetWorkouts = target,
                CompletedWorkouts = completed,
                GoalMet = completed >= target
            });
        }

        return history;
    }

    private async Task<int> CountWeeksMeetingGoalAsync(
        Guid memberId,
        MemberConsistencySnapshot snapshot,
        int year,
        int month,
        CancellationToken cancellationToken)
    {
        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var goals = await _dbContext.MemberWeeklyWorkoutGoals.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.WeekStartDate >= monthStart.AddDays(-6) && x.WeekStartDate <= monthEnd)
            .ToListAsync(cancellationToken);
        var met = 0;
        foreach (var goal in goals)
        {
            var weekEnd = goal.WeekStartDate.AddDays(6);
            if (weekEnd < monthStart || goal.WeekStartDate > monthEnd)
            {
                continue;
            }

            var completed = snapshot.CompletedDates.Count(date => date >= goal.WeekStartDate && date <= weekEnd);
            if (completed >= goal.TargetWorkouts)
            {
                met++;
            }
        }

        return met;
    }

    private static WorkoutAchievementsResponse BuildAchievements(MemberConsistencySnapshot snapshot, IReadOnlyList<string> newlyAwarded)
    {
        var awards = snapshot.Achievements.ToDictionary(x => x.AchievementCode, StringComparer.Ordinal);
        var completed = snapshot.CompletedDates.Count;
        var longest = WorkoutConsistencyCalculator.LongestStreak(snapshot.CompletedDates, snapshot.ScheduleDays, snapshot.Today);
        var items = WorkoutAchievementCatalog.All.Select(definition =>
        {
            awards.TryGetValue(definition.Code, out var award);
            var target = definition.RequiredCompletedWorkouts ?? definition.RequiredStreak ?? 1;
            var current = definition.RequiredCompletedWorkouts.HasValue ? completed : longest;
            return new WorkoutAchievementResponse
            {
                Code = definition.Code,
                Name = definition.Name,
                Description = definition.Description,
                Earned = award is not null,
                AwardedOnDate = award?.AwardedOnDate,
                AwardedAtUtc = award?.AwardedAtUtc,
                ProgressCurrent = Math.Min(current, target),
                ProgressTarget = target
            };
        }).ToArray();

        return new WorkoutAchievementsResponse
        {
            Earned = items.Where(x => x.Earned).ToArray(),
            Upcoming = items.Where(x => !x.Earned).ToArray(),
            NextMilestone = items.FirstOrDefault(x => !x.Earned),
            NewlyAwardedCodes = newlyAwarded
        };
    }

    private static (string State, string Focus, string NextAction) BuildTodayFocus(
        WorkoutScheduleDay? schedule,
        SessionDay? session,
        WeeklyWorkoutGoalResponse weekly)
    {
        if (session?.IsFullyCompleted == true)
        {
            return ("CompletedToday", "You've already completed today's workout. Great work!", "Review your progress");
        }

        if (schedule is null || !schedule.HasAssignment)
        {
            return ("NoAssignment", "You don't have an active workout plan yet.", "Check with the gym team");
        }

        if (!schedule.IsTrainingDay)
        {
            return ("RestDay", "Today is your scheduled recovery day.", "Rest is part of your progress");
        }

        if (session?.Status == WorkoutSessionStatus.InProgress)
        {
            return ("InProgress", "Today's workout is in progress.", "Resume workout");
        }

        var remaining = weekly.RemainingWorkouts;
        var next = remaining <= 0
            ? "Today's workout is ready."
            : remaining == 1
                ? "One more workout to reach your weekly goal."
                : "Today's workout is ready.";
        return ("TrainingDay", next, "Start today's workout");
    }

    private static string BuildMotivation(WeeklyWorkoutGoalResponse weekly, string todayState)
    {
        if (todayState == "RestDay")
        {
            return "Your recovery day is part of your progress.";
        }

        if (todayState == "CompletedToday")
        {
            return "Every completed session moves you forward.";
        }

        if (weekly.RemainingWorkouts == 1)
        {
            return "One more workout to reach your weekly goal.";
        }

        if (weekly.CompletedWorkouts > 0)
        {
            return "You're building a great habit. Keep going!";
        }

        return "Every completed session moves you forward.";
    }

    private static string ResolveDayState(DateOnly date, DateOnly today, WorkoutScheduleDay? schedule, SessionDay? session)
    {
        if (session?.IsFullyCompleted == true)
        {
            return "Completed";
        }

        if (session?.Status == WorkoutSessionStatus.Completed)
        {
            return "Partial";
        }

        if (session?.Status == WorkoutSessionStatus.Abandoned)
        {
            return "Abandoned";
        }

        if (date > today)
        {
            return schedule is { HasAssignment: true, IsTrainingDay: true } ? "FutureTraining" : schedule is { HasAssignment: true } ? "FutureRest" : "Future";
        }

        if (schedule is null || !schedule.HasAssignment)
        {
            return "Unassigned";
        }

        if (!schedule.IsTrainingDay)
        {
            return "Rest";
        }

        return date == today ? "ScheduledToday" : "Missed";
    }

    private static AssignmentWindow? ResolveAssignment(IReadOnlyList<AssignmentWindow> assignments, DateOnly date) =>
        assignments
            .Where(assignment => Applies(assignment, date))
            .OrderByDescending(assignment => assignment.CreatedAtUtc)
            .FirstOrDefault();

    private static bool Applies(AssignmentWindow assignment, DateOnly date)
    {
        if (assignment.StartDate > date)
        {
            return false;
        }

        if (assignment.PlannedEndDate.HasValue && assignment.PlannedEndDate.Value < date)
        {
            return false;
        }

        if (assignment.EndedAtUtc.HasValue && GymTimeZone.ToLocalDate(assignment.EndedAtUtc.Value) < date)
        {
            return false;
        }

        return true;
    }

    private static SessionDay PreferSession(IEnumerable<SessionDay> sessions) =>
        sessions
            .OrderByDescending(x => x.IsFullyCompleted)
            .ThenByDescending(x => x.Status == WorkoutSessionStatus.Completed)
            .ThenByDescending(x => x.CompletedAtUtc ?? DateTime.MinValue)
            .First();

    private IQueryable<WorkoutSession> FullyCompletedSessions() =>
        _dbContext.WorkoutSessions.AsNoTracking()
            .Where(x => x.Status == WorkoutSessionStatus.Completed && x.Exercises.All(exercise => exercise.Status == WorkoutSessionExerciseStatus.Completed));

    private async Task<int?> CurrentPlanFrequencyAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var assignment = await _dbContext.MemberWorkoutAssignments.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.Status == WorkoutAssignmentStatus.Active)
            .Select(x => (int?)x.WorkoutPlanVersion.WeeklyFrequency)
            .FirstOrDefaultAsync(cancellationToken);
        return assignment;
    }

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

    private sealed record AssignmentWindow(
        Guid Id,
        Guid VersionId,
        DateOnly StartDate,
        DateOnly? PlannedEndDate,
        DateTime? EndedAtUtc,
        DateTime CreatedAtUtc,
        int WeeklyFrequency);

    private sealed record SessionDay(
        Guid Id,
        DateOnly Date,
        WorkoutSessionStatus Status,
        string Title,
        DateTime? CompletedAtUtc,
        int CompletedExercises,
        int IncompleteExercises,
        int CompletedSets)
    {
        public bool IsFullyCompleted => Status == WorkoutSessionStatus.Completed && IncompleteExercises == 0;
        public string DisplayStatus => Status == WorkoutSessionStatus.Abandoned
            ? "Abandoned"
            : Status == WorkoutSessionStatus.InProgress
                ? "In progress"
                : IsFullyCompleted ? "Completed" : "Partially completed";
    }

    private sealed record MemberConsistencySnapshot(
        DateOnly Today,
        IReadOnlyDictionary<DateOnly, WorkoutScheduleDay> Schedule,
        IReadOnlyList<WorkoutScheduleDay> ScheduleDays,
        IReadOnlyDictionary<DateOnly, string> Titles,
        IReadOnlyDictionary<DateOnly, SessionDay> SessionsByDate,
        HashSet<DateOnly> CompletedDates,
        int? CurrentFrequency,
        IReadOnlyList<MemberWorkoutAchievement> Achievements);
}
