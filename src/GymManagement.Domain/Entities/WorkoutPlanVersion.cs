using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class WorkoutPlanVersion
{
    public Guid Id { get; set; }
    public Guid WorkoutPlanId { get; set; }
    public int VersionNumber { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public WorkoutObjective Objective { get; set; }
    public DifficultyLevel Difficulty { get; set; }
    public int DurationWeeks { get; set; }
    public int WeeklyFrequency { get; set; }
    public WorkoutPlanVersionStatus Status { get; set; } = WorkoutPlanVersionStatus.Draft;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? ActivatedAtUtc { get; set; }

    public WorkoutPlan WorkoutPlan { get; set; } = null!;
    public ICollection<WorkoutDay> Days { get; set; } = new List<WorkoutDay>();
    public ICollection<MemberWorkoutAssignment> Assignments { get; set; } = new List<MemberWorkoutAssignment>();
}
