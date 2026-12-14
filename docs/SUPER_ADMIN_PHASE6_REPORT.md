# Super Admin Phase 6 — Platform Operations: Implementation Report

Date: 26 Nov 2026 · Baseline commit: `614f3db` · Nothing committed, pushed or deployed.

Phase 6 adds support tickets with SLA tracking, platform announcements, centralized notifications with an email outbox, real reports with CSV/Excel/PDF exports, and platform settings. Browser verification ran against the **local dev database** (`talentspheredb9`), not an isolated one. The isolated database could not be created (see §18).

---

## 1. Phase 4 and Phase 5 Browser Verification Results

Test set-up (local dev DB, clearly labelled test records):

| Record | Details |
|---|---|
| Test Institute A (ORG-0003, id 3) | Registered through the public form, approved in the Super Admin UI, **Basic** monthly plan, paid with a test UPI proof |
| Test Institute B (ORG-0004, id 4) | Created by Platform Admin, **Professional** trial |
| 5 platform staff | `sa`, `admin`, `finance`, `support`, `auditor` `@kini-test.test`, one per role. Generated passwords and MFA keys are in the git-ignored `database/test-fixtures/phase6-devdb-test-accounts.local.json` |

The backend ran in **test mode** during verification:
- SMTP pointed at a closed local port; delivery failures were confirmed in the log.
- MSG91, Zoom and OpenRouter keys were replaced.
- The email outbox worker was off.

| Check | Result | How |
|---|---|---|
| Super Admin password sign-in + first-time MFA set-up | ✅ | Browser |
| Public registration → Pending approval → staff notified | ✅ | API + browser bell |
| Approve from Organizations page (confirm dialog) | ✅ | Browser |
| Activation email | ✅ blocked as intended (SMTP refused) | Log |
| Owner activation (single-use token) → owner sign-in | ✅ | API + browser |
| Assign Basic (paid) / Professional (trial) | ✅ | API |
| Org submits UTR + screenshot → "Pending verification" | ✅ | Browser (org portal) |
| Finance verifies; Support / Auditor get 403 | ✅ | API |
| Invoice `KINI-2026-00001` (₹1,999) generated; A downloads PDF; B gets 404 | ✅ | API |
| Plan feature gates: Basic gets `FEATURE_DISABLED` on employees, departments, teams, branches, HR; Professional allowed | ✅ | API |
| Organization ID spoofing: B posted a branch with A's `organizationId` → stored under B (server uses the token) | ✅ | API + DB |
| Platform-role page access: Support's sidebar hides Billing, Settings and Audit; typing those URLs shows a 403 page | ✅ | Browser |
| Super Admin dashboard revenue visible to Support / Platform Admin | ❌ → **fixed** (§19) | Browser + API |
| "Sample data" banner on real pages (payments, revenue, subscriptions, reports, settings, plans) | ❌ → **fixed** (§19) | Browser |
| HR dashboard (`/api/hr/dashboard`) 500 for every organization | ❌ → **fixed** (§19) | API |

## 2. Features Completed

- **Support tickets** for organizations and platform staff:
  - SLA policies per priority, with business hours and a 24×7 option for Critical.
  - Assignment, internal notes, a status workflow, reopen window, private attachments, workload stats and exports.
- **Announcements**:
  - Draft, scheduled, published, unpublished and archived states.
  - Targeting by organizations, plans or audience, plus expiry, read tracking and a plain-text-only display.
- **Centralized notifications** for platform staff: bell, unread count, notification center, per-type preferences and a deduplicated email outbox with retries. They are wired into existing flows: registration, approval, payments, renewals, expiry, usage limits and tickets.
- **Reports and analytics**: 13 sections built from real data, with notes on how each figure is calculated. Course payments are excluded from platform revenue.
- **Exports**: CSV (streamed), Excel (≤ 50k rows) and PDF (≤ 5k rows, branded), all audited.
- **Platform settings**: general, support/SLA, notifications, branding (logo stored privately), payment, and a maintenance **notice**. The notice does not lock anyone out.

