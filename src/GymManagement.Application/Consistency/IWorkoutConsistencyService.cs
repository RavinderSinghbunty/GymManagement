namespace GymManagement.Application.Consistency;

public interface IWorkoutConsistencyService
{
    Task<MemberWorkoutConsistencyDashboardResponse> GetDashboardAsync(CancellationToken cancellationToken);
    Task<WeeklyWorkoutGoalResponse> GetWeeklyGoalAsync(CancellationToken cancellationToken);
    Task<WeeklyWorkoutGoalResponse> UpdateWeeklyGoalAsync(UpdateWeeklyWorkoutGoalRequest request, CancellationToken cancellationToken);
    Task<WorkoutConsistencyCalendarResponse> GetCalendarAsync(WorkoutConsistencyMonthQuery query, CancellationToken cancellationToken);
    Task<WorkoutAchievementsResponse> GetAchievementsAsync(CancellationToken cancellationToken);
    Task<WorkoutConsistencyInsightResponse> GetInsightsAsync(WorkoutConsistencyMonthQuery query, CancellationToken cancellationToken);
    Task<WorkoutStreakResponse> GetStreaksAsync(CancellationToken cancellationToken);
    Task TryReconcileAchievementsAsync(Guid memberId, CancellationToken cancellationToken);
    Task<AdminWorkoutConsistencyOverviewResponse> GetAdminOverviewAsync(AdminWorkoutConsistencyQuery query, CancellationToken cancellationToken);
    Task<MemberWorkoutConsistencyDashboardResponse> GetAdminMemberSummaryAsync(Guid memberId, CancellationToken cancellationToken);
}
