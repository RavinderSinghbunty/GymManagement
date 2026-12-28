using GymManagement.Application.Engagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/engagement")]
public sealed class EngagementController : ControllerBase
{
    private readonly IEngagementService _engagementService;

    public EngagementController(IEngagementService engagementService)
    {
        _engagementService = engagementService;
    }

    [HttpGet]
    [ProducesResponseType<AdminEngagementOverviewResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Overview([FromQuery] AdminEngagementQuery query, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(await _engagementService.GetAdminOverviewAsync(query, cancellationToken));
    }
}
