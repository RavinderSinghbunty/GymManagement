using GymManagement.Application.Attendance;
using GymManagement.Infrastructure.Identity;

namespace GymManagement.API.Security;

/// <summary>
/// Cookies for the kiosk session and the member's QR code. Both are HTTP-only, limited to their own endpoints,
/// never sent from other sites, and always Secure in production.
/// </summary>
public sealed class CredentialCookies
{
    private const string MemberQrCookieName = "GymManagement.MemberQr";
    private const string MemberQrCookiePath = "/api/v1/member-portal/qr";

    private readonly bool _isProduction;

    public CredentialCookies(IHostEnvironment environment)
    {
        _isProduction = environment.IsProduction();
    }

    public void SetKiosk(HttpContext context, KioskActivationResult result) =>
        context.Response.Cookies.Append(
            KioskAuthenticationDefaults.CookieName,
            $"{result.KioskId:N}.{result.SessionToken}",
            Options(context, KioskAuthenticationDefaults.CookiePath, result.Session.SessionExpiresAtUtc));

    /// <summary>Keeps the browser cookie in step with a renewed session.</summary>
    public void ExtendKiosk(HttpContext context, KioskSessionResponse session)
    {
        if (context.Request.Cookies.TryGetValue(KioskAuthenticationDefaults.CookieName, out var value))
        {
            context.Response.Cookies.Append(
                KioskAuthenticationDefaults.CookieName,
                value,
                Options(context, KioskAuthenticationDefaults.CookiePath, session.SessionExpiresAtUtc));
        }
    }

    public string? GetMemberQr(HttpContext context) => context.Request.Cookies[MemberQrCookieName];

    public void SetMemberQr(HttpContext context, string content) =>
        context.Response.Cookies.Append(MemberQrCookieName, content, Options(context, MemberQrCookiePath, DateTime.UtcNow.AddYears(1)));

    public void DeleteMemberQr(HttpContext context) =>
        context.Response.Cookies.Delete(MemberQrCookieName, Options(context, MemberQrCookiePath, expiresAtUtc: null));

    private CookieOptions Options(HttpContext context, string path, DateTime? expiresAtUtc) => new()
    {
        HttpOnly = true,
        Secure = _isProduction || context.Request.IsHttps,
        SameSite = SameSiteMode.Strict,
        IsEssential = true,
        Path = path,
        Expires = expiresAtUtc is { } value ? new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)) : null
    };
}
