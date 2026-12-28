using System.Text.RegularExpressions;

namespace GymManagement.Domain.Members;

public static partial class MobileNumber
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var digits = DigitsOnly().Replace(value, string.Empty);
        if (digits.StartsWith("91", StringComparison.Ordinal) && digits.Length == 12)
        {
            digits = digits[2..];
        }

        return digits;
    }

    public static bool IsValid(string? value)
    {
        var normalized = Normalize(value);
        return normalized.Length == 10 && normalized[0] is >= '6' and <= '9';
    }

    [GeneratedRegex("[^0-9]")]
    private static partial Regex DigitsOnly();
}
