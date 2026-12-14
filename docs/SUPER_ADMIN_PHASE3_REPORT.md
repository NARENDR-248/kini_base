# Super Admin Phase 3 — Organization Management & Tenant Isolation

Status: implemented and tested on the **local** database (`talentspheredb9`). Nothing deployed, nothing committed. Production untouched.

## 1. Summary

The Super Admin now has a full organization management module. It covers:

- A list with stat cards, filters, sorting, server-side paging and a CSV export.
- An Add/Edit form with every profile field.
- A details page with live tabs.
- Suspend, reactivate, archive and restore, with approval history taken from the audit log.

Multi-tenant isolation was extended to the last unscoped tables: Skills, Roles, Competencies and role-competency links. A cross-user leak in payment orders and history was closed.

## 2. Database migration

Migration: `20261125005743_AddOrganizationProfileAndTenantCatalogs` (additive only, no data loss).

| Table | Change |
|---|---|
| Organizations | + `OrganizationCode` (unique), `OrganizationType`, `Description`, `AlternatePhone`, `PinCode`, `TimeZone` (default `Asia/Kolkata`), `Currency` (default `INR`), `ArchivedAt` |
| Skills, Roles, Competencies | + nullable `OrganizationId`, index, FK → Organizations (`ON DELETE RESTRICT`) |

- **Backfill:** the one existing organization got `ORG-0001`. Skills, Roles and Competencies had 0 rows, so nothing was assigned to an organization without verified ownership.
- **Backup:** `database/backups/*_before_phase3_20261125_063016.json`, covering 4 tables. This folder is git-ignored.
- **Scripts:**
  - `database/superadmin_phase3_migration.sql` is the reviewed, idempotent copy.
  - `database/superadmin_phase3_rollback.sql` is the rollback.
- **Apply method:** the apply script refused to run unless the database was exactly in the pre-migration state. It then recorded the migration in `__EFMigrationsHistory`.

## 3. Organization list (`/super-admin/organizations`)

- **Stat cards:** Organizations (archived excluded), Active, Pending approval, Suspended and Archived. Each card is clickable and filters the list.
- **Filters:** a status tab, a search box, type, city, registered from/to dates, and sort. Search covers name, code, email, phone, owner and city.
- **Sorting:** newest, oldest, name, most students, most courses, plan expiring soonest.
- **Columns:** logo, name and code, type, owner and phone, plan and expiry, students, mentors, courses, status with reason, registered date, actions.
- **Archived:** hidden by default and shown only on the Archived tab.
- **Paging:** server-side, with a "Showing x–y of n" footer.

## 4. Add / Edit organization

- **Shared form:** one form (`OrganizationDetailsFields`, `extended` mode) with 17 fields:
  - name, owner, email, phone, website, GST, city, state
  - code, type, alternate phone, PIN, country, time zone, currency
  - address, description
- **Add:** choose to start as **Active**, which emails the owner an activation link, or **Pending approval**.
- **Code:** generated automatically as `ORG-0001` when left empty, and must be unique (409 `CODE_IN_USE`).
- **Server validation:**
  - email and phone formats
  - GST is 15 characters
  - website must be http(s), so `javascript:` is refused
  - code pattern, a real time zone, a 3-letter currency, PIN 4–10 digits
  - email must be unique across organizations
- **Archived organizations** can't be edited until they are restored.

## 5. Organization details (`/super-admin/organizations/:id`)

- **Header:** logo upload and removal (PNG, JPG or WebP, 2 MB max, type checked by content), status and reason, and the available actions.
- **KPIs:** students, mentors, employees, courses, batches and branches, each with its active count.
- **Tabs:** Overview, Branches, Students, Mentors, Employees, Courses, Batches, Subscription, Activity. Each list tab is paged and searchable on the server.
- **Replaced leak:** the old page loaded *every* student and filtered in the browser. It now uses organization-scoped endpoints.

## 6. Status actions

| Action | Allowed from | Effect |
|---|---|---|
| Approve | Pending, Rejected | Active, plus the activation email |
| Reject | Pending | Reason required; owner emailed |
| Suspend | Active | Everyone in the institute loses access within ~1 minute; data kept |
| Reactivate / **Activate** | Suspended, **Archived** | Active again ("Restore" for archived) |
| **Archive** | Active, Suspended, Rejected | Sign-in blocked, hidden from the default list, activation link voided, data kept |

Every transition is audited and refreshes the access-guard cache.

## 7. Approvals & history

- **Approvals page:** still the list on the Pending tab.
- **History:** each organization's Activity tab shows its full timeline from `PlatformAuditLogs`. That covers applied, created, approved, rejected, suspended, reactivated, restored, archived, edited, logo changes and owner activation.

