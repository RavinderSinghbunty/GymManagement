using System.Security.Claims;
using System.Text.Encodings.Web;
using GymManagement.Infrastructure.Persistence;
using GymManagement.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymManagement.Infrastructure.Identity;

/// <summary>
/// Reads the kiosk from the database on every request, so revoking a kiosk takes effect immediately.
/// </summary>
public sealed class KioskAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly GymDbContext _dbContext;

    public KioskAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        GymDbContext dbContext)
        : base(options, logger, encoder)
    {
        _dbContext = dbContext;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(KioskAuthenticationDefaults.CookieName, out var cookie))
        {
            return AuthenticateResult.NoResult();
        }

        var parts = cookie.Split('.', 2);
        if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out var kioskId) || parts[1].Length == 0)
        {
            return AuthenticateResult.NoResult();
        }

        var kiosk = await _dbContext.AttendanceKiosks.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == kioskId, Context.RequestAborted);
        if (kiosk is null ||
            !kiosk.HasActiveSession(DateTime.UtcNow) ||
            !DeviceTokenHasher.Verify(kiosk.SessionTokenHash!, parts[1]))
        {
            Logger.LogWarning("A request with a revoked, expired or invalid session was refused for kiosk {KioskId}.", kioskId);
            return AuthenticateResult.NoResult();
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(KioskAuthenticationDefaults.KioskIdClaim, kiosk.Id.ToString()),
                new Claim(ClaimTypes.Role, KioskAuthenticationDefaults.Scheme)
            ],
            Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
