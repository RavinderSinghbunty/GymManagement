namespace GymManagement.Domain.Workouts;

public static class WorkoutAchievementCodes
{
    public const string FirstWorkout = "FirstWorkout";
    public const string GettingStarted = "GettingStarted";
    public const string BuildingDiscipline = "BuildingDiscipline";
    public const string ConsistencyBuilder = "ConsistencyBuilder";
    public const string FitnessHabit = "FitnessHabit";
    public const string DedicatedMember = "DedicatedMember";
    public const string StrongCommitment = "StrongCommitment";
    public const string FitnessChampion = "FitnessChampion";
    public const string Consistency3 = "Consistency3";
    public const string Consistency7 = "Consistency7";
    public const string Consistency14 = "Consistency14";
    public const string Consistency30 = "Consistency30";
}

public sealed record WorkoutAchievementDefinition(
    string Code,
    string Name,
    string Description,
    int SortOrder,
    int? RequiredCompletedWorkouts,
    int? RequiredStreak);

public static class WorkoutAchievementCatalog
{
    public static readonly IReadOnlyList<WorkoutAchievementDefinition> All =
    [
        new(WorkoutAchievementCodes.FirstWorkout, "First Workout", "Completed a first planned workout.", 1, 1, null),
        new(WorkoutAchievementCodes.GettingStarted, "Getting Started", "Completed 5 workouts.", 2, 5, null),
        new(WorkoutAchievementCodes.BuildingDiscipline, "Building Discipline", "Completed 10 workouts.", 3, 10, null),
        new(WorkoutAchievementCodes.ConsistencyBuilder, "Consistency Builder", "Completed 25 workouts.", 4, 25, null),
        new(WorkoutAchievementCodes.FitnessHabit, "Fitness Habit", "Completed 50 workouts.", 5, 50, null),
        new(WorkoutAchievementCodes.DedicatedMember, "Dedicated Member", "Completed 100 workouts.", 6, 100, null),
        new(WorkoutAchievementCodes.StrongCommitment, "Strong Commitment", "Completed 150 workouts.", 7, 150, null),
        new(WorkoutAchievementCodes.FitnessChampion, "Fitness Champion", "Completed 200 workouts.", 8, 200, null),
        new(WorkoutAchievementCodes.Consistency3, "3-Day Consistency", "Completed 3 consecutive scheduled training days.", 9, null, 3),
        new(WorkoutAchievementCodes.Consistency7, "7-Day Consistency", "Completed 7 consecutive scheduled training days.", 10, null, 7),
        new(WorkoutAchievementCodes.Consistency14, "14-Day Consistency", "Completed 14 consecutive scheduled training days.", 11, null, 14),
        new(WorkoutAchievementCodes.Consistency30, "30-Day Consistency", "Completed 30 consecutive scheduled training days.", 12, null, 30)
    ];
}
