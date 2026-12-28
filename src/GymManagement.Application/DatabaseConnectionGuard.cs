namespace GymManagement.Application;

public static class DatabaseConnectionGuard
{
    public const string DevelopmentDatabaseName = "GymManagement_Dev";
    public const string TestDatabaseName = "GymManagement_Test";

    private static readonly string[] ProductionMarkers =
    [
        "smarterasp",
        "smarterasp.net",
        "database.windows.net"
    ];

    public static void EnsureDevelopmentDatabase(string? connectionString)
    {
        EnsureSafeConnection(connectionString, DevelopmentDatabaseName);
    }

    public static void EnsureTestDatabase(string? connectionString)
    {
        EnsureSafeConnection(connectionString, TestDatabaseName);
    }

    public static void EnsureSafeConnection(string? connectionString, string requiredDatabaseName)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("A SQL Server connection string is required.");
        }

        var databaseName = GetDatabaseName(connectionString);
        if (!string.Equals(databaseName, requiredDatabaseName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Refusing to use database '{databaseName}'. This environment requires '{requiredDatabaseName}'.");
        }

        var dataSource = GetValue(connectionString, "Data Source", "Server", "Addr", "Address", "Network Address");
        if (ContainsProductionMarker(dataSource) || ContainsProductionMarker(connectionString))
        {
            throw new InvalidOperationException("Refusing to connect to a production SQL Server target.");
        }
    }

    public static string GetDatabaseName(string connectionString)
    {
        return GetValue(connectionString, "Initial Catalog", "Database") ?? string.Empty;
    }

    private static string? GetValue(string connectionString, params string[] keys)
    {
        foreach (var segment in connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separatorIndex = segment.IndexOf('=');
            if (separatorIndex <= 0)
            {
                continue;
            }

            var key = segment[..separatorIndex].Trim();
            var value = segment[(separatorIndex + 1)..].Trim();
            foreach (var expected in keys)
            {
                if (string.Equals(key, expected, StringComparison.OrdinalIgnoreCase))
                {
                    return value;
                }
            }
        }

        return null;
    }

    private static bool ContainsProductionMarker(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        foreach (var marker in ProductionMarkers)
        {
            if (value.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
