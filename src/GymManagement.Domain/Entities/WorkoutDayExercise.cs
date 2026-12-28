using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class WorkoutDayExercise
{
    public Guid Id { get; set; }
    public Guid WorkoutDayId { get; set; }
    public Guid ExerciseId { get; set; }
    public int DisplayOrder { get; set; }
    public int Sets { get; set; }
    public ExerciseTargetType TargetType { get; set; }
    public int? TargetRepetitions { get; set; }
    public int? TargetDurationSeconds { get; set; }
    public int RestSeconds { get; set; }
    public string? WeightGuidance { get; set; }
    public string? Instructions { get; set; }

    public WorkoutDay WorkoutDay { get; set; } = null!;
    public Exercise Exercise { get; set; } = null!;
}
