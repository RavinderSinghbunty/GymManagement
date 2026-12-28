using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class MemberWorkoutAssignment
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public Guid WorkoutPlanId { get; set; }
    public Guid WorkoutPlanVersionId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? PlannedEndDate { get; set; }
    public WorkoutAssignmentStatus Status { get; set; } = WorkoutAssignmentStatus.Active;
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }

    public Member Member { get; set; } = null!;
    public WorkoutPlan WorkoutPlan { get; set; } = null!;
    public WorkoutPlanVersion WorkoutPlanVersion { get; set; } = null!;
}
