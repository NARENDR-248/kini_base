# Pirnav HRMS: Phase 0 Implementation Report

**Date:** 13 December 2026
**Scope:** Phase 0 stabilization for the two employee roles, HR and Mentor. The organization admin manages employees and approvals but is not an employee role.
**Status:** Phase 0 closure verification done (§16). The backend on port 5148 was restarted on 13 Dec 2026 (approved) and runs the **final** Phase 0 build, including the N7 identity fix and the environment-restricted email capture, against `talentspheredb9`. 821/821 automated tests pass; 68 live checks pass with 0 failures (43 + 23 + 2). Organization-admin leave approval and rejection are verified live (§11.4). The exact N7 collision is **not verified live**, because it would mean deciding a real employee's leave (§11.3).

**Not done in this phase:** no database migrations or schema changes, no changes to existing records (dedicated test accounts were added, §7), no packages installed, no new roles, no payroll, no Phase 1 shift or payable-day policies, no Phase 3 leave policies, and no commits or deployment. The mentor workload engine was not modified, except for one status check before a class can start.

---

## 1. Original audit findings

These come from `docs/HR_MENTOR_MANAGEMENT_AUDIT.md`.

| ID | Finding | Severity | Phase 0? |
|---|---|---|---|
| B1 | HR users can't use self check-in/out. The endpoints allow only the `Employee` and `Mentor` roles. | High | Yes |
| B2 | `MentorController` has no role or permission check, so any signed-in user, including a student, can create, update or delete mentors. | High (security) | Yes |
| B3 | The legacy mentor-create path writes `EmployeeId = 0` with no Employees row. Mentor update syncs the login by the *new* email. | High | Yes |
| B4 | Resigned or deactivated status doesn't block login or check-in. Status casing is mixed, and `Mentor.Status` is not kept in sync. | High | Yes |
| B5 | Approved leave never updates attendance. | High | No (Phase 3) |
| B6 | Leave balances are hard-coded and not enforced. Self-service leave accepts any leave type. | High | No (Phase 3) |
| B7 | Attendance corrections only send a notification. HR edits leave no audit trail. | High | No (later phase) |
| B8 | Aadhaar, PAN, bank account, UAN and PF numbers are stored and returned in plain text. | Medium–High | Yes (masking and permission; encryption is planned only) |
| B9 | Several HR pages show mock data. | Medium | No |
| B10 | `TotalWorkingDays` counts every row, including absent and leave days. | Medium | Yes |
| B11 | Self check-in never sets a status, and different writers use different status words. | Medium | Yes |
| B12 | A concurrent duplicate check-in returns a 500 error. | Low | Yes |
| B13 | Employee and login creation are not in one transaction. | Low–Medium | Yes |
| B14 | HR can approve their own leave. | Medium | Yes |
| B15 | The frontend `tutorService` calls routes that don't exist in the backend. | Not verified | No |

**Added at approval:**
- Block public staff self-registration.
- Add a sensitive-data permission, separate from profile Edit.
- Revoke existing tokens when employment status changes.
- Keep separate attendance day counters.

## 2. Verified bugs

All Phase 0 findings were confirmed in the source code at Checkpoint 1. Further bugs found while implementing:

| New | Bug | Evidence |
|---|---|---|
| N1 | Public sign-up allowed the `Employee` and `Mentor` roles, so anyone could create a staff login with no Employees row. | `AuthService.SelfRegistrationRoles`; `RegistrationForm.jsx` role list |
| N2 | When an organization admin edited an employee, the two notifications were swapped. A deactivation said "New Employee Created", and every ordinary edit said "Employee Deactivated". | `EmployeeService.UpdateAsync` |
| N3 | The background job overwrote the status of anyone who hadn't checked out by 6:15 PM with `"LateCheckout"`, and HR counts treated `LateCheckout` as a *late arrival*. Present days disappeared and late counts were inflated. | `EmployeeAttendanceBackgroundService`, `HrAttendanceService.IsLateStatus` |
| N4 | Removed employees kept working tokens. Google sign-in accepted only status `"Active"`, so `ON_LEAVE` users were wrongly refused. | `EmployeeService.GoogleLoginAsync`; `HrEmployeeService.DeleteAsync` |
| N5 | The HR active-headcount query excluded `RESIGNED` but still counted deactivated (`INACTIVE`) staff. | `HrAttendanceService` (3 queries) |
| N6 | The background job's leave filter checked `"OnLeave"`, but HR stores `"ON_LEAVE"`, so staff on leave were flagged for late check-out. | `EmployeeAttendanceBackgroundService` |
| N7 | The first self-approval guard (B14), and the "is this my own profile" check for revealing sensitive data, compared the token's `NameIdentifier` with `Employees.UserId`. An organization admin's token carries the **OrganizationId** there. In Kini (organization 1) a real mentor has `UserId = 1`, so the Kini admin would have been refused on that mentor's leave and treated as "self" on that mentor's profile. | `HrLeaveService`, `LeaveRequestService`, `EmployeeProfileService`; confirmed in `talentspheredb9` |