## 3. Files Created (Phase 6)

**Backend**
- `Models/PlatformOperations.cs`
- `Services/Operations/`:
  - `OperationsCommon.cs`, `PlatformSettingsService.cs`
  - `PlatformNotifier.cs`, `PlatformEventPublisher.cs`
  - `SupportTicketService.cs`, `AnnouncementService.cs`
  - `PlatformReportsService.cs` (+ `.Sections.cs`, `.Export.cs`)
  - `OperationsJobs.cs`
- `Controllers/OperationsControllers.cs`
- `Migrations/20261126013534_AddPlatformOperations.cs` (+ `.Designer.cs`)
- `backend.Tests/PlatformOperationsTests.cs`

**Frontend**
- Shared: `shared/services/operationsApi.js`, `shared/utils/operationsFormat.js`
- Shared components: `shared/components/PlatformNotices.jsx`, `shared/components/support/TicketThread.jsx`, `shared/components/reports/ReportBlocks.jsx`
- Super Admin pages: `features/super-admin/pages/SuperAdminSupport.jsx`, `SuperAdminSupportTicket.jsx`, `SuperAdminAnnouncements.jsx`
- Super Admin component: `features/super-admin/components/PlatformSettingsSection.jsx`
- Organization pages: `features/organization/pages/OrganizationSupport.jsx`, `OrganizationSupportTicket.jsx`

**Database and docs**
- `database/superadmin_phase6_migration.sql`, `database/superadmin_phase6_rollback.sql`
- `docs/SUPER_ADMIN_PHASE6_PROPOSAL.md`, this report

## 4. Files Modified (Phase 6)

**Backend**
- `Controllers/NotificationController.cs`: cross-tenant IDOR fixed.
- `Controllers/SuperAdminPlatformController.cs`: dashboard data filtered per role.
- `Data/ApplicationDbContext.cs`, `Models/Notification.cs`, `EnumsFolder/NotificationType.cs`, `EnumsFolder/ReferenceType.cs`
- `Program.cs`, `Middleware/ExceptionMiddleware.cs` (usage-limit notifications)
- `Services/Access/AccessCatalog.cs`
- `Services/Billing/SubscriptionLifecycleJobs.cs`, `SubscriptionBillingService.cs`, `PlatformRevenueService.cs`
- `Services/OrganizationLifecycleService.cs`
- `Services/SuperAdminPlatformService.cs`: `ForViewer` filtering.
- `Repositories/DashboardRepository.cs`: HR dashboard 500 fix.
- `Migrations/ApplicationDbContextModelSnapshot.cs`

**Frontend**
- `app/routes/AppRoutes.jsx`, `shared/constants/routeConstants.js`, `shared/constants/accessMaps.js`
- `features/dashboard/components/Sidebar.jsx`, `shared/layouts/DashboardLayout.jsx`, `shared/utils/notificationDestination.js`
- `features/super-admin/pages/`: `SuperAdminReports.jsx` (was a mock), `SuperAdminNotifications.jsx` (was a localStorage mock), `SuperAdminSettings.jsx`, `SuperAdminRevenue.jsx`, `SuperAdminDashboard.jsx`
- `features/super-admin/components/SuperAdminSampleBanner.jsx`

**Other**
- `.gitignore`: test fixtures ignored; Phase 6 SQL files allowed.

## 5. APIs Implemented

Super Admin APIs. All need a full MFA Super Admin session plus the listed platform permission.

