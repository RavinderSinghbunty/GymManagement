using GymManagement.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace GymManagement.IntegrationTests;

/// <summary>
/// Checks that startup passes the host environment and configuration to the guard. No database is contacted.
/// </summary>
public class DatabaseEnvironmentTests
{
    [Fact]
    public void Production_registers_with_the_configured_database()
    {
        Register("Production", "example_production", "example_production");
    }

    [Theory]
    [InlineData("Production", "GymManagement_Dev", "example_production")]
    [InlineData("Production", "example_production", null)]
    [InlineData("Development", "example_production", "example_production")]
    [InlineData("Staging", "GymManagement_Dev", "example_production")]
    public void Unsafe_configuration_stops_startup(string environment, string database, string? productionDatabaseName)
    {
        Assert.Throws<InvalidOperationException>(() => Register(environment, database, productionDatabaseName));
    }

    private static void Register(string environment, string database, string? productionDatabaseName)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Server=sql.example.test;Database={database};User Id=app;Password=secret",
                ["DatabaseSafety:ProductionDatabaseName"] = productionDatabaseName
            })
            .Build();

        new ServiceCollection().AddInfrastructure(configuration, new TestHostEnvironment(environment));
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "GymManagement.API";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
