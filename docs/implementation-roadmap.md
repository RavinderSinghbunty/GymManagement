# Implementation Roadmap

This roadmap keeps the portal incremental. Each stage starts only after the previous stage is complete and explicitly approved.

## Stage 0 — Local project initialization and environment verification

**Status: complete**

- Inspected the Windows development environment
- Confirmed the project root `C:\SourceControl\GymManagement`
- Prepared initial documentation

## Stage 1 — Foundation implementation

**Status: complete**

- Installed .NET SDK 10.0.405 and pinned `global.json`
- Created the four-layer solution, test projects, and React PWA shell
- Created `GymManagement_Dev` and `GymManagement_Test` with compatibility level 150
- Added EF Core Identity foundation and the initial migration
- Added health, Swagger, `/api/v1`, logging, and exception handling
- Added database safety checks and automated tests

## Stage 2 — Member management

**Status: complete**

- Admin login, logout, HTTP-only cookies, and Admin role authorization
- Development-only admin provisioning from User Secrets
- Member registration, listing, search, pagination, sorting, edit, deactivate/reactivate
- Unique member codes that are not used as login credentials
- Hashed initial PINs
- Member device records and admin PIN reset / device revocation
- Member profile screen with placeholders for later modules

## Stage 3 — Membership plans and member subscriptions

**Status: complete**

- Membership plan create, list, edit, search, filter, activate/deactivate
- Member subscription assignment, renewal, cancellation, and history
- Price and duration snapshots
- Gym-local subscription status for Scheduled, Active, Expired, and Cancelled
- Member profile Membership section
- Basic dashboard membership counts

## Stage 4 — Fee collection and payment management

**Status: complete**

- Manual Cash, UPI, and Bank Transfer payment recording
- Partial payments and derived Unpaid / Partially Paid / Paid status
- Payment history, printable receipts, refunds, and reversals
- Outstanding fee and collection reports using Asia/Kolkata dates
- Member profile and subscription payment sections

## Stage 5 — QR attendance and member device activation

**Status: complete**

- Permanent gym attendance QR code
- Member device activation with the existing admin-issued PIN
- Remembered-device check-in, logout, and admin revocation
- Attendance eligibility, duplicate prevention, manual entry, and corrections
- Admin attendance list, summary, and member attendance history

## Stage 6 — Member self-service portal

**Status: complete**

- Member dashboard, profile, membership, payments, receipts, attendance history, and devices
- Remembered-device authentication with server-derived member identity
- Separate MemberDevice authorization, CSRF protection, and ownership checks
- Existing QR check-in workflow retained

## Stage 7 — Attendance engagement and motivation

**Status: complete** (pending owner review of the Stage 7 report)

- Member monthly attendance calendar using gym-local dates
- Current and longest attendance streaks calculated from existing attendance records
- Monthly attendance goals with a snapshotted target per calendar month
- Persistent achievement awards with unique member/achievement constraints
- Member engagement dashboard and achievements screen
- Admin engagement overview, attendance ranking, and streak statistics

## Stage 10 — QR attendance kiosk

**Status: implemented and tested locally; not deployed** (pending owner review and a test on the real tablet)

- Personal member QR with regeneration
- Kiosk registration, one-time activation, revocation and history
- Full-screen tablet scanning page using the existing attendance service
- The Stage 5 gym QR flow is still available

## Later stages (not started)

These are planning placeholders. Scope and order may be refined before implementation.

1. Performance pass: pagination, query shape, indexes, frontend lazy loading
2. Local hardening: validation, authorization checks, and additional integration tests

## Out of initial scope

Do not implement these unless a later approved stage adds them:

- Face recognition
- RFID
- Online payments
- Trainer management
- OTP or paid SMS
- Redis, RabbitMQ, microservices, MediatR, CQRS frameworks, generic repositories

## Stage gate

Later business modules must not start until Stage 7 is accepted and the next stage is explicitly approved.
