using GymManagement.Domain.Enums;

namespace GymManagement.Application.Payments;

public sealed class PaymentListQuery
{
    public string? Search { get; set; }
    public Guid? MemberId { get; set; }
    public Guid? SubscriptionId { get; set; }
    public PaymentMethod? Method { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed class RecordPaymentRequest
{
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public string? TransactionReference { get; set; }
    public string? Notes { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
}

public sealed class RecordRefundRequest
{
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime? RefundedAtUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public sealed class ReversePaymentRequest
{
    public string Reason { get; set; } = string.Empty;
}

public sealed class PaymentResponse
{
    public Guid Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public Guid SubscriptionId { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public DateOnly SubscriptionStartDate { get; set; }
    public DateOnly SubscriptionEndDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime PaidAtUtc { get; set; }
    public string? TransactionReference { get; set; }
    public string? Notes { get; set; }
    public string RecordedByUserName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public bool IsReversed { get; set; }
    public decimal RefundedAmount { get; set; }
    public decimal NetAmount { get; set; }
    public PaymentReversalResponse? Reversal { get; set; }
}

public sealed class PaymentRefundResponse
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime RefundedAtUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string RecordedByUserName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class PaymentReversalResponse
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string ReversedByUserName { get; set; } = string.Empty;
    public DateTime ReversedAtUtc { get; set; }
}

public sealed class SubscriptionFeeSummaryResponse
{
    public Guid SubscriptionId { get; set; }
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public SubscriptionStatus SubscriptionStatus { get; set; }
    public decimal AgreedPrice { get; set; }
    public decimal TotalReceived { get; set; }
    public decimal TotalRefunded { get; set; }
    public decimal OutstandingAmount { get; set; }
    public FeePaymentStatus PaymentStatus { get; set; }
    public bool CanRecordPayment { get; set; }
}

public sealed class MemberFeeSummaryResponse
{
    public Guid MemberId { get; set; }
    public decimal TotalCharges { get; set; }
    public decimal TotalReceived { get; set; }
    public decimal TotalRefunded { get; set; }
    public decimal OutstandingAmount { get; set; }
    public IReadOnlyList<SubscriptionFeeSummaryResponse> Subscriptions { get; set; } = [];
    public IReadOnlyList<PaymentResponse> Payments { get; set; } = [];
}

public sealed class PaymentReceiptResponse
{
    public string GymName { get; set; } = string.Empty;
    public string ReceiptNumber { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public string MemberCode { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public DateOnly SubscriptionStartDate { get; set; }
    public DateOnly SubscriptionEndDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime PaidAtUtc { get; set; }
    public string? TransactionReference { get; set; }
    public decimal OutstandingBalanceAfterPayment { get; set; }
    public bool IsReversed { get; set; }
}

public sealed class FinancialSummaryResponse
{
    public decimal CollectedToday { get; set; }
    public decimal CollectedThisMonth { get; set; }
    public decimal TotalOutstanding { get; set; }
    public int MembersWithOutstandingBalances { get; set; }
}

public sealed class CollectionReportQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public sealed class CollectionPeriodTotal
{
    public string Period { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public sealed class CollectionMethodTotal
{
    public PaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
}

public sealed class CollectionReportResponse
{
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public decimal TotalNetCollected { get; set; }
    public IReadOnlyList<CollectionPeriodTotal> Daily { get; set; } = [];
    public IReadOnlyList<CollectionPeriodTotal> Monthly { get; set; } = [];
    public IReadOnlyList<CollectionMethodTotal> ByMethod { get; set; } = [];
}

public sealed class OutstandingBalanceResponse
{
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public Guid SubscriptionId { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public decimal AgreedPrice { get; set; }
    public decimal TotalReceived { get; set; }
    public decimal OutstandingAmount { get; set; }
    public FeePaymentStatus PaymentStatus { get; set; }
}
