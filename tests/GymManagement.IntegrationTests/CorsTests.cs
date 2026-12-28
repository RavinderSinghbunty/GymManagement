using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GymManagement.IntegrationTests;

/// <summary>
/// Runs the real Production settings file. These requests never reach a database.
/// </summary>
public class ProductionCorsTests : IClassFixture<ProductionCorsTests.ProductionApiFactory>
{
    private readonly HttpClient _client;

    public ProductionCorsTests(ProductionApiFactory factory)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
    }

    [Theory]
    [InlineData("https://aryafitness.com", "GET", "/health")]
    [InlineData("https://www.aryafitness.com", "GET", "/health")]
    [InlineData("https://aryafitness.com", "POST", "/api/v1/auth/login")]
    [InlineData("https://www.aryafitness.com", "PUT", "/api/v1/member-portal/profile")]
    public async Task Preflight_allows_production_origins_with_credentials(string origin, string method, string path)
    {
        var response = await _client.SendAsync(CorsRequests.Preflight(origin, method, path));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        CorsRequests.AssertAllowed(response, origin);
        Assert.Contains(method, CorsRequests.Header(response, "Access-Control-Allow-Methods"));
        var headers = CorsRequests.Header(response, "Access-Control-Allow-Headers");
        Assert.Contains("Content-Type", headers, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("X-CSRF-TOKEN", headers, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("https://aryafitness.com")]
    [InlineData("https://www.aryafitness.com")]
    public async Task Unauthenticated_response_is_readable_by_production_origins(string origin)
    {
        var response = await _client.SendAsync(CorsRequests.WithOrigin(HttpMethod.Get, "/api/v1/members", origin));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        CorsRequests.AssertAllowed(response, origin);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("http://www.aryafitness.com")]
    [InlineData("https://other.aryafitness.com")]
    [InlineData("https://aryafitness.com.example.com")]
    [InlineData("http://localhost:5173")]
    public async Task Other_origins_are_rejected(string origin)
    {
        CorsRequests.AssertNotAllowed(await _client.SendAsync(CorsRequests.Preflight(origin, "GET", "/health")));
        CorsRequests.AssertNotAllowed(await _client.SendAsync(CorsRequests.WithOrigin(HttpMethod.Get, "/api/v1/members", origin)));
    }

    public sealed class ProductionApiFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=sql.example.test;Database=example_production;User Id=app;Password=secret");
            builder.UseSetting("DatabaseSafety:ProductionDatabaseName", "example_production");
        }
    }
}

public class CorsTests : IClassFixture<GymManagementApiFactory>
{
    private const string Origin = "https://www.aryafitness.com";

    private readonly GymManagementApiFactory _factory;

    public CorsTests(GymManagementApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task No_origin_is_allowed_without_configuration()
    {
        var client = _factory.CreateClient();

        CorsRequests.AssertNotAllowed(await client.SendAsync(CorsRequests.WithOrigin(HttpMethod.Get, "/health", Origin)));
    }

    [Fact]
    public async Task Sign_in_and_cookie_requests_receive_cors_headers()
    {
        await using var factory = _factory.WithWebHostBuilder(builder => builder
            .UseSetting("Cors:AllowedOrigins:0", "https://aryafitness.com")
            .UseSetting("Cors:AllowedOrigins:1", Origin));
        var client = factory.CreateClient();

        var rejected = await LoginAsync(client, "wrong-password");
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        CorsRequests.AssertAllowed(rejected, Origin);

        var signedIn = await LoginAsync(client, GymManagementApiFactory.AdminPassword);
        signedIn.EnsureSuccessStatusCode();
        CorsRequests.AssertAllowed(signedIn, Origin);

        var members = await client.SendAsync(CorsRequests.WithOrigin(HttpMethod.Get, "/api/v1/members", Origin));
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
        CorsRequests.AssertAllowed(members, Origin);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string password)
    {
        var request = CorsRequests.WithOrigin(HttpMethod.Post, "/api/v1/auth/login", Origin);
        request.Content = JsonContent.Create(new { userName = GymManagementApiFactory.AdminUserName, password });
        return client.SendAsync(request);
    }
}

internal static class CorsRequests
{
    public static HttpRequestMessage WithOrigin(HttpMethod method, string path, string origin)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Origin", origin);
        return request;
    }

    public static HttpRequestMessage Preflight(string origin, string method, string path)
    {
        var request = WithOrigin(HttpMethod.Options, path, origin);
        request.Headers.Add("Access-Control-Request-Method", method);
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-csrf-token");
        return request;
    }

    public static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(',', values) : null;

    public static void AssertAllowed(HttpResponseMessage response, string origin)
    {
        Assert.Equal(origin, Header(response, "Access-Control-Allow-Origin"));
        Assert.Equal("true", Header(response, "Access-Control-Allow-Credentials"));
        Assert.Contains("Origin", Header(response, "Vary"));
    }

    public static void AssertNotAllowed(HttpResponseMessage response)
    {
        Assert.Null(Header(response, "Access-Control-Allow-Origin"));
        Assert.Null(Header(response, "Access-Control-Allow-Credentials"));
    }
}
