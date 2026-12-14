# Super Admin Phase 6: Proposal

Platform support tickets, announcements, notifications, reports and analytics, exports, and platform settings.

Status: **proposal, awaiting approval.** No Phase 6 migration exists yet and no database has been changed for Phase 6.

---

## 0. Pre-Phase-6 gate (spec §3)

### 0.1 Fixes already made (uncommitted)

| # | Finding | Severity | Fix |
|---|---|---|---|
| F1 | **Notifications are readable across organizations.** `NotificationController` had `[Authorize]` commented out. It took `studentId`, `mentorId` and `organizationId` from the URL without checking them. Because of the global sign-in requirement, any signed-in user could still read, mark read or delete another organization's notifications, for example `GET /api/v1/notifications/organization/2` called with a KINI student token. | High (tenant isolation) | Every endpoint now checks the route ID against the token. Students are checked by the `StudentId` claim. Mentors are checked through `Mentors → Employees.UserId`. Organization admins are checked by their role plus the `OrganizationId` claim. Mark-read and delete now check that the notification belongs to the caller. A mismatch returns 403. All 233 tests pass. |
| F2 | The `/api/v1/organization/enrollment-approvals` API was not feature-gated, although its page (`/organization/approvals`) is gated by `admin.enrollment-approvals`. | Medium | Added to `FeatureRouteMap`. Basic and higher plans include this feature, so nobody loses access. |
| F3 | Three HR pages, `/employee/hr-settings`, `/employee/announcements` and `/employee/resources`, had no feature mapping. Their APIs (`/api/hr/*`) are gated by `hr.dashboard`, so the pages loaded and then failed. | Low (UX) | All three now map to `hr.dashboard`. |
| F4 | Seven Super Admin pages had no permission mapping, so their direct URLs were not guarded: students, employees, users, courses, analytics, reports and governance. | Low (the backend already enforces it) | Each now has a permission mapping. Reports will move to `reports.view` in Phase 6. |

Consistency check: every feature code and permission code used in the frontend maps and in `AccessCatalog.cs` exists in the database. No unknown codes were found.

### 0.2 Still open, not fixed

- **`backend/appsettings.json` holds live secrets**: the production database host and password, the JWT key, the SMTP app password, Zoom, MSG91 and OpenRouter keys. The file is git-ignored, so it isn't in the repository, but these secrets should be rotated and moved to user secrets or environment variables. This belongs to the Phase 7 security audit. It is noted here because a Phase 6 test instance must explicitly override the connection string and SMTP settings so that it never touches the production database or sends real email.
- `/super-admin/governance`, `/super-admin/courses`, `/super-admin/reports` (to be replaced in Phase 6) and `/organization/support` (to be replaced in Phase 6) are static or `localStorage` mocks.
- `/api/Calendar` is not feature-gated. It is also used by dashboard widgets, so it is left ungated to avoid breaking dashboards.

### 0.3 Authenticated browser verification: blocked on one setup step

Plan: run a separate backend on port **5149** against an **isolated database `kini_test_phase6`**, with a Vite instance on port **5174** pointed at it.
- SMTP points at a dead local port, so no real emails are sent. MSG91 is blanked.
- The test database gets the schema plus platform catalog rows only: plans, features, permissions, roles and migration history. It gets **no KINI or ORG-0002 data.**
- Five generated test platform users, one per platform role, are created. Their passwords are stored in `database/test-fixtures/phase6-test-accounts.local.json`, which is git-ignored and never printed.
- Test Institute A (Basic) and Test Institute B (Professional) are created through the real UI flows, including the Phase 4 checkout, proof and verification flow.

The local MySQL user `kini_app` only has rights on `talentspheredb9` and can't create a database. A MySQL root user must run the one-time command given in the chat reply. After that, `scratchpad/make_testdb.py` builds the test database, and it refuses to run if the database already has tables.

---

## 1. Reuse map (no duplicates)

