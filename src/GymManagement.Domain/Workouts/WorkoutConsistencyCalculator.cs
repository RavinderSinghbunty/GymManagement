namespace GymManagement.Domain.Workouts;

public sealed record WorkoutScheduleDay(DateOnly Date, bool HasAssignment, bool IsTrainingDay);

public static class WorkoutConsistencyCalculator
{
    public const int DefaultWeeklyTarget = 3;
    public const int MinWeeklyTarget = 2;
    public const int MaxWeeklyTarget = 6;

    public static int ResolveDefaultTarget(int? planWeeklyFrequency)
    {
        if (planWeeklyFrequency is >= MinWeeklyTarget and <= MaxWeeklyTarget)
        {
            return planWeeklyFrequency.Value;
        }

        if (planWeeklyFrequency == 1)
        {
            return MinWeeklyTarget;
        }

        if (planWeeklyFrequency >= 7)
        {
            return MaxWeeklyTarget;
        }

        return DefaultWeeklyTarget;
    }

    public static bool IsValidTarget(int target) =>
        target is >= MinWeeklyTarget and <= MaxWeeklyTarget;

    public static int CurrentStreak(
        IReadOnlySet<DateOnly> completedTrainingDates,
        IReadOnlyDictionary<DateOnly, WorkoutScheduleDay> schedule,
        DateOnly today)
    {
        var streak = 0;
        for (var date = today; date >= today.AddYears(-5); date = date.AddDays(-1))
        {
            if (!schedule.TryGetValue(date, out var day) || !day.HasAssignment || !day.IsTrainingDay)
            {
                continue;
            }

            if (completedTrainingDates.Contains(date))
            {
                streak++;
                continue;
            }

            if (date == today)
            {
                continue;
            }

            break;
        }

        return streak;
    }

    public static int LongestStreak(
        IReadOnlySet<DateOnly> completedTrainingDates,
        IReadOnlyList<WorkoutScheduleDay> schedule,
        DateOnly today)
    {
        var longest = 0;
        var current = 0;
        foreach (var day in schedule.OrderBy(x => x.Date))
        {
            if (day.Date > today || !day.HasAssignment || !day.IsTrainingDay)
            {
                continue;
            }

            if (completedTrainingDates.Contains(day.Date))
            {
                current++;
                if (current > longest)
                {
                    longest = current;
                }
            }
            else if (day.Date != today)
            {
                current = 0;
            }
        }

        return longest;
    }

    public static DateOnly? FirstDateReachingStreak(
        IReadOnlySet<DateOnly> completedTrainingDates,
        IReadOnlyList<WorkoutScheduleDay> schedule,
        int requiredStreak,
        DateOnly today)
    {
        if (requiredStreak <= 0)
        {
            return null;
        }

        var current = 0;
        foreach (var day in schedule.OrderBy(x => x.Date))
        {
            if (day.Date > today || !day.HasAssignment || !day.IsTrainingDay)
            {
                continue;
            }

            if (completedTrainingDates.Contains(day.Date))
            {
                current++;
                if (current >= requiredStreak)
                {
                    return day.Date;
                }
            }
            else if (day.Date != today)
            {
                current = 0;
            }
        }

        return null;
    }

    public static (int Completed, int Eligible, int Percent) Consistency(
        IReadOnlySet<DateOnly> completedTrainingDates,
        IEnumerable<WorkoutScheduleDay> schedule,
        DateOnly today)
    {
        var eligible = 0;
        var completed = 0;
        foreach (var day in schedule)
        {
            if (day.Date > today || !day.HasAssignment || !day.IsTrainingDay)
            {
                continue;
            }

            eligible++;
            if (completedTrainingDates.Contains(day.Date))
            {
                completed++;
            }
        }

        var percent = eligible == 0 ? 0 : (int)Math.Round(completed * 100d / eligible);
        return (completed, eligible, percent);
    }
}
