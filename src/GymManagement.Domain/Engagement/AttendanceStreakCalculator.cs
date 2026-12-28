namespace GymManagement.Domain.Engagement;

public static class AttendanceStreakCalculator
{
    public static int CurrentStreak(IEnumerable<DateOnly> attendanceDates, DateOnly today)
    {
        var dates = attendanceDates as HashSet<DateOnly> ?? attendanceDates.ToHashSet();
        DateOnly cursor;
        if (dates.Contains(today))
        {
            cursor = today;
        }
        else if (dates.Contains(today.AddDays(-1)))
        {
            cursor = today.AddDays(-1);
        }
        else
        {
            return 0;
        }

        var streak = 0;
        while (dates.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        return streak;
    }

    public static int LongestStreak(IEnumerable<DateOnly> attendanceDates)
    {
        var ordered = attendanceDates.Distinct().OrderBy(x => x).ToArray();
        if (ordered.Length == 0)
        {
            return 0;
        }

        var longest = 1;
        var current = 1;
        for (var i = 1; i < ordered.Length; i++)
        {
            current = ordered[i] == ordered[i - 1].AddDays(1) ? current + 1 : 1;
            if (current > longest)
            {
                longest = current;
            }
        }

        return longest;
    }

    public static DateOnly? FirstDateReachingStreak(IEnumerable<DateOnly> attendanceDates, int requiredStreak)
    {
        if (requiredStreak <= 0)
        {
            return null;
        }

        var ordered = attendanceDates.Distinct().OrderBy(x => x).ToArray();
        var current = 0;
        DateOnly? previous = null;
        foreach (var date in ordered)
        {
            current = previous.HasValue && date == previous.Value.AddDays(1) ? current + 1 : 1;
            if (current >= requiredStreak)
            {
                return date;
            }

            previous = date;
        }

        return null;
    }
}
