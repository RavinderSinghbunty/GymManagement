using GymManagement.Domain;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Memberships;

namespace GymManagement.UnitTests;

public class SubscriptionCalendarTests
{
    [Fact]
    public void Calculates_inclusive_day_and_month_end_dates()
    {
        Assert.Equal(new DateOnly(2026, 1, 30), SubscriptionCalendar.CalculateEndDate(new DateOnly(2026, 1, 1), 30, DurationUnit.Days));
        Assert.Equal(new DateOnly(2026, 2, 14), SubscriptionCalendar.CalculateEndDate(new DateOnly(2026, 1, 15), 1, DurationUnit.Months));
        Assert.Equal(new DateOnly(2026, 2, 27), SubscriptionCalendar.CalculateEndDate(new DateOnly(2026, 1, 31), 1, DurationUnit.Months));
    }

    [Theory]
    [InlineData("2026-03-10", "2026-03-01", "2026-03-31", SubscriptionStatus.Active, SubscriptionStatus.Active)]
    [InlineData("2026-02-28", "2026-03-01", "2026-03-31", SubscriptionStatus.Active, SubscriptionStatus.Scheduled)]
    [InlineData("2026-04-01", "2026-03-01", "2026-03-31", SubscriptionStatus.Active, SubscriptionStatus.Expired)]
    [InlineData("2026-03-10", "2026-03-01", "2026-03-31", SubscriptionStatus.Cancelled, SubscriptionStatus.Cancelled)]
    public void Resolves_status_from_gym_local_dates(
        string today,
        string start,
        string end,
        SubscriptionStatus stored,
        SubscriptionStatus expected)
    {
        var status = SubscriptionCalendar.ResolveStatus(
            DateOnly.Parse(start),
            DateOnly.Parse(end),
            stored,
            DateOnly.Parse(today));

        Assert.Equal(expected, status);
    }

    [Fact]
    public void Detects_overlapping_subscription_periods()
    {
        Assert.True(SubscriptionCalendar.Overlaps(
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 1, 31),
            new DateOnly(2026, 1, 31),
            new DateOnly(2026, 2, 15)));
        Assert.False(SubscriptionCalendar.Overlaps(
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 1, 31),
            new DateOnly(2026, 2, 1),
            new DateOnly(2026, 2, 28)));
    }

    [Fact]
    public void Gym_today_uses_Asia_Kolkata()
    {
        var expected = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, GymTimeZone.Info));
        Assert.Equal(expected, GymTimeZone.Today());
    }
}
