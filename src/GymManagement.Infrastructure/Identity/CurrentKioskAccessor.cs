using System.Security.Claims;
using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using Microsoft.AspNetCore.Http;

namespace GymManagement.Infrastructure.Identity;

public sealed class CurrentKioskAccessor : ICurrentKioskAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentKioskAccessor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid KioskId =>
        Guid.TryParse(_httpContextAccessor.HttpContext?.User.FindFirstValue(KioskAuthenticationDefaults.KioskIdClaim), out var id)
            ? id
            : throw new UnauthorizedAppException("Kiosk activation is required.");
}
