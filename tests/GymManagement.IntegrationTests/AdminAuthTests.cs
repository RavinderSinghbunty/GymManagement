using System.Net;
using System.Net.Http.Json;
using GymManagement.Application.Auth;

namespace GymManagement.IntegrationTests;

public class AdminAuthTests : IClassFixture<GymManagementApiFactory>
{
    private readonly GymManagementApiFactory _factory;

    public AdminAuthTests(GymManagementApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Admin_can_login_and_read_current_user()
    {
        var client = _factory.CreateClient(new() { HandleCookies = true });
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            UserName = GymManagementApiFactory.AdminUserName,
            Password = GymManagementApiFactory.AdminPassword
        });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var user = await login.Content.ReadFromJsonAsync<CurrentUserResponse>();
        Assert.NotNull(user);
        Assert.Contains("Admin", user.Roles);

        var me = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Invalid_login_is_rejected()
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            UserName = GymManagementApiFactory.AdminUserName,
            Password = "wrong-password"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Logout_clears_the_session()
    {
        var client = _factory.CreateClient(new() { HandleCookies = true });
        await LoginAsync(client);

        var logout = await client.PostAsync("/api/v1/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var me = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Members_api_requires_authentication()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/v1/members");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Member_role_cannot_access_admin_apis()
    {
        var client = _factory.CreateClient(new() { HandleCookies = true });
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            UserName = "test-member",
            Password = "TestMember#2026"
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var members = await client.GetAsync("/api/v1/members");
        Assert.Equal(HttpStatusCode.Forbidden, members.StatusCode);

        var me = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Forbidden, me.StatusCode);
    }

    internal static async Task LoginAsync(HttpClient client)
    {
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest
        {
            UserName = GymManagementApiFactory.AdminUserName,
            Password = GymManagementApiFactory.AdminPassword
        });
        login.EnsureSuccessStatusCode();
    }
}
