using System.Security.Cryptography;
using System.Text;

namespace GymManagement.Domain.Attendance;

/// <summary>
/// The content of a member's personal QR code: a format prefix and 256 random bits.
/// It identifies nobody by itself. Only <see cref="Hash"/> may be stored.
/// </summary>
public static class MemberQrCode
{
    public const string Prefix = "AF1-";
    private const int TokenBytes = 32;
    private const int Length = 4 + TokenBytes * 2;

    public static string Create() => Prefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(TokenBytes));

    public static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    public static bool TryParse(string? value, out string code)
    {
        code = value?.Trim() ?? string.Empty;
        return code.Length == Length &&
            code.StartsWith(Prefix, StringComparison.Ordinal) &&
            code.AsSpan(Prefix.Length).IndexOfAnyExcept("0123456789ABCDEF") < 0;
    }
}
