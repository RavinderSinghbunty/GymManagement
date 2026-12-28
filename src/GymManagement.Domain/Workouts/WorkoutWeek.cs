namespace GymManagement.Domain.Workouts;

public static class WorkoutWeek
{
    public static DateOnly Start(DateOnly date)
    {
        var offset = date.DayOfWeek == DayOfWeek.Sunday ? 6 : (int)date.DayOfWeek - 1;
        return date.AddDays(-offset);
    }

    public static DateOnly NextMonday(DateOnly today) => Start(today).AddDays(7);

    public static int DayNumber(DateOnly date) =>
        date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
}
