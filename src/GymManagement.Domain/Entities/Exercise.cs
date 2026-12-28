using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class Exercise
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public MuscleGroup PrimaryMuscleGroup { get; set; }
    public string? SecondaryMuscleGroups { get; set; }
    public ExerciseCategory Category { get; set; }
    public EquipmentType Equipment { get; set; }
    public DifficultyLevel Difficulty { get; set; }
    public string Instructions { get; set; } = string.Empty;
    public string? BreathingGuidance { get; set; }
    public string? SafetyNotes { get; set; }
    public string? ImageUrl { get; set; }
    public string? VideoUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<WorkoutDayExercise> WorkoutDayExercises { get; set; } = new List<WorkoutDayExercise>();
}
