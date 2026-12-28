using GymManagement.Domain.Attendance;
using GymManagement.Domain.Enums;

namespace GymManagement.UnitTests;

public class AttendanceEligibilityTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);

    [Fact]
    public void Active_subscription_is_allowed()
    {
        var result = AttendanceEligibility.Evaluate(
            MemberAccountStatus.Active,
            [(Today.AddDays(-5), Today.AddDays(10), SubscriptionStatus.Active)],
            Today,
            false);

        Assert.True(result.IsAllowed);
    }

    [Fact]
    public void Inactive_member_is_rejected()
    {
        var result = AttendanceEligibility.Evaluate(
            MemberAccountStatus.Inactive,
            [(Today.AddDays(-5), Today.AddDays(10), SubscriptionStatus.Active)],
            Today,
            true);

        Assert.False(result.IsAllowed);
    }

    [Fact]
    public void Expired_membership_follows_policy()
    {
        var subscriptions = new[] { (Today.AddDays(-40), Today.AddDays(-1), SubscriptionStatus.Active) };
        Assert.False(AttendanceEligibility.Evaluate(MemberAccountStatus.Active, subscriptions, Today, false).IsAllowed);
        Assert.True(AttendanceEligibility.Evaluate(MemberAccountStatus.Active, subscriptions, Today, true).IsAllowed);
    }

    [Fact]
    public void Cancelled_subscription_is_rejected()
    {
        var result = AttendanceEligibility.Evaluate(
            MemberAccountStatus.Active,
            [(Today.AddDays(-5), Today.AddDays(10), SubscriptionStatus.Cancelled)],
            Today,
            true);

        Assert.False(result.IsAllowed);
    }

    [Fact]
    public void Gym_timezone_boundary_uses_local_date()
    {
        var lateUtc = new DateTime(2026, 12, 25, 18, 45, 0, DateTimeKind.Utc);
        Assert.Equal(new DateOnly(2026, 12, 26), GymManagement.Domain.GymTimeZone.ToLocalDate(lateUtc));
    }
}
