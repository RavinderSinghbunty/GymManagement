using GymManagement.Domain.Engagement;

namespace GymManagement.UnitTests;

public class AchievementCatalogTests
{
    [Fact]
    public void Catalog_contains_every_required_milestone()
    {
        var codes = AchievementCatalog.All.Select(x => x.Code).ToArray();
        Assert.Equal(
            [
                AchievementCodes.FirstVisit,
                AchievementCodes.Streak3,
                AchievementCodes.Streak7,
                AchievementCodes.Streak14,
                AchievementCodes.Streak30,
                AchievementCodes.Visits10,
                AchievementCodes.Visits25,
                AchievementCodes.Visits50,
                AchievementCodes.Visits100,
                AchievementCodes.MonthlyGoalAchieved
            ],
            codes);
    }
}
