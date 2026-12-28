using GymManagement.Application.Common;
using GymManagement.Application.Workouts;
using GymManagement.Domain.Enums;

namespace GymManagement.UnitTests;

public class WorkoutSessionValidatorTests
{
    [Fact]
    public void Accepts_valid_repetition_and_duration_sets()
    {
        WorkoutSessionValidator.ValidateSet(new RecordWorkoutSetRequest
        {
            ActualRepetitions = 10,
            WeightKg = 22.5m,
            IsCompleted = true
        }, ExerciseTargetType.Repetitions, 1, 3);

        WorkoutSessionValidator.ValidateSet(new RecordWorkoutSetRequest
        {
            ActualDurationSeconds = 25,
            IsCompleted = true
        }, ExerciseTargetType.Duration, 2, 3);
    }

    [Fact]
    public void Rejects_negative_excessive_and_invalid_set_values()
    {
        var negative = Assert.Throws<AppValidationException>(() =>
            WorkoutSessionValidator.ValidateSet(new RecordWorkoutSetRequest { ActualRepetitions = -1 }, ExerciseTargetType.Repetitions, 1, 3));
        Assert.True(negative.Errors.ContainsKey("actualRepetitions"));

        var excessive = Assert.Throws<AppValidationException>(() =>
            WorkoutSessionValidator.ValidateSet(new RecordWorkoutSetRequest { ActualDurationSeconds = 8000 }, ExerciseTargetType.Duration, 1, 3));
        Assert.True(excessive.Errors.ContainsKey("actualDurationSeconds"));

        var weight = Assert.Throws<AppValidationException>(() =>
            WorkoutSessionValidator.ValidateSet(new RecordWorkoutSetRequest { ActualRepetitions = 8, WeightKg = -1 }, ExerciseTargetType.Repetitions, 1, 3));
        Assert.True(weight.Errors.ContainsKey("weightKg"));

        var setNumber = Assert.Throws<AppValidationException>(() =>
            WorkoutSessionValidator.ValidateSet(new RecordWorkoutSetRequest { ActualRepetitions = 8 }, ExerciseTargetType.Repetitions, 4, 3));
        Assert.True(setNumber.Errors.ContainsKey("setNumber"));
    }

    [Fact]
    public void Estimates_duration_only_from_plan_duration_and_rest_data()
    {
        var durationDay = new WorkoutDayResponse
        {
            DayType = WorkoutDayType.Training,
            Exercises =
            [
                new WorkoutDayExerciseResponse { Sets = 3, TargetType = ExerciseTargetType.Duration, TargetDurationSeconds = 30, RestSeconds = 60 },
                new WorkoutDayExerciseResponse { Sets = 1, TargetType = ExerciseTargetType.Duration, TargetDurationSeconds = 900, RestSeconds = 60 }
            ]
        };
        Assert.Equal(1110, WorkoutSessionValidator.EstimateDurationSeconds(durationDay));

        var repsOnly = new WorkoutDayResponse
        {
            DayType = WorkoutDayType.Training,
            Exercises = [new WorkoutDayExerciseResponse { Sets = 3, TargetType = ExerciseTargetType.Repetitions, TargetRepetitions = 12, RestSeconds = 60 }]
        };
        Assert.Null(WorkoutSessionValidator.EstimateDurationSeconds(repsOnly));
    }
}
