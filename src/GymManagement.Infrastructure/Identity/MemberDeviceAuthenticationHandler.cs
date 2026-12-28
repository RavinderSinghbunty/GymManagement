using System.Security.Claims;
using System.Text.Encodings.Web;
using GymManagement.Infrastructure.Persistence;
using GymManagement.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymManagement.Infrastructure.Identity;

public sealed class MemberDeviceAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly GymDbContext _dbContext;

    public MemberDeviceAuthenticationHandler(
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
        if (!Request.Cookies.TryGetValue(MemberDeviceAuthenticationDefaults.CookieName, out var cookie) ||
            string.IsNullOrWhiteSpace(cookie))
        {
            return AuthenticateResult.NoResult();
        }

        var parts = cookie.Split('.', 2);
        if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out var deviceId) || string.IsNullOrWhiteSpace(parts[1]))
        {
            return AuthenticateResult.NoResult();
        }

        var device = await _dbContext.MemberDevices
            .Include(x => x.Member)
            .FirstOrDefaultAsync(x => x.Id == deviceId);

        if (device is null || device.RevokedAtUtc is not null || device.Member.AccountStatus != GymManagement.Domain.Enums.MemberAccountStatus.Active)
        {
            return AuthenticateResult.NoResult();
        }

        try
        {
            if (!DeviceTokenHasher.Verify(device.DeviceTokenHash, parts[1]))
            {
                return AuthenticateResult.NoResult();
            }
        }
        catch (FormatException)
        {
            return AuthenticateResult.NoResult();
        }

        var claims = new[]
        {
            new Claim(MemberDeviceAuthenticationDefaults.MemberIdClaim, device.MemberId.ToString()),
            new Claim(MemberDeviceAuthenticationDefaults.DeviceIdClaim, device.Id.ToString()),
            new Claim(ClaimTypes.Name, device.Member.MemberCode),
            new Claim(ClaimTypes.Role, "MemberDevice")
        };
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
