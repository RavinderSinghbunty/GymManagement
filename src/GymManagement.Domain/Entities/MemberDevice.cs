namespace GymManagement.Domain.Entities;

public class MemberDevice
{
    public Guid Id { get; set; }
    public Guid MemberId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string DeviceTokenHash { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastSeenAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public bool IsRevoked => RevokedAtUtc.HasValue;

    public Member Member { get; set; } = null!;
}