| Endpoint | Purpose | Permission |
|---|---|---|
| `GET /api/v1/super-admin/support-tickets` (+ `/stats`, `/agents`, `/{id}`) | List and read tickets | `support.view` |
| `POST .../{id}/assign` | Assign | `support.assign` |
| `POST .../{id}/reply` · `/internal-note` | Reply or add an internal note (multipart) | `support.reply` |
| `POST .../{id}/status` · `/priority` · `/resolve` · `/close` · `/reopen` | Change status or priority, resolve, close, reopen | `support.resolve` (D10 scope rules) |
| `GET .../{id}/attachments/{aid}` | Download an attachment | `support.view` |
| `GET/POST/PUT /api/v1/super-admin/announcements` (+ `/stats`, `/options`, `/{id}/history`) | List, create, edit | `announcements.view` · `.create` · `.edit` |
| `POST .../{id}/publish` · `/unpublish` | Publish or unpublish | `announcements.publish` |
| `POST .../{id}/archive` | Archive | `announcements.archive` |
| `GET /api/v1/super-admin/reports/options` · `/{section}` | Report options and sections | `reports.view` (+ section permission) |
| `GET /api/v1/super-admin/reports/export?type=&format=csv\|xlsx\|pdf` | Export | `reports.export` / `revenue.export` / `support.export` |
| `GET/PUT /api/v1/super-admin/platform-settings` · `/{section}` · `/sla` | Read or update settings | `settings.view` / `settings.manage` |
| `POST/DELETE /api/v1/super-admin/platform-settings/logo` | Upload or remove the logo | `settings.manage` |

Organization, shared and public APIs:

| Endpoint | Purpose | Who can call it |
|---|---|---|
| `/api/v1/organization/support-tickets`: options, list, create (multipart), get, reply, reopen, close, attachments | Institute support | The organization owner; the server always uses the organization ID from the token |
| `GET /api/v1/announcements/feed` (alias `/api/v1/organization/announcements`) · `POST /{id}/read` · attachment | Announcement feed | Any signed-in user, filtered by the server |
| `GET /api/v1/notifications/me` · `/unread-count` · `/{id}/read` · `/read-all` · `GET/PUT /preferences` | Staff notifications | Platform staff (own rows only) |
| `GET /api/v1/platform/info` · `/logo` | Platform name, branding and maintenance notice | Anonymous; contains no secrets and no storage paths |

## 6. Frontend Routes

| Route | Page |
|---|---|
| `/super-admin/support` | Support Tickets |
| `/super-admin/support/:ticketId` | Ticket details |
| `/super-admin/announcements` | Announcements |
| `/super-admin/reports` | Reports & Analytics (rewritten from a mock) |
| `/super-admin/notifications` | Notifications (rewritten from a localStorage mock) |
| `/super-admin/settings` | Settings: new tabs General, Support & SLA, Notifications, Branding, Maintenance; existing Payment tab |
| `/organization/support` | Institute support; replaces the Operations Center mock |
| `/organization/support/:ticketId` | Institute ticket details |

The sidebar has a new Operations group (Support Tickets, Announcements, Reports & Analytics, Notifications), a System group, and Support for organization admins. Route-to-permission maps were updated.

## 7. Database Changes

The migration `AddPlatformOperations` adds 11 tables:
- `PlatformSupportTickets`, `PlatformSupportMessages`, `PlatformSupportAttachments`, `PlatformSupportTicketHistory`, `PlatformSupportSlaPolicies`
- `PlatformAnnouncements`, `PlatformAnnouncementTargets`, `PlatformAnnouncementReads`
- `PlatformNotificationPreferences`, `PlatformEmailOutbox`, `PlatformSettings`

`Notifications` gets 3 nullable columns: `SuperAdminId`, `DedupKey` (unique) and `Link`. Existing rows are untouched.

Seed data:
- 15 permissions.
- Role links: SUPER_ADMIN 15, PLATFORM_ADMIN 15, SUPPORT 7, FINANCE 3, AUDITOR 5.
- 4 SLA policies: Critical 60/480 min, 24×7; High 240/1440; Medium 720/4320; Low 1440/7200.
- 5 settings rows.

## 8. Migration Status

Applied to local `talentspheredb9` on 26 Nov 2026 after your approval:
- 40/40 statements succeeded.
- Backups are in `database/backups/talentspheredb9_{Notifications,PlatformPermissions,PlatformRolePermissions}_before_phase6_20261126_071339.json` (git-ignored).
- After the migration: PlatformPermissions 47, PlatformRolePermissions 110, Notifications 98 (unchanged).

