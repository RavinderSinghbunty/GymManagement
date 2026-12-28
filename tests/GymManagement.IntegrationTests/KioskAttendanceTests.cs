using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.API.Security;
using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using GymManagement.Application.Engagement;
using GymManagement.Application.MembershipPlans;
using GymManagement.Application.Members;
using GymManagement.Application.Subscriptions;
using GymManagement.Domain;
using GymManagement.Domain.Attendance;
using GymManagement.Domain.Entities;
using GymManagement.Domain.Enums;
using GymManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GymManagement.IntegrationTests;

public class KioskAttendanceTests : IClassFixture<GymManagementApiFactory>, IAsyncLifetime
{
    private const string QrPath = "/api/v1/member-portal/qr";
    private const string CheckInPath = "/api/v1/kiosk/check-in";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly GymManagementApiFactory _factory;
    private HttpClient _admin = null!;

    public KioskAttendanceTests(GymManagementApiFactory factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync() => _admin = await CreateAdminAsync(_factory);

    public Task DisposeAsync() => Task.CompletedTask;

    // Member QR codes

    [Fact]
    public async Task Member_generates_and_reopens_a_qr_code_that_is_stored_only_as_a_hash()
    {
        var member = await CreateMemberAsync();
        var phone = await ActivatePhoneAsync(member);

        var before = await GetQrAsync(phone);
        Assert.Equal(MemberQrStatus.None, before.Status);
        Assert.Null(before.QrContent);

        var response = await phone.PostAsync(QrPath, null);
        var created = await ReadAsync<MemberQrResponse>(response);
        Assert.Equal(MemberQrStatus.Ready, created.Status);
        Assert.Equal(member.FullName, created.MemberName);
        Assert.Equal(member.MemberCode, created.MemberCode);
        Assert.True(response.Headers.CacheControl?.NoStore);

        var content = created.QrContent!;
        Assert.True(MemberQrCode.TryParse(content, out _));
        foreach (var personal in new[] { member.Id.ToString("N"), member.Id.ToString(), member.MemberCode, member.MobileNumber, member.Pin, member.FullName })
        {
            Assert.DoesNotContain(personal, content, StringComparison.OrdinalIgnoreCase);
        }

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), x => x.StartsWith("GymManagement.MemberQr=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"path={QrPath}", cookie, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(content, (await GetQrAsync(phone)).QrContent);

        var stored = Assert.Single(await LoadCredentialsAsync(member.Id));
        Assert.Equal(MemberQrCode.Hash(content), stored.TokenHash);
        Assert.DoesNotContain(content[4..], stored.TokenHash);
    }

    [Fact]
    public async Task Generating_again_keeps_the_same_qr_code()
    {
        var member = await CreateMemberAsync();
        var phone = await ActivatePhoneAsync(member);

        var first = await GenerateQrAsync(phone);
        var second = await GenerateQrAsync(phone);

        Assert.Equal(first, second);
        Assert.Single(await LoadCredentialsAsync(member.Id));
    }

    [Fact]
    public async Task Simultaneous_generation_creates_one_active_qr_code()
    {
        var member = await CreateMemberAsync();
        var phone = await ActivatePhoneAsync(member);
        var secondPhone = await ActivatePhoneAsync(member);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(index => (index % 2 == 0 ? phone : secondPhone).PostAsync(QrPath, null)));

        var results = await Task.WhenAll(responses.Select(ReadAsync<MemberQrResponse>));
        Assert.Single(results, x => x.QrContent is not null);
        Assert.Single(await LoadCredentialsAsync(member.Id));
    }

