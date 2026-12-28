using GymManagement.Domain.Enums;
using GymManagement.Domain.Memberships;

namespace GymManagement.Domain.Attendance;

public static class AttendanceEligibility
{
    public static AttendanceEligibilityResult Evaluate(
        MemberAccountStatus accountStatus,
        IEnumerable<(DateOnly StartDate, DateOnly EndDate, SubscriptionStatus StoredStatus)> subscriptions,
        DateOnly today,
        bool allowExpiredMembership)
    {
        if (accountStatus != MemberAccountStatus.Active)
        {
            return AttendanceEligibilityResult.Rejected("This member account is inactive.");
        }

        var resolved = subscriptions
            .Select(x => SubscriptionCalendar.ResolveStatus(x.StartDate, x.EndDate, x.StoredStatus, today))
            .ToArray();

        if (resolved.Any(x => x == SubscriptionStatus.Active))
        {
            return AttendanceEligibilityResult.Allowed();
        }

        if (resolved.Any(x => x == SubscriptionStatus.Cancelled) &&
            subscriptions.Any(x =>
                SubscriptionCalendar.ResolveStatus(x.StartDate, x.EndDate, x.StoredStatus, today) == SubscriptionStatus.Cancelled &&
                x.StartDate <= today &&
                x.EndDate >= today))
        {
            return AttendanceEligibilityResult.Rejected("A cancelled subscription cannot be used for check-in.");
        }

        if (allowExpiredMembership && resolved.Any(x => x == SubscriptionStatus.Expired))
        {
            return AttendanceEligibilityResult.Allowed();
        }

        if (resolved.Any(x => x == SubscriptionStatus.Expired))
        {
            return AttendanceEligibilityResult.Rejected("This membership has expired.");
        }

        return AttendanceEligibilityResult.Rejected("A valid membership is required to check in.");
    }
}

public sealed class AttendanceEligibilityResult
{
    public bool IsAllowed { get; private init; }
    public string? Reason { get; private init; }

    public static AttendanceEligibilityResult Allowed() => new() { IsAllowed = true };

    public static AttendanceEligibilityResult Rejected(string reason) => new() { IsAllowed = false, Reason = reason };
}
