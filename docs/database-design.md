# Database Design

## Engine and environments

| Item | Decision |
| --- | --- |
| Engine | Microsoft SQL Server |
| Local instance | `localhost` / default instance `MSSQLSERVER` |
| Local version | SQL Server 2025 Developer Edition |
| Compatibility level | 150 |
| ORM | Entity Framework Core 10.0.16 |
| Development database | `GymManagement_Dev` |
| Test database | `GymManagement_Test` |

Production SmarterASP.NET must never be accessed during local development.

## Stage 1 database status

Created on 25 December 2026 after verifying `@@SERVERNAME`, edition, and version:

- Server: `RAVINDER-LAPTOP`
- Edition: Standard Developer Edition (64-bit)
- Version: SQL Server 2025 (RTM) 17.0.1000.7
- `GymManagement_Dev` created, compatibility level 150
- `GymManagement_Test` created, compatibility level 150

Existing databases belonging to other applications were left unchanged.

## Connection strings

Connection strings are not committed to Git. Local development uses .NET User Secrets.

Development:

```
Server=localhost;Database=GymManagement_Dev;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true
```

Test:

```
Server=localhost;Database=GymManagement_Test;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true
```

## Environment database protection

`DatabaseConnectionGuard` checks the connection string at startup, before any connection is opened. The API refuses to start if the check fails.

| Environment | Required database |
| --- | --- |
| `Development` | `GymManagement_Dev` |
| `Testing` | `GymManagement_Test` |
| `Production` | The name in `DatabaseSafety:ProductionDatabaseName` |
| Any other | None. Startup is refused. |

- Development and Testing also reject production-looking hosts such as SmarterASP.NET.
- Production refuses to start if `DatabaseSafety:ProductionDatabaseName` is missing, or if it names the Development or Testing database.
- The production database name is matched exactly, including letter case. It is not stored in source code.
- Empty or malformed connection strings, and strings that set the database with more than one keyword, are rejected.

Production settings are supplied by the host as environment variables:

```
ASPNETCORE_ENVIRONMENT=Production
DatabaseSafety__ProductionDatabaseName=<production database name>
ConnectionStrings__DefaultConnection=<production connection string>
```

Migrations and admin account provisioning run automatically only in Development and Testing. In Production, both are separate, deliberate steps. The EF Core design-time tools accept only the Development and Testing databases.

Integration tests:

- Use `GymManagement_Test` only
- Refuse production targets
- Refuse any database name other than `GymManagement_Test`
- Never fall back to `GymManagement_Dev`

## Applied migrations

- `20261225170916_InitialIdentity`: ASP.NET Core Identity tables
- `20261225173041_AddMembers`: `Members`, `MemberDevices`, `MemberCodeSequences`
- `20261225173109_FixMemberCodeSequenceKey`: `MemberCodeSequences.Year` is no longer an identity column
- `20261225173905_RenameMemberAccountStatus`: `Members.Status` renamed to `Members.AccountStatus`
- `20261225174743_AddMembershipPlansAndSubscriptions`: `MembershipPlans` and `MemberSubscriptions`
- `20261225183354_AddPaymentsRefundsAndReceipts`: `Payments`, `PaymentRefunds`, `PaymentReversals`, and `PaymentReceiptSequences`
- `20261225184111_AddAttendanceAndGymSettings`: `AttendanceRecords`, `GymSettings`, and member PIN lockout columns
- `20261226023636_AddAttendanceEngagement`: `MonthlyAttendanceGoals`, `MemberAchievements`, and `GymSettings.MonthlyAttendanceGoalDays`
- `20261228123341_AddKioskAttendance`: `MemberQrCredentials`, `AttendanceKiosks`, `AttendanceKioskEvents`, and nullable `AttendanceRecords.KioskId`

Identity tables were preserved. Unique indexes exist on `Members.MemberCode`, `Members.MobileNumber`, and `Members.UserId`. Additional indexes exist on `Members.FullName` and `Members.AccountStatus`.

