using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Entities;

public class AttendanceKiosk
{
    public static readonly TimeSpan ActivationCodeLifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan RenewalInterval = TimeSpan.FromDays(1);

    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string? ActivationCodeHash { get; set; }
    public DateTime? ActivationExpiresAtUtc { get; set; }
    public DateTime? ActivatedAtUtc { get; set; }
    public string? SessionTokenHash { get; set; }
    public DateTime? SessionExpiresAtUtc { get; set; }
    public DateTime? LastSeenAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }

    public ICollection<AttendanceKioskEvent> Events { get; set; } = new List<AttendanceKioskEvent>();

    public void IssueActivationCode(string codeHash, DateTime nowUtc)
    {
        ActivationCodeHash = codeHash;
        ActivationExpiresAtUtc = nowUtc.Add(ActivationCodeLifetime);
    }

    /// <summary>Uses up the activation code. A new session replaces any earlier one.</summary>
    public bool TryActivate(string codeHash, string sessionTokenHash, DateTime nowUtc)
    {
        if (RevokedAtUtc is not null || ActivationCodeHash != codeHash || !(ActivationExpiresAtUtc > nowUtc))
        {
            return false;
        }

        ActivationCodeHash = null;
        ActivationExpiresAtUtc = null;
        ActivatedAtUtc = nowUtc;
        LastSeenAtUtc = nowUtc;
        SessionTokenHash = sessionTokenHash;
        SessionExpiresAtUtc = nowUtc.Add(SessionLifetime);
        return true;
    }

    public bool HasActiveSession(DateTime nowUtc) =>
        RevokedAtUtc is null && SessionTokenHash is not null && SessionExpiresAtUtc > nowUtc;

    public bool ShouldRenewSession(DateTime nowUtc) =>
        HasActiveSession(nowUtc) && SessionExpiresAtUtc < nowUtc.Add(SessionLifetime - RenewalInterval);

    public void Revoke(DateTime nowUtc)
    {
        RevokedAtUtc ??= nowUtc;
        ActivationCodeHash = null;
        ActivationExpiresAtUtc = null;
        SessionTokenHash = null;
        SessionExpiresAtUtc = null;
    }

    public KioskStatus GetStatus(DateTime nowUtc)
    {
        if (RevokedAtUtc is not null)
        {
            return KioskStatus.Revoked;
        }

        if (HasActiveSession(nowUtc))
        {
            return KioskStatus.Active;
        }

        return ActivationExpiresAtUtc > nowUtc ? KioskStatus.AwaitingActivation : KioskStatus.Expired;
    }
}