**Not applied to production.**

## 9. Support Ticket Implementation

- **Ticket numbers:** `SUP-{yyyy}-{id:D6}`.
- **Creation limit:** 30 tickets per day per organization.
- **Validation:** subject, category, priority, module, contact email and description are validated on the server.
- **SLA:**
  - Calculated from the ticket's own timestamps, in business hours (Mon–Sat 09:00–18:00 Asia/Kolkata); Critical runs 24×7.
  - First response stops at the first public staff reply.
  - The SLA pauses while the ticket is *Waiting for organization*, and due times move forward by the paused business time.
  - Reopening restarts the resolution clock.
  - Verified in the browser test: ticket created Thu 17:43 IST, High priority → first response due Fri 12:43 IST.
- **D10:** `support.view` can read every ticket. Acting on a ticket requires owning it or it being unassigned, unless the user has `support.manage`. Resolving requires a note.
- **Privacy:**
  - Organizations never see internal notes or the names of individual staff.
  - Attachments are stored privately and served only to the owning organization or staff. B gets 404, an anonymous request gets 401.
  - Only PDF, PNG and JPG are allowed, and the file content must match its extension. A `.exe` and a disguised `.png` were both rejected.

## 10. Announcement Implementation

- **States:** Draft → Scheduled / Published → Unpublished / Archived; Expired is derived from the expiry date. A background job publishes scheduled items and sends their notifications exactly once.
- **Targeting:** all, specific organizations, or plans, combined with audiences. The server enforces targeting: the Basic-only test announcement reached A, not B, and B got 404 when trying to mark it read.
- **Display:** bodies are shown only as text. `<script>` and `<img onerror>` appeared as literal text in the browser.

## 11. Notification Implementation

- **Storage:** the existing `Notifications` table is reused for staff rows (`SuperAdminId`, never `OrganizationId`).
- **Who gets what:** recipients are chosen by permission. In the test, Super Admin received registration, approval, payment and ticket events; Finance received only the payment event.
- **Dedup and preferences:** a unique `DedupKey` prevents duplicates. Per-type in-app and email preferences and global settings are respected.
- **Email:** queued in `PlatformEmailOutbox` and sent by a background worker (backoff 1/5/15/60 min; marked Failed after 5 tries).
- **Failure handling:** notification failures never break the business action that triggered them.

## 12. Reports and Analytics Implementation

- **Sections (13):** overview, organizations, subscriptions, payments, revenue, students, mentors, employees, courses, batches, features, support, monitoring.
- **Revenue rules:**
  - Revenue counts only verified **platform subscription** payments; student course payments are excluded.
  - MRR and ARR are labelled as estimates.
  - Refunds are shown as "not supported" rather than as invented values.
- **Permission fix:** the overview's "Verified collections" figure and chart are now removed on the server for viewers without `revenue.view` (§19).

## 13. Export Implementation

- **Formats:** CSV is streamed with a BOM and protected against formula injection. Excel uses ClosedXML (≤ 50k rows). PDF uses QuestPDF (≤ 5k rows) with the platform's branding.
- **Privacy and audit:** UTRs are masked (`…0001`), and every export is recorded as `Report.Exported`.
- **Verified:** Finance downloaded the payments and organizations exports in all three formats and the file signatures were correct (`"`, `PK`, `%PDF`). Support and Auditor are refused (403), which matches the approved role seeds: neither has an export permission.

## 14. Permission Integration

15 new platform permissions are enforced on the server with `[PlatformPermission]` and service checks. The UI also hides buttons the user can't use, but the server checks are what protect the data.

Role matrix observed with the test accounts (HTTP status):

| Endpoint | Platform Admin | Finance | Support | Auditor |
|---|---|---|---|---|
| organizations | 200 | 403 | 200 | 200 |
| payments / invoices / revenue | 403 | 200 | 403 | 200 |
| support-tickets / announcements | 200 | 403 | 200 | 200 |
| reports/revenue | 403 | 200 | 403 | 200 |
| platform-settings / platform-users | 403 | 403 | 403 | 403 |
| audit-logs | 403 | 403 | 403 | 200 |
| dashboard revenue figures (after fix) | hidden | shown | hidden | shown |

