using System.Security.Cryptography;
using System.Text;

namespace GymManagement.Domain.Attendance;

/// <summary>
/// A short code typed on the tablet once. 12 characters from a 32-character alphabet give 60 random bits.
/// </summary>
public static class KioskActivationCode
{
    // I, L, O and U are left out because they are easily misread.
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int Length = 12;

    public static string Create()
    {
        var characters = RandomNumberGenerator.GetString(Alphabet, Length);
        return $"{characters[..4]}-{characters[4..8]}-{characters[8..]}";
    }

    public static bool TryNormalize(string? value, out string code)
    {
        code = string.Concat((value ?? string.Empty).Where(x => x != '-' && !char.IsWhiteSpace(x))).ToUpperInvariant();
        return code.Length == Length && code.AsSpan().IndexOfAnyExcept(Alphabet) < 0;
    }

    public static string Hash(string code) =>
        TryNormalize(code, out var normalized)
            ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)))
            : throw new ArgumentException("The activation code format is invalid.", nameof(code));
}