    [Fact]
    public async Task Simultaneous_regeneration_leaves_one_active_qr_code()
    {
        var member = await CreateMemberAsync();
        var phone = await ActivatePhoneAsync(member);
        await GenerateQrAsync(phone);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => phone.PostAsync($"{QrPath}/regenerate", null)));

        Assert.All(responses, x => Assert.Equal(HttpStatusCode.OK, x.StatusCode));
        var credentials = await LoadCredentialsAsync(member.Id);
        Assert.Equal(5, credentials.Length);
        Assert.Single(credentials, x => x.RevokedAtUtc is null);
    }

    [Fact]
    public async Task Qr_codes_are_private_to_their_member()
    {
        var owner = await CreateMemberAsync();
        var ownerPhone = await ActivatePhoneAsync(owner);
        var content = await GenerateQrAsync(ownerPhone);
        var otherPhone = await ActivatePhoneAsync(await CreateMemberAsync());

        Assert.Equal(MemberQrStatus.None, (await GetQrAsync(otherPhone)).Status);
        await RegenerateQrAsync(otherPhone);
        Assert.Equal(content, (await GetQrAsync(ownerPhone)).QrContent);

        // Presenting the owner's cookie from another member's phone reveals nothing.
        var request = new HttpRequestMessage(HttpMethod.Get, QrPath);
        request.Headers.Add("Cookie", $"GymManagement.MemberQr={content}");
        var body = await (await otherPhone.SendAsync(request)).Content.ReadAsStringAsync();
        Assert.DoesNotContain(content, body);

        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync(QrPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _admin.GetAsync(QrPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _admin.PostAsync($"{QrPath}/regenerate", null)).StatusCode);
    }

    [Fact]
    public async Task Regenerating_replaces_the_previous_qr_code_immediately()
    {
        var phone = await ActivatePhoneAsync(await CreateMemberAsync());
        var previous = await GenerateQrAsync(phone);
        var current = await RegenerateQrAsync(phone);
        var kiosk = await CreateKioskAsync();

        Assert.NotEqual(previous, current);
        Assert.Equal(current, (await GetQrAsync(phone)).QrContent);
        await AssertRejectedAsync(await ScanAsync(kiosk, previous), "RevokedQr");
        Assert.False((await ReadAsync<KioskCheckInResponse>(await ScanAsync(kiosk, current))).AlreadyCheckedIn);
    }

    [Fact]
    public async Task A_second_phone_must_replace_the_qr_code_to_show_one()
    {
        var member = await CreateMemberAsync();
        var first = await ActivatePhoneAsync(member);
        await GenerateQrAsync(first);
        var second = await ActivatePhoneAsync(member);

        var onSecond = await GetQrAsync(second);
        Assert.Equal(MemberQrStatus.OnAnotherPhone, onSecond.Status);
        Assert.Null(onSecond.QrContent);

        await RegenerateQrAsync(second);
        Assert.Equal(MemberQrStatus.OnAnotherPhone, (await GetQrAsync(first)).Status);
    }

    [Fact]
    public async Task Pin_reset_revokes_the_qr_code_and_deactivated_members_are_refused()
    {
        var kiosk = await CreateKioskAsync();

        var reset = await CreateMemberAsync();
        var resetQr = await GenerateQrAsync(await ActivatePhoneAsync(reset));
        (await _admin.PostAsync($"/api/v1/members/{reset.Id}/reset-pin", null)).EnsureSuccessStatusCode();
        await AssertRejectedAsync(await ScanAsync(kiosk, resetQr), "RevokedQr");

        var deactivated = await CreateMemberAsync();
        var deactivatedQr = await GenerateQrAsync(await ActivatePhoneAsync(deactivated));
        (await _admin.PostAsync($"/api/v1/members/{deactivated.Id}/deactivate", null)).EnsureSuccessStatusCode();
        await AssertRejectedAsync(await ScanAsync(kiosk, deactivatedQr), "MemberUnavailable");
        Assert.Equal(0, await CountAttendanceAsync(deactivated.Id));
    }

    // Kiosk registration and sign-in

    [Fact]
    public async Task Activation_creates_a_restricted_session_and_stores_only_hashes()
    {
        var code = await RegisterKioskAsync();
        var client = await CreateClientWithKioskCsrfAsync(_factory);

        var response = await client.PostAsJsonAsync("/api/v1/kiosk/activate", new ActivateKioskRequest { ActivationCode = code.ActivationCode.ToLowerInvariant() });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), x => x.StartsWith("GymManagement.Kiosk=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/v1/kiosk", cookie, StringComparison.OrdinalIgnoreCase);

        var secret = cookie.Split(';')[0].Split('.').Last();
        Assert.DoesNotContain(secret, await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/kiosk/session")).StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<GymDbContext>().AttendanceKiosks.AsNoTracking().SingleAsync(x => x.Id == code.KioskId);
        Assert.Null(stored.ActivationCodeHash);
        Assert.NotNull(stored.SessionTokenHash);
        Assert.NotEqual(secret, stored.SessionTokenHash);
    }

    [Fact]
    public async Task Used_expired_and_unknown_activation_codes_are_refused_alike()
    {
        var used = await RegisterKioskAsync();
        await ActivateKioskAsync(used.ActivationCode);

        var expired = await RegisterKioskAsync();
        await UpdateKioskAsync(expired.KioskId, x => x.SetProperty(k => k.ActivationExpiresAtUtc, DateTime.UtcNow.AddSeconds(-1)));

        var client = await CreateClientWithKioskCsrfAsync(_factory);
        var bodies = new List<string>();
        foreach (var code in new[] { used.ActivationCode, expired.ActivationCode, KioskActivationCode.Create(), "nonsense" })
        {
            var response = await client.PostAsJsonAsync("/api/v1/kiosk/activate", new ActivateKioskRequest { ActivationCode = code });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.False(response.Headers.Contains("Set-Cookie"));
            bodies.Add(await response.Content.ReadAsStringAsync());
        }

        Assert.Single(bodies.Distinct());
    }

    [Fact]
    public async Task Simultaneous_activation_with_one_code_succeeds_once()
    {
        var code = await RegisterKioskAsync();
        var clients = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => CreateClientWithKioskCsrfAsync(_factory)));

        var responses = await Task.WhenAll(clients.Select(client =>
            client.PostAsJsonAsync("/api/v1/kiosk/activate", new ActivateKioskRequest { ActivationCode = code.ActivationCode })));

        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.OK);
        Assert.Equal(4, responses.Count(x => x.StatusCode == HttpStatusCode.Unauthorized));
    }

    [Fact]
    public async Task Revoked_and_expired_kiosks_lose_access_immediately()
    {
        var qr = await GenerateQrAsync(await ActivatePhoneAsync(await CreateMemberAsync()));

        var revoked = await RegisterKioskAsync();
        var revokedClient = await ActivateKioskAsync(revoked.ActivationCode);
        Assert.Equal(HttpStatusCode.OK, (await revokedClient.GetAsync("/api/v1/kiosk/session")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PostAsync($"/api/v1/admin/kiosks/{revoked.KioskId}/revoke", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await revokedClient.GetAsync("/api/v1/kiosk/session")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ScanAsync(revokedClient, qr)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PostAsync($"/api/v1/admin/kiosks/{revoked.KioskId}/activation-code", null)).StatusCode);

        var expired = await RegisterKioskAsync();
        var expiredClient = await ActivateKioskAsync(expired.ActivationCode);
        await UpdateKioskAsync(expired.KioskId, x => x.SetProperty(k => k.SessionExpiresAtUtc, DateTime.UtcNow.AddSeconds(-1)));
        Assert.Equal(HttpStatusCode.Unauthorized, (await ScanAsync(expiredClient, qr)).StatusCode);
    }

    [Fact]
    public async Task Session_is_renewed_and_a_new_code_moves_the_kiosk_to_another_tablet()
    {
        var registered = await RegisterKioskAsync();
        var firstTablet = await ActivateKioskAsync(registered.ActivationCode);

        await UpdateKioskAsync(registered.KioskId, x => x.SetProperty(k => k.SessionExpiresAtUtc, DateTime.UtcNow.AddDays(3)));
        var renewed = await ReadAsync<KioskSessionResponse>(await firstTablet.GetAsync("/api/v1/kiosk/session"));
        Assert.True(renewed.SessionExpiresAtUtc > DateTime.UtcNow.AddDays(29));

        var next = await ReadAsync<KioskActivationCodeResponse>(await _admin.PostAsync($"/api/v1/admin/kiosks/{registered.KioskId}/activation-code", null));
        Assert.Equal(HttpStatusCode.OK, (await firstTablet.GetAsync("/api/v1/kiosk/session")).StatusCode);
        var secondTablet = await ActivateKioskAsync(next.ActivationCode);
        Assert.Equal(HttpStatusCode.OK, (await secondTablet.GetAsync("/api/v1/kiosk/session")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await firstTablet.GetAsync("/api/v1/kiosk/session")).StatusCode);
    }

    [Fact]
    public async Task Kiosk_member_and_admin_identities_do_not_overlap()
    {
        var code = await RegisterKioskAsync();
        var client = await CreateClientWithKioskCsrfAsync(_factory);
        var activation = await client.PostAsJsonAsync("/api/v1/kiosk/activate", new ActivateKioskRequest { ActivationCode = code.ActivationCode });
        var kioskCookie = activation.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("GymManagement.Kiosk=", StringComparison.Ordinal)).Split(';')[0];

        // Sent by hand, because a browser would not send this cookie outside the kiosk path.
        var elsewhere = _factory.CreateClient(new() { HandleCookies = false });
        elsewhere.DefaultRequestHeaders.Add("Cookie", kioskCookie);
        foreach (var path in new[]
        {
            "/api/v1/members", "/api/v1/attendance", "/api/v1/payments", "/api/v1/membership-plans", "/api/v1/admin/kiosks",
            "/api/v1/admin/attendance/settings", "/api/v1/member-portal/dashboard", "/api/v1/member-attendance/today", QrPath
        })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await elsewhere.GetAsync(path)).StatusCode);
        }

        var phone = await ActivatePhoneAsync(await CreateMemberAsync());
        var qr = await GenerateQrAsync(phone);
        foreach (var other in new[] { _factory.CreateClient(), phone, _admin })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/v1/kiosk/session")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await ScanAsync(other, qr)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/v1/admin/kiosks")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.PostAsJsonAsync("/api/v1/admin/kiosks", new RegisterKioskRequest { Name = "x" })).StatusCode);
    }

    [Fact]
    public async Task Admin_sees_kiosk_status_and_history_without_secrets()
    {
        var code = await RegisterKioskAsync();
        Assert.Equal(KioskStatus.AwaitingActivation, (await FindKioskAsync(code.KioskId)).Status);
        await ActivateKioskAsync(code.ActivationCode);
        Assert.Equal(KioskStatus.Active, (await FindKioskAsync(code.KioskId)).Status);
        await _admin.PostAsync($"/api/v1/admin/kiosks/{code.KioskId}/revoke", null);

        var kiosk = await FindKioskAsync(code.KioskId);
        Assert.Equal(KioskStatus.Revoked, kiosk.Status);
        Assert.NotNull(kiosk.ActivatedAtUtc);
        Assert.NotNull(kiosk.LastSeenAtUtc);
        Assert.Equal([KioskEventType.Revoked, KioskEventType.Activated, KioskEventType.Registered], kiosk.RecentEvents.Select(x => x.Type));
        Assert.Equal(GymManagementApiFactory.AdminUserName, kiosk.RecentEvents[0].ActorUserName);

        var body = await _admin.GetStringAsync("/api/v1/admin/kiosks");
        Assert.DoesNotContain("hash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(code.ActivationCode, body);

        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.PostAsJsonAsync("/api/v1/admin/kiosks", new RegisterKioskRequest { Name = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.PostAsync($"/api/v1/admin/kiosks/{Guid.NewGuid()}/revoke", null)).StatusCode);
    }

    // Attendance

    [Fact]
    public async Task Scan_records_a_visit_that_appears_in_every_existing_report()
    {
        var member = await CreateMemberAsync();
        var phone = await ActivatePhoneAsync(member);
        var qr = await GenerateQrAsync(phone);
        var registered = await RegisterKioskAsync();
        var kiosk = await ActivateKioskAsync(registered.ActivationCode);
        var today = GymTimeZone.Today();

        // This member has no membership or payment. The kiosk records visits only.
        var response = await ScanAsync(kiosk, qr);
        var result = await ReadAsync<KioskCheckInResponse>(response);
        Assert.False(result.AlreadyCheckedIn);
        Assert.Equal(member.FullName, result.MemberName);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(member.MobileNumber, body);
        Assert.DoesNotContain(member.Id.ToString(), body);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var stored = await scope.ServiceProvider.GetRequiredService<GymDbContext>().AttendanceRecords.AsNoTracking().SingleAsync(x => x.MemberId == member.Id);
            Assert.Equal(AttendanceMethod.Kiosk, stored.Method);
            Assert.Equal(registered.KioskId, stored.KioskId);
            Assert.Equal(GymTimeZone.ToLocalDate(stored.CheckInAtUtc), stored.AttendanceDate);
            Assert.Equal(today, stored.AttendanceDate);
        }

        var adminList = await _admin.GetFromJsonAsync<PagedResult<AttendanceRecordResponse>>($"/api/v1/attendance?memberId={member.Id}&date={today:yyyy-MM-dd}", JsonOptions);
        Assert.Equal(AttendanceMethod.Kiosk, Assert.Single(adminList!.Items).Method);
        Assert.Single((await _admin.GetFromJsonAsync<AttendanceRecordResponse[]>($"/api/v1/members/{member.Id}/attendance", JsonOptions))!);
        Assert.Single((await phone.GetFromJsonAsync<AttendanceRecordResponse[]>("/api/v1/member-attendance/history", JsonOptions))!);
        var calendar = await phone.GetFromJsonAsync<MemberCalendarResponse>("/api/v1/member-portal/attendance/calendar", JsonOptions);
        Assert.Equal(AttendanceMethod.Kiosk, calendar!.Days.Single(x => x.Date == today).Method);
        var engagement = await phone.GetFromJsonAsync<MemberEngagementSummaryResponse>("/api/v1/member-portal/engagement", JsonOptions);
        Assert.Equal(1, engagement!.CurrentMonthAttendanceCount);
        Assert.Equal(1, engagement.CurrentStreak);
    }

    [Fact]
    public async Task Second_scan_returns_the_first_check_in()
    {
        var member = await CreateMemberAsync();
        var qr = await GenerateQrAsync(await ActivatePhoneAsync(member));
        var kiosk = await CreateKioskAsync();

        var first = await ReadAsync<KioskCheckInResponse>(await ScanAsync(kiosk, qr));
        var second = await ReadAsync<KioskCheckInResponse>(await ScanAsync(kiosk, qr));

        Assert.False(first.AlreadyCheckedIn);
        Assert.True(second.AlreadyCheckedIn);
        Assert.Equal(member.FullName, second.MemberName);
        Assert.Equal(first.CheckInAtUtc, second.CheckInAtUtc, TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, await CountAttendanceAsync(member.Id));
    }

    [Fact]
    public async Task Simultaneous_scans_on_two_kiosks_record_one_visit()
    {
        var member = await CreateMemberAsync();
        var qr = await GenerateQrAsync(await ActivatePhoneAsync(member));
        var kiosks = new[] { await CreateKioskAsync(), await CreateKioskAsync() };

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(index => ScanAsync(kiosks[index % 2], qr)));

        var results = await Task.WhenAll(responses.Select(ReadAsync<KioskCheckInResponse>));
        Assert.Single(results, x => !x.AlreadyCheckedIn);
        Assert.Equal(1, await CountAttendanceAsync(member.Id));
    }

    [Fact]
    public async Task Scan_that_races_an_admin_correction_never_fails_or_duplicates()
    {
        var kiosk = await CreateKioskAsync();
        var today = GymTimeZone.Today();
        for (var round = 0; round < 8; round++)
        {
            var member = await CreateMemberAsync(withMembershipFrom: today.AddDays(-3));
            var qr = await GenerateQrAsync(await ActivatePhoneAsync(member));
            var yesterday = await ReadAsync<AttendanceRecordResponse>(await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest
            {
                MemberId = member.Id,
                CheckInAtUtc = GymTimeZone.LocalDateStartUtc(today.AddDays(-1)).AddHours(8)
            }));

            // Moving yesterday's record to today does not take the member lock, so only the unique index can stop a duplicate.
            var correction = _admin.PostAsJsonAsync($"/api/v1/attendance/{yesterday.Id}/correct", new CorrectAttendanceRequest
            {
                CheckInAtUtc = GymTimeZone.LocalDateStartUtc(today).AddMinutes(1),
                Reason = "Wrong day"
            });
            var scan = ScanAsync(kiosk, qr);
            await Task.WhenAll(correction, scan);

            Assert.Equal(HttpStatusCode.OK, (await scan).StatusCode);
            Assert.Contains((await correction).StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
            await using var scope = _factory.Services.CreateAsyncScope();
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<GymDbContext>().AttendanceRecords
                .CountAsync(x => x.MemberId == member.Id && x.AttendanceDate == today));
        }
    }

    [Fact]
    public async Task Database_refuses_a_second_record_for_the_same_day()
    {
        var member = await CreateMemberAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<GymDbContext>();
        for (var index = 0; index < 2; index++)
        {
            dbContext.AttendanceRecords.Add(new AttendanceRecord
            {
                Id = Guid.NewGuid(),
                MemberId = member.Id,
                AttendanceDate = GymTimeZone.Today(),
                OriginalAttendanceDate = GymTimeZone.Today(),
                Method = AttendanceMethod.Kiosk,
                OriginalMethod = AttendanceMethod.Kiosk
            });
        }

        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task Kiosk_works_alongside_manual_attendance_without_member_self_check_in()
    {
        var kiosk = await CreateKioskAsync();

        var manualFirst = await CreateMemberAsync(withMembershipFrom: GymTimeZone.Today());
        var manualQr = await GenerateQrAsync(await ActivatePhoneAsync(manualFirst));
        (await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = manualFirst.Id })).EnsureSuccessStatusCode();
        Assert.True((await ReadAsync<KioskCheckInResponse>(await ScanAsync(kiosk, manualQr))).AlreadyCheckedIn);

        var kioskFirst = await CreateMemberAsync(withMembershipFrom: GymTimeZone.Today());
        var phone = await ActivatePhoneAsync(kioskFirst);
        await ScanAsync(kiosk, await GenerateQrAsync(phone));
        var manual = await _admin.PostAsJsonAsync("/api/v1/attendance/manual", new ManualAttendanceRequest { MemberId = kioskFirst.Id });
        Assert.Equal(HttpStatusCode.Conflict, manual.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await phone.PostAsync("/api/v1/member-attendance/check-in", null)).StatusCode);
        var kioskRecord = await _admin.GetFromJsonAsync<AttendanceRecordResponse[]>($"/api/v1/members/{kioskFirst.Id}/attendance", JsonOptions);
        Assert.Single(kioskRecord!);
        Assert.Equal(AttendanceMethod.Kiosk, kioskRecord![0].Method);

        Assert.Equal(1, await CountAttendanceAsync(manualFirst.Id));
        Assert.Equal(1, await CountAttendanceAsync(kioskFirst.Id));
    }

    [Fact]
    public async Task Unknown_and_malformed_qr_codes_are_rejected_with_a_clear_reason()
    {
        var kiosk = await CreateKioskAsync();

        foreach (var qr in new string?[] { MemberQrCode.Create(), "GYM-2026-0001", "", null, new string('A', 5000), "' OR 1=1 --" })
        {
            await AssertRejectedAsync(await ScanAsync(kiosk, qr), "InvalidQr");
        }
    }

    // Cross-cutting protection

    [Fact]
    public async Task State_changes_require_a_csrf_token()
    {
        var kioskCode = await RegisterKioskAsync();
        var member = await CreateMemberAsync();
        var phone = await ActivatePhoneAsync(member);
        var qr = await GenerateQrAsync(phone);
        var kiosk = await ActivateKioskAsync(kioskCode.ActivationCode);
        var admin = _factory.CreateClient(new() { HandleCookies = true });
        await AdminAuthTests.LoginAsync(admin);
        kiosk.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        phone.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        var responses = new[]
        {
            await ScanAsync(kiosk, qr),
            await _factory.CreateClient().PostAsJsonAsync("/api/v1/kiosk/activate", new ActivateKioskRequest { ActivationCode = kioskCode.ActivationCode }),
            await phone.PostAsync(QrPath, null),
            await phone.PostAsync($"{QrPath}/regenerate", null),
            await admin.PostAsJsonAsync("/api/v1/admin/kiosks", new RegisterKioskRequest { Name = "No token" }),
            await admin.PostAsync($"/api/v1/admin/kiosks/{kioskCode.KioskId}/activation-code", null),
            await admin.PostAsync($"/api/v1/admin/kiosks/{kioskCode.KioskId}/revoke", null)
        };

        Assert.All(responses, x => Assert.Equal(HttpStatusCode.BadRequest, x.StatusCode));
        Assert.Equal(0, await CountAttendanceAsync(member.Id));
        Assert.Equal(KioskStatus.Active, (await FindKioskAsync(kioskCode.KioskId)).Status);
    }

    [Fact]
    public async Task Sensitive_endpoints_are_rate_limited()
    {
        await using var limited = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimits:KioskActivationsPerTenMinutes", "3");
            builder.UseSetting("RateLimits:KioskCheckInsPerMinute", "2");
            builder.UseSetting("RateLimits:MemberQrChangesPerTenMinutes", "2");
        });

        var member = await CreateMemberAsync();
        var phone = await ActivatePhoneAsync(member, limited);
        await AssertLimitAsync(2, () => phone.PostAsync($"{QrPath}/regenerate", null), HttpStatusCode.OK);

        var code = await RegisterKioskAsync();
        var kiosk = await ActivateKioskAsync(code.ActivationCode, limited);
        await AssertLimitAsync(2, () => ScanAsync(kiosk, "nonsense"), HttpStatusCode.UnprocessableEntity);

        var guesser = await CreateClientWithKioskCsrfAsync(limited);
        await AssertLimitAsync(2, () => guesser.PostAsJsonAsync("/api/v1/kiosk/activate", new ActivateKioskRequest { ActivationCode = KioskActivationCode.Create() }), HttpStatusCode.Unauthorized);

        static async Task AssertLimitAsync(int allowed, Func<Task<HttpResponseMessage>> send, HttpStatusCode expected)
        {
            for (var index = 0; index < allowed; index++)
            {
                Assert.Equal(expected, (await send()).StatusCode);
            }

            var refused = await send();
            Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
            Assert.NotNull(refused.Headers.RetryAfter);
            Assert.Contains("Too many attempts", await refused.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Credentials_never_reach_the_logs()
    {
        var logs = new CapturedLogs();
        await using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<ILoggerProvider>(logs)));
        var admin = await CreateAdminAsync(factory);
        var code = await RegisterKioskAsync(admin);
        var kiosk = await ActivateKioskAsync(code.ActivationCode, factory);
        var phone = await ActivatePhoneAsync(await CreateMemberAsync(), factory);
        var previous = await GenerateQrAsync(phone);
        var current = await RegenerateQrAsync(phone);
        await ScanAsync(kiosk, previous);
        await ScanAsync(kiosk, current);
        await ScanAsync(kiosk, current);

        var text = string.Join('\n', logs.Messages);
        Assert.Contains(CheckInPath, text);
        Assert.DoesNotContain(previous[4..], text);
        Assert.DoesNotContain(current[4..], text);
        Assert.DoesNotContain(MemberQrCode.Hash(current), text);
        Assert.DoesNotContain(code.ActivationCode, text);
        Assert.DoesNotContain(code.ActivationCode.Replace("-", ""), text);
    }

    [Theory]
    [InlineData("Production", false, true)]
    [InlineData("Development", true, true)]
    [InlineData("Development", false, false)]
    public void Credential_cookies_are_always_secure_in_production(string environment, bool https, bool expectSecure)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = https ? "https" : "http";

        new CredentialCookies(new TestEnvironment(environment)).SetMemberQr(context, "value");

        Assert.Equal(expectSecure, context.Response.Headers.SetCookie.ToString().Contains("secure", StringComparison.OrdinalIgnoreCase));
    }

    // Helpers

    private static async Task<HttpClient> CreateAdminAsync(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient(new() { HandleCookies = true });
        await AdminAuthTests.LoginAsync(client);
        await AttachCsrfAsync(client, "/api/v1/admin/kiosks/csrf");
        return client;
    }

    private static async Task<HttpClient> CreateClientWithKioskCsrfAsync(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient(new() { HandleCookies = true });
        await AttachCsrfAsync(client, "/api/v1/kiosk/csrf");
        return client;
    }

    private static async Task AttachCsrfAsync(HttpClient client, string path)
    {
        var csrf = await client.GetFromJsonAsync<KioskCsrfResponse>(path);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf!.Token);
    }

    private async Task<KioskActivationCodeResponse> RegisterKioskAsync(HttpClient? admin = null) =>
        await ReadAsync<KioskActivationCodeResponse>(await (admin ?? _admin).PostAsJsonAsync("/api/v1/admin/kiosks", new RegisterKioskRequest { Name = "Test entrance" }));

    private async Task<HttpClient> ActivateKioskAsync(string code, WebApplicationFactory<Program>? factory = null)
    {
        var client = await CreateClientWithKioskCsrfAsync(factory ?? _factory);
        (await client.PostAsJsonAsync("/api/v1/kiosk/activate", new ActivateKioskRequest { ActivationCode = code })).EnsureSuccessStatusCode();
        await AttachCsrfAsync(client, "/api/v1/kiosk/csrf");
        return client;
    }

    private async Task<HttpClient> CreateKioskAsync() => await ActivateKioskAsync((await RegisterKioskAsync()).ActivationCode);

    private async Task<KioskResponse> FindKioskAsync(Guid id) =>
        (await _admin.GetFromJsonAsync<KioskResponse[]>("/api/v1/admin/kiosks", JsonOptions))!.Single(x => x.Id == id);

    private static Task<HttpResponseMessage> ScanAsync(HttpClient kiosk, string? qr) =>
        kiosk.PostAsJsonAsync(CheckInPath, new { qrCode = qr });

    private static async Task AssertRejectedAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, problem.RootElement.GetProperty("code").GetString());
    }

    private static async Task<MemberQrResponse> GetQrAsync(HttpClient phone) => await ReadAsync<MemberQrResponse>(await phone.GetAsync(QrPath));

    private static async Task<string> GenerateQrAsync(HttpClient phone) =>
        (await ReadAsync<MemberQrResponse>(await phone.PostAsync(QrPath, null))).QrContent!;

    private static async Task<string> RegenerateQrAsync(HttpClient phone) =>
        (await ReadAsync<MemberQrResponse>(await phone.PostAsync($"{QrPath}/regenerate", null))).QrContent!;

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {response.RequestMessage?.RequestUri}");
        return (await response.Content.ReadFromJsonAsync<T>(JsonOptions))!;
    }

    private async Task<TestMember> CreateMemberAsync(DateOnly? withMembershipFrom = null)
    {
        var name = $"Kiosk Member {Guid.NewGuid().ToString("N")[..6]}";
        var created = await ReadAsync<MemberCreatedResponse>(await _admin.PostAsJsonAsync("/api/v1/members", new MemberUpsertRequest
        {
            FullName = name,
            MobileNumber = $"6{Random.Shared.Next(100000000, 999999999)}",
            JoiningDate = new DateOnly(2026, 4, 1),
            AccountStatus = MemberAccountStatus.Active
        }));

        if (withMembershipFrom is { } start)
        {
            var plan = await ReadAsync<MembershipPlanResponse>(await _admin.PostAsJsonAsync("/api/v1/membership-plans", new MembershipPlanUpsertRequest
            {
                Name = $"Kiosk {Guid.NewGuid():N}"[..18],
                DurationValue = 30,
                DurationUnit = DurationUnit.Days,
                Price = 900m,
                Status = MembershipPlanStatus.Active
            }));
            (await _admin.PostAsJsonAsync($"/api/v1/members/{created.Member.Id}/subscriptions", new AssignSubscriptionRequest
            {
                MembershipPlanId = plan.Id,
                StartDate = start
            })).EnsureSuccessStatusCode();
        }

        return new TestMember(created.Member.Id, created.Member.MemberCode, name, created.Member.MobileNumber, created.InitialPin);
    }

    private async Task<HttpClient> ActivatePhoneAsync(TestMember member, WebApplicationFactory<Program>? factory = null)
    {
        var client = (factory ?? _factory).CreateClient(new() { HandleCookies = true });
        (await client.PostAsJsonAsync("/api/v1/member-device/activate", new ActivateDeviceRequest
        {
            MobileNumber = member.MobileNumber,
            Pin = member.Pin,
            DeviceName = "Test phone"
        })).EnsureSuccessStatusCode();
        await MemberDeviceTestHelper.AttachCsrfAsync(client);
        return client;
    }

    private async Task<MemberQrCredential[]> LoadCredentialsAsync(Guid memberId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<GymDbContext>().MemberQrCredentials.AsNoTracking()
            .Where(x => x.MemberId == memberId).ToArrayAsync();
    }

    private async Task<int> CountAttendanceAsync(Guid memberId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<GymDbContext>().AttendanceRecords.CountAsync(x => x.MemberId == memberId);
    }

    private async Task UpdateKioskAsync(Guid id, Action<Microsoft.EntityFrameworkCore.Query.UpdateSettersBuilder<AttendanceKiosk>> set)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<GymDbContext>().AttendanceKiosks.Where(x => x.Id == id).ExecuteUpdateAsync(set));
    }

    private sealed record TestMember(Guid Id, string MemberCode, string FullName, string MobileNumber, string Pin);

    private sealed class TestEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class CapturedLogs : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Enqueue($"{formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
