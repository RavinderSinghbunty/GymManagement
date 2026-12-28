# Development Setup

## Project location

```
C:\SourceControl\GymManagement
```

Confirm the working directory before implementation work. Do not mix this portal with other repositories.

## Isolation

- Do not access or modify the RasoiX repository.
- Do not reuse RasoiX source code.
- Do not modify any existing projects or databases except the approved Gym Management databases.
- Do not access production or SmarterASP.NET during local development.

## Toolchain

Stage 1 installed the .NET 10 SDK side-by-side with .NET 11 and pinned this repository to .NET 10.

| Tool | Version |
| --- | --- |
| .NET SDK used by this repo | 10.0.405 (`global.json`) |
| Other installed .NET SDK | 11.0.101 (left unchanged) |
| Target framework | `net10.0` |
| ASP.NET Core / EF Core packages | 10.0.16 |
| Node.js | v24.17.0 |
| npm | 11.13.0 |
| Git | 2.54.0.windows.1 |

`dotnet --version` inside this repository should report `10.0.405`.

## SQL Server

| Item | Value |
| --- | --- |
| Server | `localhost` |
| Instance | default `MSSQLSERVER` |
| `@@SERVERNAME` | `RAVINDER-LAPTOP` |
| Version | SQL Server 2025 (RTM) 17.0.1000.7 |
| Edition | Standard Developer Edition (64-bit) |
| Development database | `GymManagement_Dev` |
| Test database | `GymManagement_Test` |
| Compatibility level | 150 |

## Admin provisioning

The initial admin account is created only in Development or Testing, and only when these User Secrets are present:

```powershell
dotnet user-secrets set "Admin:UserName" "admin" --project src/GymManagement.API
dotnet user-secrets set "Admin:Password" "<choose-a-strong-password>" --project src/GymManagement.API
dotnet user-secrets set "Admin:Email" "admin@local.test" --project src/GymManagement.API
```

There is no public registration endpoint. Do not commit admin credentials.

## First-time local configuration

From `C:\SourceControl\GymManagement`:

```powershell
dotnet tool restore
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=GymManagement_Dev;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true" --project src/GymManagement.API
dotnet user-secrets set "ConnectionStrings:GymManagementTest" "Server=localhost;Database=GymManagement_Test;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true" --project tests/GymManagement.IntegrationTests
```

Do not put these connection strings in committed `appsettings` files.

Apply migrations if needed:

```powershell
dotnet ef database update --project src/GymManagement.Infrastructure --startup-project src/GymManagement.API
```

## Run locally

API:

```powershell
dotnet run --project src/GymManagement.API --launch-profile http
```

Frontend:

```powershell
cd frontend
npm install
npm run dev
```

Then open:

- http://localhost:5173
- http://localhost:5168/health
- http://localhost:5168/swagger

The frontend health card calls `/health` through the Vite proxy.

## Verification commands

```powershell
dotnet --list-sdks
dotnet --version
dotnet restore
dotnet build
dotnet test
cd frontend
npm install
npm run build
sqlcmd -S localhost -E -d GymManagement_Dev -Q "SELECT DB_NAME(), compatibility_level FROM sys.databases WHERE name = DB_NAME();"
sqlcmd -S localhost -E -d GymManagement_Test -Q "SELECT DB_NAME(), compatibility_level FROM sys.databases WHERE name = DB_NAME();"
```

## Stage 1 notes

- `.NET 11` was not uninstalled.
- npm packages were installed only under `frontend/`.
- User secrets stay in the local user profile, outside Git.