| Need | Reuse | New |
|---|---|---|
| Permissions | `PlatformPermissions` / `PlatformRolePermissions`, `[PlatformPermission]`, `accessMaps.js` | Seed 15 permission codes (§4) |
| Audit | `IPlatformAuditLogger` / `PlatformAuditLogs` | — |
| File storage | `PrivateFileStorage.SaveDocumentAsync`: magic-byte check for PDF, PNG and JPG; random GUID names; private root; path-safe category | Size limit from settings; streaming download with ownership checks |
| Notifications | **Existing `Notifications` table and `NotificationService`**, used by org, student, mentor and employee bells | Add `SuperAdminId`, `DedupKey` (unique) and `Link` columns. Add new `NotificationType` enum values (an int column, so no schema change). Add token-based `/api/v1/notifications/me*` endpoints. |
| Org HR announcements | `HrAnnouncements` stays org-internal and **is not reused for platform announcements**, because it is owned by an organization | `PlatformAnnouncements` (+ targets, reads) |
| Revenue | `PlatformRevenueService` and `/super-admin/revenue` (Phase 4), extended | New breakdowns: new vs renewal, by plan, by organization, and status distribution |
| Payment settings | `PlatformPaymentSettings` (Phase 4), shown as a tab in Settings | — |
| Excel / PDF | ClosedXML and QuestPDF, both already referenced | — |
| CSV safety | `OrganizationLifecycleService.Csv()` (formula-safe) | Moved to a shared helper |
| Subscription reminder dedup | `SubscriptionNotifications` (Phase 4), unchanged | — |
| Org support page | `/organization/support` route (currently a `localStorage` mock) | Replaced by a real page |

---

## 2. Proposed schema (one migration: `AddPlatformOperations`)

All new tables are additive. They use `InnoDB` and `utf8mb4`, have foreign keys to `Organizations` and `SuperAdmins` with **Restrict** delete (tickets and history are never cascade-deleted), and have `CreatedAt`/`UpdatedAt` columns. Mutable rows get a `ConcurrencyStamp`.

1. **PlatformSupportTickets**
   - Columns:
     - Identity: `TicketId`, `TicketNumber` (unique, `SUP-2026-000123`), `OrganizationId` (FK).
     - Creator: `CreatedByType`, `CreatedById`, `CreatedByName`, `ContactEmail`.
     - Content: `Subject` (200), `Description` (8,000), `Category`, `RelatedModule`, `Priority`, `Status`, `AssignedToSuperAdminId` (FK, nullable).
     - SLA timestamps: `FirstResponseDueAt`, `FirstResponseAt`, `ResolutionDueAt`, `ResolvedAt`, `ClosedAt`.
     - SLA pause and reopen tracking: `SlaPausedAt`, `SlaPausedSeconds`, `ReopenCount`.
     - Timestamps: `LastActivityAt`, `CreatedAt`, `UpdatedAt`, `ConcurrencyStamp`.
   - Indexes:
     - (`OrganizationId`, `Status`)
     - (`Status`, `Priority`)
     - (`AssignedToSuperAdminId`, `Status`)
     - `CreatedAt`
2. **PlatformSupportMessages**
   - Columns: `MessageId`, `TicketId` (FK), `AuthorType` (Organization, Platform or System), `AuthorId`, `AuthorName`, `Body` (8,000, plain text), `IsInternal`, `CreatedAt`.
   - Index: (`TicketId`, `CreatedAt`).
3. **PlatformSupportAttachments**
   - Columns: `AttachmentId`, `TicketId` (FK), `MessageId` (FK, nullable), `IsInternal`, `StoragePath`, `OriginalFileName` (sanitized), `ContentType`, `SizeBytes`, `Sha256`, `UploadedByType`, `UploadedById`, `CreatedAt`, `ScanStatus` (`NotScanned` when no scanner is configured).
4. **PlatformSupportTicketHistory**
   - Columns: `HistoryId`, `TicketId`, `Action`, `FromValue`, `ToValue`, `ActorType`, `ActorId`, `ActorName`, `Note`, `CreatedAt`.
   - Append-only.
5. **PlatformSupportSlaPolicies**
   - Columns: `Priority` (PK), `FirstResponseMinutes`, `ResolutionMinutes`, `IsActive`, `UpdatedAt`, `UpdatedBy`.
   - Seeded defaults (configurable):

     | Priority | First response | Resolution |
     |---|---|---|
     | Critical | 60 min | 8 h |
     | High | 4 h | 24 h |
     | Medium | 12 h | 3 d |
     | Low | 24 h | 5 d |
