using System.Security.Claims;
using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using Microsoft.AspNetCore.Http;

namespace GymManagement.Infrastructure.Identity;

public sealed class CurrentMemberDeviceAccessor : ICurrentMemberDeviceAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentMemberDeviceAccessor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid MemberId => ParseClaim(MemberDeviceAuthenticationDefaults.MemberIdClaim);

    public Guid DeviceId => ParseClaim(MemberDeviceAuthenticationDefaults.DeviceIdClaim);

    private Guid ParseClaim(string claimType)
    {
        var value = _httpContextAccessor.HttpContext?.User.FindFirstValue(claimType);
        if (!Guid.TryParse(value, out var id))
        {
            throw new UnauthorizedAppException("Device activation is required.");
        }

        return id;
    }
}
