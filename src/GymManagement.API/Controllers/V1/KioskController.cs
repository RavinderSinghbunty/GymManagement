using GymManagement.API.Filters;
using GymManagement.API.Security;
using GymManagement.Application.Attendance;
using GymManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GymManagement.API.Controllers.V1;

/// <summary>Everything the entrance tablet can use. The kiosk identity is not accepted by any other endpoint.</summary>
[ApiController]
[Authorize(Policy = KioskAuthenticationDefaults.Scheme)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v1/kiosk")]
public sealed class KioskController : ControllerBase
{
    private readonly IKioskService _kioskService;
    private readonly IAttendanceService _attendanceService;
    private readonly IAntiforgery _antiforgery;
    private readonly CredentialCookies _cookies;

    public KioskController(
        IKioskService kioskService,
        IAttendanceService attendanceService,
        IAntiforgery antiforgery,
        CredentialCookies cookies)
    {
        _kioskService = kioskService;
        _attendanceService = attendanceService;
        _antiforgery = antiforgery;
        _cookies = cookies;
    }

    [HttpGet("csrf")]
    [AllowAnonymous]
    [ProducesResponseType<KioskCsrfResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Csrf()
    {
        // The token is bound to the caller's identity, which is the kiosk once it is activated.
        var kiosk = await HttpContext.AuthenticateAsync(KioskAuthenticationDefaults.Scheme);
        if (kiosk.Succeeded)
        {
            HttpContext.User = kiosk.Principal;
        }

        return Ok(new KioskCsrfResponse { Token = _antiforgery.GetAndStoreTokens(HttpContext).RequestToken ?? string.Empty });
    }

    [HttpPost("activate")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.KioskActivation)]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<KioskSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Activate([FromBody] ActivateKioskRequest request, CancellationToken cancellationToken)
    {
        var result = await _kioskService.ActivateAsync(request, cancellationToken);
        _cookies.SetKiosk(HttpContext, result);
        return Ok(result.Session);
    }

    [HttpGet("session")]
    [ProducesResponseType<KioskSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Session(CancellationToken cancellationToken)
    {
        var session = await _kioskService.GetSessionAsync(cancellationToken);
        _cookies.ExtendKiosk(HttpContext, session);
        return Ok(session);
    }

    [HttpPost("check-in")]
    [EnableRateLimiting(RateLimitPolicies.KioskCheckIn)]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<KioskCheckInResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckIn([FromBody] KioskCheckInRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _attendanceService.CheckInAtKioskAsync(request, cancellationToken));
    }
}
