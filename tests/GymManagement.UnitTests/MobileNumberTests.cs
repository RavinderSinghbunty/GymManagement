using GymManagement.Domain.Members;

namespace GymManagement.UnitTests;

public class MobileNumberTests
{
    [Theory]
    [InlineData("9876543210")]
    [InlineData("+91 98765 43210")]
    [InlineData("919876543210")]
    public void Accepts_valid_indian_mobile_numbers(string input)
    {
        Assert.True(MobileNumber.IsValid(input));
        Assert.Equal("9876543210", MobileNumber.Normalize(input));
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("5876543210")]
    [InlineData("")]
    public void Rejects_invalid_numbers(string input)
    {
        Assert.False(MobileNumber.IsValid(input));
    }
}
