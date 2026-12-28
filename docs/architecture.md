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
- This flow does not request camera permission.
- The kiosk below is a second way to check in. Both use `AttendanceService` and the same records. The phone flow stays available until its removal is approved.

### Attendance kiosk

A tablet at the entrance opens `/kiosk/attendance` and scans the personal QR that a member shows from `/member/qr`. Admins manage tablets under `/admin/kiosks`.

**Member QR**

- The QR contains `AF1-` and 256 random bits. It holds no personal data. The database stores only its SHA-256 hash.
- The value is kept in an HTTP-only cookie on the phone that created it, so another phone cannot show it. Creating a new QR there cancels the old one.
- A member has one active QR. A new QR, a PIN reset, a mobile number change and deactivation all cancel it immediately.
- **Limitation:** the QR does not prove who is holding it. A screenshot works for anyone until the member creates a new QR. The kiosk shows the member's name so staff can notice misuse.

**Kiosk identity**

- An admin registers a kiosk and gets an activation code. It works once, within 10 minutes, and only its hash is stored.
- Activation sets the HTTP-only cookie `GymManagement.Kiosk`, limited to `/api/v1/kiosk`. It lasts 30 days and is renewed while the kiosk is in use.
- The kiosk identity is accepted only by the kiosk endpoints. Admin, member and device sessions are not accepted there.
- Revoking takes effect at the next request. Registration, new codes, activation and revocation are kept in `AttendanceKioskEvents`.

**Check-in**

- The kiosk records attendance even when a membership is expired or unpaid. It refuses only members whose account an admin deactivated.
- One record per member per Asia/Kolkata day, enforced by the unique database index. A second scan shows the first check-in time.
- The tablet shows success only after the server confirms the record. There is no offline mode.
- Frames are read in memory on the tablet and are never stored or sent. The `zxing-wasm` decoder is served from this site, not from a CDN.

**Limits** (per API process; override with environment variables)

| Setting | Default | Counted per |
| --- | --- | --- |
| `RateLimits:KioskActivationsPerTenMinutes` | 10 | IP address |
| `RateLimits:KioskCheckInsPerMinute` | 60 | kiosk |
| `RateLimits:MemberQrChangesPerTenMinutes` | 10 | member |

**Production domains**

- Browsers offer the camera only on HTTPS (and on localhost). Use `https://www.aryafitness.com/kiosk/attendance`.
- `www.aryafitness.com` and `api.aryafitness.com` are the same site, so the `SameSite=Strict` cookies are sent. `Cors:AllowedOrigins` must contain the exact frontend origin. A preview address on another domain will not work.
- Cookies are `Secure` in Production.

**Tablet setup**

1. Set the tablet's date and time to automatic, turn off screen sleep while charging, and connect it to reliable Wi-Fi.
2. Open the kiosk address in an up-to-date Chrome (Android) or Safari (iPad). Do not use private browsing, which forgets the activation.
3. In the admin portal, register the kiosk and enter its code on the tablet.
4. Tap **Start camera** and allow the camera permanently for this site.
5. Choose the camera. The rear camera is the default. On a wall-mounted tablet, choose the front camera because it faces the member.
6. Tap the full-screen button. To stop people leaving the page, also use the tablet's own lock: screen pinning on Android or Guided Access on iPad. A website cannot block the Home button.
7. Reload the page after each release.

If a tablet is lost or replaced, revoke its kiosk and register a new one.

## Member photos

- Photos are files on disk. `Members.PhotoPath` holds only the file name (`<member id>.jpg`, `.png` or `.webp`), never a path or URL.
- Only admins can upload or read photos, through `/api/v1/members/{id}/photo`. The folder is never served as static files.
- `MemberPhotos:StoragePath` sets the folder. It can be absolute or relative to the application folder. When it is empty, photos go to `App_Data/member-photos` inside the application folder.
- When a folder is configured, photos already in `App_Data/member-photos` stay readable until they are replaced.
- Publishing does not include photos, and the database does not contain them. Copy and back up the photo folder separately.

### SmarterASP.NET

Keep photos outside the published folder so a deployment cannot remove them.

1. Using FTP or the File Manager, create `aryafitness-data/member-photos` next to the API folder (`aryafitnessapi`), not inside it.
2. Make sure no website or virtual directory points to `aryafitness-data` or to its parent folder. Otherwise photos could be opened without signing in.
3. Set the environment variable `MemberPhotos__StoragePath` to `../aryafitness-data/member-photos` and restart the site.
4. Copy existing photos into the new folder, keeping their file names.
5. Upload a photo from the member edit page and check that the file appears in the new folder. If the upload fails, give the site's application pool write permission on `aryafitness-data`.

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
