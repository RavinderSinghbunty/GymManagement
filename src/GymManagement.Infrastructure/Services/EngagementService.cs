using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Application.Engagement;
using GymManagement.Domain;
using GymManagement.Domain.Engagement;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GymManagement.Infrastructure.Services;

public sealed class EngagementService : IEngagementService
{
    private readonly GymDbContext _dbContext;
    private readonly GymSettingsStore _settingsStore;
    private readonly ICurrentMemberDeviceAccessor _currentDevice;
    private readonly ILogger<EngagementService> _logger;

    public EngagementService(
        GymDbContext dbContext,
        GymSettingsStore settingsStore,
        ICurrentMemberDeviceAccessor currentDevice,
        ILogger<EngagementService> logger)
    {
        _dbContext = dbContext;
        _settingsStore = settingsStore;
        _currentDevice = currentDevice;
        _logger = logger;
    }

    public async Task<MemberCalendarResponse> GetMemberCalendarAsync(MemberCalendarQuery query, CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var (year, month) = EngagementValidator.ResolveMonth(query.Year, query.Month, allowFuture: false);
        var today = GymTimeZone.Today();
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var records = await _dbContext.AttendanceRecords.AsNoTracking()
            .Where(x => x.MemberId == member.Id && x.AttendanceDate >= start && x.AttendanceDate <= end && x.AttendanceDate <= today)
            .Select(x => new { x.AttendanceDate, x.CheckInAtUtc, x.Method })
            .ToListAsync(cancellationToken);
        var byDate = records
            .GroupBy(x => x.AttendanceDate)
            .ToDictionary(x => x.Key, x => x.OrderBy(item => item.CheckInAtUtc).First());

        var days = new List<MemberCalendarDayResponse>();
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            byDate.TryGetValue(date, out var record);
            days.Add(new MemberCalendarDayResponse
            {
                Date = date,
                IsToday = date == today,
                IsFuture = date > today,
                Attended = record is not null,
                CheckInAtUtc = record?.CheckInAtUtc,
                Method = record?.Method
            });
        }

