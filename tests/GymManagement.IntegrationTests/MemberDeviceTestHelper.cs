using System.Net.Http.Json;
using GymManagement.Application.MemberPortal;

namespace GymManagement.IntegrationTests;

internal static class MemberDeviceTestHelper
{
    public static async Task AttachCsrfAsync(HttpClient client)
    {
        var csrf = await client.GetFromJsonAsync<MemberPortalCsrfResponse>("/api/v1/member-portal/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf?.Token ?? string.Empty);
    }

    public static async Task<(string Token, string Cookie)> GetCsrfAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/member-portal/csrf");
        response.EnsureSuccessStatusCode();
        var csrf = await response.Content.ReadFromJsonAsync<MemberPortalCsrfResponse>();
        var cookie = response.Headers.TryGetValues("Set-Cookie", out var values)
            ? string.Join("; ", values.Select(value => value.Split(';')[0]))
            : string.Empty;
        return (csrf?.Token ?? string.Empty, cookie);
    }
}
