using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class WorkoutPlan
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public WorkoutPlanStatus Status { get; set; } = WorkoutPlanStatus.Draft;
    public int CurrentVersionNumber { get; set; } = 1;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<WorkoutPlanVersion> Versions { get; set; } = new List<WorkoutPlanVersion>();
    public ICollection<MemberWorkoutAssignment> Assignments { get; set; } = new List<MemberWorkoutAssignment>();
}