6. **PlatformAnnouncements**
   - Columns:
     - Content: `AnnouncementId`, `Title` (200), `Body` (5,000, plain text with line breaks, HTML-encoded on output), `Type`, `Priority`.
     - Audience: `TargetScope` (All, Organizations or Plans), `AudienceJson` (OrganizationAdmins, Mentors, Employees, HR, Students, PlatformStaff).
     - Lifecycle: `Status` (Draft, Scheduled, Published, Unpublished, Archived), `PublishAt`, `ExpiresAt`, `PublishedAt`, `NotifiedAt` (prevents duplicate notifications).
     - Attachment: `AttachmentPath`, `AttachmentName`, `AttachmentType`.
     - Tracking: `CreatedBy`, `UpdatedBy`, timestamps, `ConcurrencyStamp`.
7. **PlatformAnnouncementTargets**
   - Columns: (`AnnouncementId`, `TargetType`, `TargetId`) as the primary key.
8. **PlatformAnnouncementReads**
   - Columns: (`AnnouncementId`, `ReaderType`, `ReaderId`) as the primary key, `ReadAt`.
9. **Notifications** (existing table): add `SuperAdminId` (FK, nullable), `DedupKey` (varchar 150, unique, nullable) and `Link` (varchar 300, nullable). Existing rows are unaffected: the new columns are NULL, and the unique index allows multiple NULLs.
10. **PlatformNotificationPreferences**
    - Columns: (`RecipientType`, `RecipientId`, `NotificationType`) as the primary key, `InApp`, `Email`, `UpdatedAt`.
11. **PlatformEmailOutbox**
    - Columns: `Id`, `ToEmail`, `Subject`, `HtmlBody`, `DedupKey` (unique), `Status` (Pending, Sent or Failed), `Attempts`, `NextAttemptAt`, `LastError` (exception type only, never secrets), `CreatedAt`, `SentAt`.
    - Index: (`Status`, `NextAttemptAt`).
12. **PlatformSettings**
    - Columns: `Key` (PK, e.g. `general`, `support`, `notifications`, `branding`, `maintenance`), `ValueJson`, `UpdatedAt`, `UpdatedBy`, `ConcurrencyStamp`.
    - Seeded with defaults. Secrets are never stored here; SMTP stays in configuration.

Seed data:
- 15 new platform permissions, mapped to roles as described in §4.
- The SUPER_ADMIN role gets all of them automatically.

**Backfill:** none. No existing rows are reassigned, and KINI and ORG-0002 are unaffected.

**Data loss:** none. The only change to an existing table is three nullable columns and one index on `Notifications`.

Following the Phase 3 to Phase 5 process, I will deliver:
- an exact idempotent SQL script,
- a rollback script,
- a JSON backup of `Notifications` and the permission tables,
- and a guarded `check|apply` script.

The migration is applied only after you approve it.

---

## 3. Behaviour

### Support tickets
- Statuses: Open → Assigned → In Progress → Waiting for Organization → Resolved → Closed, plus Reopened.
- Transitions are validated on the server. Every change writes a history row and an audit-log entry.
- An organization can reopen a ticket for 14 days after it is resolved. Platform staff can reopen it at any time. Messages and history are never deleted.
- **Organization side** (`/organization/support`, role `OrganizationAdmin`):
  - Organization admins can create, list, view, reply to, reopen and confirm closure of tickets.
  - `OrganizationId` always comes from the token.
  - Internal notes and internal attachments are filtered out on the server and never sent to the organization.
  - Support endpoints are **exempt from the expired-subscription read-only rule**, so a lapsed institute can still get help. They are **not** exempt from suspension, archiving or tenant checks.
- **Ticket number:** taken from the identity value inside the same transaction: `SUP-{yyyy}-{id:D6}`, with a unique index.
- **SLA:**
  - **Starts** when the ticket is created, and again when it is reopened.
  - **Pauses** while the status is *Waiting for Organization*.
  - The first-response timer **stops** at the first public platform reply.
  - The resolution timer **stops** at *Resolved*.
  - Due dates are computed with the configured business hours (D11).
  - "Overdue" and "SLA met %" are calculated only from stored timestamps. Tickets without a first response are shown as *pending*, never as *met*.