## 15. Tenant Isolation Results

All checks against Test Institute B (a different tenant) passed:
- B can't read, reply to or close A's ticket, and can't download its attachment (404).
- B's ticket list is empty.
- B can't see A's plan-targeted announcement and can't mark it read.
- B can't download A's invoice.
- A branch posted with A's `organizationId` from B's token was stored under B.
- The notification IDOR fixed before Phase 6 is covered by a unit test.

## 16. Backend Testing Results

`dotnet test backend.Tests -c Release`: **256 passed, 0 failed.**
- 233 tests existed before Phase 6.
- Phase 6 adds 23: 21 from the build, plus 2 for the fixes in this pass (overview collections hidden from viewers without `revenue.view`; dashboard revenue and audit hidden per role).

## 17. Frontend Build Results

- `vite build` passes.
- ESLint is clean on every Phase 6 file and the two pages changed in this pass.
- 4 errors and 1 warning remain in **older** Super Admin pages that Phase 6 did not touch: `SuperAdminDemoDashboard.jsx`, `SuperAdminStudentDetails.jsx`, `SuperAdminUsers.jsx`, `SuperAdminEmployees.jsx` (§20).

## 18. Browser Testing Results

**Environment.** The isolated database `kini_test_phase6` could not be created: the app's MySQL user has no CREATE privilege, and the root command never completed. With your approval, testing used the local dev DB with labelled test records. Production was never touched. Two browser origins kept the sessions apart: `:5173` for staff, and a temporary `:5180` frontend for the institute owner.

**Verified in the browser**
- Staff side:
  - Super Admin sign-in and MFA set-up; dashboard; Organizations list and the approve dialog.
  - Phase 6 pages load without errors: Support list and detail, Announcements, Reports, Notifications, Settings, Payments, Invoices, Revenue, Subscriptions.
  - The Support role's sidebar, its direct-URL 403 pages, hidden export buttons and the filtered dashboard.
- Institute side:
  - Owner sign-in; the subscription page and submitting payment proof with a screenshot.
  - Creating a support ticket with an attachment.
  - The maintenance notice and announcement banners, rendered safely.

**Verified only through the API**
- Finance verification.
- The role matrix and isolation checks.
- Export file contents.
- Announcement publishing, settings updates, SLA, and feature gates.

**Not verified in the browser**
- The browser views of the Finance, Auditor and Platform Admin roles.
- Test Institute B's portal.
- The announcement editor form.
- The notification preferences UI.
- Visual checks of report charts and of the Excel and PDF files.
- The logo upload.
- Dark mode and mobile layouts.
- The HR employee portal.
- Real email delivery (deliberately blocked).
- The overdue-SLA alerts as they fire.

## 19. Existing Issues (found and fixed during verification)

1. **Dashboard revenue leak (pre-Phase 6).** `/super-admin/dashboard` sent revenue figures, the monthly revenue series, renewal prices and recent audit activity to every role with `dashboard.view`. It now blanks them on the server for viewers without `revenue.view` / `audit.view` / `payments.view`, and the page hides those cards.
2. **Overview report leak (Phase 6).** Support saw "Verified collections". It is now removed for viewers without `revenue.view`.
3. **Stale "Sample data" banner.** It appeared on real pages: payments, revenue, plans, subscriptions, users, reports, settings. It is now limited to Analytics and Governance, which still use sample data.
4. **HR dashboard 500 for every organization (pre-Phase 6).** `string.Equals(..., OrdinalIgnoreCase)` couldn't be translated to MySQL. It now uses `==`; the column collation is already case-insensitive.
5. **Settings update returned 500 on a malformed body.** It now returns 400.
6. **Misleading "Active Organizations" card.** It counts organizations with a current subscription, so it was relabelled "Organizations on a Plan".

