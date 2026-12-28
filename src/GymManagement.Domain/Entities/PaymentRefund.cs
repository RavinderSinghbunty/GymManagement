using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class PaymentRefund
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime RefundedAtUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string RecordedByUserId { get; set; } = string.Empty;
    public string RecordedByUserName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }

    public Payment Payment { get; set; } = null!;
}
