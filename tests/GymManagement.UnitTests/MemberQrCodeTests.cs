using GymManagement.Domain.Attendance;

namespace GymManagement.UnitTests;

public class MemberQrCodeTests
{
    [Fact]
    public void Codes_are_unique_and_carry_256_random_bits()
    {
        var codes = Enumerable.Range(0, 1000).Select(_ => MemberQrCode.Create()).ToArray();

        Assert.Equal(codes.Length, codes.Distinct().Count());
        Assert.All(codes, code =>
        {
            Assert.StartsWith("AF1-", code);
            Assert.Equal(32, Convert.FromHexString(code[4..]).Length);
        });
    }

    [Fact]
    public void Hash_is_repeatable_and_does_not_contain_the_code()
    {
        var code = MemberQrCode.Create();

        Assert.Equal(MemberQrCode.Hash(code), MemberQrCode.Hash(code));
        Assert.NotEqual(MemberQrCode.Hash(code), MemberQrCode.Hash(MemberQrCode.Create()));
        Assert.Equal(64, MemberQrCode.Hash(code).Length);
        Assert.DoesNotContain(code[4..], MemberQrCode.Hash(code));
    }

    [Fact]
    public void Generated_codes_are_accepted()
    {
        var code = MemberQrCode.Create();

        Assert.True(MemberQrCode.TryParse($" {code} ", out var parsed));
        Assert.Equal(code, parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("GYM-2026-0001")]
    [InlineData("https://www.aryafitness.com/member/attendance")]
    [InlineData("AF1-")]
    [InlineData("AF1-0123")]
    [InlineData("AF2-0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF")]
    [InlineData("AF1-0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEG")]
    [InlineData("AF1-0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("AF1-0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF00")]
    public void Anything_else_is_rejected(string? value)
    {
        Assert.False(MemberQrCode.TryParse(value, out _));
    }
}
