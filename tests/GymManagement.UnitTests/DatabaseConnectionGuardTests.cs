using GymManagement.Application;

namespace GymManagement.UnitTests;

public class DatabaseConnectionGuardTests
{
    [Fact]
    public void Accepts_development_database()
    {
        var connectionString = "Server=localhost;Database=GymManagement_Dev;Trusted_Connection=True;TrustServerCertificate=True";
        DatabaseConnectionGuard.EnsureDevelopmentDatabase(connectionString);
        Assert.Equal("GymManagement_Dev", DatabaseConnectionGuard.GetDatabaseName(connectionString));
    }

    [Fact]
    public void Accepts_test_database()
    {
        var connectionString = "Server=localhost;Initial Catalog=GymManagement_Test;Trusted_Connection=True;TrustServerCertificate=True";
        DatabaseConnectionGuard.EnsureTestDatabase(connectionString);
    }

    [Fact]
    public void Refuses_dev_database_for_tests()
    {
        var connectionString = "Server=localhost;Database=GymManagement_Dev;Trusted_Connection=True";
        var exception = Assert.Throws<InvalidOperationException>(() => DatabaseConnectionGuard.EnsureTestDatabase(connectionString));
        Assert.Contains("GymManagement_Test", exception.Message);
    }

    [Fact]
    public void Refuses_any_other_database_name()
    {
        var connectionString = "Server=localhost;Database=master;Trusted_Connection=True";
        Assert.Throws<InvalidOperationException>(() => DatabaseConnectionGuard.EnsureTestDatabase(connectionString));
        Assert.Throws<InvalidOperationException>(() => DatabaseConnectionGuard.EnsureDevelopmentDatabase(connectionString));
    }

    [Fact]
    public void Refuses_production_host()
    {
        var connectionString = "Server=sql.smarterasp.net;Database=GymManagement_Test;User Id=app;Password=secret";
        var exception = Assert.Throws<InvalidOperationException>(() => DatabaseConnectionGuard.EnsureTestDatabase(connectionString));
        Assert.Contains("production", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Refuses_missing_connection_string()
    {
        Assert.Throws<InvalidOperationException>(() => DatabaseConnectionGuard.EnsureTestDatabase(" "));
    }

    [Fact]
    public void Does_not_fall_back_from_test_to_dev()
    {
        var connectionString = "Server=localhost;Database=GymManagement_Dev;Trusted_Connection=True";
        Assert.Throws<InvalidOperationException>(() => DatabaseConnectionGuard.EnsureTestDatabase(connectionString));
    }

    [Theory]
    [InlineData("Development", "GymManagement_Dev")]
    [InlineData("development", "GymManagement_Dev")]
    [InlineData("Testing", "GymManagement_Test")]
    [InlineData("Production", ProductionDatabase)]
    [InlineData("production", ProductionDatabase)]
    public void Each_environment_accepts_its_own_database(string environment, string database)
    {
        DatabaseConnectionGuard.EnsureForEnvironment(environment, ConnectionTo(database), ProductionDatabase);
    }

    [Theory]
    [InlineData("Development", "GymManagement_Test")]
    [InlineData("Development", ProductionDatabase)]
    [InlineData("Testing", "GymManagement_Dev")]
    [InlineData("Testing", ProductionDatabase)]
    [InlineData("Production", "GymManagement_Dev")]
    [InlineData("Production", "GymManagement_Test")]
    [InlineData("Production", "another_database")]
    public void Each_environment_rejects_other_databases(string environment, string database)
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionGuard.EnsureForEnvironment(environment, ConnectionTo(database), ProductionDatabase));
        Assert.Contains($"Refusing to use database '{database}'", exception.Message);
    }

    [Theory]
    [InlineData("GymManagement_Dev")]
    [InlineData("GymManagement_Test")]
    [InlineData("gymmanagement_dev")]
    public void Production_cannot_be_configured_to_use_a_non_production_database(string database)
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionGuard.EnsureForEnvironment("Production", ConnectionTo(database), database));
        Assert.Contains("must not name", exception.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Production_requires_a_configured_database_name(string? productionDatabaseName)
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionGuard.EnsureForEnvironment("Production", ConnectionTo(ProductionDatabase), productionDatabaseName));
        Assert.Contains("DatabaseSafety:ProductionDatabaseName", exception.Message);
    }

    [Theory]
    [InlineData("Staging")]
    [InlineData("Prod")]
    [InlineData("")]
    [InlineData(null)]
    public void Unknown_environments_are_refused_for_every_database(string? environment)
    {
        foreach (var database in new[] { "GymManagement_Dev", "GymManagement_Test", ProductionDatabase })
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                DatabaseConnectionGuard.EnsureForEnvironment(environment, ConnectionTo(database), ProductionDatabase));
            Assert.Contains("no database safety rule", exception.Message);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Server=localhost;Trusted_Connection=True")]
    [InlineData("Server=localhost;Database=")]
    [InlineData("not a connection string")]
    public void Empty_or_invalid_connection_strings_are_refused_in_every_environment(string? connectionString)
    {
        foreach (var environment in new[] { "Development", "Testing", "Production" })
        {
            Assert.Throws<InvalidOperationException>(() =>
                DatabaseConnectionGuard.EnsureForEnvironment(environment, connectionString, ProductionDatabase));
        }
    }

    [Theory]
    [InlineData("Server=sql.example.test;Database=example_production;Initial Catalog=GymManagement_Dev")]
    [InlineData("Server=sql.example.test;Database=example_production;Database=GymManagement_Dev")]
    public void A_second_database_keyword_cannot_hide_the_real_target(string connectionString)
    {
        Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionGuard.EnsureForEnvironment("Production", connectionString, ProductionDatabase));
    }

    [Fact]
    public void Invalid_connection_string_errors_do_not_reveal_its_content()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionGuard.EnsureForEnvironment("Production", "Password=top-secret;broken", ProductionDatabase));
        Assert.DoesNotContain("top-secret", exception.ToString());
    }

    private const string ProductionDatabase = "example_production";

    private static string ConnectionTo(string database) =>
        $"Server=sql.example.test;Database={database};User Id=app;Password=secret";
}
