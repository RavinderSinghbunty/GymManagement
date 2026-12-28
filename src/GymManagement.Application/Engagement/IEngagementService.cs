namespace GymManagement.Application.Engagement;

public interface IEngagementService
{
    Task<MemberCalendarResponse> GetMemberCalendarAsync(MemberCalendarQuery query, CancellationToken cancellationToken);
    Task<MemberEngagementSummaryResponse> GetMemberSummaryAsync(CancellationToken cancellationToken);
    Task<MemberGoalProgressResponse> GetMemberGoalAsync(MemberCalendarQuery query, CancellationToken cancellationToken);
    Task<MemberAchievementsResponse> GetMemberAchievementsAsync(CancellationToken cancellationToken);
    Task<AdminEngagementOverviewResponse> GetAdminOverviewAsync(AdminEngagementQuery query, CancellationToken cancellationToken);
    Task TryAwardAfterAttendanceAsync(Guid memberId, CancellationToken cancellationToken);
    Task ReconcileMemberAsync(Guid memberId, CancellationToken cancellationToken);
}
