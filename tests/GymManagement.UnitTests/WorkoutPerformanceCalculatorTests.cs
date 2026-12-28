using GymManagement.Application.Common;
using GymManagement.Application.Performance;
using GymManagement.Domain;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Workouts;

namespace GymManagement.UnitTests;

public class WorkoutPerformanceCalculatorTests
{
    [Fact]
    public void Highest_recorded_weight_ignores_null_and_keeps_zero()
    {
        var session = Guid.NewGuid();
        var sets = new[]
        {
            Sample(session, new DateOnly(2026, 4, 1), 1, reps: 8, weight: null),
            Sample(session, new DateOnly(2026, 4, 1), 2, reps: 8, weight: 0m),
            Sample(session, new DateOnly(2026, 4, 2), 1, reps: 6, weight: 40m)
        };

        var record = WorkoutPerformanceCalculator.HighestWeight(sets);
        Assert.NotNull(record);
        Assert.Equal(40m, record!.Value);
        Assert.Equal("kg", record.Unit);
        Assert.Equal(new DateOnly(2026, 4, 2), record.WorkoutDate);

        var zeroOnly = WorkoutPerformanceCalculator.HighestWeight(
        [
            Sample(session, new DateOnly(2026, 4, 1), 1, reps: 10, weight: 0m)
        ]);
        Assert.Equal(0m, zeroOnly?.Value);
        Assert.Null(WorkoutPerformanceCalculator.HighestWeight(
        [
            Sample(session, new DateOnly(2026, 4, 1), 1, reps: 10, weight: null)
        ]));
    }

    [Fact]
    public void Repetition_and_duration_records_exclude_zero_and_stay_separated()
    {
        var session = Guid.NewGuid();
        var sets = new[]
        {
            Sample(session, new DateOnly(2026, 4, 1), 1, reps: 0, weight: 20m),
            Sample(session, new DateOnly(2026, 4, 1), 2, reps: 12, weight: 20m),
            Sample(session, new DateOnly(2026, 4, 2), 1, duration: 0),
            Sample(session, new DateOnly(2026, 4, 2), 2, duration: 45)
        };

        Assert.Equal(12, WorkoutPerformanceCalculator.MostRepetitions(sets)?.Value);
        Assert.Equal(45, WorkoutPerformanceCalculator.LongestDuration(sets)?.Value);
        Assert.DoesNotContain(
            WorkoutPerformanceCalculator.RecordsFor(sets, ExerciseTargetType.Repetitions),
            x => x.MeasurementType == WorkoutPerformanceMetric.Duration);
        Assert.DoesNotContain(
            WorkoutPerformanceCalculator.RecordsFor(sets, ExerciseTargetType.Duration),
            x => x.MeasurementType == WorkoutPerformanceMetric.Repetitions);
    }

    [Fact]
    public void Tied_records_keep_the_earliest_date_then_set_number()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var record = WorkoutPerformanceCalculator.HighestWeight(
        [
            Sample(second, new DateOnly(2026, 4, 3), 1, reps: 5, weight: 50m),
            Sample(first, new DateOnly(2026, 4, 1), 2, reps: 5, weight: 50m),
            Sample(first, new DateOnly(2026, 4, 1), 1, reps: 5, weight: 50m)
        ]);

