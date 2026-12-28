using GymManagement.Domain.Enums;

namespace GymManagement.Application.Workouts;

public sealed class WorkoutPlanListQuery
{
    public string? Search { get; set; }
    public WorkoutPlanStatus? Status { get; set; }
    public DifficultyLevel? Difficulty { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed class WorkoutPlanUpsertRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public WorkoutObjective Objective { get; set; }
    public DifficultyLevel Difficulty { get; set; }
    public int DurationWeeks { get; set; } = 4;
    public int WeeklyFrequency { get; set; } = 3;
    public IReadOnlyList<WorkoutDayUpsertRequest> Days { get; set; } = [];
}

public sealed class WorkoutDayUpsertRequest
{
    public int DayNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public WorkoutDayType DayType { get; set; } = WorkoutDayType.Rest;
    public IReadOnlyList<WorkoutDayExerciseUpsertRequest> Exercises { get; set; } = [];
}

public sealed class WorkoutDayExerciseUpsertRequest
{
    public Guid ExerciseId { get; set; }
    public int DisplayOrder { get; set; }
    public int Sets { get; set; }
    public ExerciseTargetType TargetType { get; set; }
    public int? TargetRepetitions { get; set; }
    public int? TargetDurationSeconds { get; set; }
    public int RestSeconds { get; set; }
    public string? WeightGuidance { get; set; }
    public string? Instructions { get; set; }
}

public sealed class WorkoutPlanListItemResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public WorkoutPlanStatus Status { get; set; }
    public int CurrentVersionNumber { get; set; }
    public WorkoutPlanVersionStatus? CurrentVersionStatus { get; set; }
    public DifficultyLevel? Difficulty { get; set; }
    public WorkoutObjective? Objective { get; set; }
    public int ActiveAssignmentCount { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class WorkoutPlanDetailsResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public WorkoutPlanStatus Status { get; set; }
    public int CurrentVersionNumber { get; set; }
    public Guid? DraftVersionId { get; set; }
    public Guid? ActiveVersionId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public WorkoutPlanVersionResponse Version { get; set; } = new();
    public IReadOnlyList<WorkoutPlanVersionSummaryResponse> Versions { get; set; } = [];
}

public sealed class WorkoutPlanVersionSummaryResponse
{
    public Guid Id { get; set; }
    public int VersionNumber { get; set; }
    public WorkoutPlanVersionStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ActivatedAtUtc { get; set; }
}

public sealed class WorkoutPlanVersionResponse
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
    public WorkoutPlanVersionStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? ActivatedAtUtc { get; set; }
    public IReadOnlyList<WorkoutDayResponse> Days { get; set; } = [];
}

public sealed class WorkoutDayResponse
{
    public Guid Id { get; set; }
    public int DayNumber { get; set; }
    public string Weekday { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public WorkoutDayType DayType { get; set; }
    public IReadOnlyList<WorkoutDayExerciseResponse> Exercises { get; set; } = [];
}

public sealed class WorkoutDayExerciseResponse
{
    public Guid Id { get; set; }
    public Guid ExerciseId { get; set; }
    public string ExerciseName { get; set; } = string.Empty;
    public bool ExerciseIsActive { get; set; }
    public string Instructions { get; set; } = string.Empty;
    public string? SafetyNotes { get; set; }
    public int DisplayOrder { get; set; }
    public int Sets { get; set; }
    public ExerciseTargetType TargetType { get; set; }
    public int? TargetRepetitions { get; set; }
    public int? TargetDurationSeconds { get; set; }
    public int RestSeconds { get; set; }
    public string? WeightGuidance { get; set; }
    public string? ExerciseInstructions { get; set; }
    public string? ImageUrl { get; set; }
    public string? VideoUrl { get; set; }
}