## 3. Bugs fixed

| ID | Fix |
|---|---|
| B1 | The five self-service attendance endpoints (check-in, check-out, `my`, `my/report`, `correction-request`) now allow `Employee,Mentor,HR`. The employee is always taken from the token, never from the request. The organization-admin endpoints are unchanged. |
| B2 | `MentorController` changes:<ul><li>Now has `[Authorize]`.</li><li>Create, update and delete need `Employees:add`, `edit` and `delete`. Organization admins pass all checks, as before. HR users need an explicit grant; no blanket access was added.</li><li>The list and detail endpoints need `Employees:view`. Without that grant, a **mentor sees only their own record** (the mentor portal looks itself up here). Students and everyone else get 403.</li></ul> |
| B3 | The legacy `MentorRepository.CreateAsync` is removed. `MentorService.CreateAsync` now calls the common `EmployeeService.CreateAsync` with role Mentor. Mentor update finds the linked employee and login through `Mentors.EmployeeId → Employees.UserId` (never by email), checks for duplicate emails in Employees and Users, and saves all three rows in one `SaveChanges`. Existing mentor IDs, batches and courses are untouched. |
| B13 | `EmployeeService.CreateAsync` opens one transaction around the Employees, Mentors, Users and profile writes. `EmployeeRepository.CreateAsync` joins an existing transaction instead of committing its own. The welcome email (the mentor template for mentors) and notifications go out only after the commit. |
| B4 | One status vocabulary, `StaffStatus`: ACTIVE, ON_LEAVE, INACTIVE, RESIGNED. Older spellings are read case-insensitively; stored rows are not rewritten.<br><br>INACTIVE and RESIGNED are blocked from:<ul><li>password login</li><li>Google login</li><li>every authenticated request (see §9)</li><li>self check-in</li><li>starting a teaching session</li></ul>ON_LEAVE is **not** blocked. `Mentors.Status` follows the employee status on HR status changes, admin edits and mentor edits.<br><br>A removed mentor's employee record becomes INACTIVE (soft delete, history kept). A hard-deleted HR record (allowed only when no history exists) also soft-deletes its login. |
| B10 / B11 | Self check-in records `PRESENT`; no shift rule decides "late" in this phase. An HR-set `ON_LEAVE` row is left as it is.<br><br>The background job now sets only `IsLateCheckout` and a remark, and no longer overwrites the status.<br><br>A shared `AttendanceDayStatus` classifier drives both reports. `LateCheckout` counts as present, not late. |
| B11 (report) | `EmployeeAttendanceReportDto` adds `PresentDays`, `LateDays`, `AbsentDays`, `LeaveDays`, `IncompleteDays`, `AttendedDays` (present + late) and `TotalRecordedDays`.<ul><li>**Incomplete days** (checked in, never checked out) are counted separately and never as attended.</li><li>`TotalWorkingDays` is kept for existing screens and equals `TotalRecordedDays`. It is documented as not being scheduled or payable days.</li><li>`AverageWorkingHours` now averages completed days only.</li><li>The organization report and "my report" share one calculation.</li></ul> |
| B12 | A `DbUpdateException` on the check-in insert, raised by the unique `(OrganizationId, EmployeeId, AttendanceDate)` index, now returns the normal "already checked in today" 400 instead of a 500. Check-in time always comes from the server clock. |
| B14 | Both leave APIs (HR `HrLeaveService` and the legacy `LeaveRequestService`) refuse to let a user approve or reject a request belonging to their own employee record, returning 403 `SELF_APPROVAL`. The organization admin or another authorized HR user can still decide. Tenant isolation is unchanged: another organization's leave returns 404. |
| B8 | Aadhaar, PAN, account, UAN and PF numbers are **masked by default** in every profile response, including the employee's own (e.g. `********1234`), and **always masked in the profile PDF**.<ul><li>Full values need `?revealSensitive=true` **and** either being that employee or holding the new `EmployeeSensitiveData:view` permission. Organization admins hold every permission. `EmployeeProfile` View or Edit alone is **not** enough (403).</li><li>A masked value sent back by a form **never overwrites** the stored number; a blank value still clears it.</li><li>No logging of these fields exists. None was added, and notifications never include them.</li></ul> |
| N1 | `SelfRegistrationRoles` is now `{Student, Organization}`. HR, Mentor, Employee, HRRecruiter, HRExecutive and OperationAssociate are refused at the backend. The registration form offers only Student and Organization. |
| N7 | "Own record" is now decided by **role and employee identity**, never by comparing raw IDs. The new `StaffIdentity.CurrentEmployeeIdAsync` returns the caller's EmployeeId only when the token has an employee role (HR, Mentor or a legacy staff role) and the login is an undeleted user of this organization linked to an undeleted employee here. Organization admins, students and other roles get `null`, so they can never be the owner. Both leave APIs block only when that EmployeeId equals the request's `EmployeeId`; the profile reveal treats the caller as "self" only on the same rule. Test data was **not** chosen to avoid the collision: the regression tests use colliding IDs on purpose. |
| N2–N6 | The notifications are corrected. Google login uses `StaffStatus.IsBlocked`, so ON_LEAVE is allowed. Removed employees are blocked. Headcount excludes INACTIVE. The background job respects `ON_LEAVE`. |

