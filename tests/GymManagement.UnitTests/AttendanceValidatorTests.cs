using GymManagement.Application.Attendance;
using GymManagement.Application.Common;

namespace GymManagement.UnitTests;

public class AttendanceValidatorTests
{
    [Theory]
    [InlineData("9876543210")]
    [InlineData("+91 98765 43210")]
    public void Accepts_normalized_indian_mobile_numbers(string mobileNumber)
    {
        AttendanceValidator.ValidateActivate(new ActivateDeviceRequest
        {
            MobileNumber = mobileNumber,
            Pin = "123456"
        });
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("GYM-2026-0001")]
    [InlineData("")]
    public void Rejects_invalid_mobile_numbers_and_member_codes(string mobileNumber)
    {
        var exception = Assert.Throws<AppValidationException>(() => AttendanceValidator.ValidateActivate(new ActivateDeviceRequest
        {
            MobileNumber = mobileNumber,
            Pin = "123456"
        }));

        Assert.True(exception.Errors.ContainsKey("mobileNumber"));
    }
}