### Attachments
- Allowed types: PDF, PNG, JPG and JPEG. The extension must match the content's magic bytes, and the content-type sent by the browser is ignored.
- The maximum size is configurable (default 5 MB), with at most 5 files per message.
- Files get GUID names and live under the private root `support/{orgId}/…`.
- Downloads go through `GET …/attachments/{id}`, which re-checks the ticket's organization, the caller's permission and the internal flag. Responses use `Content-Disposition: attachment` and `X-Content-Type-Options: nosniff`.
- `ScanStatus` is `NotScanned`, because no antivirus is configured. This is a hook for Phase 7.

### Announcements
- Audience resolution happens **on the server, when reading**. An organization user sees an announcement only if:
  - it is Published,
  - `PublishAt ≤ now < ExpiresAt`,
  - the scope matches (All, or the user's organization is a target, or the organization's current plan is a target),
  - and the user's role is in the audience.
- Scheduled publishing and expiry are handled by a 1-minute hosted job. The job sends in-app notifications exactly once per announcement, guarded by `NotifiedAt` and `DedupKey`.
- The body is plain text, rendered with line breaks, and there is no raw HTML anywhere, which prevents stored XSS.
- Read and unread status is tracked per reader in `PlatformAnnouncementReads`.

### Notifications
- One set of token-based endpoints: `GET /api/v1/notifications/me`, `/me/unread-count`, `PUT /me/{id}/read` and `PUT /me/read-all`. They work for Super Admin staff and organization admins.
- The existing student, mentor and organization endpoints stay, with the F1 checks.
- Producers call `IPlatformNotifier.NotifyAsync(recipients, type, dedupKey, …)`, which writes in-app rows and queues email in the outbox. Producers include organization registration, approval, payment, expiry, usage limit, tickets and announcements.
- The outbox worker retries up to 5 times with backoff.
- In tests, `IEmailService` is replaced and the worker is disabled, so no real email is sent.

### Reports and analytics (`/super-admin/reports`)
- Sections: Platform overview, Organizations, Subscriptions, Payments, Revenue, Students, Mentors, Employees, Courses, Batches, Feature usage, Support.
- All values are server-side `COUNT` and `SUM` queries on real tables. The filters are date range, organization, organization status, plan, subscription status, payment status and report type.
- **Honest labels:**
  - Students have no creation date, so the chart is "Monthly *enrollments* (CourseEnrollments.EnrolledAt)" and never "registrations".
  - Organization growth uses `Organizations.CreatedDate`.
  - "Feature **availability**" (enabled by plan or override) is kept separate from usage. Real usage is only shown where it can be counted, for example the number of courses or live classes.
  - MRR and ARR are **estimates** from active, non-trial, Enforced subscriptions: monthly price, or annual price ÷ 12. This is kept apart from verified cash collections.
  - Renewal rate, churn and trial conversion are defined in the report and computed from `SubscriptionHistory`. When there is too little history, the report says "Not enough data" instead of showing a number.
- No student names, emails or phone numbers appear in platform reports. Only counts per organization are shown.

### Exports
- Formats: CSV, Excel and PDF.
- Every export:
  - repeats the server-side query with the same filters and permissions,
  - includes the generation time and the applied filters,
  - makes cells formula-safe,
  - and writes an audit entry.
- Row limits (D13):
  - CSV is streamed in pages of 1,000 rows.
  - Excel is capped at 50,000 rows.
  - PDF is capped at 5,000 rows.
  - A larger export is refused with "narrow the filters".

### Platform settings (`/super-admin/settings`)
- Tabs: General, Support (SLA, business hours, categories, default priority, escalation), Notifications, Branding, Maintenance **notice** (a banner only, with **no** lockout), and Payment (the existing Phase 4 settings).
- Changes require `settings.manage` and are audited. No secret is ever returned.

---

## 4. Permissions (new) and role mapping

New permissions:
- Support: `support.view`, `support.reply`, `support.assign`, `support.resolve`, `support.manage`, `support.export`
- Announcements: `announcements.view`, `announcements.create`, `announcements.edit`, `announcements.publish`, `announcements.archive`
- Reports and notifications: `reports.view`, `reports.export`, `notifications.view`
- Organization activity: `organizations.monitor`

`revenue.*` and `settings.*` already exist.

