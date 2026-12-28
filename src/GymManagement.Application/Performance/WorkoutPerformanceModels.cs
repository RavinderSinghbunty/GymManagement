using GymManagement.Application.Common;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Workouts;

namespace GymManagement.Application.Performance;

public sealed class WorkoutPerformanceExerciseListQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed class WorkoutPerformanceDetailQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Range { get; set; }
    public string? Metric { get; set; }
    public ExerciseTargetType? TargetType { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public sealed class WorkoutPerformanceHighlightResponse
{
    public ExerciseTargetType TargetType { get; set; }
    public int? ActualRepetitions { get; set; }
    public int? ActualDurationSeconds { get; set; }
    public decimal? WeightKg { get; set; }
    public DateOnly WorkoutDate { get; set; }
    public Guid SessionId { get; set; }
}

public sealed class WorkoutPerformanceExerciseListItemResponse
{
    public Guid ExerciseId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public IReadOnlyList<ExerciseTargetType> AvailableTargetTypes { get; set; } = [];
    public DateOnly LastPerformedDate { get; set; }
    public WorkoutPerformanceHighlightResponse? LastHighlight { get; set; }
}

public sealed class WorkoutPersonalRecordResponse
{
    public WorkoutPerformanceMetric MeasurementType { get; set; }
    public decimal Value { get; set; }
    public string Unit { get; set; } = string.Empty;
    public DateOnly WorkoutDate { get; set; }
    public string ExerciseName { get; set; } = string.Empty;
    public Guid SessionId { get; set; }
    public int SetNumber { get; set; }
    public ExerciseTargetType TargetType { get; set; }
}

public sealed class WorkoutPerformanceChartPointResponse
{
    public DateOnly WorkoutDate { get; set; }
    public Guid SessionId { get; set; }
    public decimal Value { get; set; }
    public string Unit { get; set; } = string.Empty;
    public ExerciseTargetType TargetType { get; set; }
    public WorkoutPerformanceMetric Metric { get; set; }
}

public sealed class WorkoutPerformanceSetResponse
{
    public int SetNumber { get; set; }
    public int? ActualRepetitions { get; set; }
    public int? ActualDurationSeconds { get; set; }
    public decimal? WeightKg { get; set; }
}

public sealed class WorkoutPerformanceSessionHistoryItemResponse
{
    public Guid SessionId { get; set; }
    public DateOnly WorkoutDate { get; set; }
    public string ExerciseName { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public int VersionNumber { get; set; }
    public string WorkoutTitle { get; set; } = string.Empty;
    public ExerciseTargetType TargetType { get; set; }
    public int TargetSets { get; set; }
    public int? TargetRepetitions { get; set; }
    public int? TargetDurationSeconds { get; set; }
    public IReadOnlyList<WorkoutPerformanceSetResponse> Sets { get; set; } = [];
}

public sealed class WorkoutPerformanceSeriesResponse
{
    public ExerciseTargetType TargetType { get; set; }
    public WorkoutPerformanceMetric Metric { get; set; }
    public IReadOnlyList<WorkoutPersonalRecordResponse> Records { get; set; } = [];
    public IReadOnlyList<WorkoutPerformanceChartPointResponse> ChartPoints { get; set; } = [];
}

public sealed class WorkoutPerformanceDetailResponse
{
    public Guid ExerciseId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public IReadOnlyList<ExerciseTargetType> AvailableTargetTypes { get; set; } = [];
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public string Range { get; set; } = "90d";
    public IReadOnlyList<WorkoutPerformanceSeriesResponse> Series { get; set; } = [];
    public required PagedResult<WorkoutPerformanceSessionHistoryItemResponse> History { get; init; }
}

public sealed class WorkoutPerformanceSummaryResponse
{
    public IReadOnlyList<WorkoutPerformanceExerciseListItemResponse> RecentlyPerformedExercises { get; set; } = [];
    public IReadOnlyList<WorkoutPerformanceHighlightResponse> RecentHighlights { get; set; } = [];
    public IReadOnlyList<WorkoutPersonalRecordResponse> PersonalRecords { get; set; } = [];
}
