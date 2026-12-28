using GymManagement.Domain.Attendance;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;

namespace GymManagement.UnitTests;

public class AttendanceKioskTests
{
    private static readonly DateTime Now = new(2026, 12, 28, 6, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Activation_codes_are_unique_and_readable()
    {
        var codes = Enumerable.Range(0, 1000).Select(_ => KioskActivationCode.Create()).ToArray();

        Assert.Equal(codes.Length, codes.Distinct().Count());
        Assert.All(codes, code => Assert.Matches("^[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{4}){2}$", code));
    }

    [Fact]
    public void Activation_code_can_be_typed_without_dashes_or_capitals()
    {
        var code = KioskActivationCode.Create();

        Assert.True(KioskActivationCode.TryNormalize($" {code.Replace("-", " ").ToLowerInvariant()} ", out var typed));
        Assert.Equal(KioskActivationCode.Hash(code), KioskActivationCode.Hash(typed));
        Assert.DoesNotContain(typed, KioskActivationCode.Hash(code));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABCD-EFGH")]
    [InlineData("ABCD-EFGH-JKM!")]
    [InlineData("OOOO-OOOO-OOOO")]
    public void Malformed_activation_codes_are_rejected(string? value)
    {
        Assert.False(KioskActivationCode.TryNormalize(value, out _));
    }

    [Fact]
    public void Activation_code_works_once()
    {
        var kiosk = Pending("code");

        Assert.Equal(KioskStatus.AwaitingActivation, kiosk.GetStatus(Now));
        Assert.False(kiosk.TryActivate("other", "session", Now));
        Assert.True(kiosk.TryActivate("code", "session", Now));
        Assert.Equal(KioskStatus.Active, kiosk.GetStatus(Now));
        Assert.Null(kiosk.ActivationCodeHash);
        Assert.False(kiosk.TryActivate("code", "second session", Now));
        Assert.Equal("session", kiosk.SessionTokenHash);
    }

    [Fact]
    public void Activation_code_expires()
    {
        var expiry = Now.Add(AttendanceKiosk.ActivationCodeLifetime);

        Assert.True(Pending("code").TryActivate("code", "session", expiry.AddSeconds(-1)));
        Assert.False(Pending("code").TryActivate("code", "session", expiry));
        Assert.Equal(KioskStatus.Expired, Pending("code").GetStatus(expiry));
    }

    [Fact]
    public void Session_expires_and_is_renewed_at_most_daily()
    {
        var kiosk = Active();

        Assert.False(kiosk.ShouldRenewSession(Now.AddHours(23)));
        Assert.True(kiosk.ShouldRenewSession(Now.AddHours(25)));
        Assert.True(kiosk.HasActiveSession(Now.Add(AttendanceKiosk.SessionLifetime).AddSeconds(-1)));

        var expired = Now.Add(AttendanceKiosk.SessionLifetime);
        Assert.False(kiosk.HasActiveSession(expired));
        Assert.False(kiosk.ShouldRenewSession(expired));
        Assert.Equal(KioskStatus.Expired, kiosk.GetStatus(expired));
    }

    [Fact]
    public void Revoked_kiosk_loses_its_session_and_cannot_be_activated()
    {
        var kiosk = Active();
        kiosk.IssueActivationCode("next", Now);
        kiosk.Revoke(Now);

        Assert.False(kiosk.HasActiveSession(Now));
        Assert.Null(kiosk.SessionTokenHash);
        Assert.False(kiosk.TryActivate("next", "session", Now));
        Assert.Equal(KioskStatus.Revoked, kiosk.GetStatus(Now));

        kiosk.Revoke(Now.AddHours(1));
        Assert.Equal(Now, kiosk.RevokedAtUtc);
    }

    [Fact]
    public void Kiosk_without_a_code_cannot_be_activated()
    {
        Assert.False(new AttendanceKiosk().TryActivate("code", "session", Now));
        Assert.False(Active().TryActivate(string.Empty, "session", Now));
    }

    private static AttendanceKiosk Pending(string codeHash)
    {
        var kiosk = new AttendanceKiosk { Id = Guid.NewGuid(), Name = "Entrance" };
        kiosk.IssueActivationCode(codeHash, Now);
        return kiosk;
    }

    private static AttendanceKiosk Active()
    {
        var kiosk = Pending("code");
        Assert.True(kiosk.TryActivate("code", "session", Now));
        return kiosk;
    }
}
