namespace GymManagement.Domain.Entities;

public class PaymentReversal
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string ReversedByUserId { get; set; } = string.Empty;
    public string ReversedByUserName { get; set; } = string.Empty;
    public DateTime ReversedAtUtc { get; set; }

    public Payment Payment { get; set; } = null!;
}
