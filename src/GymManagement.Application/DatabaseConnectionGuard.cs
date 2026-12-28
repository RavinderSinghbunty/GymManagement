using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace GymManagement.Application;

public static class DatabaseConnectionGuard
{
    public const string DevelopmentDatabaseName = "GymManagement_Dev";
    public const string TestDatabaseName = "GymManagement_Test";
    public const string ProductionDatabaseNameKey = "DatabaseSafety:ProductionDatabaseName";

    private static readonly string[] ProductionMarkers =
    [
        "smarterasp",
        "smarterasp.net",
        "database.windows.net"
    ];

    /// <summary>
    /// Applies the database rule for the host environment. Environments without a rule are refused.
    /// </summary>
    public static void EnsureForEnvironment(
        string? environmentName,
        string? connectionString,
        string? productionDatabaseName)
    {
        if (string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase))
        {
            EnsureDevelopmentDatabase(connectionString);
        }
        else if (string.Equals(environmentName, "Testing", StringComparison.OrdinalIgnoreCase))
        {
            EnsureTestDatabase(connectionString);
        }
        else if (string.Equals(environmentName, "Production", StringComparison.OrdinalIgnoreCase))
        {
            EnsureProductionDatabase(connectionString, productionDatabaseName);
        }
        else
        {
            throw new InvalidOperationException(
                $"Environment '{environmentName}' has no database safety rule. Use Development, Testing, or Production.");
        }
    }

    public static void EnsureProductionDatabase(string? connectionString, string? productionDatabaseName)
    {
        var requiredDatabaseName = productionDatabaseName?.Trim();
        if (string.IsNullOrEmpty(requiredDatabaseName))
        {
            throw new InvalidOperationException(
                $"Production requires the '{ProductionDatabaseNameKey}' setting.");
        }

        if (IsNonProductionDatabase(requiredDatabaseName))
        {
            throw new InvalidOperationException(
                $"'{ProductionDatabaseNameKey}' must not name the Development or Testing database.");
        }

        EnsureDatabaseName(connectionString, requiredDatabaseName);
    }

    public static void EnsureDevelopmentDatabase(string? connectionString)
    {
        EnsureSafeConnection(connectionString, DevelopmentDatabaseName);
    }

    public static void EnsureTestDatabase(string? connectionString)
    {
        EnsureSafeConnection(connectionString, TestDatabaseName);
    }

    public static void EnsureSafeConnection([NotNull] string? connectionString, string requiredDatabaseName)
    {
        EnsureDatabaseName(connectionString, requiredDatabaseName);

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

    private static void EnsureDatabaseName([NotNull] string? connectionString, string requiredDatabaseName)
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
    }

    private static bool IsNonProductionDatabase(string databaseName) =>
        string.Equals(databaseName, DevelopmentDatabaseName, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(databaseName, TestDatabaseName, StringComparison.OrdinalIgnoreCase);

    private static string? GetValue(string connectionString, params string[] keys)
    {
        var builder = new DbConnectionStringBuilder();
        try
        {
            builder.ConnectionString = connectionString;
        }
        catch (ArgumentException)
        {
            // The original exception is dropped so connection string content cannot reach the logs.
            throw new InvalidOperationException("The SQL Server connection string is not valid.");
        }

        var values = keys.Where(builder.ContainsKey).Select(key => builder[key].ToString()?.Trim()).ToArray();
        if (values.Length > 1)
        {
            // SqlClient would let the last synonym win, so the checked value might not be the one used.
            throw new InvalidOperationException($"The SQL Server connection string sets '{keys[0]}' more than once.");
        }

        return values.SingleOrDefault();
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