        Assert.Equal(first, record?.SessionId);
        Assert.Equal(new DateOnly(2026, 4, 1), record?.WorkoutDate);
        Assert.Equal(1, record?.SetNumber);
    }

    [Fact]
    public void Chart_points_omit_sessions_without_the_selected_measurement()
    {
        var withWeight = Guid.NewGuid();
        var withoutWeight = Guid.NewGuid();
        var points = WorkoutPerformanceCalculator.ChartPoints(
        [
            Sample(withWeight, new DateOnly(2026, 4, 1), 1, reps: 8, weight: 30m),
            Sample(withoutWeight, new DateOnly(2026, 4, 2), 1, reps: 10, weight: null)
        ],
        ExerciseTargetType.Repetitions,
        WorkoutPerformanceMetric.Weight);

        Assert.Single(points);
        Assert.Equal(withWeight, points[0].SessionId);
        Assert.Equal(30m, points[0].Value);
        Assert.DoesNotContain(points, x => x.Value == 0 && x.SessionId == withoutWeight);
    }

    [Fact]
    public void Chart_points_do_not_mix_repetition_and_duration_series()
    {
        var reps = Guid.NewGuid();
        var duration = Guid.NewGuid();
        var points = WorkoutPerformanceCalculator.ChartPoints(
        [
            Sample(reps, new DateOnly(2026, 4, 1), 1, reps: 10, weight: 25m),
            Sample(duration, new DateOnly(2026, 4, 2), 1, duration: 40)
        ],
        ExerciseTargetType.Repetitions,
        WorkoutPerformanceMetric.Repetitions);

        Assert.Single(points);
        Assert.Equal(reps, points[0].SessionId);
        Assert.Empty(WorkoutPerformanceCalculator.ChartPoints(
        [
            Sample(duration, new DateOnly(2026, 4, 2), 1, duration: 40)
        ],
        ExerciseTargetType.Duration,
        WorkoutPerformanceMetric.Repetitions));
    }

    private static WorkoutPerformanceSetSample Sample(
        Guid sessionId,
        DateOnly date,
        int setNumber,
        int? reps = null,
        int? duration = null,
        decimal? weight = null) =>
        new(
            sessionId,
            date,
            "Bench Press",
            duration.HasValue ? ExerciseTargetType.Duration : ExerciseTargetType.Repetitions,
            setNumber,
            reps,
            duration,
            weight);
}

public class WorkoutPerformanceValidatorTests
{
    [Fact]
    public void Default_range_uses_ninety_gym_local_days()
    {
        var resolved = WorkoutPerformanceValidator.ValidateDetail(new WorkoutPerformanceDetailQuery());
        var today = GymTimeZone.Today();
        Assert.Equal("90d", resolved.Range);
        Assert.Equal(today, resolved.To);
        Assert.Equal(today.AddDays(-89), resolved.From);
        Assert.False(resolved.AllHistory);
    }

    [Fact]
    public void Rejects_invalid_ranges_paging_and_future_dates()
    {
        var today = GymTimeZone.Today();
        Assert.Throws<GymManagement.Application.Common.AppValidationException>(() =>
            WorkoutPerformanceValidator.ValidateDetail(new WorkoutPerformanceDetailQuery { Range = "14d" }));
        Assert.Throws<AppValidationException>(() =>
            WorkoutPerformanceValidator.ValidateDetail(new WorkoutPerformanceDetailQuery { Page = 0 }));
        Assert.Throws<AppValidationException>(() =>
            WorkoutPerformanceValidator.ValidateDetail(new WorkoutPerformanceDetailQuery { PageSize = 51 }));
        Assert.Throws<AppValidationException>(() =>
            WorkoutPerformanceValidator.ValidateDetail(new WorkoutPerformanceDetailQuery
            {
                From = today.AddDays(1),
                To = today.AddDays(1)
            }));
        Assert.Throws<AppValidationException>(() =>
            WorkoutPerformanceValidator.ValidateDetail(new WorkoutPerformanceDetailQuery
            {
                From = today,
                To = today.AddDays(-1)
            }));
        Assert.Throws<AppValidationException>(() =>
            WorkoutPerformanceValidator.ValidateExerciseList(new WorkoutPerformanceExerciseListQuery { PageSize = 100 }));
    }

    [Fact]
    public void Custom_dates_and_supported_ranges_resolve_on_gym_local_today()
    {
        var today = GymTimeZone.Today();
        var custom = WorkoutPerformanceValidator.ValidateDetail(new WorkoutPerformanceDetailQuery
        {
            From = today.AddDays(-10),
            To = today
        });
        Assert.Equal("custom", custom.Range);
        Assert.Equal(today.AddDays(-10), custom.From);

        var month = WorkoutPerformanceValidator.ValidateDetail(new WorkoutPerformanceDetailQuery { Range = "30d" });
        Assert.Equal(today.AddDays(-29), month.From);

        var all = WorkoutPerformanceValidator.ValidateDetail(new WorkoutPerformanceDetailQuery { Range = "all" });
        Assert.True(all.AllHistory);
        Assert.Null(all.From);
        Assert.Equal(today, all.To);
    }

    [Fact]
    public void Gym_local_date_near_utc_midnight_uses_asia_kolkata()
    {
        var utcEvening = new DateTime(2026, 4, 1, 20, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateOnly(2026, 4, 2), GymTimeZone.ToLocalDate(utcEvening));
        Assert.Equal(new DateOnly(2026, 4, 1), GymTimeZone.ToLocalDate(new DateTime(2026, 4, 1, 10, 0, 0, DateTimeKind.Utc)));
    }
}