| Role | Gets |
|---|---|
| PLATFORM_ADMIN | support.* (all six), announcements.* (all five), reports.view, reports.export, notifications.view, organizations.monitor |
| PLATFORM_SUPPORT | support.view, support.reply, support.assign, support.resolve, announcements.view, reports.view, notifications.view. **Not** payments.verify, reports.export or settings.manage. |
| PLATFORM_FINANCE | reports.view, reports.export, notifications.view (revenue.* already granted). **Not** settings.manage or support. |
| PLATFORM_AUDITOR | support.view, announcements.view, reports.view, notifications.view, organizations.monitor. Read-only: no reply, assign, publish, export or manage. |

Ticket scope (D10): `support.view` lets a user read tickets, internal notes included. `support.reply`, `support.resolve` and `support.assign` act on tickets **assigned to you or unassigned**. `support.manage` acts on any ticket and can reassign tickets owned by others.

---

## 5. Decisions needed

- **D10 Ticket scope for support staff.**
  - Recommended: everyone with `support.view` can read all tickets, but can only act on tickets that are their own or unassigned.
  - Alternative: support staff can see only their own and unassigned tickets.
- **D11 SLA clock.**
  - Recommended: business hours Mon–Sat, 09:00–18:00 Asia/Kolkata, configurable, with Critical tickets running 24×7.
  - Alternative: 24×7 for all priorities.
- **D12 Email notifications.**
  - Recommended: outbox plus background sender with retries, in-app always, and email for staff-facing events and for replies to the organization.
  - Alternative: in-app only in Phase 6.
- **D13 Export size.**
  - Recommended: CSV streamed with no hard cap (paged), Excel ≤ 50k rows, PDF ≤ 5k rows, run synchronously.
  - Alternative: a background job queue with downloadable files. This is heavier and needs new storage.

## 6. Order of work after approval

1. Run the browser verification of Phase 4 and 5 on `kini_test_phase6` and fix anything it finds. This gates the work that depends on it.
2. Write the migration, SQL, rollback and backup scripts, then wait for your approval to apply.
3. Build the backend in this order: services, controllers, permissions, jobs, and tests (aiming for about 40 new tests).
4. Build the frontend in this order: support (Super Admin and organization), announcements, notification bell and center, reports, revenue extension, settings tabs, and sidebar "Operations" and "System" groups.
5. Run the full test suite, lint, build, and authenticated browser tests with Test Institute A and B and each platform role.
6. Write `docs/SUPER_ADMIN_PHASE6_REPORT.md`.

---

## 7. Migration ready for approval (design approved with D10 to D13 as recommended)

- EF migration: `backend/Migrations/20261126013534_AddPlatformOperations.cs`. Seed SQL is appended to `Up()`, and `Down()` removes the seeded permissions.
- Idempotent SQL: `database/superadmin_phase6_migration.sql`. Rollback: `database/superadmin_phase6_rollback.sql`.
- Guarded apply script: `scratchpad/apply_phase6.py check|apply [--db name]`. It runs only on a local database. It refuses unless Phase 5 is recorded, Phase 6 is not, and no Phase 6 objects exist. Before applying, it backs up `Notifications`, `PlatformPermissions` and `PlatformRolePermissions` to `database/backups/`, which is git-ignored.
- Statements:
  - 11 `CREATE TABLE`
  - 3 nullable `ADD` columns on `Notifications`, plus 1 foreign key to `SuperAdmins`
  - 16 indexes, 3 of them unique
  - Seeds: 15 permissions, role links, 4 SLA rows, 5 settings rows
- There is no `DROP`, `ALTER COLUMN` or `UPDATE` of existing data.
- Dry run (`check`) on `talentspheredb9`:
  - Phase 5 is recorded, Phase 6 is not, and no Phase 6 objects are present.
  - Row counts: Notifications 98, PlatformPermissions 32, PlatformRolePermissions 65.
- Expected role-link counts after applying:

  | Role | Links |
  |---|---|
  | SUPER_ADMIN | +15 |
  | PLATFORM_ADMIN | +15 |
  | PLATFORM_SUPPORT | +7 |
  | PLATFORM_FINANCE | +3 |
  | PLATFORM_AUDITOR | +5 |

- KINI and ORG-0002 are untouched. Existing notifications keep NULL in the new columns.
- **Don't restart the backend in tab c1 on the new build until the migration is applied.** The updated `Notification` model reads the new columns. The process running now is the Phase 5 build and is unaffected.
