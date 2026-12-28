using GymManagement.API.OpenApi;
using GymManagement.Domain;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Controllers.V1;

[ApiController]
[Route("api/v1/status")]
public sealed class StatusController : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<ApiStatusDocument>(StatusCodes.Status200OK)]
    public IActionResult Get()
    {
        return Ok(new
        {
            name = "GymManagement.API",
            version = "v1",
            timezone = GymTimeZone.IanaId
        });
    }
}
