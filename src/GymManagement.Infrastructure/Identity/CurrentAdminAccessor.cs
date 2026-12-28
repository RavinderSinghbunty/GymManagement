using System.Security.Claims;
using GymManagement.Application.Common;
using GymManagement.Application.Payments;
using Microsoft.AspNetCore.Http;

namespace GymManagement.Infrastructure.Identity;

public sealed class CurrentAdminAccessor : ICurrentAdminAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentAdminAccessor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string UserId =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new UnauthorizedAppException("Authentication is required.");

    public string UserName =>
        _httpContextAccessor.HttpContext?.User.Identity?.Name
        ?? throw new UnauthorizedAppException("Authentication is required.");
}
