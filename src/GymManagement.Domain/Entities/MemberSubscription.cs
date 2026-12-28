using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class MemberSubscription
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public Guid MembershipPlanId { get; set; }
    public Guid? PreviousSubscriptionId { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal AgreedPrice { get; set; }
    public int DurationValue { get; set; }
    public DurationUnit DurationUnit { get; set; }
    public SubscriptionStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    public Member Member { get; set; } = null!;
    public MembershipPlan MembershipPlan { get; set; } = null!;
    public MemberSubscription? PreviousSubscription { get; set; }
    public MemberSubscription? NextSubscription { get; set; }
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