        var currentMonth = new DateOnly(today.Year, today.Month, 1);
        return new MemberCalendarResponse
        {
            Year = year,
            Month = month,
            Today = today,
            CanGoToNextMonth = start < currentMonth,
            AttendanceCount = byDate.Count,
            Days = days
        };
    }

    public async Task<MemberEngagementSummaryResponse> GetMemberSummaryAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        await TryAwardAfterAttendanceAsync(member.Id, cancellationToken);
        var today = GymTimeZone.Today();
        var dates = await LoadAttendanceDatesAsync(member.Id, today, cancellationToken);
        var goal = await BuildGoalAsync(member.Id, today.Year, today.Month, cancellationToken);
        var achievements = await BuildAchievementsAsync(member.Id, cancellationToken);
        var currentStreak = AttendanceStreakCalculator.CurrentStreak(dates, today);
        var longestStreak = AttendanceStreakCalculator.LongestStreak(dates);

        return new MemberEngagementSummaryResponse
        {
            CurrentStreak = currentStreak,
            LongestStreak = longestStreak,
            CurrentMonthAttendanceCount = goal.AttendanceDays,
            MonthlyGoal = goal,
            RecentAchievements = achievements.Earned.OrderByDescending(x => x.AwardedAtUtc).Take(3).ToArray(),
            NextMilestone = achievements.Upcoming.FirstOrDefault(),
            MotivationalMessage = BuildMessage(goal, currentStreak)
        };
    }

    public async Task<MemberGoalProgressResponse> GetMemberGoalAsync(MemberCalendarQuery query, CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        var (year, month) = EngagementValidator.ResolveMonth(query.Year, query.Month, allowFuture: false);
        return await BuildGoalAsync(member.Id, year, month, cancellationToken);
    }

    public async Task<MemberAchievementsResponse> GetMemberAchievementsAsync(CancellationToken cancellationToken)
    {
        var member = await LoadActiveMemberAsync(cancellationToken);
        await TryAwardAfterAttendanceAsync(member.Id, cancellationToken);
        return await BuildAchievementsAsync(member.Id, cancellationToken);
    }

    public async Task<AdminEngagementOverviewResponse> GetAdminOverviewAsync(AdminEngagementQuery query, CancellationToken cancellationToken)
    {
        EngagementValidator.ValidateAdminQuery(query);
        var (year, month) = EngagementValidator.ResolveMonth(query.Year, query.Month, allowFuture: false);
        var today = GymTimeZone.Today();
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        if (end > today)
        {
            end = today;
        }

        var goal = await EnsureMonthGoalAsync(year, month, cancellationToken);
        var monthAttendance = await _dbContext.AttendanceRecords.AsNoTracking()
            .Where(x => x.AttendanceDate >= start && x.AttendanceDate <= end)
            .Select(x => new { x.MemberId, x.AttendanceDate })
            .Distinct()
            .ToListAsync(cancellationToken);
        var daysByMember = monthAttendance
            .GroupBy(x => x.MemberId)
            .ToDictionary(x => x.Key, x => x.Select(item => item.AttendanceDate).Distinct().Count());

        var activeMemberIds = await _dbContext.Members.AsNoTracking()
            .Where(x => x.AccountStatus == MemberAccountStatus.Active)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        var activeSet = activeMemberIds.ToHashSet();
        var membersWithAttendance = daysByMember.Keys.Count(activeSet.Contains);
        var totalActiveDays = daysByMember.Where(x => activeSet.Contains(x.Key)).Sum(x => x.Value);
        var average = activeMemberIds.Count == 0
            ? 0
            : Math.Round(totalActiveDays / (decimal)activeMemberIds.Count, 2);
        var goalAchievers = daysByMember.Count(x => activeSet.Contains(x.Key) && x.Value >= goal.TargetDays);

        var streakDates = await _dbContext.AttendanceRecords.AsNoTracking()
            .Where(x => x.AttendanceDate <= today)
            .Select(x => new { x.MemberId, x.AttendanceDate })
            .Distinct()
            .ToListAsync(cancellationToken);
        var datesByMember = streakDates
            .GroupBy(x => x.MemberId)
            .ToDictionary(x => x.Key, x => x.Select(item => item.AttendanceDate).Distinct().ToArray());

        var members = await _dbContext.Members.AsNoTracking()
            .Where(x => activeSet.Contains(x.Id))
            .Select(x => new { x.Id, x.MemberCode, x.FullName })
            .ToListAsync(cancellationToken);

        var ranked = members.Select(member =>
        {
            daysByMember.TryGetValue(member.Id, out var attendanceDays);
            datesByMember.TryGetValue(member.Id, out var dates);
            dates ??= [];
            return new AdminEngagementMemberResponse
            {
                MemberId = member.Id,
                MemberCode = member.MemberCode,
                FullName = member.FullName,
                AttendanceDays = attendanceDays,
                CurrentStreak = AttendanceStreakCalculator.CurrentStreak(dates, today),
                LongestStreak = AttendanceStreakCalculator.LongestStreak(dates),
                GoalAchieved = attendanceDays >= goal.TargetDays
            };
        }).ToArray();

        var maintaining = ranked.Count(x => x.CurrentStreak > 0);
        var topAttendance = ranked
            .Where(x => x.AttendanceDays > 0)
            .OrderByDescending(x => x.AttendanceDays)
            .ThenBy(x => x.FullName)
            .ToArray();
        var highestStreaks = ranked
            .Where(x => x.CurrentStreak > 0 || x.LongestStreak > 0)
            .OrderByDescending(x => x.CurrentStreak)
            .ThenByDescending(x => x.LongestStreak)
            .ThenBy(x => x.FullName)
            .ToArray();

        return new AdminEngagementOverviewResponse
        {
            Year = year,
            Month = month,
            TargetDays = goal.TargetDays,
            MembersWithAttendance = membersWithAttendance,
            AverageAttendanceDaysPerActiveMember = average,
            MembersWhoAchievedGoal = goalAchievers,
            MembersMaintainingStreak = maintaining,
            TopAttendanceMembers = Page(topAttendance, query.Page, query.PageSize),
            HighestStreakMembers = Page(highestStreaks, query.Page, query.PageSize)
        };
    }

    public async Task TryAwardAfterAttendanceAsync(Guid memberId, CancellationToken cancellationToken)
    {
        try
        {
            await ReconcileMemberAsync(memberId, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Achievement processing failed for a member and will be retried later.");
        }
    }

    public async Task ReconcileMemberAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var today = GymTimeZone.Today();
        var dates = await LoadAttendanceDatesAsync(memberId, today, cancellationToken);
        if (dates.Count == 0)
        {
            return;
        }

        var existing = await _dbContext.MemberAchievements
            .Where(x => x.MemberId == memberId)
            .Select(x => x.AchievementCode)
            .ToListAsync(cancellationToken);
        var earned = existing.ToHashSet(StringComparer.Ordinal);
        var awards = new List<MemberAchievement>();
        var now = DateTime.UtcNow;

        void Consider(string code, DateOnly? awardedOn)
        {
            if (awardedOn is null || earned.Contains(code))
            {
                return;
            }

            awards.Add(new MemberAchievement
            {
                Id = Guid.NewGuid(),
                MemberId = memberId,
                AchievementCode = code,
                AwardedOnDate = awardedOn.Value,
                AwardedAtUtc = now
            });
            earned.Add(code);
        }

        Consider(AchievementCodes.FirstVisit, dates[0]);
        Consider(AchievementCodes.Visits10, dates.Count >= 10 ? dates[9] : null);
        Consider(AchievementCodes.Visits25, dates.Count >= 25 ? dates[24] : null);
        Consider(AchievementCodes.Visits50, dates.Count >= 50 ? dates[49] : null);
        Consider(AchievementCodes.Visits100, dates.Count >= 100 ? dates[99] : null);
        Consider(AchievementCodes.Streak3, AttendanceStreakCalculator.FirstDateReachingStreak(dates, 3));
        Consider(AchievementCodes.Streak7, AttendanceStreakCalculator.FirstDateReachingStreak(dates, 7));
        Consider(AchievementCodes.Streak14, AttendanceStreakCalculator.FirstDateReachingStreak(dates, 14));
        Consider(AchievementCodes.Streak30, AttendanceStreakCalculator.FirstDateReachingStreak(dates, 30));
        Consider(AchievementCodes.MonthlyGoalAchieved, await FirstMonthlyGoalDateAsync(dates, cancellationToken));

        if (awards.Count == 0)
        {
            return;
        }

        _dbContext.MemberAchievements.AddRange(awards);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            foreach (var award in awards)
            {
                _dbContext.Entry(award).State = EntityState.Detached;
            }
        }
    }

    private async Task<MemberGoalProgressResponse> BuildGoalAsync(
        Guid memberId,
        int year,
        int month,
        CancellationToken cancellationToken)
    {
        var today = GymTimeZone.Today();
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        if (end > today)
        {
            end = today;
        }

        var attendanceDays = await _dbContext.AttendanceRecords.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.AttendanceDate >= start && x.AttendanceDate <= end)
            .Select(x => x.AttendanceDate)
            .Distinct()
            .CountAsync(cancellationToken);
        var goal = await EnsureMonthGoalAsync(year, month, cancellationToken);
        var counted = MonthlyGoalCalculator.CountedDays(attendanceDays, DateTime.DaysInMonth(year, month));
        return new MemberGoalProgressResponse
        {
            Year = year,
            Month = month,
            AttendanceDays = counted,
            TargetDays = goal.TargetDays,
            RemainingDays = MonthlyGoalCalculator.RemainingDays(counted, goal.TargetDays),
            ProgressPercent = MonthlyGoalCalculator.ProgressPercent(counted, goal.TargetDays),
            IsComplete = MonthlyGoalCalculator.IsComplete(counted, goal.TargetDays)
        };
    }

    private async Task<MemberAchievementsResponse> BuildAchievementsAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var awards = await _dbContext.MemberAchievements.AsNoTracking()
            .Where(x => x.MemberId == memberId)
            .ToListAsync(cancellationToken);
        var byCode = awards.ToDictionary(x => x.AchievementCode, StringComparer.Ordinal);
        var earned = new List<MemberAchievementResponse>();
        var upcoming = new List<MemberAchievementResponse>();
        foreach (var definition in AchievementCatalog.All)
        {
            if (byCode.TryGetValue(definition.Code, out var award))
            {
                earned.Add(MapAchievement(definition, true, award.AwardedOnDate, award.AwardedAtUtc));
            }
            else
            {
                upcoming.Add(MapAchievement(definition, false, null, null));
            }
        }

        return new MemberAchievementsResponse
        {
            Earned = earned,
            Upcoming = upcoming
        };
    }

    private async Task<DateOnly?> FirstMonthlyGoalDateAsync(
        IReadOnlyList<DateOnly> dates,
        CancellationToken cancellationToken)
    {
        var snapshots = await _dbContext.MonthlyAttendanceGoals.AsNoTracking().ToListAsync(cancellationToken);
        var snapshotByMonth = snapshots.ToDictionary(x => (x.Year, x.Month));
        foreach (var group in dates.GroupBy(x => new { x.Year, x.Month }).OrderBy(x => x.Key.Year).ThenBy(x => x.Key.Month))
        {
            if (!snapshotByMonth.TryGetValue((group.Key.Year, group.Key.Month), out var goal))
            {
                goal = await EnsureMonthGoalAsync(group.Key.Year, group.Key.Month, cancellationToken);
                snapshotByMonth[(group.Key.Year, group.Key.Month)] = goal;
            }

            var ordered = group.OrderBy(x => x).ToArray();
            if (ordered.Length >= goal.TargetDays)
            {
                return ordered[goal.TargetDays - 1];
            }
        }

        return null;
    }

    private async Task<MonthlyAttendanceGoal> EnsureMonthGoalAsync(int year, int month, CancellationToken cancellationToken)
    {
        var existing = await _dbContext.MonthlyAttendanceGoals
            .FirstOrDefaultAsync(x => x.Year == year && x.Month == month, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var settings = await _settingsStore.GetAsync(cancellationToken);
        var target = MonthlyGoalCalculator.IsValidTarget(settings.MonthlyAttendanceGoalDays)
            ? settings.MonthlyAttendanceGoalDays
            : MonthlyGoalCalculator.DefaultTargetDays;
        var created = new MonthlyAttendanceGoal
        {
            Id = Guid.NewGuid(),
            Year = year,
            Month = month,
            TargetDays = target,
            CreatedAtUtc = DateTime.UtcNow
        };
        _dbContext.MonthlyAttendanceGoals.Add(created);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return created;
        }
        catch (DbUpdateException)
        {
            _dbContext.Entry(created).State = EntityState.Detached;
            return await _dbContext.MonthlyAttendanceGoals
                .FirstAsync(x => x.Year == year && x.Month == month, cancellationToken);
        }
    }

    private async Task<List<DateOnly>> LoadAttendanceDatesAsync(Guid memberId, DateOnly today, CancellationToken cancellationToken)
    {
        return await _dbContext.AttendanceRecords.AsNoTracking()
            .Where(x => x.MemberId == memberId && x.AttendanceDate <= today)
            .Select(x => x.AttendanceDate)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);
    }

    private async Task<Domain.Entities.Member> LoadActiveMemberAsync(CancellationToken cancellationToken)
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

    private static MemberAchievementResponse MapAchievement(
        AchievementDefinition definition,
        bool earned,
        DateOnly? awardedOnDate,
        DateTime? awardedAtUtc) => new()
    {
        Code = definition.Code,
        Name = definition.Name,
        Description = definition.Description,
        Earned = earned,
        AwardedOnDate = awardedOnDate,
        AwardedAtUtc = awardedAtUtc
    };

    private static PagedResult<AdminEngagementMemberResponse> Page(
        IReadOnlyList<AdminEngagementMemberResponse> items,
        int page,
        int pageSize) => new()
    {
        Items = items.Skip((page - 1) * pageSize).Take(pageSize).ToArray(),
        Page = page,
        PageSize = pageSize,
        TotalCount = items.Count
    };

    private static string BuildMessage(MemberGoalProgressResponse goal, int currentStreak)
    {
        if (goal.IsComplete)
        {
            return "Your monthly attendance goal is complete. Well done!";
        }

        if (currentStreak >= 7)
        {
            return $"You've maintained a {currentStreak}-day streak!";
        }

        if (goal.AttendanceDays > 0 && goal.RemainingDays > 0)
        {
            var visits = goal.RemainingDays == 1 ? "visit" : "visits";
            return $"{goal.RemainingDays} more {visits} to reach your monthly goal.";
        }

        if (goal.AttendanceDays > 0)
        {
            return $"Great start! You've visited {goal.AttendanceDays} days this month.";
        }

        return "Your next visit will start this month's attendance progress.";
    }
}
