using GymManagement.Application.Attendance;
using GymManagement.Application.Payments;
using GymManagement.Application.Subscriptions;
using GymManagement.Domain.Enums;

namespace GymManagement.Application.MemberPortal;

public sealed class MemberPortalDashboardResponse
{
    public string FullName { get; set; } = string.Empty;
    public string MemberCode { get; set; } = string.Empty;
    public MemberAccountStatus AccountStatus { get; set; }
    public string? CurrentPlanName { get; set; }
    public DateOnly? MembershipStartDate { get; set; }
    public DateOnly? MembershipEndDate { get; set; }
    public string MembershipStatus { get; set; } = "None";
    public decimal OutstandingAmount { get; set; }
    public decimal TotalReceived { get; set; }
    public DateOnly? LatestAttendanceDate { get; set; }
    public int CurrentMonthAttendanceCount { get; set; }
    public string? MembershipMessage { get; set; }
}

public sealed class MemberPortalProfileResponse
{
    public string FullName { get; set; } = string.Empty;
    public string MemberCode { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public Gender Gender { get; set; }
    public string? Address { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public DateOnly JoiningDate { get; set; }
    public MemberAccountStatus AccountStatus { get; set; }
}

public sealed class MemberPortalProfileUpdateRequest
{
    public string FullName { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public Gender? Gender { get; set; }
    public string? Address { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
}

public sealed class MemberPortalMembershipResponse
{
    public MemberSubscriptionResponse? Current { get; set; }
    public string? Message { get; set; }
    public IReadOnlyList<MemberPortalSubscriptionResponse> Subscriptions { get; set; } = [];
}

public sealed class MemberPortalSubscriptionResponse
{
    public Guid Id { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public SubscriptionStatus Status { get; set; }
    public decimal AgreedPrice { get; set; }
    public FeePaymentStatus PaymentStatus { get; set; }
    public decimal OutstandingAmount { get; set; }
    public decimal TotalReceived { get; set; }
}

public sealed class MemberPortalPaymentResponse
{
    public Guid Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime PaidAtUtc { get; set; }
    public string? TransactionReference { get; set; }
    public bool IsReversed { get; set; }
    public decimal RefundedAmount { get; set; }
    public decimal NetAmount { get; set; }
    public MemberPortalReversalResponse? Reversal { get; set; }
    public IReadOnlyList<MemberPortalRefundResponse> Refunds { get; set; } = [];
}

public sealed class MemberPortalRefundResponse
{
    public Guid Id { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime RefundedAtUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public sealed class MemberPortalReversalResponse
{
    public string Reason { get; set; } = string.Empty;
    public DateTime ReversedAtUtc { get; set; }
}

public sealed class MemberPortalPaymentsResponse
{
    public decimal OutstandingAmount { get; set; }
    public decimal TotalReceived { get; set; }
    public decimal TotalRefunded { get; set; }
    public IReadOnlyList<SubscriptionFeeSummaryResponse> Subscriptions { get; set; } = [];
    public IReadOnlyList<MemberPortalPaymentResponse> Payments { get; set; } = [];
}

public sealed class MemberPortalAttendanceQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed class MemberPortalAttendanceResponse
{
    public bool CheckedInToday { get; set; }
    public DateTime? TodayCheckInAtUtc { get; set; }
    public int CurrentMonthAttendanceCount { get; set; }
    public required GymManagement.Application.Common.PagedResult<AttendanceRecordResponse> History { get; init; }
}

public sealed class MemberPortalDeviceResponse
{
    public Guid Id { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastSeenAtUtc { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsRevoked { get; set; }
}

public sealed class MemberPortalCsrfResponse
{
    public required string Token { get; init; }
}
