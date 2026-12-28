using GymManagement.Application.Common;
using GymManagement.Application.Engagement;
using GymManagement.Domain;

namespace GymManagement.UnitTests;

public class EngagementValidatorTests
{
    [Fact]
    public void Defaults_to_the_current_gym_month()
    {
        var today = GymTimeZone.Today();
        var resolved = EngagementValidator.ResolveMonth(null, null, allowFuture: false);
        Assert.Equal(today.Year, resolved.Year);
        Assert.Equal(today.Month, resolved.Month);
    }

    [Fact]
    public void Rejects_future_months()
    {
        var next = GymTimeZone.Today().AddMonths(1);
        var exception = Assert.Throws<AppValidationException>(() =>
            EngagementValidator.ResolveMonth(next.Year, next.Month, allowFuture: false));
        Assert.Contains("month", exception.Errors.Keys);
    }

    [Fact]
    public void Accepts_leap_day_month()
    {
        var resolved = EngagementValidator.ResolveMonth(2024, 2, allowFuture: false);
        Assert.Equal(2024, resolved.Year);
        Assert.Equal(2, resolved.Month);
        Assert.Equal(29, DateTime.DaysInMonth(2024, 2));
    }

    [Fact]
    public void Rejects_invalid_month_numbers()
    {
        Assert.Throws<AppValidationException>(() => EngagementValidator.ResolveMonth(2026, 13, allowFuture: false));
    }
}
