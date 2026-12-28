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
}
