using GymManagement.Application.Common;
using GymManagement.Domain;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Workouts;

namespace GymManagement.Application.Performance;

public static class WorkoutPerformanceValidator
{
    public const int DefaultHistoryPageSize = 10;
    public const int DefaultExercisePageSize = 20;
    public const int MaxPageSize = 50;
    public const int DefaultRangeDays = 90;
    public const int MaxCustomRangeDays = 1826;

    public static void ValidateExerciseList(WorkoutPerformanceExerciseListQuery query)
    {
        var errors = new Dictionary<string, string[]>();
        ValidatePaging(query.Page, query.PageSize, errors);
        if (errors.Count > 0)
        {
            throw new AppValidationException("The exercise performance query is invalid.", errors);
        }
    }

    public static ResolvedPerformanceRange ValidateDetail(WorkoutPerformanceDetailQuery query)
    {
        var errors = new Dictionary<string, string[]>();
        ValidatePaging(query.Page, query.PageSize, errors);

        WorkoutPerformanceMetric? metric = null;
        if (!string.IsNullOrWhiteSpace(query.Metric))
        {
            if (!Enum.TryParse<WorkoutPerformanceMetric>(query.Metric.Trim(), ignoreCase: true, out var parsed)
                || !Enum.IsDefined(parsed))
            {
                errors["metric"] = ["Choose weight, repetitions or duration."];
            }
            else
            {
                metric = parsed;
            }
        }

        if (query.TargetType.HasValue && !Enum.IsDefined(query.TargetType.Value))
        {
            errors["targetType"] = ["The target type is invalid."];
        }

        var range = ResolveRange(query, errors);
        if (errors.Count > 0)
        {
            throw new AppValidationException("The exercise performance query is invalid.", errors);
        }

        return range with { Metric = metric };
    }

    private static ResolvedPerformanceRange ResolveRange(
        WorkoutPerformanceDetailQuery query,
        Dictionary<string, string[]> errors)
    {
        var today = GymTimeZone.Today();
        var hasCustomDates = query.From.HasValue || query.To.HasValue;
        var rangeKey = string.IsNullOrWhiteSpace(query.Range) ? null : query.Range.Trim().ToLowerInvariant();

        if (rangeKey is not null && rangeKey is not ("30d" or "90d" or "365d" or "all"))
        {
            errors["range"] = ["Choose 30d, 90d, 365d or all."];
        }

        if (hasCustomDates)
        {
            var to = query.To ?? today;
            var from = query.From ?? to.AddDays(1 - DefaultRangeDays);
            if (from > to)
            {
                errors["to"] = ["The end date cannot be before the start date."];
            }

            if (to > today || from > today)
            {
                errors["to"] = ["Future dates are not available."];
            }

            if (to.DayNumber - from.DayNumber + 1 > MaxCustomRangeDays)
            {
                errors["from"] = [$"Choose a date range of {MaxCustomRangeDays} days or fewer."];
            }

            return new ResolvedPerformanceRange(from, to, "custom", false, null);
        }

        rangeKey ??= "90d";
        if (rangeKey == "all")
        {
            return new ResolvedPerformanceRange(null, today, "all", true, null);
        }

        var days = rangeKey switch
        {
            "30d" => 30,
            "365d" => 365,
            _ => DefaultRangeDays
        };
        return new ResolvedPerformanceRange(today.AddDays(1 - days), today, rangeKey, false, null);
    }

    private static void ValidatePaging(int page, int pageSize, Dictionary<string, string[]> errors)
    {
        if (page < 1)
        {
            errors["page"] = ["Page must be 1 or greater."];
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            errors["pageSize"] = [$"Page size must be between 1 and {MaxPageSize}."];
        }
    }
}

public sealed record ResolvedPerformanceRange(
    DateOnly? From,
    DateOnly To,
    string Range,
    bool AllHistory,
    WorkoutPerformanceMetric? Metric);
