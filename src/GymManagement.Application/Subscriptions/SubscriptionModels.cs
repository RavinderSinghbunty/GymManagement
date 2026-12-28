using GymManagement.Domain.Enums;

namespace GymManagement.Application.Subscriptions;

public sealed class AssignSubscriptionRequest
{
    public Guid MembershipPlanId { get; set; }
    public DateOnly StartDate { get; set; }
}

public sealed class RenewSubscriptionRequest
{
    public Guid MembershipPlanId { get; set; }
    public DateOnly? StartDate { get; set; }
}

public sealed class MemberSubscriptionResponse
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public Guid MembershipPlanId { get; set; }
    public Guid? PreviousSubscriptionId { get; set; }
    public Guid? NextSubscriptionId { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal AgreedPrice { get; set; }
    public int DurationValue { get; set; }
    public DurationUnit DurationUnit { get; set; }
    public SubscriptionStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
}

public sealed class MemberSubscriptionHistoryResponse
{
    public MemberSubscriptionResponse? Current { get; set; }
    public IReadOnlyList<MemberSubscriptionResponse> Subscriptions { get; set; } = [];
}
