namespace GymManagement.Infrastructure.Identity;

public static class KioskAuthenticationDefaults
{
    public const string Scheme = "Kiosk";
    public const string CookieName = "GymManagement.Kiosk";

    /// <summary>The browser sends the kiosk cookie only to the kiosk endpoints.</summary>
    public const string CookiePath = "/api/v1/kiosk";
    public const string KioskIdClaim = "kiosk_id";
}
