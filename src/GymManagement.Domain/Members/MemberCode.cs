namespace GymManagement.Domain.Members;

public static class MemberCode
{
    public static string Format(int year, int sequence)
    {
        if (year < 2000 || year > 2100)
        {
            throw new ArgumentOutOfRangeException(nameof(year));
        }

        if (sequence < 1 || sequence > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(sequence));
        }

        return $"GYM-{year}-{sequence:0000}";
    }
}
