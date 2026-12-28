using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Workouts;

public enum WorkoutPerformanceMetric
{
    Weight = 1,
    Repetitions = 2,
    Duration = 3
}

public sealed record WorkoutPerformanceSetSample(
    Guid SessionId,
    DateOnly WorkoutDate,
    string ExerciseName,
    ExerciseTargetType TargetType,
    int SetNumber,
    int? ActualRepetitions,
    int? ActualDurationSeconds,
    decimal? WeightKg);

public sealed record WorkoutPerformanceRecordResult(
    WorkoutPerformanceMetric MeasurementType,
    decimal Value,
    string Unit,
    DateOnly WorkoutDate,
    string ExerciseName,
    Guid SessionId,
    int SetNumber,
    ExerciseTargetType TargetType);

public sealed record WorkoutPerformanceChartPoint(
    DateOnly WorkoutDate,
    Guid SessionId,
    decimal Value,
    string Unit,
    ExerciseTargetType TargetType,
    WorkoutPerformanceMetric Metric);

public static class WorkoutPerformanceCalculator
{
    public static WorkoutPerformanceRecordResult? HighestWeight(IEnumerable<WorkoutPerformanceSetSample> sets) =>
        SelectRecord(
            sets.Where(x => x.WeightKg.HasValue),
            WorkoutPerformanceMetric.Weight,
            "kg",
            x => x.WeightKg!.Value);

    public static WorkoutPerformanceRecordResult? MostRepetitions(IEnumerable<WorkoutPerformanceSetSample> sets) =>
        SelectRecord(
            sets.Where(x => x.TargetType == ExerciseTargetType.Repetitions && x.ActualRepetitions is > 0),
            WorkoutPerformanceMetric.Repetitions,
            "reps",
            x => x.ActualRepetitions!.Value);

    public static WorkoutPerformanceRecordResult? LongestDuration(IEnumerable<WorkoutPerformanceSetSample> sets) =>
        SelectRecord(
            sets.Where(x => x.TargetType == ExerciseTargetType.Duration && x.ActualDurationSeconds is > 0),
            WorkoutPerformanceMetric.Duration,
            "seconds",
            x => x.ActualDurationSeconds!.Value);

    public static IReadOnlyList<WorkoutPerformanceRecordResult> RecordsFor(
        IEnumerable<WorkoutPerformanceSetSample> sets,
        ExerciseTargetType targetType)
    {
        var typed = sets.Where(x => x.TargetType == targetType).ToArray();
        var records = new List<WorkoutPerformanceRecordResult>();
        if (targetType == ExerciseTargetType.Repetitions)
        {
            AddIfPresent(records, MostRepetitions(typed));
            AddIfPresent(records, HighestWeight(typed));
        }
        else
        {
            AddIfPresent(records, LongestDuration(typed));
            AddIfPresent(records, HighestWeight(typed));
        }

        return records;
    }

    public static WorkoutPerformanceMetric DefaultMetric(
        ExerciseTargetType targetType,
        IEnumerable<WorkoutPerformanceSetSample> sets)
    {
        if (targetType == ExerciseTargetType.Duration)
        {
            return WorkoutPerformanceMetric.Duration;
        }

        return sets.Any(x => x.TargetType == ExerciseTargetType.Repetitions && x.WeightKg.HasValue)
            ? WorkoutPerformanceMetric.Weight
            : WorkoutPerformanceMetric.Repetitions;
    }

    public static bool MetricApplies(ExerciseTargetType targetType, WorkoutPerformanceMetric metric) =>
        metric switch
        {
            WorkoutPerformanceMetric.Weight => true,
            WorkoutPerformanceMetric.Repetitions => targetType == ExerciseTargetType.Repetitions,
            WorkoutPerformanceMetric.Duration => targetType == ExerciseTargetType.Duration,
            _ => false
        };

