using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GymManagement.IntegrationTests;

public sealed class GymManagementApiFactory : WebApplicationFactory<Program>
{
    public const string AdminUserName = "test-admin";
    public const string AdminPassword = "TestAdmin#2026";

    private readonly string _connectionString = TestDatabaseGuard.GetRequiredTestConnectionString();

    /// <summary>
    /// Keeps test uploads out of the local development photos.
    /// </summary>
    public string PhotoFolder { get; } = Path.Combine(Path.GetTempPath(), $"gym-test-photos-{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
        builder.UseSetting("Admin:UserName", AdminUserName);
        builder.UseSetting("Admin:Password", AdminPassword);
        builder.UseSetting("Admin:Email", "test-admin@local.test");
        builder.UseSetting("MemberPhotos:StoragePath", PhotoFolder);
        // All test clients share one address, so the default limit would stop unrelated tests.
        builder.UseSetting("RateLimits:KioskActivationsPerTenMinutes", "1000");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(PhotoFolder))
        {
            Directory.Delete(PhotoFolder, recursive: true);
        }
    }
}
