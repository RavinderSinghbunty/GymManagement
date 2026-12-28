namespace GymManagement.Domain.Entities;

public class MemberWeeklyWorkoutGoal
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public DateOnly WeekStartDate { get; set; }
    public int TargetWorkouts { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public Member Member { get; set; } = null!;
}