## 4. Remaining issues

These are **not** fixed and are out of Phase 0 scope:
- B5, B6: leave–attendance integration, balances, leave-type validation and overlap on the self-service path (Phase 3).
- B7: stored correction requests, an approval workflow and an attendance audit log.
- B9: mock data on the HR pages.
- B15: `tutorService` routes still unverified.
- Shift, holiday, weekly-off, scheduled-day and payable-day rules (Phase 1). Single-device login for staff (Phase 1).
- An exit date / last working day for resigned employees. Status is enforced, but there is no date field yet; that needs a migration.
- Sensitive data is masked but **still stored in plain text**. The encryption plan is in §9; it needs a migration and a data backfill.
- Two leave-approval APIs still exist. Both now carry the self-approval guard, but they should be unified later.
- The frontend profile screen doesn't yet offer a "show full value" control. Employees see masked values unless a client sends `revealSensitive=true`.

## 5. Changed frontend files

| File | Change |
|---|---|
| `frontend/src/features/auth/components/RegistrationForm.jsx` | Role options and the validation enum are reduced to Student and Organization. |
| `frontend/src/shared/components/EmployeeProfileWizard.jsx` | Format validation skips masked values (`*`), so unchanged masked fields can be saved. Typed values are validated as before. |

No other screen changed. The added response fields are optional, so existing consumers keep working:
- `EmployeeAttendance.jsx`
- `mentorWorkAttendance.js`
- `mentorIdentityService.js` (a mentor still finds their own row via `Search=email`)
- `MentorManagement.jsx`

## 6. Changed backend files

**New:**
- `backend/Services/Staff/StaffStatus.cs`: status vocabulary, `StaffAccessGuard` and `IStaffAccessGuard`.
- `backend/Services/Staff/AttendanceDayStatus.cs`: attendance classifier.
- `backend/Services/Staff/SensitiveData.cs`: masking, the masked-echo rule and the permission constant.
- `backend/Services/Staff/StaffIdentity.cs`: role- and identity-based "own employee record" lookup (N7).

**Modified:**

| File | What changed |
|---|---|
| `Program.cs` | Staff guard registered, plus a staff check in `OnTokenValidated`. |
| `Controllers/EmployeeAttendanceController.cs` | HR role; 403 for blocked check-in; shared report. |
| `Controllers/MentorController.cs` | Authorization. |
| `Controllers/EmployeeProfileController.cs` | `revealSensitive` and 403. |
| `Controllers/HrLeaveController.cs`, `Controllers/LeaveRequestController.cs` | 403 for self-approval. |
| `Services/AuthService.cs` | Registration roles; staff block at login. |
| `Services/EmployeeService.cs` | Transaction; status normalization; mentor sync; cache invalidation; notification fix; Google login status. |
| `Services/MentorService.cs`, `Services/IMentorService.cs` | Common creation; own-record lookup; invalidation. |
| `Repositories/MentorRepository.cs`, `Repositories/IMentorRepository.cs` | Legacy create removed; linked sync; identity helpers. |
| `Repositories/EmployeeRepository.cs` | Joins the caller's transaction; mentor flag from status. |
| `Services/HrEmployeeService.cs` | Status vocabulary (adds INACTIVE); mentor sync; invalidation; delete soft-deletes the login. |
| `Services/HrAttendanceService.cs` | Shared present/late reading; INACTIVE excluded; status check. |
| `Services/EmployeeAttendanceService.cs` | Blocked check; PRESENT; duplicate handling; shared report builder. |
| `Services/EmployeeAttendanceBackgroundService.cs` | No status overwrite; `ON_LEAVE` respected. |
| `Services/HrLeaveService.cs`, `Services/LeaveRequestService.cs` | Self-approval guard, by role and employee identity (N7). |
| `Services/EmployeeProfileService.cs`, `Services/IEmployeeProfileService.cs` | Masking, reveal authorization (self by employee identity, N7), masked-echo protection, masked PDF. |
| `Models/EmailSettings.cs`, `Services/EmailService.cs` | Optional `EmailSettings:CaptureDirectory`. When set **and** the host environment is `Development` or `QA`, each message is written to an `.eml` file and not sent; only the recipient is logged. In any other environment, or with no known environment, the setting is **ignored with a warning and mail is sent normally**, so it cannot suppress real email in production. It is not set anywhere (appsettings, user secrets, launch settings), so it is inert today. |
| `Services/CoursePlanning/ClassSessionService.cs` | Blocked mentors cannot start a class. |
| `DTOs/EmployeeAttendance/EmployeeAttendanceReportDto.cs`, `DTOs/EmployeeAttendance/AttendanceResponseDto.cs` | Additive fields. |

