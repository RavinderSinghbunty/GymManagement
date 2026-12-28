namespace GymManagement.Domain.Entities;

public class MemberQrCredential
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }

    public Member Member { get; set; } = null!;
}