## 8. CSV export

- **Endpoint:** `GET /api/v1/super-admin/organizations/export` uses the same filters as the list. Limits: 10,000 rows, `Cache-Control: no-store`, UTF-8 with BOM so Excel opens it correctly.
- **Formula-injection protection:** a cell starting with `= + - @ TAB CR` gets a leading `'`, and every cell is quoted.
- **Excluded data:** password hashes, tokens and Google ids are never exported.
- **Audit:** each export is logged with its row count and filter names. The search text itself is left out because it may be personal data.

## 9. New / changed API endpoints

All of these sit under `/api/v1/super-admin/organizations` and require the Super Admin role.

| Method | Path | Purpose |
|---|---|---|
| GET | `/` | List: `status, search, type, city, state, plan, createdFrom, createdTo, sortBy, sortDir, page, pageSize` |
| GET | `/export` | CSV |
| PUT | `/{id}` | Edit |
| POST | `/{id}/archive` | Archive (reason) |
| POST | `/{id}/activate` | Same as reactivate |
| GET | `/{id}/statistics` | KPI counts and plan |
| GET | `/{id}/branches\|students\|mentors\|employees\|courses\|batches` | Paged tabs |
| GET | `/{id}/activity` | Audit timeline |
| POST / DELETE | `/{id}/logo` | Logo upload / remove |

`POST /` (create) also accepts the new fields and `initialStatus`. Public registration ignores any code the applicant sends.

## 10. Tenant isolation

- **`ITenantGuard`:** a central rule for "does this record belong to the caller's organization". The organization always comes from the token.
- **`TenantRouteFilter`:** a global filter that checks route ids (course, batch, assessment, team, goal, student, employee, department, live class). It returns 404 for another organization's record.
- **Controller fixes:** Teams, Goals and Assessments were fixed in this phase.
- **Skills, Roles, Competencies, RoleCompetencies:**
  - Every query is filtered by the caller's organization.
  - New records take `OrganizationId` from the token, never from the request.
  - A role-competency link must use the caller's own role *and* competency.
  - A caller with no organization sees nothing.
- **Payments:** `GET /api/v1/orders/{id}` and `GET /api/v1/payments/history` used to accept any id, which let one user read another user's orders. Both now use the user from the token. Super Admin can still read orders.

## 11. Remaining tenant review

| Area | Result |
|---|---|
| Invoices | Already scoped: the repository filters every query by the token's organization |
| Leave attachments | Already scoped and covered by existing cross-organization tests |
| Payroll | No payroll controller exists in this codebase |
| Payment orders / history | **Fixed** (section 10) |
| Guest checkout (`orders/create`, `payments/verify`) | Still anonymous, and the client supplies `UserId`. This belongs to platform payments, which is **Phase 4** |

## 12. Security notes

- No password, OTP, activation token or hash goes into a response, export or log.
- The edit audit records **field names only**, never their values.
- Logo files are typed by their content, not their extension. SVG is refused. A replaced file is deleted only if it sits inside the logos folder.
- Sort columns are allow-listed (`INVALID_SORT`), so a client can't sort by an arbitrary property.

## 13. Testing

- **Backend:** **183 tests pass, 0 fail.** New tests:
  - `SuperAdminPhase3Tests` (14): code generation and uniqueness; public code ignored; validation; edit audit without values; archive, hide, block edit and restore; filters and sort; details tabs isolated with no secrets; CSV formula neutralisation; export audit.
  - `TenantIsolationTests` (+2): Skills, Roles and Competencies are private to two organizations; order and payment-history ownership.
- **Frontend:** the production build succeeds. ESLint is clean on every Phase 3 file. Older lint errors in untouched files remain.
- **Browser (local, real data):**
  - The list showed KINI / ORG-0001.
  - The details page showed 16 students, 9 mentors, 11 employees, 11 courses, 7 batches and 1 branch, and every tab loaded rows.
  - The CSV downloaded correctly.
  - The Add form showed all 17 fields.

## 14. Not done / limitations

- I didn't click any write action in the browser (edit, archive, create, logo) against your real KINI record, because that would change your data and send real emails. Automated tests cover these paths.
- Subscription billing, plan changes, invoices and platform payments are Phase 4 and were not started.
- The Approvals page has no separate "decided" history view. History is per organization, on its Activity tab.

## 15. Rollback

1. Stop the backend.
2. Run `database/superadmin_phase3_rollback.sql`. It drops the 3 FKs, 4 indexes and 11 columns and deletes the migration-history row.
3. If needed, restore rows from `database/backups/*_before_phase3_*.json`.
4. Revert the Phase 3 code changes.

Values entered into the new columns after the migration are lost on rollback.
