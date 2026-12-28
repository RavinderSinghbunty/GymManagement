using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class WorkoutSession
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public Guid MemberWorkoutAssignmentId { get; set; }
    public Guid WorkoutPlanVersionId { get; set; }
    public Guid WorkoutDayId { get; set; }
    public int DayNumber { get; set; }
    public DateOnly WorkoutDate { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public int VersionNumber { get; set; }
    public string WorkoutTitle { get; set; } = string.Empty;
    public WorkoutSessionStatus Status { get; set; } = WorkoutSessionStatus.InProgress;
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? AbandonedAtUtc { get; set; }
    public int? DurationSeconds { get; set; }
    public string? Notes { get; set; }
    public string? StartRequestId { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Member Member { get; set; } = null!;
    public MemberWorkoutAssignment Assignment { get; set; } = null!;
    public WorkoutPlanVersion WorkoutPlanVersion { get; set; } = null!;
    public WorkoutDay WorkoutDay { get; set; } = null!;
    public ICollection<WorkoutSessionExercise> Exercises { get; set; } = new List<WorkoutSessionExercise>();
}
