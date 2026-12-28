using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class WorkoutSessionExercise
{
    public Guid Id { get; set; }
    public Guid WorkoutSessionId { get; set; }
    public Guid WorkoutDayExerciseId { get; set; }
    public Guid ExerciseId { get; set; }
    public int DisplayOrder { get; set; }
    public string ExerciseName { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string? ExerciseInstructions { get; set; }
    public string? SafetyNotes { get; set; }
    public string? ImageUrl { get; set; }
    public string? VideoUrl { get; set; }
    public int TargetSets { get; set; }
    public ExerciseTargetType TargetType { get; set; }
    public int? TargetRepetitions { get; set; }
    public int? TargetDurationSeconds { get; set; }
    public int RestSeconds { get; set; }
    public string? WeightGuidance { get; set; }
    public WorkoutSessionExerciseStatus Status { get; set; } = WorkoutSessionExerciseStatus.Pending;
    public string? SkipReason { get; set; }
    public DateTime? CompletedAtUtc { get; set; }

    public WorkoutSession WorkoutSession { get; set; } = null!;
    public WorkoutDayExercise WorkoutDayExercise { get; set; } = null!;
    public Exercise Exercise { get; set; } = null!;
    public ICollection<WorkoutSetLog> Sets { get; set; } = new List<WorkoutSetLog>();
}
