using GymManagement.Application;
using GymManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace GymManagement.API.Persistence;

public sealed class GymDbContextFactory : IDesignTimeDbContextFactory<GymDbContext>
{
    public GymDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets<Program>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        var databaseName = string.IsNullOrWhiteSpace(connectionString)
            ? string.Empty
            : DatabaseConnectionGuard.GetDatabaseName(connectionString);

        if (string.Equals(databaseName, DatabaseConnectionGuard.TestDatabaseName, StringComparison.Ordinal))
        {
            DatabaseConnectionGuard.EnsureTestDatabase(connectionString);
        }
        else
        {
            DatabaseConnectionGuard.EnsureDevelopmentDatabase(connectionString);
        }

        var options = new DbContextOptionsBuilder<GymDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new GymDbContext(options);
    }
}
