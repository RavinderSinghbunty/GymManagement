using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class MembershipPlan
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DurationValue { get; set; }
    public DurationUnit DurationUnit { get; set; }
    public decimal Price { get; set; }
    public MembershipPlanStatus Status { get; set; } = MembershipPlanStatus.Active;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<MemberSubscription> Subscriptions { get; set; } = new List<MemberSubscription>();
}
