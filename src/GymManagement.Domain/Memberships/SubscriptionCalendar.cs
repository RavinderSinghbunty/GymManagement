using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Memberships;

public static class SubscriptionCalendar
{
    public static DateOnly CalculateEndDate(DateOnly startDate, int durationValue, DurationUnit durationUnit)
    {
        if (durationValue < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(durationValue), "Duration must be at least 1.");
        }

        return durationUnit switch
        {
            DurationUnit.Days => startDate.AddDays(durationValue - 1),
            DurationUnit.Months => startDate.AddMonths(durationValue).AddDays(-1),
            _ => throw new ArgumentOutOfRangeException(nameof(durationUnit), "Duration unit is invalid.")
        };
    }

    public static SubscriptionStatus ResolveStatus(
        DateOnly startDate,
        DateOnly endDate,
        SubscriptionStatus storedStatus,
        DateOnly today)
    {
        if (storedStatus == SubscriptionStatus.Cancelled)
        {
            return SubscriptionStatus.Cancelled;
        }

        if (today < startDate)
        {
            return SubscriptionStatus.Scheduled;
        }

        if (today > endDate)
        {
            return SubscriptionStatus.Expired;
        }

        return SubscriptionStatus.Active;
    }

    public static bool Overlaps(DateOnly startA, DateOnly endA, DateOnly startB, DateOnly endB) =>
        startA <= endB && startB <= endA;
}