**Tests:** `backend.Tests/HrmsPhase0Tests.cs` (new).

All edits were targeted replacements. Existing uncommitted changes in these files were preserved; no git reset, clean, checkout or stash was run.

## 7. Database changes

**No migration and no schema change.** Note: the running backend uses `talentspheredb9` on the local MySQL (from user secrets, fully migrated, latest `20261211055550_AddTeachingReviews`). The remote `TalentSphereDB` named in `appsettings.json` was only read, never modified; it has just 11 of the 39 migrations applied and is not what port 5148 uses.

**Test data added to Kini (organization 1), inserts only, kept for future phases.** No existing employee, mentor, student, course, batch, attendance or leave row was changed (checked after the run: 0 changes to non-test Kini employees). All emails use the reserved `@pirnav-qa.invalid` domain. Passwords exist only as BCrypt hashes in the database and in plain form only in the git-ignored `database/test-fixtures/hrms-phase0-qa.local.json`.

| Account | Records (IDs) | Purpose |
|---|---|---|
| QA HR Phase0 | User 37, Employee 17; EmployeePermissions: Employees view/add/edit, EmployeeProfile view/edit, Leave Management view/add/edit | HR with explicit rights |
| QA HR NoPerms Phase0 | User 38, Employee 18; EmployeePermissions: Employees all false | Overrides the global HR role default |
| QA Mentor Phase0 | User 39, Employee 19, Mentor 12; EmployeeProfile with **fake** Aadhaar, PAN, account, UAN and PF numbers | Mentor and sensitive-data checks |
| QA Resign Mentor Phase0 | User 40, Employee 20, Mentor 13; now **RESIGNED** | Revocation checks |
| QA Student Phase0 | User 41, Student 21; `[QA] Phase 0 Test Course` (Course 14, private, archived) and `[QA] Phase 0 Test Batch` (Batch 13, cancelled, mentor 12) | Student denial checks |

