using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace GymManagement.IntegrationTests;

public class HealthEndpointTests : IClassFixture<GymManagementApiFactory>
{
    private readonly HttpClient _client;

    public HealthEndpointTests(GymManagementApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_reports_application_availability()
    {
        var response = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        Assert.Equal("Healthy", document.RootElement.GetProperty("status").GetString());
        Assert.Equal("GymManagement.API", document.RootElement.GetProperty("application").GetString());
    }

    [Fact]
    public async Task Versioned_status_endpoint_is_available()
    {
        var response = await _client.GetAsync("/api/v1/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var payload = await response.Content.ReadFromJsonAsync<StatusResponse>();
        Assert.NotNull(payload);
        Assert.Equal("v1", payload.Version);
        Assert.Equal("Asia/Kolkata", payload.Timezone);
    }

    private sealed record StatusResponse(string Name, string Version, string Timezone);
}
