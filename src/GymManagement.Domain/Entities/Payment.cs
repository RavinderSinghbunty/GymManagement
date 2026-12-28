using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class Payment
{
    public Guid Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public Guid MemberId { get; set; }
    public Guid SubscriptionId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime PaidAtUtc { get; set; }
    public string? TransactionReference { get; set; }
    public string? Notes { get; set; }
    public string RecordedByUserId { get; set; } = string.Empty;
    public string RecordedByUserName { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }

    public Member Member { get; set; } = null!;
    public MemberSubscription Subscription { get; set; } = null!;
    public PaymentReversal? Reversal { get; set; }
    public ICollection<PaymentRefund> Refunds { get; set; } = new List<PaymentRefund>();
}
