using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class WorkoutSetLog
{
    public Guid Id { get; set; }
    public Guid WorkoutSessionExerciseId { get; set; }
    public int SetNumber { get; set; }
    public ExerciseTargetType TargetType { get; set; }
    public int? ActualRepetitions { get; set; }
    public int? ActualDurationSeconds { get; set; }
    public decimal? WeightKg { get; set; }
    public bool IsCompleted { get; set; }
    public string? Notes { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public WorkoutSessionExercise WorkoutSessionExercise { get; set; } = null!;
}
