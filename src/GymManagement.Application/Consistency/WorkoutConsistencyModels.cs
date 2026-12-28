using GymManagement.Application.Common;

namespace GymManagement.Application.Consistency;

public sealed class UpdateWeeklyWorkoutGoalRequest
{
    public int TargetWorkouts { get; set; }
}

public sealed class WorkoutConsistencyMonthQuery
{
    public int? Year { get; set; }
    public int? Month { get; set; }
}

public sealed class WeeklyWorkoutGoalResponse
{
    public DateOnly WeekStartDate { get; set; }
    public DateOnly WeekEndDate { get; set; }
    public int TargetWorkouts { get; set; }
    public int CompletedWorkouts { get; set; }
    public int RemainingWorkouts { get; set; }
    public int ProgressPercent { get; set; }
    public bool GoalMet { get; set; }
    public int? PendingTargetWorkouts { get; set; }
    public DateOnly? PendingEffectiveFrom { get; set; }
}

public sealed class WorkoutStreakResponse
{
    public int CurrentStreak { get; set; }
    public int LongestStreak { get; set; }
}

public sealed class WorkoutAchievementResponse
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool Earned { get; set; }
    public DateOnly? AwardedOnDate { get; set; }
    public DateTime? AwardedAtUtc { get; set; }
    public int ProgressCurrent { get; set; }
    public int ProgressTarget { get; set; }
}

public sealed class WorkoutAchievementsResponse
{
    public IReadOnlyList<WorkoutAchievementResponse> Earned { get; set; } = [];
    public IReadOnlyList<WorkoutAchievementResponse> Upcoming { get; set; } = [];
    public WorkoutAchievementResponse? NextMilestone { get; set; }
    public IReadOnlyList<string> NewlyAwardedCodes { get; set; } = [];
}

public sealed class WorkoutConsistencyDayResponse
{
    public DateOnly Date { get; set; }
    public string State { get; set; } = "Unassigned";
    public bool IsToday { get; set; }
    public bool IsFuture { get; set; }
    public string? WorkoutTitle { get; set; }
    public string? SessionStatus { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public int CompletedExerciseCount { get; set; }
    public int CompletedSetCount { get; set; }
    public Guid? SessionId { get; set; }
}

public sealed class WorkoutConsistencyCalendarResponse
{
    public int Year { get; set; }
    public int Month { get; set; }
    public DateOnly Today { get; set; }
    public bool CanGoToNextMonth { get; set; }
    public int CompletedCount { get; set; }
    public IReadOnlyList<WorkoutConsistencyDayResponse> Days { get; set; } = [];
}

public sealed class WeeklyGoalHistoryItemResponse
{
    public DateOnly WeekStartDate { get; set; }
    public int TargetWorkouts { get; set; }
    public int CompletedWorkouts { get; set; }
    public bool GoalMet { get; set; }
}

public sealed class WorkoutConsistencyInsightResponse
{
    public int CompletedThisWeek { get; set; }
    public int CompletedThisMonth { get; set; }
    public int TotalCompletedWorkouts { get; set; }
    public int WeeksMeetingGoal { get; set; }
    public int MonthlyEligibleDays { get; set; }
    public int MonthlyCompletedDays { get; set; }
    public int MonthlyConsistencyPercent { get; set; }
    public string ConsistencyExplanation { get; set; } =
        "Consistency is completed scheduled training days divided by eligible scheduled training days. Rest days, unassigned days and future days are excluded. Partial or abandoned sessions do not count as completed.";
}

public sealed class MemberWorkoutConsistencyDashboardResponse
{
    public string TodayFocus { get; set; } = string.Empty;
    public string TodayState { get; set; } = string.Empty;
    public string NextAction { get; set; } = string.Empty;
    public string MotivationalMessage { get; set; } = string.Empty;
    public WeeklyWorkoutGoalResponse WeeklyGoal { get; set; } = new();
    public WorkoutStreakResponse Streaks { get; set; } = new();
    public WorkoutConsistencyInsightResponse Insights { get; set; } = new();
    public IReadOnlyList<WeeklyGoalHistoryItemResponse> RecentWeeks { get; set; } = [];
    public IReadOnlyList<WorkoutAchievementResponse> RecentAchievements { get; set; } = [];
    public WorkoutAchievementResponse? NextMilestone { get; set; }
    public IReadOnlyList<string> NewlyAwardedCodes { get; set; } = [];
}

public sealed class AdminWorkoutConsistencyQuery
{
    public int? Year { get; set; }
    public int? Month { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public sealed class AdminWorkoutConsistencyTrendPoint
{
    public DateOnly Date { get; set; }
    public int CompletedWorkouts { get; set; }
}

public sealed class AdminWorkoutConsistencyMemberResponse
{
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public int CompletedThisMonth { get; set; }
    public int WeeklyTarget { get; set; }
    public int CompletedThisWeek { get; set; }
    public bool WeeklyGoalMet { get; set; }
    public int CurrentStreak { get; set; }
    public int AchievementCount { get; set; }
}

public sealed class AdminWorkoutConsistencyOverviewResponse
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int CompletedWorkoutsThisMonth { get; set; }
    public int MembersMeetingWeeklyGoal { get; set; }
    public DateOnly WeeklyGoalWeekStartDate { get; set; }
    public DateOnly WeeklyGoalWeekEndDate { get; set; }
    public string WeeklyGoalPeriodDescription { get; set; } = string.Empty;
    public decimal AverageCompletedWorkoutsPerActiveMember { get; set; }
    public int MembersMaintainingStreak { get; set; }
    public int TotalAchievementsAwarded { get; set; }
    public IReadOnlyList<AdminWorkoutConsistencyTrendPoint> Trends { get; set; } = [];
    public required PagedResult<AdminWorkoutConsistencyMemberResponse> Members { get; init; }
}
