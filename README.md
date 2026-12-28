# Gym Management Portal

Simple, modern, mobile-friendly gym management portal for one gym, initially sized for approximately 500 members.

This repository is independent of any other application. All work stays inside `C:\SourceControl\GymManagement`. Production hosting (including SmarterASP.NET) must never be accessed during local development.

## Experiences

### Member Portal

- Member profile and personal information
- Membership details and expiry date
- Fee and payment history
- Attendance history
- QR-based attendance check-in

### Admin Portal

- Dashboard
- Member registration and management
- Membership plans
- Membership assignment and renewal
- Fee collection and payment history
- Outstanding fee tracking
- Attendance management
- Basic reports

## Out of initial scope

Face recognition, RFID, online payments, and trainer management are future features and are not part of the initial implementation.

## Approved technology stack

| Component | Technology |
| --- | --- |
| Frontend | React + TypeScript |
| Build | Vite |
| UI | Tailwind CSS + shadcn/ui |
| Application | PWA |
| Backend | ASP.NET Core Web API |
| Framework | .NET 10 LTS |
| Architecture | Four-layer modular monolith |
| ORM | Entity Framework Core 10 |
| Database | Microsoft SQL Server |
| Authentication | ASP.NET Core Identity |
| Attendance | QR code |
| Timezone | Asia/Kolkata |

## Local URLs

- Frontend: http://localhost:5173
- Admin login: http://localhost:5173/admin/login
- API: http://localhost:5168
- Health: http://localhost:5168/health
- Swagger: http://localhost:5168/swagger

Admin credentials are provisioned from .NET User Secrets and are not stored in Git.

## Documentation

- [Architecture](docs/architecture.md)
- [Database design](docs/database-design.md)
- [Development setup](docs/development-setup.md)
- [Implementation roadmap](docs/implementation-roadmap.md)

## Current status

**Stage 3 complete:** membership plans, member subscriptions, and basic dashboard counts are in place.

Fees, payments, and QR attendance are not implemented yet. The next stage starts only after explicit approval.
