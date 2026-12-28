using System.Security.Cryptography;
using System.Text;

namespace GymManagement.Infrastructure.Services;

public static class DeviceTokenHasher
{
    public static string CreateToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static bool Verify(string tokenHash, string token)
    {
        var computed = Hash(token);
        return CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(tokenHash),
            Convert.FromHexString(computed));
    }
}
