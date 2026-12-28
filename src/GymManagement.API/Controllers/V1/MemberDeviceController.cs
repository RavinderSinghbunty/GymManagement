using GymManagement.API.Filters;
using GymManagement.API.Security;
using GymManagement.Application.Attendance;
using GymManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Route("api/v1/member-device")]
public sealed class MemberDeviceController : ControllerBase
{
    private readonly IMemberDeviceService _memberDeviceService;
    private readonly CredentialCookies _cookies;

    public MemberDeviceController(IMemberDeviceService memberDeviceService, CredentialCookies cookies)
    {
        _memberDeviceService = memberDeviceService;
        _cookies = cookies;
    }

    [HttpPost("activate")]
    [AllowAnonymous]
    [ProducesResponseType<MemberDeviceSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Activate([FromBody] ActivateDeviceRequest request, CancellationToken cancellationToken)
    {
        var result = await _memberDeviceService.ActivateAsync(request, cancellationToken);
        Response.Cookies.Append(
            MemberDeviceAuthenticationDefaults.CookieName,
            $"{result.DeviceId:N}.{result.DeviceToken}",
            new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                Path = "/",
                Expires = DateTimeOffset.UtcNow.AddYears(1)
            });
        return Ok(result.Session);
    }

    [HttpPost("logout")]
    [Authorize(Policy = "MemberDevice")]
    [ValidateMemberAntiforgery]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _memberDeviceService.LogoutAsync(cancellationToken);
        Response.Cookies.Delete(MemberDeviceAuthenticationDefaults.CookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/"
        });
        _cookies.DeleteMemberQr(HttpContext);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize(Policy = "MemberDevice")]
    [ProducesResponseType<MemberDeviceSessionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _memberDeviceService.GetCurrentAsync(cancellationToken));
    }
}
