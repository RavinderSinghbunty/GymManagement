using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace GymManagement.IntegrationTests;

public class SwaggerTests : IClassFixture<GymManagementApiFactory>
{
    private const string DocumentPath = "/swagger/v1/swagger.json";

    private readonly GymManagementApiFactory _factory;

    public SwaggerTests(GymManagementApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Swagger_is_not_exposed_outside_development_by_default()
    {
        var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(DocumentPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/swagger/index.html")).StatusCode);
    }

    [Fact]
    public async Task Document_describes_every_endpoint_with_responses_and_security()
    {
        await using var factory = _factory.WithWebHostBuilder(builder => builder.UseSetting("Swagger:Enabled", "true"));
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/swagger/index.html")).StatusCode);

        using var document = JsonDocument.Parse(await client.GetStringAsync(DocumentPath));
        var root = document.RootElement;
        var operations = root.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(method => (Name: $"{method.Name} {path.Name}", Value: method.Value)))
            .ToArray();

        var actions = factory.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items;
        Assert.Equal(actions.Count, operations.Length);

        foreach (var (name, operation) in operations)
        {
            var success = operation.GetProperty("responses").EnumerateObject().Single(x => x.Name.StartsWith('2'));
            Assert.True(success.Name == "204" || success.Value.TryGetProperty("content", out _), $"{name} has no response schema.");
        }

        var bearer = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());

        Assert.Equal(["AdminCookie", "Bearer"], SchemesFor("get /api/v1/members"));
        Assert.Equal(["MemberDeviceCookie", "Bearer"], SchemesFor("get /api/v1/member-portal/dashboard"));
        Assert.Equal(["MemberDeviceCookie+CsrfToken", "Bearer+CsrfToken"], SchemesFor("post /api/v1/member-attendance/check-in"));
        Assert.Equal(["KioskCookie+CsrfToken", "Bearer+CsrfToken"], SchemesFor("post /api/v1/kiosk/check-in"));
        Assert.Equal(["AdminCookie+CsrfToken", "Bearer+CsrfToken"], SchemesFor("post /api/v1/admin/kiosks"));
        Assert.Empty(SchemesFor("post /api/v1/auth/login"));

        string[] SchemesFor(string name)
        {
            var operation = operations.Single(x => x.Name == name).Value;
            return operation.TryGetProperty("security", out var security)
                ? security.EnumerateArray().Select(x => string.Join('+', x.EnumerateObject().Select(scheme => scheme.Name))).ToArray()
                : [];
        }
    }

    [Fact]
    public async Task Bearer_header_does_not_bypass_existing_authentication()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "not-a-real-token");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/member-portal/dashboard")).StatusCode);
    }
}
