using GymManagement.Domain.Enums;

namespace GymManagement.Application.Exercises;

public sealed class ExerciseListQuery
{
    public string? Search { get; set; }
    public MuscleGroup? MuscleGroup { get; set; }
    public ExerciseCategory? Category { get; set; }
    public DifficultyLevel? Difficulty { get; set; }
    public bool? IsActive { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed class ExerciseUpsertRequest
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public MuscleGroup PrimaryMuscleGroup { get; set; }
    public IReadOnlyList<MuscleGroup> SecondaryMuscleGroups { get; set; } = [];
    public ExerciseCategory Category { get; set; }
    public EquipmentType Equipment { get; set; }
    public DifficultyLevel Difficulty { get; set; }
    public string Instructions { get; set; } = string.Empty;
    public string? BreathingGuidance { get; set; }
    public string? SafetyNotes { get; set; }
    public string? ImageUrl { get; set; }
    public string? VideoUrl { get; set; }
}

public sealed class ExerciseResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public MuscleGroup PrimaryMuscleGroup { get; set; }
    public IReadOnlyList<MuscleGroup> SecondaryMuscleGroups { get; set; } = [];
    public ExerciseCategory Category { get; set; }
    public EquipmentType Equipment { get; set; }
    public DifficultyLevel Difficulty { get; set; }
    public string Instructions { get; set; } = string.Empty;
    public string? BreathingGuidance { get; set; }
    public string? SafetyNotes { get; set; }
    public string? ImageUrl { get; set; }
    public string? VideoUrl { get; set; }
    public bool IsActive { get; set; }
    public bool IsReferenced { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
