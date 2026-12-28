# Temporary Production admin password reset

One-time console utility. Uses ASP.NET Core Identity `UserManager.GeneratePasswordResetTokenAsync` and `ResetPasswordAsync` against the live Production database.

**Delete this folder after use.** Do not commit connection strings or run this against Development or Testing.

## Prerequisites

- .NET SDK 10 (same as the main solution)
- Production SQL connection string (SmarterASP.NET), provided only through environment variables in your shell session
- The production database name configured on the live API (`DatabaseSafety:ProductionDatabaseName`)

## Environment variables

| Variable | Purpose |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | Must be `Production` |
| `GYMMANAGEMENT_PRODUCTION_CONNECTION_STRING` | Full SQL Server connection string (never printed) |
| `GYMMANAGEMENT_PRODUCTION_DATABASE_NAME` | Must match `Initial Catalog` / `Database` in the connection string |

## Build and run (PowerShell)

```powershell
cd C:\SourceControl\GymManagement

$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:GYMMANAGEMENT_PRODUCTION_CONNECTION_STRING = '<paste connection string here>'
$env:GYMMANAGEMENT_PRODUCTION_DATABASE_NAME = '<production database name>'

dotnet run --project .\tools\AdminPasswordReset\AdminPasswordReset.csproj -c Release
```

Clear the variables when finished:

```powershell
Remove-Item Env:GYMMANAGEMENT_PRODUCTION_CONNECTION_STRING -ErrorAction SilentlyContinue
Remove-Item Env:GYMMANAGEMENT_PRODUCTION_DATABASE_NAME -ErrorAction SilentlyContinue
```

## Interactive prompts

1. Type `PRODUCTION` to confirm the environment (after the utility prints server and database names only).
2. Enter the admin **username** (admin sign-in uses `UserName`, not member mobile) or email on file.
3. Type the username again to confirm the matched account.
4. Enter the new password twice (hidden).
5. Type `RESET` for final confirmation.

Identity policy in this project: minimum length **8** characters (see `AddIdentity` in `DependencyInjection.cs`). Other default Identity rules may apply.

## Verify

1. Open https://www.aryafitness.com/admin/login in a private window (or sign out first).
2. Sign in with the admin username and the new password.
3. Confirm an old session (if any) no longer works after refresh.

## Session invalidation

`ResetPasswordAsync` updates the password hash through Identity. The utility also calls `UpdateSecurityStampAsync`, which rotates the security stamp. Admin auth uses the `GymManagement.Auth` cookie; when the stamp no longer matches, existing admin sessions are rejected on the next validation. The admin should use a fresh sign-in after the reset.

## Remove after use

```powershell
Remove-Item -Recurse -Force C:\SourceControl\GymManagement\tools\AdminPasswordReset
```

If you prefer to keep the folder for reference, do not commit it with secrets and do not leave production connection strings in your shell profile.