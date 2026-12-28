using GymManagement.Application.Common;
using GymManagement.Application.Workouts;
using GymManagement.Domain.Enums;

namespace GymManagement.UnitTests;

public class WorkoutPlanValidatorTests
{
    [Fact]
    public void Accepts_complete_plan_with_rest_and_training_days()
    {
        WorkoutPlanValidator.Validate(CompletePlan(), requireCompleteStructure: true);
    }

    [Fact]
    public void Rejects_rest_day_with_exercises()
    {
        var request = CompletePlan();
        request.Days[1].Exercises =
        [
            ValidExercise(1)
        ];

        var exception = Assert.Throws<AppValidationException>(() =>
            WorkoutPlanValidator.Validate(request, requireCompleteStructure: true));
        Assert.Contains(exception.Errors.Keys, key => key.Contains(".exercises"));
    }

    [Fact]
    public void Rejects_training_day_without_exercises_when_complete()
    {
        var request = CompletePlan();
        request.Days[0].Exercises = [];

        var exception = Assert.Throws<AppValidationException>(() =>
            WorkoutPlanValidator.Validate(request, requireCompleteStructure: true));
        Assert.Contains(exception.Errors.Keys, key => key.Contains(".exercises"));
    }

    [Fact]
    public void Rejects_complete_plan_with_only_rest_days()
    {
        var request = CompletePlan();
        foreach (var day in request.Days)
        {
            day.DayType = WorkoutDayType.Rest;
            day.Exercises = [];
            day.Title = "Rest";
        }

        var exception = Assert.Throws<AppValidationException>(() =>
            WorkoutPlanValidator.Validate(request, requireCompleteStructure: true));
        Assert.True(exception.Errors.ContainsKey("days"));
    }

    [Fact]
    public void Rejects_invalid_sets_reps_duration_and_duplicate_order()
    {
        var request = CompletePlan();
        request.Days[0].Exercises =
        [
            new WorkoutDayExerciseUpsertRequest
            {
                ExerciseId = Guid.NewGuid(),
                DisplayOrder = 1,
                Sets = 0,
                TargetType = ExerciseTargetType.Repetitions,
                TargetRepetitions = 0,
                RestSeconds = -1
            },
            new WorkoutDayExerciseUpsertRequest
            {
                ExerciseId = Guid.NewGuid(),
                DisplayOrder = 1,
                Sets = 3,
                TargetType = ExerciseTargetType.Duration,
                TargetDurationSeconds = 2,
                RestSeconds = 30
            }
        ];

        var exception = Assert.Throws<AppValidationException>(() =>
            WorkoutPlanValidator.Validate(request, requireCompleteStructure: true));
        Assert.Contains(exception.Errors.Keys, key => key.Contains(".order") || key.Contains(".sets") || key.Contains(".target"));
    }

    private static WorkoutPlanUpsertRequest CompletePlan()
    {
        var days = Enumerable.Range(1, 7).Select(day => new WorkoutDayUpsertRequest
        {
            DayNumber = day,
            Title = day == 1 ? "Chest" : "Rest",
            DayType = day == 1 ? WorkoutDayType.Training : WorkoutDayType.Rest,
            Exercises = day == 1 ? [ValidExercise(1)] : []
        }).ToArray();

        return new WorkoutPlanUpsertRequest
        {
            Name = "Beginner Full Body",
            Objective = WorkoutObjective.GeneralFitness,
            Difficulty = DifficultyLevel.Beginner,
            DurationWeeks = 4,
            WeeklyFrequency = 3,
            Days = days
        };
    }

    private static WorkoutDayExerciseUpsertRequest ValidExercise(int order) => new()
    {
        ExerciseId = Guid.NewGuid(),
        DisplayOrder = order,
        Sets = 3,
        TargetType = ExerciseTargetType.Repetitions,
        TargetRepetitions = 12,
        RestSeconds = 60
    };
}
