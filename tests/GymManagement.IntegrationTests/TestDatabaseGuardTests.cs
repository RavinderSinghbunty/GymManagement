using GymManagement.Application;

namespace GymManagement.IntegrationTests;

public class TestDatabaseGuardTests
{
    [Fact]
    public void Configured_connection_must_target_GymManagement_Test()
    {
        var connectionString = TestDatabaseGuard.GetRequiredTestConnectionString();
        Assert.Equal(DatabaseConnectionGuard.TestDatabaseName, DatabaseConnectionGuard.GetDatabaseName(connectionString));
        DatabaseConnectionGuard.EnsureTestDatabase(connectionString);
    }

    [Theory]
    [InlineData("Server=localhost;Database=GymManagement_Dev;Trusted_Connection=True")]
    [InlineData("Server=localhost;Database=master;Trusted_Connection=True")]
    [InlineData("Server=localhost;Database=RasoiX_Test;Trusted_Connection=True")]
    public void Refuses_non_test_databases(string connectionString)
    {
        Assert.Throws<InvalidOperationException>(() => DatabaseConnectionGuard.EnsureTestDatabase(connectionString));
    }

    [Fact]
    public void Refuses_production_connection()
    {
        var connectionString = "Server=prod-sql.smarterasp.net;Database=GymManagement_Test;User Id=app;Password=secret";
        Assert.Throws<InvalidOperationException>(() => DatabaseConnectionGuard.EnsureTestDatabase(connectionString));
    }
}
