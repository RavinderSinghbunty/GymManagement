using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymManagement.Application.Common;
using GymManagement.Application.Members;
using GymManagement.Domain.Enums;

namespace GymManagement.IntegrationTests;

public class MemberManagementTests : IClassFixture<GymManagementApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client;

    public MemberManagementTests(GymManagementApiFactory factory)
    {
        _client = factory.CreateClient(new() { HandleCookies = true });
    }

    [Fact]
    public async Task Admin_can_create_search_update_and_deactivate_members()
    {
        await AdminAuthTests.LoginAsync(_client);

        var mobile = UniqueMobile();
        var createResponse = await _client.PostAsJsonAsync("/api/v1/members", NewMember("Riya Sharma", mobile));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<MemberCreatedResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.StartsWith("GYM-2026-", created.Member.MemberCode);
        Assert.False(string.IsNullOrWhiteSpace(created.InitialPin));
        Assert.Equal(6, created.InitialPin.Length);
        Assert.DoesNotContain(created.InitialPin, created.Member.MemberCode);

        var duplicate = await _client.PostAsJsonAsync("/api/v1/members", NewMember("Other Person", mobile));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var search = await _client.GetFromJsonAsync<PagedResult<MemberListItemResponse>>(
            $"/api/v1/members?search={mobile}&page=1&pageSize=10",
            JsonOptions);
        Assert.NotNull(search);
        Assert.Contains(search.Items, item => item.Id == created.Member.Id);

        var updateRequest = NewMember("Riya Sharma Updated", mobile);
        updateRequest.Email = "riya@example.com";
        var update = await _client.PutAsJsonAsync($"/api/v1/members/{created.Member.Id}", updateRequest);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<MemberDetailsResponse>(JsonOptions);
        Assert.Equal("Riya Sharma Updated", updated?.FullName);

        var plus91 = UniqueMobile();
        var formattedCreate = await _client.PostAsJsonAsync("/api/v1/members", NewMember("Normalized Mobile", $"+91 {plus91[..5]} {plus91[5..]}"));
        Assert.Equal(HttpStatusCode.Created, formattedCreate.StatusCode);
        var formattedMember = await formattedCreate.Content.ReadFromJsonAsync<MemberCreatedResponse>(JsonOptions);
        Assert.Equal(plus91, formattedMember?.Member.MobileNumber);

        var duplicatePlus91 = await _client.PostAsJsonAsync("/api/v1/members", NewMember("Duplicate Plus91", $"+91{plus91}"));
        Assert.Equal(HttpStatusCode.Conflict, duplicatePlus91.StatusCode);

        var searchPlus91 = await _client.GetFromJsonAsync<PagedResult<MemberListItemResponse>>(
            $"/api/v1/members?search={Uri.EscapeDataString($"+91{plus91}")}&page=1&pageSize=10",
            JsonOptions);
        Assert.Contains(searchPlus91!.Items, item => item.Id == formattedMember!.Member.Id);

        var deactivate = await _client.PostAsync($"/api/v1/members/{created.Member.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        var deactivated = await deactivate.Content.ReadFromJsonAsync<MemberDetailsResponse>(JsonOptions);
        Assert.Equal(MemberAccountStatus.Inactive, deactivated?.AccountStatus);

        var inactiveList = await _client.GetFromJsonAsync<PagedResult<MemberListItemResponse>>(
            $"/api/v1/members?accountStatus=Inactive&search={Uri.EscapeDataString(created.Member.FullName)}&page=1&pageSize=10",
            JsonOptions);
        Assert.Contains(inactiveList!.Items, item => item.Id == created.Member.Id);

        var reactivate = await _client.PostAsync($"/api/v1/members/{created.Member.Id}/reactivate", null);
        Assert.Equal(HttpStatusCode.OK, reactivate.StatusCode);
        var reactivated = await reactivate.Content.ReadFromJsonAsync<MemberDetailsResponse>(JsonOptions);
        Assert.Equal(MemberAccountStatus.Active, reactivated?.AccountStatus);
    }

    [Fact]
    public async Task Member_codes_are_unique()
    {
        await AdminAuthTests.LoginAsync(_client);

        var first = await CreateMemberAsync("Code One", UniqueMobile());
        var second = await CreateMemberAsync("Code Two", UniqueMobile());

        Assert.NotEqual(first.Member.MemberCode, second.Member.MemberCode);
    }

    [Fact]
    public async Task Pagination_returns_requested_page_size()
    {
        await AdminAuthTests.LoginAsync(_client);
        await CreateMemberAsync("Page One", UniqueMobile());
        await CreateMemberAsync("Page Two", UniqueMobile());

        var page = await _client.GetFromJsonAsync<PagedResult<MemberListItemResponse>>(
            "/api/v1/members?page=1&pageSize=1",
            JsonOptions);

        Assert.NotNull(page);
        Assert.Single(page.Items);
        Assert.True(page.TotalCount >= 2);
        Assert.Equal(1, page.PageSize);
    }

    [Fact]
    public async Task Invalid_member_payload_returns_validation_error()
    {
        await AdminAuthTests.LoginAsync(_client);
        var response = await _client.PostAsJsonAsync("/api/v1/members", new MemberUpsertRequest
        {
            FullName = "A",
            MobileNumber = "123",
            JoiningDate = default,
            AccountStatus = MemberAccountStatus.Active
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Member_details_do_not_expose_pin_or_password()
    {
        await AdminAuthTests.LoginAsync(_client);
        var created = await CreateMemberAsync("Secure Member", UniqueMobile());

        var detailsResponse = await _client.GetAsync($"/api/v1/members/{created.Member.Id}");
        var json = await detailsResponse.Content.ReadAsStringAsync();

        Assert.DoesNotContain("pinHash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(created.InitialPin, json);
        Assert.DoesNotContain("userName", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Member_code_cannot_be_used_as_a_login_credential()
    {
        await AdminAuthTests.LoginAsync(_client);
        var created = await CreateMemberAsync("Code Login Check", UniqueMobile());

        var anonymous = _client;
        await anonymous.PostAsync("/api/v1/auth/logout", null);

        var login = await anonymous.PostAsJsonAsync("/api/v1/auth/login", new
        {
            userName = created.Member.MemberCode,
            password = created.InitialPin
        });

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        await AdminAuthTests.LoginAsync(_client);
    }

    [Fact]
    public async Task Members_can_be_sorted_by_name()
    {
        await AdminAuthTests.LoginAsync(_client);
        var token = $"Sort{Guid.NewGuid():N}"[..16];
        await CreateMemberAsync($"Zed {token}", UniqueMobile());
        await CreateMemberAsync($"Abe {token}", UniqueMobile());

        var page = await _client.GetFromJsonAsync<PagedResult<MemberListItemResponse>>(
            $"/api/v1/members?search={Uri.EscapeDataString(token)}&sortBy=fullName&sortDirection=asc&page=1&pageSize=10",
            JsonOptions);

        Assert.NotNull(page);
        var names = page.Items.Select(x => x.FullName).ToList();
        Assert.Contains($"Abe {token}", names);
        Assert.Contains($"Zed {token}", names);
        Assert.True(names.IndexOf($"Abe {token}") < names.IndexOf($"Zed {token}"));
    }

    [Fact]
    public async Task Invalid_list_query_returns_validation_error()
    {
        await AdminAuthTests.LoginAsync(_client);
        var response = await _client.GetAsync("/api/v1/members?page=0&pageSize=10&sortBy=password");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<MemberCreatedResponse> CreateMemberAsync(string name, string mobile)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/members", NewMember(name, mobile));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MemberCreatedResponse>(JsonOptions))!;
    }

    private static MemberUpsertRequest NewMember(string name, string mobile) => new()
    {
        FullName = name,
        MobileNumber = mobile,
        JoiningDate = new DateOnly(2026, 4, 1),
        AccountStatus = MemberAccountStatus.Active
    };

    private static string UniqueMobile()
    {
        var suffix = Random.Shared.Next(100000000, 999999999);
        return $"9{suffix}";
    }
}
