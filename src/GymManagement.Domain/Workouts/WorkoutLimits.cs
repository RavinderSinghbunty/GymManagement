namespace GymManagement.Domain.Workouts;

public static class WorkoutLimits
{
    public const int MinSets = 1;
    public const int MaxSets = 20;
    public const int MinRepetitions = 1;
    public const int MaxRepetitions = 200;
    public const int MinDurationSeconds = 5;
    public const int MaxDurationSeconds = 7200;
    public const int MinRestSeconds = 0;
    public const int MaxRestSeconds = 600;
    public const int MinDurationWeeks = 1;
    public const int MaxDurationWeeks = 52;
    public const int MinWeeklyFrequency = 1;
    public const int MaxWeeklyFrequency = 7;
    public const int DaysPerWeek = 7;
    public const int MinActualRepetitions = 0;
    public const int MaxActualRepetitions = 200;
    public const int MinActualDurationSeconds = 0;
    public const int MaxActualDurationSeconds = 7200;
    public const decimal MinWeightKg = 0;
    public const decimal MaxWeightKg = 500;
    public const int MaxSessionDurationSeconds = 604800;
}
