# Kini EduHub — production database deployment plan (TalentSphereDB)

Prepared 2026-11-19 from **read-only** checks of the live database. Nothing on the live
server has been changed. Every step marked **APPROVAL** waits for your explicit go-ahead.

## 1. Findings

| | Live `TalentSphereDB` (3.7.215.34, MySQL 8.4, Linux) | Local `talentspheredb9` (Windows) |
|---|---|---|
| Tables | 61 (incl. a duplicate lowercase `__efmigrationshistory`) | 67 |
| Table-name case | **case-sensitive** (`lower_case_table_names=0`), PascalCase | all lowercase |
| EF migrations recorded | 3 (`InitialCreate`, `AddBatchModuleCompletion`*, `AddPublicCourseVisibility`) | 11 |
| Size | 2.8 MB | ~0.15 MB dump |

\* `AddBatchModuleCompletion` exists only on live (another branch). Harmless.

**Schema differences (live is missing):**

| Missing on live | Comes from | Needed by |
|---|---|---|
| `CourseEnrollments`, `CoursePayments`, `EnrollmentApprovalHistory`, `BatchAssignmentHistory`, `OrganizationPaymentSettings`, `PasswordSetupTokens` | `20261118090000_AdoptCourseEnrollmentUpiWorkflow` | guest enrollment, UPI payments & verification, approvals, invoices-on-approval, finance page, account activation, forgot-password reset tokens |
| `LeaveRequestAttachments` | `20261118100000_AddLeaveRequestAttachments` | medical / leave documents |
| `Permissions` rows *Payment Verification*, *Enrollment Approval* (+ global RolePermissions) | same UPI migration | permission checks on the new endpoints |

Everything else matches exactly: all 60 shared tables have identical columns, types,
nullability, indexes and foreign keys. `Courses.PosterUrl` and `Organizations.LogoUrl`
**already exist on live** (added outside EF), so those two migrations must be no-ops; the
plain EF scripts would fail with "duplicate column".

**Data:** live has its own real data (e.g. 16 students, 20 users, 10 courses, 25 orders,
352 notifications, 44 attendance records). It must be kept. The local dump contains
**local test data** and must **never** be imported on live — it starts with
`DROP TABLE IF EXISTS` for all 67 tables and uses lowercase names (on Linux it would create
duplicate tables and/or replace live tables).

## 2. Files

| File | Purpose |
|---|---|
| `database/production_migration.sql` | Additive, re-runnable migration (reviewed: no DROP TABLE/DATABASE, TRUNCATE, DELETE or UPDATE; the only DROPs are its own temporary procedures). Has a guard that aborts unless `Courses` and `LeaveRequests` exist. |
| `database/backups/live_TalentSphereDB_2026-11-19_before_migration.sql` | Read-only backup of live taken 2026-11-19 11:40 IST (61 tables, data in 40). **Personal data — keep private, never commit.** |
| `database/backups/live_counts_before_migration.txt` | Row counts of every live table before migration. |

## 3. Steps

### A. Staging test (local only) — **APPROVAL 1**
The local app user can only use `talentspheredb9`, so a staging database needs your MySQL
root account once (run by you in a terminal; I never see the password):

```sql
-- mysql -u root -p
CREATE DATABASE kini_staging CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
GRANT ALL PRIVILEGES ON kini_staging.* TO 'kini_app'@'localhost';
```

Then I restore the live backup into `kini_staging`, apply `production_migration.sql`, and
verify: 7 new tables with the same structure as local, both permissions present, 4 history
rows, **every existing row count unchanged**, re-running the script changes nothing.
Limitation: Windows MySQL is not case-sensitive, so the duplicate lowercase history table
on live cannot be reproduced locally (it is skipped during the staging restore only).
If any check fails: stop, report, nothing goes near live.

### B. Production deployment — **APPROVAL 2** (only after A passes)
Pick a quiet time (expected downtime < 2 min; the migration takes seconds on 2.8 MB).

1. Fresh backup right before migrating (read-only):
   ```powershell
   mysqldump -h 3.7.215.34 -u talentsphere -p --single-transaction --no-tablespaces --routines --triggers --set-gtid-purged=OFF --databases TalentSphereDB --result-file=database\backups\live_TalentSphereDB_<date>_pre_deploy.sql
   ```
   Check the file ends with `-- Dump completed` and has 61 `CREATE TABLE`. If not: **stop**.
2. Apply the migration:
   ```powershell
   cmd /c "mysql -h 3.7.215.34 -u talentsphere -p TalentSphereDB < database\production_migration.sql"
   ```
   The script prints the 7 new tables, the 2 permissions and the migration list at the end.
3. Compare row counts with `live_counts_before_migration.txt` (all existing tables must
   be equal or higher, never lower).
4. Deploy the new backend build to the server and restart it. The migration is additive, so
   the old backend keeps working until the restart. (Server deployment method: tell me how
   the backend runs on the server — systemd service, IIS, Docker — and I'll write the
   exact commands.)
5. Uploaded files: **no local files are copied**. Live references only files already on
   the server (1 employee photo, 6 course PDFs, 1 chat attachment). Before restarting,
   back up the server's `wwwroot/uploads` and `App_Data`, and make sure the backend can
   write to `wwwroot/uploads/course-posters`, `wwwroot/uploads/organization-logos`,
   `App_Data/PaymentProofs`, `App_Data/UpiQrCodes`, `App_Data/leaveattachments`
   (created automatically on first upload if writable).

### C. Rollback
* **Preferred (keeps everything users entered before the migration):** the change is
  additive, so the old backend works on the migrated schema; just redeploy the previous
  backend build.
* **Full database rollback** (only if needed, **APPROVAL** — destroys anything created
  after the migration): restore the pre-deploy backup into `TalentSphereDB`.
  ```powershell
  cmd /c "mysql -h 3.7.215.34 -u talentsphere -p < database\backups\live_TalentSphereDB_<date>_pre_deploy.sql"
  ```

### D. Verification checklist (after deployment)
- [ ] Organization, student, mentor, employee (HR) logins
- [ ] Courses list + public landing page (`/api/v1/courses/public`), course poster upload
- [ ] Batches, student enrollments (guest enrollment → payment page)
- [ ] UPI payment submit → organization verification → approval (creates invoice)
- [ ] Invoices list, Fees & Payments page (real totals)
- [ ] Leave request + medical attachment upload / HR view / download
- [ ] Organization logo upload and header
- [ ] Announcements (scheduled / published / expired), Calendar, Reports
- [ ] Row counts ≥ `live_counts_before_migration.txt`

## 4. Security issues found (fix soon, separate from this deployment)
1. **The production database password is stored in plain text in `backend/appsettings.json`.**
   Move it to a server environment variable / secret store and **change the password**
   (it has been on disk and possibly in copies of the project).
2. The connection uses **`SslMode=None`**: traffic to the database, including the password,
   is unencrypted. Enable TLS on the MySQL server and use `SslMode=Required`.
3. The DB user has `ALL PRIVILEGES` on `TalentSphereDB`; the app does not need `DROP`/`ALTER`
   at runtime — use a separate migration user.
4. Never commit `database/backups/` or the local dump (personal data, password hashes).
