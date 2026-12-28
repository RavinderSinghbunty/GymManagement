using GymManagement.API.Filters;
using GymManagement.Application.Attendance;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v1/admin/kiosks")]
public sealed class KioskManagementController : ControllerBase
{
    private readonly IKioskService _kioskService;
    private readonly IAntiforgery _antiforgery;

    public KioskManagementController(IKioskService kioskService, IAntiforgery antiforgery)
    {
        _kioskService = kioskService;
        _antiforgery = antiforgery;
    }

    /// <summary>
    /// The member portal token is bound to the member when the same browser is also a member's phone,
    /// so kiosk management issues its own.
    /// </summary>
    [HttpGet("csrf")]
    [ProducesResponseType<KioskCsrfResponse>(StatusCodes.Status200OK)]
    public IActionResult Csrf() =>
        Ok(new KioskCsrfResponse { Token = _antiforgery.GetAndStoreTokens(HttpContext).RequestToken ?? string.Empty });

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<KioskResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await _kioskService.ListAsync(cancellationToken));

    [HttpPost]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<KioskActivationCodeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Register([FromBody] RegisterKioskRequest request, CancellationToken cancellationToken) =>
        Ok(await _kioskService.RegisterAsync(request, cancellationToken));

    [HttpPost("{id:guid}/activation-code")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType<KioskActivationCodeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> IssueActivationCode(Guid id, CancellationToken cancellationToken) =>
        Ok(await _kioskService.IssueActivationCodeAsync(id, cancellationToken));

    [HttpPost("{id:guid}/revoke")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        await _kioskService.RevokeAsync(id, cancellationToken);
        return NoContent();
    }
}
