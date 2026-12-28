namespace GymManagement.Application.Attendance;

public enum MemberQrStatus
{
    /// <summary>The member has no active QR code.</summary>
    None = 1,

    /// <summary>The active QR code belongs to this phone and can be shown.</summary>
    Ready = 2,

    /// <summary>The active QR code was created on another phone. Only a new one can be shown here.</summary>
    OnAnotherPhone = 3
}

public sealed class MemberQrResponse
{
    public MemberQrStatus Status { get; set; }
    public string MemberName { get; set; } = string.Empty;
    public string MemberCode { get; set; } = string.Empty;

    /// <summary>What to draw as the QR code. Only set when <see cref="Status"/> is Ready.</summary>
    public string? QrContent { get; set; }
    public DateTime? CreatedAtUtc { get; set; }
}