**Rows created by the live run:** EmployeeAttendance 4 (QA Mentor, today, PRESENT); LeaveRequest 4 (QA Mentor, approved by QA HR); LeaveRequest 5 (QA HR's own leave; rejected by the organization admin in §11.4).

**Closure run additions (test records only):** EmployeeAttendance 7 (test HR, today); LeaveRequest 6 (test mentor; approved by the organization admin in §11.4); CourseModule 16 `[QA] Phase 0 Test Module` and LiveClass 6 `[QA] Phase 0 Resigned Mentor Class` (mentor 13, `ReminderSent = 1` so no reminder is ever sent; never started); test mentor phone set to a valid-format test number; Resign Mentor reactivated and resigned again (final state RESIGNED); test course briefly active, final state inactive and archived.

**No organization was created.** The earlier plan for "Pirnav HRMS QA" organizations was dropped before any insert.

**Proposed seed, not executed**, needed only if HR users should see full sensitive values. Without it, only organization admins and the employees themselves can reveal them:

```sql
-- Proposal only. Run after approval, per environment.
INSERT INTO Permissions (Module, IsActive) VALUES ('EmployeeSensitiveData', 1);
-- Then grant per HR user (EmployeePermissions: CanView/CanAccess = 1) through the existing permission screens.
```

## 8. API changes

| Endpoint | Before | After |
|---|---|---|
| `POST /…/employee-attendance/check-in`, `check-out`, `GET my`, `GET my/report`, `POST correction-request` | Employee, Mentor | **Employee, Mentor, HR**. Check-in returns 403 for resigned or inactive staff. |
| Attendance rows | — | Add `status` and `isLateCheckout` (additive). |
| Attendance reports | `totalWorkingDays`, hours | Same fields, plus `presentDays`, `lateDays`, `absentDays`, `leaveDays`, `incompleteDays`, `attendedDays`, `totalRecordedDays`. `averageWorkingHours` covers completed days only. |
| `GET /api/v1/organization/mentors`, `GET /{id}` | Open to any signed-in user | Need `Employees:view`; a mentor gets their own record; otherwise 403. |
| `POST`, `PUT`, `DELETE /api/v1/organization/mentors…` | Open | Need `Employees:add`, `edit` or `delete`. Create now writes linked Users, Employees and Mentors rows. Delete also deactivates the employee. |
| `POST /auth/register` | Student, Employee, Mentor, Organization | **Student, Organization** only. |
| `POST /auth/login`, Google login | Only deleted users refused | Resigned, inactive and removed staff refused with a clear message. ON_LEAVE allowed. |
| Any authenticated request | — | 401 for resigned, inactive or removed staff, with response header `X-Staff-Status: Inactive`. |
| `GET /…/employee-profile`, `GET /{employeeId}` | Full values | Masked by default. `?revealSensitive=true` reveals for self or `EmployeeSensitiveData:view`; otherwise 403. |
| `GET /…/employee-profile/pdf` | Full values | Always masked. |
| `PUT /…/employee-profile/personal`, `bank` | Overwrite | A masked value keeps the stored number. |
| HR and legacy leave approve/reject | No self-check | 403 `SELF_APPROVAL` on one's own request. |
| HR employee status change | ACTIVE, ON_LEAVE, RESIGNED | Adds INACTIVE. Syncs the mentor flag and revokes access at once. |

## 9. Security improvements

- **Mentor API secured (B2):** students and unauthorized HR can no longer create, edit, delete or list mentors.
- **No public staff accounts (N1):** staff are created only through employee management, inside the organization.
- **Staff revocation:** resigned, deactivated or removed staff lose access as follows.
  - **Sign-in:** refused by an uncached check.
  - **Existing tokens:** every request from an employee-role token checks `StaffAccessGuard`, an `IMemoryCache` with a 60 s window.
  - **Immediate invalidation:** every status writer drops the cache entry after saving (HR status change, admin edit, mentor edit or delete, both employee deletes). On this server the old token is refused on its **next request**.
  - **Documented window:** on another server instance it is refused within **60 seconds** at most.
  - **Without the guard:** JWTs live 480 minutes and there are no refresh tokens.
  - **History:** preserved; nothing is deleted.
- **Self-approval blocked (B14)** on both leave paths.
- **Sensitive data (B8):** masked by default, behind a dedicated permission, protected against masked overwrites, masked in PDFs and never logged.
- **Encryption-at-rest strategy (planned, not executed; needs approval):**
  1. Add `*_Encrypted` columns (or widen the existing ones) plus a `*_Last4` column per field. Last-4 allows masked display without decrypting.
  2. Encrypt with ASP.NET Core Data Protection (`IDataProtector`, purpose `"EmployeeSensitiveData.v1"`), or AES-GCM with a key held in a secret store (Azure Key Vault or AWS KMS). Never keep the key in `appsettings`. The existing `MfaSecretProtector` pattern can be reused.
  3. Use an EF value converter on the five properties, so services keep working with plain strings in memory.
  4. Backfill with a one-off, idempotent, resumable job: encrypt row by row, verify by decrypting, then clear the plain column in a later release. Take a backup first.
  5. Plan key rotation through Data Protection key-ring versioning, and audit-log every reveal (`revealSensitive=true`).

## 10. Automated test results

| Item | Result |
|---|---|
| Baseline before Phase 0 | 759 / 759 passing |
| New tests (`HrmsPhase0Tests`) | **62** (42 methods; theories expand to 62 cases), including 5 for the N7 ID collision and 7 for the email-capture environment rule |
| Full suite, final Phase 0 code | **821 / 821 passing, 0 failures, 0 skipped** (13 Dec 2026, after the closure changes) |
| Command | `dotnet test backend.Tests/backend.Tests.csproj --artifacts-path <scratchpad>/p0-tests`. The build went to an isolated folder, so the running server's `bin` was not touched. |

**Coverage by area:**

| Area | Tests |
|---|---|
| B1 | HR, Mentor and student role checks on all five endpoints; HR check-in uses the token identity and records PRESENT. |
| B2 | `[Authorize]` and policies on the writes; student 403; organization admin sees all; HR without a grant gets 403 while HR with a grant gets 200 (real `PermissionAuthorizationHandler`, no blanket access); mentor sees only their own record, even when searching for others. |
| B3 / B13 | Mentor create writes linked Users, Employees and Mentors rows; a duplicate email creates nothing; an email change syncs the employee and login by ID with the mentor ID kept; an email taken by another login is rejected. |
| B4 | Status normalization (4 cases); resigned can't sign in while ON_LEAVE can; **resigned employee's cached token is refused on the next request after the status change**, with the mentor flag synced and the mentor row kept; ON_LEAVE not blocked while a deleted login is; resigned can't check in; guard role scope. |
| B10–B12 | Second same-day check-in refused; report counts present, late, absent, leave and incomplete separately, attended excludes incomplete, legacy field kept, average over completed days; LateCheckout is not late. |
| B14 | HR can't approve or reject their own leave; organization admin can; another organization's leave returns 404; legacy API self-approval blocked. |
| N7 (collision) | Organization admin whose token ID (= OrganizationId 1) equals an employee's `UserId` 1 **can still approve** (HR API) and **reject** (HR API) that employee's leave, and **can approve** on the legacy API; the colliding HR employee still **cannot** approve their own leave; on the profile, the colliding admin is **not** treated as "self" and is refused a reveal when the permission check denies it. |
| B8 | Masking (3 cases); masked echo keeps the original; profile masked even for the owner; owner can reveal; HR with Profile View+Edit **cannot** reveal (403); HR with the sensitive grant or an organization admin can; saving masked values keeps the originals. |
| Registration | 6 staff roles refused with no user created; student registration still works; only Student and Organization remain. |
| Email capture | Capture allowed only for `Development` and `QA` with a directory set; refused for `Production`, `Staging`, unknown environment, and empty or missing directory. |

**Simulated versus real relational verification.** The test project uses EF Core **InMemory**, which ignores transactions and unique indexes, and no relational provider is installed (installing packages was not allowed).
- `DuplicateCheckIn_InsertRace_ReturnsFriendlyError_SIMULATED` throws the `DbUpdateException` that MySQL's unique index would raise.
- `EmployeeCreation_FailureAfterEmployeeInsert_SendsNoEmailOrNotification_SIMULATED` checks the failure path: the error surfaces and no email or notification is sent.

**The actual MySQL rollback of the Employees and Mentors rows, and the real unique-index race, have not been verified.** They should be checked on a staging MySQL database after the restart.

## 11. Runtime verification results

**Environment:** backend on port 5148, final Phase 0 build (restart approved and done on 13 Dec 2026; startup clean, `Hosting environment: Development`, no capture warning), database `talentspheredb9` (confirmed from the backend's user-secrets connection string and by every API write appearing there), institute **Kini** (organization 1), dedicated test accounts (§7). Scripts read passwords from the git-ignored fixtures file and never print them.

**Email and SMS:** none sent in either run. The backend log has no `SMTP Password Length` or `Email sent` entries (both are written only on the send path; the `SMTP Server…` lines are the constructor logging settings). No OTP endpoint was called.

### 11.1 First run (pre-restart Phase 0 build): 43 PASS, 0 FAIL

| ID | Check | Result |
|---|---|---|
| L1–L5 | Test HR, HR NoPerms, Mentor, Resign Mentor and Student sign in | PASS |
| A1 | Public registration as HR and as Mentor | PASS: 400 "This account type cannot be created through registration."; no user created |
| P1–P8 | Employee and mentor lists: HR 200, HR NoPerms 403; mentor sees only own record; mentor create 403; student 403 on both | PASS |
| S1–S4 | Profile masked for HR; HR reveal 403 without grant; own profile masked; mentor reveals own | PASS |
| X1–X3 | Kini HR reads Test Institute A employee, profile, mentor | PASS (404 each; read-only) |
| T1–T6 | Mentor check-in, duplicate refused, report counters, check-out, `status` = PRESENT, student 403 | PASS |
| V1–V6 | Leave applied; HR cannot approve or reject own (403 `SELF_APPROVAL`); HR approves mentor's leave | PASS |
| R0–R8 | RESIGNED: same token 401 on next request with `X-Staff-Status: Inactive`, no check-in, no sign-in, mentor flag 0, history kept; ON_LEAVE keeps access | PASS |

### 11.2 Closure run (final build, after restart): 23 PASS, 0 FAIL

| ID | Check | Result |
|---|---|---|
| C1 | **10 concurrent check-ins by test HR** | PASS: exactly one 200, nine 400 "already checked in today", no 500 |
| C2 | Attendance rows for test HR today | PASS: exactly 1 (MySQL unique index held under real concurrency) |
| H1 | HR attendance history: today's row, `status` PRESENT | PASS |
| H2 | HR report while the day is open | PASS: `incompleteDays` 1, `attendedDays` 0, `presentDays` 0 |
| H3 | HR submits an attendance correction request | PASS (200; notification only, no email) |
| H4 / H6 | HR check-out; second check-out refused | PASS / PASS (400) |
| H5 | HR report after check-out | PASS: `presentDays` 1, `incompleteDays` 0, `attendedDays` 1 |
| M1 | Test HR changes the test mentor's email | PASS (200) |
| M2 | Users, Employees and Mentors emails all updated by link; mentor ID 12 kept | PASS |
| M3 / M4 | New email signs in; old email no longer does | PASS / PASS |
| M5 | Changing to an email held by another login | PASS: 400 "Another employee with this email already exists" |
| M6 / M7 | Email reverted; original email signs in again | PASS |
| K1 | Mentor's own profile form data arrives masked | PASS |
| K2 | Saving the personal and bank forms with masked values | PASS (200 / 200) |
| K3 | Stored Aadhaar, PAN, account, UAN and PF numbers after the masked save | PASS: byte-for-byte unchanged |
| CS1 | **Resigned mentor starts a class** inside the cache window (status set to RESIGNED directly in the database so the 60 s cache still said "active") | PASS: 403 "This staff account is no longer active" from the class-start guard itself |
| CS2 | Class sessions created for the test class | PASS: 0 |
| CS3 | Same token after the normal HR status change | PASS: 401 at the request guard |
| PDF1 | Profile PDF text (extracted with the installed `pdftotext`) contains none of the five full numbers | PASS |
| PDF2 | Each number appears as `*` plus its last 4 | PASS |
| HRP | Global HR permission review (§14) | Done (read-only) |

Two first attempts failed because of **test-data issues, not product defects**, and passed after fixing the test data: the test mentor's phone `0000000000` failed the backend's Indian-mobile rule (changed to a valid-format test number on the test rows only), and the mentor update requires an active course (the archived test course was set active for the run and back to inactive afterwards).

### 11.3 Not verified live

(Organization-admin leave decisions were verified afterwards; see §11.4.)

| Check | Reason |
|---|---|
| **N7 exact collision live** | The only leave that triggers it is Kini's real pending LeaveRequest 1, owned by the employee whose `UserId` is 1 (= the admin token's ID). Deciding it would change a real record. The fix is live in the running build and covered by 5 automated tests. |
| HR with the `EmployeeSensitiveData` grant reveals | **BLOCKED**: the permission module does not exist; adding it needs approval (§7). |
| Employee / mentor creation through the API | Sends a real welcome email; capture was not enabled (not to be enabled globally). |
| MySQL transaction rollback on a failed create | Needs a forced failure (trigger) in the shared database, not allowed. **Rollback is verified only by simulated tests; full MySQL transaction verification is not claimed.** |
| Cross-organization tests from another institute's side | No authorized credential for another institute; only Kini-side probes ran. |
| Email capture writing `.eml` files | Not enabled (correct by design); the environment rule is covered by automated tests. |

### 11.4 Organization-admin leave decisions: 2 PASS, 0 FAIL

Run on 13 Dec 2026 with your approval, using your signed-in Kini organization-admin session in the browser pane (token claims checked first: role `OrganizationAdmin`, organization 1; the token itself was never printed or stored). The frontend has **no organization-admin leave screen**, so the calls went straight to the API from that session. Both leaves were confirmed beforehand to be pending test leaves.

| ID | Check | Result |
|---|---|---|
| AD1 | Admin approves test LeaveRequest 6 (test mentor) through the HR leave API `PUT /api/hr/leave/6/approve` | PASS: 200; status Approved, decided by 1 (the admin token's ID), decision time set |
| AD2 | Admin rejects test LeaveRequest 5 (test HR) through the older admin API `PUT /api/v1/leave-requests/5/reject` | PASS: 200; status Rejected, decided by 1, decision time set |

Both pass on the running build with the N7 fix: the admin is never mistaken for the employee. The real pending LeaveRequest 1 (the colliding employee) was **not** touched and is still Pending. No email was sent (no send-path log entries).

## 12. Before and after

| Area | Before | After |
|---|---|---|
| HR attendance | 403 on self check-in | HR checks in and out, sees history and report, requests corrections |
| Mentor API | Open to students | Permission-checked; mentors see only themselves |
| Mentor creation | Legacy path broken (FK); not atomic | One common, transactional path; linked rows guaranteed |
| Mentor email change | Login stayed on the old email | Employee and login updated together, by ID |
| Resigned staff | Could sign in and keep using an 8 h token | Refused at sign-in and on the next request; no check-in or class start |
| ON_LEAVE staff | Refused at Google sign-in | Allowed everywhere (leave rules belong to Phase 3) |
| Self check-in status | "Pending", missed by counts | PRESENT |
| Late checkout | Status overwritten; counted as late arrival | Flag and remark only; counted as present |
| Attendance report | One row count called "working days" | Separate present, late, absent, leave, incomplete, attended and recorded counts |
| Duplicate check-in race | 500 | Friendly 400 |
| Leave | HR could approve their own leave | Blocked on both APIs, decided by role and employee identity (an organization admin can never collide with an employee) |
| Sensitive data | Plain text to anyone with profile View | Masked; full values need self or a dedicated permission; PDF masked |
| Public sign-up | Anyone could create a Mentor or Employee login | Student and Organization only |

## 13. Updated module completion percentages

Same method as the audit (§13 there).

| Module | Before | After | Changes |
|---|---|---|---|
| HR management | 66% | **77%** | Creation 50→100; status 25→50 (no exit date yet); permissions 50→100 |
| Mentor management | 61% | **77%** | Creation 25→100; status 25→50; permissions 25→100 |
| HR attendance | 30% | **35%** | Check-in/out 25→100 |
| Mentor attendance | 72% | 72% | Report accuracy improved; no feature changed status |
| Mentor workload | 87% | 87% | Unchanged (not rebuilt) |
| Leave management | 40% | **42%** | Approve/reject 25→50: guard done; two paths and the admin-path overlap check remain |
| Payroll readiness | 35% | 35% | Inputs are more trustworthy, but no payroll input moved category |

## 14. Known limitations

- **Revocation window:**
  - The revocation guard is per server instance (`IMemoryCache`). With several instances, the documented window is up to 60 s.
  - A shared cache (Redis) or a token version claim would make it immediate everywhere.
  - Organization admins and students are not covered by this guard; they have their own checks.
- **Unverified on MySQL:** transaction rollback and the unique-index race (see §10, §11).
- **Plain text at rest:** sensitive data is masked but not encrypted (§9 strategy pending approval).
- **No reveal control in the UI:** full values are only reachable by API with `revealSensitive=true`.
- **Late is not computed:** self check-in never produces `LATE`, because that needs Phase 1 shift rules. Only HR can mark LATE manually.
- **Legacy rows:** old `Pending` attendance rows are still read correctly by reports. The HR dashboard's status-only counters don't count them as present, because those queries load only the status column.
- **Mentor deactivation:** `MentorManagement`'s on/off switch now deactivates or reactivates the employee as well. This is intended, but it is a behaviour change worth telling admins about.
- **HR access to mentor screens (review result):** the mentor API needs `Employees` view, add, edit or delete. In `talentspheredb9` the **global HR role default grants Employees view, add and edit (not delete)**, and Kini has no organization-level HR overrides. So **yes, by default every HR user can list, create and edit mentors**, but not delete (deactivate) them. Employee-specific overrides win: in Kini one real HR user is view-only and the other has full rights including delete. The default was **not changed** (needs approval).
- **No admin leave screen:** organization admins cannot approve or reject leave from the frontend; only the API supports it. HR users decide leave from the HR portal.
- **HR can create staff:** the same `Employees:add` default lets every HR user create employees, including other HR logins. Consider restricting role assignment in Phase 1 or later.
- **Test side effects visible to the Kini admin:** in-app notifications about the test accounts (leave submitted, status changed) appear in the admin's bell; test leaves 5 (rejected) and 6 (approved) appear in leave history.

## 15. Phase 1 readiness

**Ready to start.** Phase 1 depends on what Phase 0 fixed:
- trustworthy identity (linked Users → Employees → Mentors)
- enforceable employment status
- one attendance status vocabulary with separate day counters
- a secured mentor API

**Recommended before Phase 1 work begins:**
1. Decide whether organization admins need a leave screen in the frontend (today they can decide leave only through the API).
2. Verify transaction rollback and the duplicate check-in race on a staging MySQL database.
3. Decide on the `EmployeeSensitiveData` permission seed and on the encryption-at-rest migration (§7, §9).
4. Review the global HR role default, which grants `Employees` view, add and edit to every HR user.

**Phase 1 can then add:**
- shift master and assignment
- rule-based late and early marking
- holidays and weekly offs
- scheduled and payable days, building on the new report counters
- an exit date
- single-device login for staff

## 16. Phase 0 closure status

**Implemented and verified live**
- Public staff registration blocked (A1).
- Mentor API authorization: HR with/without rights, mentor own-record scope, student denial (P1–P8).
- HR self-service attendance: check-in, check-out, history, report, correction request (C1, H1–H6).
- Mentor attendance and the new day counters, including incomplete days (T1–T5, H2, H5).
- Concurrent duplicate check-in on MySQL: one row, friendly 400s, no 500 (C1, C2).
- Employment status enforcement: RESIGNED refused at sign-in, on the next request, at check-in and at class start; ON_LEAVE allowed; history kept (R0–R8, CS1–CS3).
- HR leave self-approval and self-rejection blocked; HR decides other staff leave (V1–V6).
- Sensitive data: masked in API responses and in the PDF text; reveal limited to self; masked saves keep stored numbers (S1–S4, K1–K3, PDF1–PDF2).
- Mentor email sync by link with duplicate protection (M1–M7).
- Kini-side cross-organization read protection (X1–X3).
- Organization-admin leave approval (HR API) and rejection (older admin API) on the build with the N7 fix (AD1, AD2).

**Implemented and verified through automated tests only**
- N7 identity-based self checks (admin never collides with an employee).
- Employee and mentor creation in one transaction, with email only after commit (simulated failure path).
- Email-capture environment restriction.
- Legacy leave API self-approval guard; report counters for late, absent and leave days.

**Not verified:** the N7 exact collision live (only a real employee's leave triggers it); MySQL rollback; API employee creation; cross-organization from another institute's side (§11.3).

**Blocked:** HR reveal with the `EmployeeSensitiveData` permission (module not seeded; needs approval).

**Deferred to future phases:** encryption at rest (§9); exit date; shifts, holidays, weekly offs, late/early rules, payable days and staff device security (Phase 1); correction workflow and audit (Phase 2); leave policies, balances and leave–attendance integration (Phase 3); admin leave screen and unifying the two leave APIs; review of HR role defaults.

**Phase 0 is closed**, approved on 13 Dec 2026 with the documented verification limitations above (the N7 exact collision live, MySQL rollback, API employee creation, cross-organization from another institute, and the blocked sensitive-data permission remain as stated). The detailed Phase 1 plan is in `docs/HRMS_PHASE_1_IMPLEMENTATION_PLAN.md`. It is not started.
