using GymManagement.Application.Common;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Workouts;

namespace GymManagement.Application.Workouts;

public static class WorkoutPlanValidator
{
    private static readonly string[] Weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

    public static string WeekdayName(int dayNumber) =>
        dayNumber is >= 1 and <= 7 ? Weekdays[dayNumber - 1] : "Unknown";

    public static void Validate(WorkoutPlanUpsertRequest request, bool requireCompleteStructure)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length is < 2 or > 120)
        {
            errors["name"] = ["Plan name must be between 2 and 120 characters."];
        }

        if (!string.IsNullOrWhiteSpace(request.Description) && request.Description.Trim().Length > 500)
        {
            errors["description"] = ["Description cannot exceed 500 characters."];
        }

        if (!Enum.IsDefined(request.Objective))
        {
            errors["objective"] = ["Objective is invalid."];
        }

        if (!Enum.IsDefined(request.Difficulty))
        {
            errors["difficulty"] = ["Difficulty is invalid."];
        }

        if (request.DurationWeeks is < WorkoutLimits.MinDurationWeeks or > WorkoutLimits.MaxDurationWeeks)
        {
            errors["durationWeeks"] = [$"Duration must be between {WorkoutLimits.MinDurationWeeks} and {WorkoutLimits.MaxDurationWeeks} weeks."];
        }

        if (request.WeeklyFrequency is < WorkoutLimits.MinWeeklyFrequency or > WorkoutLimits.MaxWeeklyFrequency)
        {
            errors["weeklyFrequency"] = [$"Weekly frequency must be between {WorkoutLimits.MinWeeklyFrequency} and {WorkoutLimits.MaxWeeklyFrequency}."];
        }

        ValidateDays(request.Days, requireCompleteStructure, errors);

        if (errors.Count > 0)
        {
            throw new AppValidationException("The workout plan details are invalid.", errors);
        }
    }

    public static void ValidateQuery(WorkoutPlanListQuery query)
    {
        var errors = new Dictionary<string, string[]>();
        if (query.Page < 1)
        {
            errors["page"] = ["Page must be 1 or greater."];
        }

        if (query.PageSize is < 1 or > 100)
        {
            errors["pageSize"] = ["Page size must be between 1 and 100."];
        }

        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
        {
            errors["status"] = ["Plan status is invalid."];
        }

        if (query.Difficulty.HasValue && !Enum.IsDefined(query.Difficulty.Value))
        {
            errors["difficulty"] = ["Difficulty is invalid."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The workout plan list query is invalid.", errors);
        }
    }

    private static void ValidateDays(
        IReadOnlyList<WorkoutDayUpsertRequest> days,
        bool requireCompleteStructure,
        Dictionary<string, string[]> errors)
    {
        if (requireCompleteStructure && days.Count != WorkoutLimits.DaysPerWeek)
        {
            errors["days"] = ["A complete plan must include Monday to Sunday."];
            return;
        }

        if (requireCompleteStructure && days.All(x => x.DayType != WorkoutDayType.Training))
        {
            errors["days"] = ["A complete plan must include at least one training day."];
        }

        if (days.Select(x => x.DayNumber).Distinct().Count() != days.Count)
        {
            errors["days"] = ["Each weekday can appear only once."];
        }

        foreach (var day in days)
        {
            var key = $"days[{day.DayNumber}]";
            if (day.DayNumber is < 1 or > 7)
            {
                errors[key] = ["Day number must be between 1 and 7."];
                continue;
            }

            if (string.IsNullOrWhiteSpace(day.Title) || day.Title.Trim().Length > 80)
            {
                errors[$"{key}.title"] = ["Workout title is required and cannot exceed 80 characters."];
            }

            if (!string.IsNullOrWhiteSpace(day.Description) && day.Description.Trim().Length > 400)
            {
                errors[$"{key}.description"] = ["Day description cannot exceed 400 characters."];
            }

            if (!Enum.IsDefined(day.DayType))
            {
                errors[$"{key}.dayType"] = ["Workout type is invalid."];
            }

            if (day.DayType == WorkoutDayType.Rest && day.Exercises.Count > 0)
            {
                errors[$"{key}.exercises"] = ["A rest day cannot contain exercises."];
            }

            if (requireCompleteStructure && day.DayType == WorkoutDayType.Training && day.Exercises.Count == 0)
            {
                errors[$"{key}.exercises"] = ["A training day must contain at least one exercise."];
            }

            if (day.Exercises.Select(x => x.DisplayOrder).Distinct().Count() != day.Exercises.Count)
            {
                errors[$"{key}.order"] = ["Exercise order must be unique for the day."];
            }

            foreach (var exercise in day.Exercises)
            {
                ValidateExercise(exercise, $"{key}.exercises[{exercise.DisplayOrder}]", errors);
            }
        }
    }

    private static void ValidateExercise(
        WorkoutDayExerciseUpsertRequest exercise,
        string key,
        Dictionary<string, string[]> errors)
    {
        if (exercise.ExerciseId == Guid.Empty)
        {
            errors[$"{key}.exerciseId"] = ["Select an exercise."];
        }

        if (exercise.DisplayOrder < 1)
        {
            errors[$"{key}.displayOrder"] = ["Display order must be 1 or greater."];
        }

        if (exercise.Sets is < WorkoutLimits.MinSets or > WorkoutLimits.MaxSets)
        {
            errors[$"{key}.sets"] = [$"Sets must be between {WorkoutLimits.MinSets} and {WorkoutLimits.MaxSets}."];
        }

        if (!Enum.IsDefined(exercise.TargetType))
        {
            errors[$"{key}.targetType"] = ["Target type is invalid."];
        }
        else if (exercise.TargetType == ExerciseTargetType.Repetitions)
        {
            if (exercise.TargetRepetitions is null or < WorkoutLimits.MinRepetitions or > WorkoutLimits.MaxRepetitions)
            {
                errors[$"{key}.targetRepetitions"] = [$"Repetitions must be between {WorkoutLimits.MinRepetitions} and {WorkoutLimits.MaxRepetitions}."];
            }
        }
        else if (exercise.TargetDurationSeconds is null or < WorkoutLimits.MinDurationSeconds or > WorkoutLimits.MaxDurationSeconds)
        {
            errors[$"{key}.targetDurationSeconds"] = [$"Duration must be between {WorkoutLimits.MinDurationSeconds} and {WorkoutLimits.MaxDurationSeconds} seconds."];
        }

        if (exercise.RestSeconds is < WorkoutLimits.MinRestSeconds or > WorkoutLimits.MaxRestSeconds)
        {
            errors[$"{key}.restSeconds"] = [$"Rest must be between {WorkoutLimits.MinRestSeconds} and {WorkoutLimits.MaxRestSeconds} seconds."];
        }

        if (!string.IsNullOrWhiteSpace(exercise.WeightGuidance) && exercise.WeightGuidance.Trim().Length > 120)
        {
            errors[$"{key}.weightGuidance"] = ["Weight guidance cannot exceed 120 characters."];
        }

        if (!string.IsNullOrWhiteSpace(exercise.Instructions) && exercise.Instructions.Trim().Length > 500)
        {
            errors[$"{key}.instructions"] = ["Exercise instructions cannot exceed 500 characters."];
        }
    }
}
