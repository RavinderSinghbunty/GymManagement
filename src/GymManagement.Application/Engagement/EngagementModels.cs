using GymManagement.Application.Common;
using GymManagement.Domain.Enums;

namespace GymManagement.Application.Engagement;

public sealed class MemberCalendarQuery
{
    public int? Year { get; set; }
    public int? Month { get; set; }
}

public sealed class MemberCalendarDayResponse
{
    public DateOnly Date { get; set; }
    public bool IsToday { get; set; }
    public bool IsFuture { get; set; }
    public bool Attended { get; set; }
    public DateTime? CheckInAtUtc { get; set; }
    public AttendanceMethod? Method { get; set; }
}

public sealed class MemberCalendarResponse
{
    public int Year { get; set; }
    public int Month { get; set; }
    public DateOnly Today { get; set; }
    public bool CanGoToNextMonth { get; set; }
    public int AttendanceCount { get; set; }
    public IReadOnlyList<MemberCalendarDayResponse> Days { get; set; } = [];
}

public sealed class MemberGoalProgressResponse
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int AttendanceDays { get; set; }
    public int TargetDays { get; set; }
    public int RemainingDays { get; set; }
    public int ProgressPercent { get; set; }
    public bool IsComplete { get; set; }
}

public sealed class MemberAchievementResponse
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool Earned { get; set; }
    public DateOnly? AwardedOnDate { get; set; }
    public DateTime? AwardedAtUtc { get; set; }
}

public sealed class MemberAchievementsResponse
{
    public IReadOnlyList<MemberAchievementResponse> Earned { get; set; } = [];
    public IReadOnlyList<MemberAchievementResponse> Upcoming { get; set; } = [];
}

public sealed class MemberEngagementSummaryResponse
{
    public int CurrentStreak { get; set; }
    public int LongestStreak { get; set; }
    public int CurrentMonthAttendanceCount { get; set; }
    public MemberGoalProgressResponse MonthlyGoal { get; set; } = new();
    public IReadOnlyList<MemberAchievementResponse> RecentAchievements { get; set; } = [];
    public MemberAchievementResponse? NextMilestone { get; set; }
    public string MotivationalMessage { get; set; } = string.Empty;
}

public sealed class AdminEngagementQuery
{
    public int? Year { get; set; }
    public int? Month { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public sealed class AdminEngagementMemberResponse
{
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public int AttendanceDays { get; set; }
    public int CurrentStreak { get; set; }
    public int LongestStreak { get; set; }
    public bool GoalAchieved { get; set; }
}

public sealed class AdminEngagementOverviewResponse
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int TargetDays { get; set; }
    public int MembersWithAttendance { get; set; }
    public decimal AverageAttendanceDaysPerActiveMember { get; set; }
    public int MembersWhoAchievedGoal { get; set; }
    public int MembersMaintainingStreak { get; set; }
    public required PagedResult<AdminEngagementMemberResponse> TopAttendanceMembers { get; init; }
    public required PagedResult<AdminEngagementMemberResponse> HighestStreakMembers { get; init; }
}
