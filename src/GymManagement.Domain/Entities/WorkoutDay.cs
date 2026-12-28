using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class WorkoutDay
{
    public Guid Id { get; set; }
    public Guid WorkoutPlanVersionId { get; set; }
    public int DayNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public WorkoutDayType DayType { get; set; } = WorkoutDayType.Rest;

    public WorkoutPlanVersion WorkoutPlanVersion { get; set; } = null!;
    public ICollection<WorkoutDayExercise> Exercises { get; set; } = new List<WorkoutDayExercise>();
}