## 20. Pending Issues

**Phase 7 (security)**
- `ExceptionMiddleware` returns `exception.Message` to clients on every 500, in all environments.
- `EmailService` logs the SMTP username and password length.
- `appsettings.json` holds live production secrets (git-ignored); rotation is still pending.

**Configuration**
- The Basic plan has `maxBranches = 1`, but the `branches` feature is disabled for Basic, so Basic institutes can't create any branch. Decide which is intended.

**Pre-existing UI**
- 4 lint errors in older Super Admin pages (§17).
- The Analytics and Governance pages still show sample data.

**Test environment**
- The isolated test database is still not created. To repeat this verification in isolation, run once as MySQL root:
  `CREATE DATABASE kini_test_phase6 …; GRANT ALL ON kini_test_phase6.* TO 'kini_app'@'localhost';`

**Test records left in local `talentspheredb9`** (listed for your decision; nothing was deleted):

| Table | Rows |
|---|---|
| `SuperAdmins` | 2–6 (`*@kini-test.test`) and their `PlatformUserRoles` |
| `Organizations` | 3 (Test Institute A), 4 (Test Institute B) |
| Billing | Their subscriptions, orders 1–2, payment 1, invoice `KINI-2026-00001` |
| `Branches` | 2 ("TEST B into A", org 4) |
| Support | `PlatformSupportTickets` 1, with its messages, attachment and history |
| Announcements | `PlatformAnnouncements` 1 |
| `Notifications` / `PlatformAuditLogs` | Rows created by these actions |
| `PlatformEmailOutbox` | 1–16: all test emails, marked **Failed** ("Cancelled: local Phase 6 browser test, never sent") so the worker never sends them. 4 were addressed to the real Super Admin. |
| `PlatformPaymentSettings` | Was empty; now holds a fake test UPI (`kini-local-test@testupi`, "LOCAL TEST ONLY"). It must be replaced with real details or removed before real local payment testing. |
| `PlatformSettings` | The maintenance notice was turned on for the test, then off again |

## 21. Git Status

- Nothing is committed. The baseline is still `614f3db`; 169 changed or untracked paths cover Phases 1–6.
- Confirmed git-ignored: `database/backups/`, `database/test-fixtures/*.local.json`, `backend/appsettings.json`.
- A scan of all files that could be committed found no test passwords, MFA keys, production DB host or SMTP account.

**Proposed checkpoint** (needs your approval; not run):

```
git checkout -b super-admin/phase1-6
git add .gitignore backend backend.Tests database/*.sql docs frontend/src
git commit -m "Super Admin Phases 1-6: lifecycle, billing, access, platform operations"
```

Before committing, run `git status` and confirm that no `appsettings*.json`, backups, fixtures, uploads or screenshots are staged.

## 22. Rollback Instructions

- **Code:** the work is uncommitted, so `git stash` or a branch keeps it recoverable. Do not run `git checkout .` without a backup.
- **Database (local):**
  1. Take a fresh backup.
  2. Run `database/superadmin_phase6_rollback.sql`. It drops the 11 Phase 6 tables and the 3 `Notifications` columns, and deletes the 15 seeded permissions and their role links. It also deletes the Phase 6 staff notifications (rows with `SuperAdminId`); notifications that existed before Phase 6 stay.
  3. Then remove `20261126013534` from `__EFMigrationsHistory` (the rollback script does this).
- **Data restore:** use the JSON backups in `database/backups/` if needed.
- **Test records:** remove them separately using the list in §20, after you approve.

## 23. Phase 7 Readiness

Phase 6 is functionally complete on the local environment: the backend tests pass, the build is clean, and the core flows were verified with two tenants and five staff roles.

Phase 7 should start with:
- the security items in §20: exception message leak, credential logging, secret rotation;
- an isolated test database;
- browser coverage of the remaining roles and screens listed in §18;
- the production migration plan.

Phase 7 work (security audit, monitoring, disaster recovery) has **not** been started.
