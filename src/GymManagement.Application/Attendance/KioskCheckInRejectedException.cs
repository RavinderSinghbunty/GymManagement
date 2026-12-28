namespace GymManagement.Application.Attendance;

public enum KioskCheckInRejection
{
    InvalidQr = 1,
    RevokedQr = 2,
    MemberUnavailable = 3
}

/// <summary>A scan that cannot be recorded. The message is safe to show on the tablet.</summary>
public sealed class KioskCheckInRejectedException : Exception
{
    public KioskCheckInRejectedException(KioskCheckInRejection reason)
        : base(Describe(reason))
    {
        Reason = reason;
    }

    public KioskCheckInRejection Reason { get; }

    private static string Describe(KioskCheckInRejection reason) => reason switch
    {
        KioskCheckInRejection.RevokedQr => "This QR code is no longer valid. Please open your current QR code in the member portal.",
        KioskCheckInRejection.MemberUnavailable => "We could not find an active member for this QR code. Please ask at the front desk.",
        _ => "Invalid QR code. Please show your personal member QR."
    };
}
