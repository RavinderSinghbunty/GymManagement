using GymManagement.Application;
using Microsoft.Extensions.Configuration;

namespace GymManagement.IntegrationTests;

public static class TestDatabaseGuard
{
    public static string GetRequiredTestConnectionString()
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(typeof(TestDatabaseGuard).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString =
            configuration.GetConnectionString("GymManagementTest")
            ?? configuration["GYM_MANAGEMENT_TEST_CONNECTION"];

        DatabaseConnectionGuard.EnsureTestDatabase(connectionString);
        return connectionString!;
    }
}
