using System.Data.Common;
using System.Text;
using GymManagement.Application;
using GymManagement.Infrastructure;
using GymManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

const string ConnectionEnv = "GYMMANAGEMENT_PRODUCTION_CONNECTION_STRING";
const string DatabaseNameEnv = "GYMMANAGEMENT_PRODUCTION_DATABASE_NAME";

if (!string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Production", StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("Set ASPNETCORE_ENVIRONMENT=Production before running this utility.");
    return 1;
}

var connectionString = Environment.GetEnvironmentVariable(ConnectionEnv);
var productionDatabaseName = Environment.GetEnvironmentVariable(DatabaseNameEnv);
if (string.IsNullOrWhiteSpace(connectionString) || string.IsNullOrWhiteSpace(productionDatabaseName))
{
    Console.Error.WriteLine(
        $"Set {ConnectionEnv} and {DatabaseNameEnv}. Do not store these values in appsettings or source control.");
    return 1;
}

try
{
    DatabaseConnectionGuard.EnsureProductionDatabase(connectionString, productionDatabaseName);
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

Console.WriteLine("ARYA FITNESS — one-time Production admin password reset");
Console.WriteLine("Target SQL Server (password hidden):");
WriteConnectionSummary(connectionString, productionDatabaseName);
Console.WriteLine();
Console.WriteLine("This utility only resets an existing account in the Admin role. It does not create accounts.");
Console.Write("Type PRODUCTION to confirm the target environment: ");
if (!string.Equals(Console.ReadLine()?.Trim(), "PRODUCTION", StringComparison.Ordinal))
{
    Console.Error.WriteLine("Environment confirmation failed. No changes were made.");
    return 1;
}

var builder = Host.CreateApplicationBuilder(args);
builder.Environment.EnvironmentName = "Production";
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["ConnectionStrings:DefaultConnection"] = connectionString,
    [DatabaseConnectionGuard.ProductionDatabaseNameKey] = productionDatabaseName.Trim()
});

builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
using var host = builder.Build();

using var scope = host.Services.CreateScope();
var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

Console.Write("Admin username or email: ");
var identifier = Console.ReadLine()?.Trim();
if (string.IsNullOrWhiteSpace(identifier))
{
    Console.Error.WriteLine("A username or email is required.");
    return 1;
}

var user = await FindUserAsync(userManager, identifier);
if (user is null)
{
    Console.Error.WriteLine("No matching account was found. No changes were made.");
    return 1;
}

if (!await userManager.IsInRoleAsync(user, IdentityRoles.Admin))
{
    Console.Error.WriteLine("That account is not in the Admin role. Member accounts cannot be reset with this utility.");
    return 1;
}

if (await userManager.IsInRoleAsync(user, IdentityRoles.Member) &&
    user.UserName?.StartsWith("member-", StringComparison.OrdinalIgnoreCase) == true)
{
    Console.Error.WriteLine("That account appears to be a member login, not an admin login.");
    return 1;
}

Console.WriteLine($"Matched admin account: {user.UserName}");
if (!string.IsNullOrWhiteSpace(user.Email))
{
    Console.WriteLine($"Email on file: {user.Email}");
}

Console.Write($"Type the username '{user.UserName}' again to confirm this account: ");
if (!string.Equals(Console.ReadLine()?.Trim(), user.UserName, StringComparison.Ordinal))
{
    Console.Error.WriteLine("Account confirmation failed. No changes were made.");
    return 1;
}

Console.Write("New password (input hidden): ");
var newPassword = ReadHiddenLine();
Console.Write("New password again (input hidden): ");
var confirmPassword = ReadHiddenLine();
if (string.IsNullOrWhiteSpace(newPassword) || !string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
{
    Console.Error.WriteLine("The two password entries did not match, or the password was empty.");
    return 1;
}

Console.Write("Type RESET to apply the new password: ");
if (!string.Equals(Console.ReadLine()?.Trim(), "RESET", StringComparison.Ordinal))
{
    Console.Error.WriteLine("Final confirmation failed. No changes were made.");
    return 1;
}

var token = await userManager.GeneratePasswordResetTokenAsync(user);
var result = await userManager.ResetPasswordAsync(user, token, newPassword);
if (!result.Succeeded)
{
    Console.Error.WriteLine("Identity rejected the new password:");
    foreach (var error in result.Errors)
    {
        Console.Error.WriteLine($"- {error.Description}");
    }

    return 1;
}

// ResetPasswordAsync rotates the security stamp, which invalidates existing admin sign-in cookies.
var stamp = await userManager.UpdateSecurityStampAsync(user);
if (!stamp.Succeeded)
{
    Console.Error.WriteLine("The password was changed, but the security stamp could not be refreshed. Sign out all admin sessions manually if needed.");
    return 1;
}

Console.WriteLine("Success. The admin password was reset.");
Console.WriteLine("Existing admin sign-in cookies should stop working on the next security-stamp check. Ask the admin to sign in again at https://www.aryafitness.com/admin/login");
return 0;

static async Task<ApplicationUser?> FindUserAsync(UserManager<ApplicationUser> userManager, string identifier)
{
    var user = identifier.Contains('@', StringComparison.Ordinal)
        ? await userManager.FindByEmailAsync(identifier)
        : await userManager.FindByNameAsync(identifier);

    if (user is not null)
    {
        return user;
    }

    return identifier.Contains('@', StringComparison.Ordinal)
        ? await userManager.FindByNameAsync(identifier)
        : await userManager.FindByEmailAsync(identifier);
}

static void WriteConnectionSummary(string connectionString, string expectedDatabaseName)
{
    var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
    string? Read(params string[] keys)
    {
        foreach (var key in keys)
        {
            if (builder.ContainsKey(key))
            {
                return builder[key]?.ToString();
            }
        }

        return null;
    }

    var dataSource = Read("Data Source", "Server", "Address", "Addr", "Network Address") ?? "(unknown server)";
    var database = DatabaseConnectionGuard.GetDatabaseName(connectionString);
    Console.WriteLine($"  Server: {dataSource}");
    Console.WriteLine($"  Database: {database}");
    Console.WriteLine($"  Expected database name: {expectedDatabaseName}");

    if (!string.Equals(database, expectedDatabaseName, StringComparison.Ordinal))
    {
        Console.Error.WriteLine("The connection string database name does not match the expected production database name.");
        Environment.Exit(1);
    }

    if (string.Equals(database, DatabaseConnectionGuard.DevelopmentDatabaseName, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(database, DatabaseConnectionGuard.TestDatabaseName, StringComparison.OrdinalIgnoreCase))
    {
        Console.Error.WriteLine("Refusing to run against the Development or Testing database.");
        Environment.Exit(1);
    }
}

static string ReadHiddenLine()
{
    var password = new StringBuilder();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            break;
        }

        if (key.Key == ConsoleKey.Backspace)
        {
            if (password.Length > 0)
            {
                password.Length--;
                Console.Write("\b \b");
            }

            continue;
        }

        if (char.IsControl(key.KeyChar))
        {
            continue;
        }

        password.Append(key.KeyChar);
        Console.Write('*');
    }

    return password.ToString();
}