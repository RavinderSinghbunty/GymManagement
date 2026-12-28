namespace GymManagement.Domain.Engagement;

public static class AchievementCodes
{
    public const string FirstVisit = "FirstVisit";
    public const string Streak3 = "Streak3";
    public const string Streak7 = "Streak7";
    public const string Streak14 = "Streak14";
    public const string Streak30 = "Streak30";
    public const string Visits10 = "Visits10";
    public const string Visits25 = "Visits25";
    public const string Visits50 = "Visits50";
    public const string Visits100 = "Visits100";
    public const string MonthlyGoalAchieved = "MonthlyGoalAchieved";
}

public sealed record AchievementDefinition(
    string Code,
    string Name,
    string Description,
    int SortOrder);

public static class AchievementCatalog
{
    public static IReadOnlyList<AchievementDefinition> All { get; } =
    [
        new(AchievementCodes.FirstVisit, "First Visit", "Completed a first gym visit.", 1),
        new(AchievementCodes.Streak3, "3-Day Streak", "Attended three consecutive days.", 2),
        new(AchievementCodes.Streak7, "7-Day Streak", "Attended seven consecutive days.", 3),
        new(AchievementCodes.Streak14, "14-Day Streak", "Attended fourteen consecutive days.", 4),
        new(AchievementCodes.Streak30, "30-Day Streak", "Attended thirty consecutive days.", 5),
        new(AchievementCodes.Visits10, "10 Visits", "Attended on ten different days.", 6),
        new(AchievementCodes.Visits25, "25 Visits", "Attended on twenty-five different days.", 7),
        new(AchievementCodes.Visits50, "50 Visits", "Attended on fifty different days.", 8),
        new(AchievementCodes.Visits100, "100 Visits", "Attended on one hundred different days.", 9),
        new(AchievementCodes.MonthlyGoalAchieved, "Monthly Goal Achieved", "Reached a monthly attendance goal.", 10)
    ];

    public static AchievementDefinition Get(string code) =>
        All.First(x => x.Code == code);
}
