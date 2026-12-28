using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;

namespace GymManagement.Infrastructure.Services;

public sealed class PinHasher
{
    private readonly PasswordHasher<string> _hasher = new();

    public string Hash(string pin) => _hasher.HashPassword("member-pin", pin);

    public bool Verify(string pinHash, string pin)
    {
        var result = _hasher.VerifyHashedPassword("member-pin", pinHash, pin);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }

    public static string GeneratePin()
    {
        return RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("000000");
    }
}