`Members.AccountStatus` is the member account state (`Active` / `Inactive`). It is independent of membership subscription status.

`MembershipPlans.Price` and `MemberSubscriptions.AgreedPrice` use `decimal(18,2)`. Subscriptions keep plan name, price, and duration snapshots. Foreign keys from subscriptions to members and plans use restrict delete. A filtered unique index on `PreviousSubscriptionId` prevents branching renewal chains.

Payment amounts, refund amounts, and receipt sequences use `decimal(18,2)` where money is stored. `Payments.ReceiptNumber` and `Payments.IdempotencyKey` are unique. Financial foreign keys use restrict delete. Payments, refunds, and reversals are retained; corrections are recorded as refunds or reversals rather than edits or physical deletes.

Member PINs are stored as hashes. Device tokens are stored as hashes. Identity usernames for members are internal (`member-{id}`) and are not the member code. Timestamps are UTC. Deactivation changes account status rather than deleting the member.

`AttendanceRecords` stores UTC check-in time and the Asia/Kolkata attendance date. A unique index on `MemberId` and `AttendanceDate` prevents more than one check-in per gym day. Corrections keep the original check-in values and record the administrator and reason. Attendance foreign keys use restrict delete.

Stage 6 reused the existing member, subscription, payment, attendance, and device tables. No member-portal schema or migration was required.

Stage 7 added `MonthlyAttendanceGoals` with a unique index on `Year` and `Month`, and `MemberAchievements` with a unique index on `MemberId` and `AchievementCode`. Achievement foreign keys use restrict delete. `GymSettings.MonthlyAttendanceGoalDays` defaults to 12. Streaks and monthly progress remain derived from `AttendanceRecords`; they are not stored as authoritative counts.

The attendance kiosk adds three tables and one nullable column; existing rows are not changed. QR codes, activation codes and kiosk sessions are stored only as SHA-256 hashes. `AttendanceRecords.Method` can also be `Kiosk`, and `KioskId` shows which tablet recorded the visit. Kiosks are revoked, never deleted.

## Design principles

- One gym, approximately 500 members
- Server-side pagination for lists
- Efficient EF Core queries; no N+1 patterns
- Appropriate indexes on lookup, filter, and join columns
- Asia/Kolkata calendar dates for membership, fees, and attendance
- Keep the schema simple and explicit

## Planned business entities

These remain design notes until a later approved stage.

### Identity and access

- **User / Identity account**: ASP.NET Core Identity user for admins and members.
- **Role**: at least Admin and Member.
- **Member device**: remembered device bound to a member, with revocation support.
- **Initial PIN**: admin-issued credential used to activate a member device. Store a hash, not the raw PIN.

### Members and memberships

- **Member**: profile and personal information, linked to an Identity account.
- **Membership plan**: name, duration, fee, and active flag.
- **Membership**: assignment of a plan to a member, including start date, expiry date, and status.

### Fees and payments

- **Payment**: collection against a member subscription, using the subscription agreed-price snapshot as the fee source.
- **Payment refund**: partial or full refund against an original payment.
- **Payment reversal**: controlled correction that excludes a payment from net collections.
- **Outstanding balance**: derived from agreed price minus net successful payments after refunds and reversals.

### Attendance

- **Attendance record**: member, optional device, UTC check-in timestamp, gym-local date, method (`QR`, `Manual` or `Kiosk`), and correction audit fields.
- **Gym settings**: gym name, permanent attendance URL, expired-membership policy, maximum active devices, and default monthly attendance goal.
- **Monthly attendance goal**: snapshotted target days for a gym-local calendar month.
- **Member achievement**: persistent award of a catalog achievement to a member.

## Out of scope for the initial schema

- Face recognition templates
- RFID card mapping
- Online payment gateway transactions
- Trainer and class scheduling
