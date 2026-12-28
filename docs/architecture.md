# Architecture

## Purpose

This document records the approved architecture for the Gym Management Portal. Implementation must stay simple, lightweight, and suitable for one gym with approximately 500 members.

## System shape

The backend is a four-layer modular monolith. The frontend is a React PWA that talks to the ASP.NET Core Web API.

```mermaid
flowchart LR
  MemberDevice[Member mobile browser]
  AdminBrowser[Admin browser]
  Frontend[React PWA]
  API[GymManagement.API]
  Application[GymManagement.Application]
  Domain[GymManagement.Domain]
  Infrastructure[GymManagement.Infrastructure]
  Database[(SQL Server)]

  MemberDevice --> Frontend
  AdminBrowser --> Frontend
  Frontend --> API
  API --> Application
  API --> Infrastructure
  Application --> Domain
  Infrastructure --> Application
  Infrastructure --> Domain
  Infrastructure --> Database
```

## Backend solution structure

```
GymManagement.sln

src/
  GymManagement.API/
  GymManagement.Application/
  GymManagement.Domain/
  GymManagement.Infrastructure/

frontend/

tests/
  GymManagement.UnitTests/
  GymManagement.IntegrationTests/

docs/
deployment/
```

### Layer responsibilities

| Project | Responsibility |
| --- | --- |
| `GymManagement.Domain` | Domain entities, enums, and helpers, including Asia/Kolkata dates and fee calculation. No project dependencies. |
| `GymManagement.Application` | Application registration and shared safety rules such as database connection guards. Depends on Domain. |
| `GymManagement.Infrastructure` | EF Core, Identity persistence, SQL Server, and health checks. Depends on Application and Domain. |
| `GymManagement.API` | HTTP endpoints, cookies, Swagger, exception handling, and DI composition. Depends on Application and Infrastructure. |

### Project references

- Domain: no project dependencies.
- Application → Domain.
- Infrastructure → Application, Domain.
- API → Application, Infrastructure.
- UnitTests → Domain, Application.
- IntegrationTests → API, Infrastructure.

## Stage 1 foundation

Implemented:

- ASP.NET Core Web API targeting `net10.0`
- Central package versions pinned to EF Core / Identity 10.0.16
- `global.json` pinned to SDK 10.0.405
- Dependency injection for Application and Infrastructure
- Centralised exception handling
- Structured request logging
- `GET /health`
- `GET /api/v1/status`
- Swagger/OpenAPI in Development
- ASP.NET Core Identity with HTTP-only cookie configuration
- React + Vite + TypeScript PWA shell
- Member and admin layout placeholders
- Vite proxy for local API calls

Stage 2 added admin authentication and member management. Stage 3 added membership plans, member subscriptions, and basic dashboard counts. Stage 4 added manual fee collection, payment history, refunds, reversals, printable receipts, and collection reports. Stage 5 added remembered-device activation and QR attendance. Stage 6 added a member self-service portal that reuses the remembered-device session. Stage 7 added attendance calendars, streaks, monthly goals, achievements, and admin engagement analytics on top of the existing attendance records.

## Explicitly excluded

Do not introduce:

- MediatR
- CQRS frameworks
- Generic repositories
- Redis
- RabbitMQ
- Microservices
- Unnecessary abstractions

## Authentication

Approved decisions, with Identity foundation now registered:

- ASP.NET Core Identity
- Secure HTTP-only cookies
- Admin-created member accounts
- Admin-issued initial PIN
- Remembered member devices
- Device revocation
- No OTP or paid SMS service

Stage 2 implements admin login/logout, Admin role authorization, admin-created member accounts, hashed initial PINs, and device record/revocation. Member codes identify members only and are not authentication credentials. `AccountStatus` is separate from membership subscription status. Stage 3 stores subscription price and duration snapshots and resolves Scheduled/Active/Expired status from the Asia/Kolkata date when queried. Stage 4 records Cash, UPI, and Bank Transfer payments against subscription `AgreedPrice` snapshots. Payment status is derived from financial records and does not change subscription dates or status. Stage 5 activates member phones with the registered mobile number, the existing PIN, and remembered-device records, then records QR or manual attendance against gym-local dates. Stage 6 uses that same `GymManagement.Device` session for member-owned dashboard, profile, membership, payment, attendance, and device screens. Member identity is derived on the server. Admin APIs remain Admin-only. Cookie-authenticated member mutations require an antiforgery token. Stage 7 engagement APIs reuse the same member-device identity and Admin authorization. Streaks, monthly progress, and achievements are calculated from gym-local attendance dates. Monthly goal targets are snapshotted per calendar month so a later default change applies to the next month.

## Attendance

- The gym displays a permanent QR code.
- Members scan it with their own mobile phone's native camera.
- The remembered device identifies the member.
- After the attendance page opens, the member taps Check In.
- If the device is not remembered, the member activates it using the registered mobile number and the admin-issued PIN. Member codes remain internal identifiers and are not used for activation.
- The gym portal does not request camera permission.

## Timezone

All business dates use **Asia/Kolkata**. `GymManagement.Domain.GymTimeZone` resolves that zone, falling back to `India Standard Time` on Windows if the IANA id is unavailable.

## Frontend

- React + TypeScript
- Vite
- Tailwind CSS + shadcn/ui
- React Router
- Reusable API client
- Environment-based API URL via `VITE_API_BASE_URL`
- PWA manifest and service worker
- ARYA FITNESS dark admin sidebar and charcoal content surfaces
- Mobile-friendly ARYA FITNESS member layout

Local development uses a Vite proxy. Production is expected to serve the API and frontend from the same origin.

## Performance requirements

- Server-side pagination
- Efficient EF Core queries
- Appropriate SQL indexes
- No unnecessary database calls
- Lazy loading for larger admin modules
- Optimised production build

## Isolation rules

- All Gym Management work remains inside `C:\SourceControl\GymManagement`.
- Do not reuse or modify RasoiX source code.
- Do not modify existing projects or databases that belong to other applications.
- Do not access production or SmarterASP.NET during local development.
