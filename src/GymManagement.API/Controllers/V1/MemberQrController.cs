using GymManagement.API.Filters;
using GymManagement.API.Security;
using GymManagement.Application.Attendance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GymManagement.API.Controllers.V1;

/// <summary>The signed-in member's own QR code. No endpoint accepts a member id.</summary>
[ApiController]
[Authorize(Policy = "MemberDevice")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v1/member-portal/qr")]
public sealed class MemberQrController : ControllerBase
{
    private readonly IMemberQrService _memberQrService;
    private readonly CredentialCookies _cookies;

    public MemberQrController(IMemberQrService memberQrService, CredentialCookies cookies)
    {
        _memberQrService = memberQrService;
        _cookies = cookies;
    }

    [HttpGet]
    [ProducesResponseType<MemberQrResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Ok(await _memberQrService.GetAsync(_cookies.GetMemberQr(HttpContext), cancellationToken));

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.MemberQr)]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<MemberQrResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Generate(CancellationToken cancellationToken) =>
        Remember(await _memberQrService.GenerateAsync(_cookies.GetMemberQr(HttpContext), cancellationToken));

    [HttpPost("regenerate")]
    [EnableRateLimiting(RateLimitPolicies.MemberQr)]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<MemberQrResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Regenerate(CancellationToken cancellationToken) =>
        Remember(await _memberQrService.RegenerateAsync(cancellationToken));

    private OkObjectResult Remember(MemberQrResponse response)
    {
        if (response.QrContent is not null)
        {
            _cookies.SetMemberQr(HttpContext, response.QrContent);
        }

        return Ok(response);
    }
}
