namespace GymManagement.Domain.Engagement;

public static class MonthlyGoalCalculator
{
    public const int DefaultTargetDays = 12;
    public const int MinimumTargetDays = 1;
    public const int MaximumTargetDays = 31;

    public static bool IsValidTarget(int targetDays) =>
        targetDays is >= MinimumTargetDays and <= MaximumTargetDays;

    public static int CountedDays(int distinctAttendanceDays, int daysInMonth) =>
        Math.Clamp(distinctAttendanceDays, 0, daysInMonth);

    public static int RemainingDays(int countedDays, int targetDays) =>
        Math.Max(0, targetDays - countedDays);

    public static bool IsComplete(int countedDays, int targetDays) =>
        countedDays >= targetDays;

    public static int ProgressPercent(int countedDays, int targetDays)
    {
        if (targetDays <= 0)
        {
            return 0;
        }

        return Math.Clamp((int)Math.Round(countedDays * 100d / targetDays), 0, 100);
    }
}
