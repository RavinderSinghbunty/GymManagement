using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GymManagement.IntegrationTests;

public sealed class GymManagementApiFactory : WebApplicationFactory<Program>
{
    public const string AdminUserName = "test-admin";
    public const string AdminPassword = "TestAdmin#2026";

    private readonly string _connectionString = TestDatabaseGuard.GetRequiredTestConnectionString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
        builder.UseSetting("Admin:UserName", AdminUserName);
        builder.UseSetting("Admin:Password", AdminPassword);
        builder.UseSetting("Admin:Email", "test-admin@local.test");
    }
}
