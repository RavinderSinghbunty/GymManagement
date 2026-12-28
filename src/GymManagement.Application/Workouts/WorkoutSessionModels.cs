using GymManagement.Domain.Enums;

namespace GymManagement.Application.Workouts;

public sealed class MemberTodayWorkoutResponse
{
    public string State { get; set; } = "NoAssignment";
    public string Message { get; set; } = "You don't have an active workout plan yet.";
    public DateOnly WorkoutDate { get; set; }
    public string Weekday { get; set; } = string.Empty;
    public WorkoutAssignmentResponse? Assignment { get; set; }
    public string? PlanName { get; set; }
    public int? VersionNumber { get; set; }
    public WorkoutDayResponse? Today { get; set; }
    public int ExerciseCount { get; set; }
    public int? EstimatedDurationSeconds { get; set; }
    public bool CanStart { get; set; }
    public WorkoutSessionResponse? ActiveSession { get; set; }
    public WorkoutSessionResponse? CompletedSession { get; set; }
    public string SafetyReminder { get; set; } = "Use appropriate technique. Stop if you feel pain and seek qualified guidance where necessary.";
}

public sealed class StartWorkoutSessionRequest
{
    public string? RequestId { get; set; }
}

public sealed class RecordWorkoutSetRequest
{
    public int? ActualRepetitions { get; set; }
    public int? ActualDurationSeconds { get; set; }
    public decimal? WeightKg { get; set; }
    public bool IsCompleted { get; set; } = true;
    public string? Notes { get; set; }
    public DateTime? ExpectedUpdatedAtUtc { get; set; }
}

public sealed class SkipWorkoutExerciseRequest
{
    public string? Reason { get; set; }
}

public sealed class FinishWorkoutSessionRequest
{
    public string? Notes { get; set; }
}

public sealed class WorkoutHistoryQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed class WorkoutSessionResponse
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid WorkoutPlanVersionId { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public int VersionNumber { get; set; }
    public int DayNumber { get; set; }
    public string Weekday { get; set; } = string.Empty;
    public string WorkoutTitle { get; set; } = string.Empty;
    public DateOnly WorkoutDate { get; set; }
    public WorkoutSessionStatus Status { get; set; }
    public string DisplayStatus { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? AbandonedAtUtc { get; set; }
    public int? DurationSeconds { get; set; }
    public string? Notes { get; set; }
    public int CompletedExerciseCount { get; set; }
    public int SkippedExerciseCount { get; set; }
    public int IncompleteExerciseCount { get; set; }
    public int CompletedSetCount { get; set; }
    public IReadOnlyList<WorkoutSessionExerciseResponse> Exercises { get; set; } = [];
    public string SafetyReminder { get; set; } = "Use appropriate technique. Stop if you feel pain and seek qualified guidance where necessary.";
}

public sealed class WorkoutSessionExerciseResponse
{
    public Guid Id { get; set; }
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
    public WorkoutSessionExerciseStatus Status { get; set; }
    public string? SkipReason { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public IReadOnlyList<WorkoutSetLogResponse> Sets { get; set; } = [];
}

public sealed class WorkoutSetLogResponse
{
    public Guid Id { get; set; }
    public int SetNumber { get; set; }
    public ExerciseTargetType TargetType { get; set; }
    public int? ActualRepetitions { get; set; }
    public int? ActualDurationSeconds { get; set; }
    public decimal? WeightKg { get; set; }
    public bool IsCompleted { get; set; }
    public string? Notes { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class WorkoutHistoryItemResponse
{
    public Guid Id { get; set; }
    public DateOnly WorkoutDate { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public int VersionNumber { get; set; }
    public string WorkoutTitle { get; set; } = string.Empty;
    public WorkoutSessionStatus Status { get; set; }
    public string DisplayStatus { get; set; } = string.Empty;
    public int? DurationSeconds { get; set; }
    public int CompletedExerciseCount { get; set; }
    public int CompletedSetCount { get; set; }
}
