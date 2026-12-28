using GymManagement.Domain.Enums;

namespace GymManagement.Domain.Payments;

public static class FeeCalculator
{
    public static decimal NetReceived(decimal successfulPayments, decimal refunds) =>
        successfulPayments - refunds;

    public static decimal Outstanding(decimal agreedPrice, decimal netReceived) =>
        Math.Max(0, agreedPrice - netReceived);

    public static FeePaymentStatus ResolveStatus(decimal agreedPrice, decimal netReceived)
    {
        if (netReceived <= 0)
        {
            return FeePaymentStatus.Unpaid;
        }

        return netReceived >= agreedPrice ? FeePaymentStatus.Paid : FeePaymentStatus.PartiallyPaid;
    }

    public static decimal RefundableAmount(decimal paymentAmount, decimal refundedAmount, bool isReversed)
    {
        if (isReversed)
        {
            return 0;
        }

        return Math.Max(0, paymentAmount - refundedAmount);
    }
}
