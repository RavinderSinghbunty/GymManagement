using GymManagement.Application.Common;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Workouts;

namespace GymManagement.Application.Workouts;

public static class WorkoutSessionValidator
{
    public const int MaxNotesLength = 400;
    public const int MaxSkipReasonLength = 200;
    public const int MaxRequestIdLength = 80;

    public static void ValidateStart(StartWorkoutSessionRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.RequestId) && request.RequestId.Trim().Length > MaxRequestIdLength)
        {
            throw new AppValidationException(
                "The workout start request is invalid.",
                new Dictionary<string, string[]> { ["requestId"] = [$"Request ID cannot exceed {MaxRequestIdLength} characters."] });
        }
    }

    public static void ValidateSet(RecordWorkoutSetRequest request, ExerciseTargetType targetType, int setNumber, int targetSets)
    {
        var errors = new Dictionary<string, string[]>();
        if (setNumber < 1 || setNumber > targetSets)
        {
            errors["setNumber"] = ["Set number is not valid for this exercise."];
        }

        if (targetType == ExerciseTargetType.Repetitions)
        {
            if (!request.ActualRepetitions.HasValue)
            {
                errors["actualRepetitions"] = ["Record the repetitions completed for this set."];
            }
            else if (request.ActualRepetitions.Value is < WorkoutLimits.MinActualRepetitions or > WorkoutLimits.MaxActualRepetitions)
            {
                errors["actualRepetitions"] = [$"Repetitions must be between {WorkoutLimits.MinActualRepetitions} and {WorkoutLimits.MaxActualRepetitions}."];
            }

            if (request.ActualDurationSeconds.HasValue)
            {
                errors["actualDurationSeconds"] = ["This exercise is recorded in repetitions."];
            }
        }
        else
        {
            if (!request.ActualDurationSeconds.HasValue)
            {
                errors["actualDurationSeconds"] = ["Record the duration completed for this set."];
            }
            else if (request.ActualDurationSeconds.Value is < WorkoutLimits.MinActualDurationSeconds or > WorkoutLimits.MaxActualDurationSeconds)
            {
                errors["actualDurationSeconds"] = [$"Duration must be between {WorkoutLimits.MinActualDurationSeconds} and {WorkoutLimits.MaxActualDurationSeconds} seconds."];
            }

            if (request.ActualRepetitions.HasValue)
            {
                errors["actualRepetitions"] = ["This exercise is recorded as a duration."];
            }
        }

        if (request.WeightKg.HasValue)
        {
            if (request.WeightKg.Value < WorkoutLimits.MinWeightKg || request.WeightKg.Value > WorkoutLimits.MaxWeightKg)
            {
                errors["weightKg"] = [$"Weight must be between {WorkoutLimits.MinWeightKg} and {WorkoutLimits.MaxWeightKg} kg."];
            }
            else if (decimal.Round(request.WeightKg.Value, 2) != request.WeightKg.Value)
            {
                errors["weightKg"] = ["Weight can include at most two decimal places."];
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Notes) && request.Notes.Trim().Length > MaxNotesLength)
        {
            errors["notes"] = [$"Notes cannot exceed {MaxNotesLength} characters."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The set record is invalid.", errors);
        }
    }

    public static void ValidateSkip(SkipWorkoutExerciseRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.Reason) && request.Reason.Trim().Length > MaxSkipReasonLength)
        {
            throw new AppValidationException(
                "The skip request is invalid.",
                new Dictionary<string, string[]> { ["reason"] = [$"Reason cannot exceed {MaxSkipReasonLength} characters."] });
        }
    }

    public static void ValidateFinish(FinishWorkoutSessionRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.Notes) && request.Notes.Trim().Length > MaxNotesLength)
        {
            throw new AppValidationException(
                "The finish request is invalid.",
                new Dictionary<string, string[]> { ["notes"] = [$"Notes cannot exceed {MaxNotesLength} characters."] });
        }
    }

    public static void ValidateHistory(WorkoutHistoryQuery query)
    {
        var errors = new Dictionary<string, string[]>();
        if (query.Page < 1)
        {
            errors["page"] = ["Page must be 1 or greater."];
        }

        if (query.PageSize is < 1 or > 50)
        {
            errors["pageSize"] = ["Page size must be between 1 and 50."];
        }

        if (query.From.HasValue && query.To.HasValue && query.To.Value < query.From.Value)
        {
            errors["to"] = ["The end date cannot be before the start date."];
        }

        if (errors.Count > 0)
        {
            throw new AppValidationException("The workout history query is invalid.", errors);
        }
    }

    public static int? EstimateDurationSeconds(WorkoutDayResponse? day)
    {
        if (day is null || day.DayType != WorkoutDayType.Training || day.Exercises.Count == 0)
        {
            return null;
        }

        if (!day.Exercises.Any(x => x.TargetType == ExerciseTargetType.Duration && x.TargetDurationSeconds.HasValue))
        {
            return null;
        }

        var seconds = 0;
        foreach (var exercise in day.Exercises)
        {
            if (exercise.TargetType == ExerciseTargetType.Duration && exercise.TargetDurationSeconds.HasValue)
            {
                seconds += exercise.Sets * exercise.TargetDurationSeconds.Value;
            }

            seconds += Math.Max(exercise.Sets - 1, 0) * exercise.RestSeconds;
        }

        return seconds > 0 ? seconds : null;
    }
}
