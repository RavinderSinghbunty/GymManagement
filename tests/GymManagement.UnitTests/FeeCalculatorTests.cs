using GymManagement.Domain;
using GymManagement.Domain.Enums;
using GymManagement.Domain.Payments;

namespace GymManagement.UnitTests;

public class FeeCalculatorTests
{
    [Fact]
    public void Resolves_unpaid_partial_and_paid_states()
    {
        Assert.Equal(FeePaymentStatus.Unpaid, FeeCalculator.ResolveStatus(3000m, 0m));
        Assert.Equal(FeePaymentStatus.PartiallyPaid, FeeCalculator.ResolveStatus(3000m, 1000m));
        Assert.Equal(FeePaymentStatus.Paid, FeeCalculator.ResolveStatus(3000m, 3000m));
        Assert.Equal(2000m, FeeCalculator.Outstanding(3000m, 1000m));
        Assert.Equal(1500m, FeeCalculator.NetReceived(2000m, 500m));
        Assert.Equal(0m, FeeCalculator.RefundableAmount(1000m, 200m, true));
        Assert.Equal(800m, FeeCalculator.RefundableAmount(1000m, 200m, false));
    }

    [Fact]
    public void Converts_utc_instants_to_gym_local_dates()
    {
        var lateUtc = new DateTime(2026, 12, 24, 18, 45, 0, DateTimeKind.Utc);
        Assert.Equal(new DateOnly(2026, 12, 25), GymTimeZone.ToLocalDate(lateUtc));
        Assert.Equal(new DateTime(2026, 12, 24, 18, 30, 0, DateTimeKind.Utc), GymTimeZone.LocalDateStartUtc(new DateOnly(2026, 12, 25)));
        Assert.Equal(new DateTime(2026, 12, 25, 18, 30, 0, DateTimeKind.Utc), GymTimeZone.LocalDateEndExclusiveUtc(new DateOnly(2026, 12, 25)));
        Assert.Equal(new DateOnly(2026, 12, 24), GymTimeZone.ToLocalDate(new DateTime(2026, 12, 24, 18, 29, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void Formats_receipt_numbers()
    {
        Assert.Equal("RCP-2026-0001", ReceiptNumber.Format(2026, 1));
    }
}
