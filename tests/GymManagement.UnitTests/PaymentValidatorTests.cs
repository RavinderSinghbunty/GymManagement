using GymManagement.Application.Common;
using GymManagement.Application.Payments;
using GymManagement.Domain.Enums;

namespace GymManagement.UnitTests;

public class PaymentValidatorTests
{
    [Fact]
    public void Rejects_invalid_payment_amount_and_method()
    {
        var exception = Assert.Throws<AppValidationException>(() => PaymentValidator.ValidateRecord(new RecordPaymentRequest
        {
            Amount = 0,
            Method = 0,
            IdempotencyKey = ""
        }));

        Assert.True(exception.Errors.ContainsKey("amount"));
        Assert.True(exception.Errors.ContainsKey("method"));
        Assert.True(exception.Errors.ContainsKey("idempotencyKey"));
    }

    [Fact]
    public void Accepts_valid_cash_payment()
    {
        PaymentValidator.ValidateRecord(new RecordPaymentRequest
        {
            Amount = 1000.50m,
            Method = PaymentMethod.Cash,
            IdempotencyKey = Guid.NewGuid().ToString("N")
        });
    }
}
