namespace GymManagement.Infrastructure.Identity;

public static class MemberDeviceAuthenticationDefaults
{
    public const string Scheme = "MemberDevice";
    public const string CookieName = "GymManagement.Device";
    public const string MemberIdClaim = "member_id";
    public const string DeviceIdClaim = "device_id";
}