    public static IReadOnlyList<WorkoutPerformanceChartPoint> ChartPoints(
        IEnumerable<WorkoutPerformanceSetSample> sets,
        ExerciseTargetType targetType,
        WorkoutPerformanceMetric metric)
    {
        if (!MetricApplies(targetType, metric))
        {
            return [];
        }

        return sets
            .Where(x => x.TargetType == targetType)
            .GroupBy(x => x.SessionId)
            .Select(group => BestPoint(group, metric))
            .Where(point => point is not null)
            .Select(point => point!)
            .OrderBy(point => point.WorkoutDate)
            .ThenBy(point => point.SessionId)
            .ToArray();
    }

    public static WorkoutPerformanceSetSample? BestHighlightSet(
        IEnumerable<WorkoutPerformanceSetSample> sets,
        ExerciseTargetType targetType)
    {
        var typed = sets.Where(x => x.TargetType == targetType).ToArray();
        if (typed.Length == 0)
        {
            return null;
        }

        var metric = DefaultMetric(targetType, typed);
        return typed
            .Select(sample => new { Sample = sample, Value = MetricValue(sample, metric) })
            .Where(x => x.Value.HasValue)
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Sample.SetNumber)
            .Select(x => x.Sample)
            .FirstOrDefault()
            ?? typed.OrderBy(x => x.SetNumber).First();
    }

    public static decimal? MetricValue(WorkoutPerformanceSetSample sample, WorkoutPerformanceMetric metric) =>
        metric switch
        {
            WorkoutPerformanceMetric.Weight => sample.WeightKg,
            WorkoutPerformanceMetric.Repetitions when sample.TargetType == ExerciseTargetType.Repetitions
                && sample.ActualRepetitions is > 0 => sample.ActualRepetitions,
            WorkoutPerformanceMetric.Duration when sample.TargetType == ExerciseTargetType.Duration
                && sample.ActualDurationSeconds is > 0 => sample.ActualDurationSeconds,
            _ => null
        };

    public static string UnitFor(WorkoutPerformanceMetric metric) =>
        metric switch
        {
            WorkoutPerformanceMetric.Weight => "kg",
            WorkoutPerformanceMetric.Repetitions => "reps",
            WorkoutPerformanceMetric.Duration => "seconds",
            _ => string.Empty
        };

    private static WorkoutPerformanceChartPoint? BestPoint(
        IEnumerable<WorkoutPerformanceSetSample> sessionSets,
        WorkoutPerformanceMetric metric)
    {
        var best = sessionSets
            .Select(sample => new { Sample = sample, Value = MetricValue(sample, metric) })
            .Where(x => x.Value.HasValue)
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Sample.SetNumber)
            .FirstOrDefault();
        if (best is null)
        {
            return null;
        }

        return new WorkoutPerformanceChartPoint(
            best.Sample.WorkoutDate,
            best.Sample.SessionId,
            best.Value!.Value,
            UnitFor(metric),
            best.Sample.TargetType,
            metric);
    }

    private static WorkoutPerformanceRecordResult? SelectRecord(
        IEnumerable<WorkoutPerformanceSetSample> candidates,
        WorkoutPerformanceMetric metric,
        string unit,
        Func<WorkoutPerformanceSetSample, decimal> valueSelector)
    {
        var winner = candidates
            .OrderByDescending(valueSelector)
            .ThenBy(x => x.WorkoutDate)
            .ThenBy(x => x.SetNumber)
            .ThenBy(x => x.SessionId)
            .FirstOrDefault();
        if (winner is null)
        {
            return null;
        }

        return new WorkoutPerformanceRecordResult(
            metric,
            valueSelector(winner),
            unit,
            winner.WorkoutDate,
            winner.ExerciseName,
            winner.SessionId,
            winner.SetNumber,
            winner.TargetType);
    }

    private static void AddIfPresent(List<WorkoutPerformanceRecordResult> records, WorkoutPerformanceRecordResult? record)
    {
        if (record is not null)
        {
            records.Add(record);
        }
    }
}
