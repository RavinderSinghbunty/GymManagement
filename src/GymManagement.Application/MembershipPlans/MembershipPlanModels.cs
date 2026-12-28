using GymManagement.Domain.Enums;

namespace GymManagement.Application.MembershipPlans;

public sealed class MembershipPlanListQuery
{
    public string? Search { get; set; }
    public MembershipPlanStatus? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed class MembershipPlanUpsertRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DurationValue { get; set; }
    public DurationUnit DurationUnit { get; set; }
    public decimal Price { get; set; }
    public MembershipPlanStatus Status { get; set; } = MembershipPlanStatus.Active;
}

public sealed class MembershipPlanResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DurationValue { get; set; }
    public DurationUnit DurationUnit { get; set; }
    public decimal Price { get; set; }
    public MembershipPlanStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
