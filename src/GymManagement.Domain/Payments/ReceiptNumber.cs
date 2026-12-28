namespace GymManagement.Domain.Payments;

public static class ReceiptNumber
{
    public static string Format(int year, int sequence) => $"RCP-{year}-{sequence:0000}";
}
