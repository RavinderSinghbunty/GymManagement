using GymManagement.Domain.Enums;

namespace GymManagement.Application.Attendance;

public sealed class RegisterKioskRequest
{
    public string Name { get; set; } = string.Empty;
}

public sealed class ActivateKioskRequest
{
    public string? ActivationCode { get; set; }
}

public sealed class KioskResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public KioskStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ActivatedAtUtc { get; set; }
    public DateTime? LastSeenAtUtc { get; set; }
    public DateTime? SessionExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public IReadOnlyList<KioskEventResponse> RecentEvents { get; set; } = [];
}

public sealed class KioskEventResponse
{
    public KioskEventType Type { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public string? ActorUserName { get; set; }
}

/// <summary>The activation code is only ever returned here, when it is issued.</summary>
public sealed class KioskActivationCodeResponse
{
    public Guid KioskId { get; set; }
    public string KioskName { get; set; } = string.Empty;
    public string ActivationCode { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
}

public sealed class KioskSessionResponse
{
    public string KioskName { get; set; } = string.Empty;
    public DateTime SessionExpiresAtUtc { get; set; }
}

public sealed class KioskActivationResult
{
    public required Guid KioskId { get; init; }
    public required string SessionToken { get; init; }
    public required KioskSessionResponse Session { get; init; }
}

public sealed class KioskCsrfResponse
{
    public string Token { get; set; } = string.Empty;
}

public sealed class KioskCheckInRequest
{
    /// <summary>Nullable so a missing value is reported as an invalid QR code, not as a form error.</summary>
    public string? QrCode { get; set; }
}

public sealed class KioskCheckInResponse
{
    public bool AlreadyCheckedIn { get; set; }
    public string MemberName { get; set; } = string.Empty;
    public DateTime CheckInAtUtc { get; set; }
}
