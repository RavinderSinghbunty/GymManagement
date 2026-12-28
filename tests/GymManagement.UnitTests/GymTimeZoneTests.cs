using GymManagement.Domain;

namespace GymManagement.UnitTests;

public class GymTimeZoneTests
{
    [Fact]
    public void Uses_Asia_Kolkata()
    {
        Assert.Equal("Asia/Kolkata", GymTimeZone.IanaId);
        Assert.NotNull(GymTimeZone.Info);
    }
}
