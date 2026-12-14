# HRMS Phase 1, Step 5: Daily Attendance Processing — Implementation Report

**Date:** 13 December 2026
**Institute and database:** Kini (organization 1), `talentspheredb9`
**Approval:** the Step 5 proposal ([HRMS_PHASE_1_STEP_5_PROPOSAL.md](HRMS_PHASE_1_STEP_5_PROPOSAL.md)) and your additional requirements, approved on 13 December 2026.
**Status:** **Closed** — closure approved on 13 December 2026. Implemented and verified on QA accounts.
- **Security fix done:** the existing HR attendance endpoints exposed staff attendance to mentors (§6a). With your approval they now use the same access rule as the Step 5 endpoints (§6b). The fix is live after the third approved restart and verified with QA accounts.
- **Still off:** daily processing for Kini and all three Step 4 switches. Nothing has been saved for real staff.

## 1. Summary

| Area | Result |
|---|---|
| Database | One additive migration (two nullable columns). Full backup taken and verified before applying it. |
| Daily processing | Background job saves one status per staff member per day after the shift's cut-off. **Off until the institute admin sets a start date; Kini has none.** |
| Daily board | HR (Daily board view on the HR attendance page) and the institute admin (Staff Daily Board on the admin's attendance page). |
| Incomplete-days queue | HR resolves a day with a status and a reason; who, when and why are stored; the punches are kept. |
| Staff history | HR and mentors see their own daily statuses (last 30 days), including absent days with no punch. |
| Policy tab | "Daily processing" card with an on/off switch and a start date (today or later only). |
| Security switches | All three Step 4 switches still off (no `AttendancePolicies` row). |
| Backend tests | **1087 / 1087** pass (999 before Step 5; 42 for daily processing; 46 for the access fix). |
| Live checks (QA only) | Round 1: 32 of 34 passed; the 2 failures found an access gap in the new endpoints. Round 2, after the fix and restart: **21 of 21 passed**. All UI checks passed. |
| Existing HR attendance endpoints | Mentors could read, export, create and change staff attendance (§6a). **Fixed (§6b):** all 10 endpoints now allow only the institute admin and HR, and nobody can create or change their own record. Live: 18 of 18 scripted checks pass, plus the admin and UI checks. |
| Frontend suite (full) | Final run, alone: **56 failed** / 1564 passed / 3 skipped. No Step 5 regression found: every test whose result changed between runs passes when run alone and doesn't touch Step 5 code (§7). |
| Clean-up | All QA test data removed; every touched table is identical to the backup. |

## 2. Database change

**Migration:** `20261213073805_AddHrmsDailyProcessing`. SQL script: [database/hrms_phase1_step5_migration.sql](../database/hrms_phase1_step5_migration.sql).

| Table | Column | Purpose |
|---|---|---|
| `AttendancePolicies` | `DailyProcessingFrom DATE NULL` | First date the finalizer saves statuses. Null = off. |
| `AttendanceDaySummaries` | `OverrideAtUtc DATETIME(6) NULL` | When an HR override was made. |

- **Additive only.** The script's only `DROP` statements remove EF's own temporary helper procedure. The `Down` removes just these two columns.
- **No backfill and no new tables.** `AttendanceDaySummaries` and `AttendanceMonthLocks` already existed from Step 2 and were empty.
- **Generated** in a scratch copy of the backend, so the running server's build folder was not touched. The snapshot change is exactly these two columns.

**Backup and verification (before the migration):**

| Check | Result |
|---|---|
| Full `mysqldump` of `talentspheredb9` (single transaction, routines) | Completed with no errors; "Dump completed" marker present |
| Tables in dump vs live | 144 = 144 |
| Rows in dump vs live, per table | 3,597 = 3,597; every table matches. (The first parse showed `studentenrollments` as 0 because its INSERTs have a column list; the parser was corrected and it matches.) |
| Location | Scratchpad `p0rt/step5_backup/talentspheredb9_before_step5.sql` (SHA-256 starts `ed799243a2652c43`) |

**Applied** at 13:25 IST. Then the backend was restarted (approved). Read-only safety checks first: no open staff sessions, nobody checked in without checking out, no policy row.

## 3. How it works

1. **Cut-off:** shift end + missed-check-out grace (policy, default 120 min), in IST. Kini's general shift: 18:30 + 2 h = **20:30**. Without a shift: end of day + grace.
2. **Finalizer** (`DailyAttendanceFinalizer`): every 5 minutes, for each institute whose start date has arrived. It saves days whose cut-off has passed and that aren't saved yet.
   - **Catch-up:** at most 7 days back after downtime, never before the start date.
   - **Idempotent:** saved days are skipped; the unique index guards duplicates.
3. **Decisions:** only the existing `AttendanceRuleEngine` decides statuses.
   - **Inputs:** the work calendar (shift, holiday, weekly off, joining and exit dates); the shift recorded at check-in, which wins over a later reassignment; punches; approved leave; attendance mode.
   - **Precedence:** not employed → holiday → weekly off → leave → punches.
4. **Statuses:**

   | Situation | Saved status |
   |---|---|
   | Completed day | Present |
   | Check-in after shift start + grace | Late (with minutes) |
   | Worked at least the half-day minimum, below the full-day minimum | Half day |
   | No punch on a scheduled day | Absent |
   | Worked below the half-day minimum | Absent (the existing engine rule) |
   | Check-in, no check-out by the cut-off | Incomplete (not payable until resolved) |
   | Approved leave | Leave |
   | Weekly off | Week off |
   | Holiday | Holiday |
   | Before joining or after exit | Not employed |

   A punch on a weekly off or holiday is kept and flagged "worked on a day off".
5. **Never written by Step 5:** raw `EmployeeAttendances` rows. HR overrides and locked months are never overwritten.
6. **Missing joining date:** an absence is never created for a day before the processing start date. The start date can only be today or later, so switching processing on never creates historical absences. The board shows such days as **No record**, with the reason.
7. **HR marked by hand without times** (the existing HR "mark attendance"): Present, Late and Half day are respected; ON_LEAVE counts as leave.
8. **Leave pay (provisional until Phase 3):** approved leave is paid unless its type is Unpaid, LOP, Loss of pay, LWP or Leave without pay. The board's note says it is provisional.
9. **Teaching-only mentors:** not saved in Step 5 (their day depends on verified classes, Step 6). No Kini employee uses this mode.
10. **Tracked staff:** active or on long leave, or with an exit date. Resigned or inactive staff without an exit date are left out.

## 4. Implementation

**Backend**

| File | What |
|---|---|
| `Services/StaffAttendance/AttendanceSummaryService.cs` (new) | Builds inputs, evaluates, saves; board, queue, override, recompute, own days |
| `Services/StaffAttendance/DailyAttendanceFinalizer.cs` (new) | The 5-minute background job |
| `Controllers/DailyAttendanceController.cs` (new) | `GET /api/hr/attendance/daily`, `GET /api/hr/attendance/incomplete`, `POST /api/hr/attendance/days/{id}/override`, `POST /api/hr/attendance/days/recompute` (institute admin only) |
| `Controllers/EmployeeAttendanceController.cs` | `GET /api/EmployeeAttendance/my/days` (own statuses) |
| `DTOs/StaffAttendance/DailyAttendanceDtos.cs` (new), `AttendanceSetupDtos.cs` | Board, queue, override, recompute and policy fields |
| `Services/StaffAttendance/AttendanceSetupService.cs` | Policy start date: null keeps, "" turns off, a date (today or later) turns on |
| `Models/StaffAttendance/StaffAttendanceModels.cs`, migration and snapshot | The two columns |
| `Program.cs` | Registers the service, the finalizer and `IDateTimeService` |

**Unchanged:** the 6:15 PM late-checkout job, the Step 4 security code and switches, the workload engine, student attendance and existing HR, mentor and student screens.

**Frontend**

| File | What |
|---|---|
| `features/attendance-daily/DailyAttendanceBoard.jsx` (new) | Date navigation; status count cards that filter; search; table with shift, punches, worked time, status, notes and source; loading, empty and error states; incomplete queue with a Resolve dialog; admin "Process this day" dialog (no staff selected by default) |
| `features/attendance-daily/MyDailyStatuses.jsx` (new) | Own daily statuses on the HR and mentor attendance pages |
| `features/attendance-daily/dayStatus.js`, `DailyStatusBadge.jsx` (new) | Labels, colours and helpers |
| `features/hr/components/HrAttendanceViews.jsx` (new), `HrLiveBoundary.jsx` | "Attendance records / Daily board" switch on the HR attendance page (records stays the default) |
| `features/organization/pages/OrganizationAttendance.jsx` | "Staff Daily Board" next to Student and Employee attendance |
| `features/attendance-setup/components/PolicyTab.jsx` | "Daily processing" card |
| `shared/services/attendanceSetupApi.js` | `dailyAttendanceApi` |
| `features/employee/pages/EmployeeAttendance.jsx`, `features/mentor/pages/MentorAttendance.jsx` | Mount the daily status list |

## 5. Tests

**Backend:** `backend.Tests/HrmsPhase1DailyProcessingTests.cs`, 42 tests, covering:
- **Switch and schedule:**
  - processing off (no policy or no date) and a future start date;
  - the cut-off at 20:29, 20:30 and later;
  - the grace setting and the no-shift cut-off.
- **Statuses:**
  - every status;
  - resigned staff and other institutes excluded;
  - weekly off with a punch;
  - leave pay types; pending leave ignored;
  - HR hand-marked days;
  - the recorded shift versus a later reassignment;
  - teaching-only staff not saved.
- **Missing joining dates:**
  - no historical absence;
  - absent from the start date;
  - punched days still saved.
- **Saving rules:**
  - idempotence;
  - 7-day catch-up, never before the start date;
  - the finalizer leaves saved days, a recompute updates them;
  - overrides and locked months never overwritten.
- **Overrides:**
  - who, when, why and payable fraction stored;
  - refusals: own record, weekly off, invalid status, empty reason, another institute.
- **Recompute:** admin only, range validation, chosen staff only, open days skipped.
- **Board:**
  - today live and not saved;
  - a past day as preview, then saved;
  - counts and filters;
  - future dates refused.
- **Queue and own days:** the queue, and own days plus today live.
- **Policy start date:** today or later only, null keeps, empty turns off, switches untouched.
- **Access:**
  - endpoint permissions;
  - **non-HR staff with the Attendance permission refused** (§6);
  - HR of another institute refused.

**Frontend:** `tests/component/DailyAttendanceBoard.test.jsx`, 10 tests, covering:
- the board's punches, late minutes and processing notice;
- status-card and search filters;
- error and retry;
- day navigation;
- the Resolve dialog's validation and request;
- view-only and own-record states;
- admin processing that needs an explicit staff choice and is disabled for today;
- the own-statuses list's order, labels, empty state and failure.

## 6. Live verification (Kini, QA accounts only)

**Test data, all QA and all removed afterwards:**
- 5 punches for QA HR (17), QA HR NoPerms (18) and QA Mentor (19) on 10–11 December;
- 1 approved QA leave (19, 11 December);
- a temporary joining date for QA Mentor (1 December), so an absence could be shown;
- temporary Attendance grants for QA HR (row 97, view/edit) and QA Mentor (new row, view; the mentor page needs it, as in Step 4).

**Processing:** done in the browser pane by the institute admin with "Process this day", choosing only the three QA staff each time, for 9, 10, 11 and 12 December.

| # | Check | Result |
|---|---|---|
| 1 | 9 Dec: QA Mentor (joining date) saved Absent; QA HR and QA HR NoPerms (no joining date, no punch) **skipped** | PASS ("Saved 1 day, 2 skipped") |
| 2 | 10 Dec: Present, Half day, Late 35 min | PASS |
| 3 | 11 Dec: Late 12 min, Incomplete, Leave | PASS |
| 4 | 12 Dec (Saturday): Week off for all three | PASS |
| 5 | Today (Sunday): QA HR shown live as Week off, "worked on a day off", not saved | PASS |
| 6 | Real staff on every day: shown as "Not processed" only, never saved | PASS |
| 7 | Board says processing is off | PASS |
| 8 | Incomplete queue lists QA HR NoPerms, 11 Dec | PASS |
| 9 | QA HR cannot override their own day (403) | PASS |
| 10 | An override needs a reason (400) | PASS |
| 11 | QA HR resolves the incomplete day as Half day: status, HROverride, `User:37`, reason, time, 0.5 saved | PASS |
| 12 | The original punch row is unchanged (still no check-out) | PASS |
| 13 | The resolved day leaves the queue | PASS |
| 14 | QA HR cannot recompute (admin only, 403) | PASS |
| 15 | **QA HR NoPerms cannot open the board** | **FAIL (200)**: see below |
| 16 | **QA Mentor cannot open the board** | **FAIL (200)**: see below |
| 17 | A future date is refused (400) | PASS |
| 18 | QA Mentor's own statuses: Absent, Late, Leave, Week off, today live | PASS |
| 19 | QA HR's own statuses; no entry for the no-joining-date day | PASS |
| 20 | Saved days exist only for QA employees | PASS |
| 21 | No policy row (switches and processing off) | PASS |
| 22 | The admin re-processing 11 Dec keeps the HR override ("Saved 0 days, 1 skipped") | PASS |
| 23 | Finalizer saved nothing for real staff after ~20 min running | PASS |
| 24 | HR UI (desktop 1366 px and mobile 390 px): view switch, board, counts, notes, queue; no horizontal page overflow; no page errors | PASS |
| 25 | Mentor UI: daily status list with Absent, Late 35m, On leave, Week off, today live | PASS |
| 26 | QA HR's own page: daily status list | PASS |
| 27 | Admin Policy tab: "Daily processing — Off"; the switch shows the start-date field (today by default). Not saved. | PASS |

**The access gap (checks 15–16) and the fix:**
- **What happened:** the new endpoints required only the `Attendance` permission. Role defaults give that permission to Mentor, Employee, Organization and even Student roles, because the module also covers student attendance; mentors also have edit. QA HR NoPerms and QA Mentor could therefore open the board. A mentor could also have overridden a saved day.
- **Fix (code and tests done):** the service now also requires the institute admin or an HR role (HR, HR Recruiter, HR Executive), read from the database. Role defaults are not changed. Four new tests cover mentors, employees, operation associates and an HR user of another institute.
- **Now live:** loaded by the second approved restart. Before it, the read-only safety checks passed: no active real staff sessions, nobody checked in without checking out, no policy row, no saved days. The build was confirmed to contain the fix, and the server started with no errors.
- **Note on "QA HR NoPerms":** this account has no Attendance permission row of its own, so it gets the HR role default, which includes Attendance. It is therefore an *authorized* HR user for attendance. The account that really has no Attendance permission is QA HR (17), with an explicit all-off row; round 2 used it for that case.

### Round 2: access checks after the restart

The QA data was seeded again. The institute admin processed 10 and 11 Dec for the three QA staff only ("Saved 3 days." each time). QA HR's row 97 was turned on temporarily for the authorized-HR checks.

| # | Check | Result |
|---|---|---|
| R1 | HR **without** the Attendance permission (QA HR, all-off row): board, queue, override and recompute all 403 | PASS |
| R2 | The same HR user: all 9 existing `/api/hr/attendance` endpoints 403 (the explicit row is respected) | PASS |
| R3 | Institute admin opens the board and processes days for chosen staff | PASS (in the browser pane, QA staff only) |
| R4 | Mentor: board, queue, override and recompute all 403 | PASS |
| R5 | Student: board, queue, override and recompute all 403 | PASS |
| R6 | The refused overrides changed nothing | PASS |
| R7 | Mentor reads own daily statuses (Late, Leave, Week off) | PASS |
| R8 | HR reads own daily statuses | PASS |
| R9 | Student can't use the staff self-service endpoint (403) | PASS |
| R10 | Authorized HR opens the board (14 staff) | PASS |
| R11 | Authorized HR sees the incomplete queue | PASS |
| R12 | HR can't override their own day (403, "You can't change your own attendance.") | PASS |
| R13 | HR can't process days (403, institute admin only) | PASS |
| R14 | Authorized HR resolves another person's day: HalfDay, HROverride, `User:37`, time saved | PASS |
| R15 | The original punch row is unchanged | PASS |
| R16 | The write probes on the existing endpoints created nothing | PASS |
| R17–R21 | QA HR, QA HR NoPerms, QA Mentor and QA Student sign in; QA test days exist | PASS |

**Other institutes:** no QA account exists in another institute, and creating one isn't allowed, so this was not tested live. The automated test `HrUserOfAnotherInstitute_IsRefused` covers it. Every query is also limited to the signed-in user's institute.

## 6a. Existing HR attendance endpoints (pre-existing, confirmed)

**How it was tested:**
- **Read endpoints:** called with the QA accounts.
- **Write endpoints:** called with deliberately invalid requests (employee id `EMP-0`; an attendance id that doesn't exist). These fail validation before any data is touched. A 400 or 404 means the caller got past authorization; a 403 means they were refused. No attendance row was created or changed.

| Endpoint (`/api/hr/attendance…`) | Mentor | Student | HR, all-off row | HR (role default or granted) |
|---|---|---|---|---|
| `GET summary`, `GET overview`, `GET distribution` | **200** | 403 | 403 | 200 |
| `GET` (list, paged) | **200** | 403 | 403 | 200 |
| `GET employee/{id}` | **200** | 403 | 403 | 200 |
| `GET export` | **200** | 403 | 403 | 200 |
| `GET filters` | **200** | 403 | 403 | 200 |
| `POST mark` (create) | **passes authorization** (400 from validation) | 403 | 403 | passes |
| `PUT {id}` (change) | **passes authorization** (404, row missing) | 403 | 403 | passes |

`GET {id}` is guarded by the same attribute and permission, so it behaves the same (not called separately).

**What a mentor actually receives (QA Mentor, counts only):**
- the institute-wide list, for example 10 records for 1–13 Dec;
- each record has the employee's name, role, date, check-in, check-out, working hours and status;
- the CSV export (13 lines);
- the institute's daily counts.

**Security impact**
1. **Confidentiality, confirmed:** any mentor can read and export every staff member's attendance, including HR staff.
2. **Integrity, authorization confirmed (writes not executed):**
   - Mentors have Attendance view/add/edit by role default, so a mentor can create or change any staff member's raw attendance record.
   - Neither endpoint checks who the record belongs to, so a mentor or HR user can also change **their own** attendance.
   - Phase 5–6 payroll will use these records, so this is the more serious problem.
3. **Other roles, by code reading (no QA account):** the Employee role default also includes Attendance, so a non-HR staff user probably has the same access. Students are refused.
4. **Cause:** the `Attendance` permission serves both student attendance (mentors need it) and staff attendance. The Step 5 endpoints now add an HR-or-admin check; these older endpoints don't.

**Proposed fix (recommended, approved and implemented, see §6b): Option A**
- Apply the Step 5 rule to every `/api/hr/attendance` endpoint: the institute admin, or a user whose role is HR, HR Recruiter or HR Executive in the same institute. This comes on top of the existing permission check, so an explicit all-off row still refuses HR.
- Add a self-edit guard to `POST mark` and `PUT {id}`: HR can't create or change their own record; the admin can.
- Role defaults and permission data stay unchanged, with no database change.
- **No frontend change:** only the HR portal calls these endpoints; mentor and admin pages use other endpoints.
- **Tests:** a role matrix (mentor, employee, student, HR with and without a grant, admin, another institute) for all 10 endpoints, plus the self-edit guard.
- Needs one backend restart and a live re-check with QA accounts.

**Option B (not recommended now):** split `Attendance` into separate student and staff permissions. This changes role defaults and permission data, which needs a separate approval and a data change, and takes longer.

## 6b. The security fix (implemented)

**Shared rule, one place:** `Services/StaffAttendance/StaffAttendanceAccess.cs`
- `IStaffAttendanceAccess` lets through:
  - the institute admin (owner sign-in, or a user with the Organization role);
  - a user with an HR role (HR, HR Recruiter, HR Executive) of the same institute.
- It resolves the caller from the database (`IOrganizationActorResolver`), never from the token's role. The token must name the caller's own institute, which the HR queries read from the token.
- It also finds the caller's own staff record, for the own-record guard.
- The Step 5 daily-attendance service now calls the same helper instead of its own copy.
- `[StaffAttendanceAccess]` is an authorization filter on the whole `HrAttendanceController`. It runs after the permission check and **before model binding and the action**, so nothing is read or written for a refused caller.

**What each endpoint requires now:**

| Endpoint | Attendance permission (unchanged) | Plus |
|---|---|---|
| `GET summary`, `overview`, `distribution`, list, `{id}`, `employee/{id}`, `export`, `filters` | View | Admin or HR of the same institute |
| `POST mark` | Edit | Admin or HR; **not for your own record** (403 `OWN_RECORD`) |
| `PUT {id}` | Edit | Admin or HR; **not for your own record**, checked before any write |

- **`mark` stays on Edit, not Add.** The HR role default has Edit but not Add, and the HR screens show marking to users with Edit. Requiring Add would take marking away from every HR user on role defaults unless the role defaults changed, which was ruled out. The permission split is the Option B decision.
- **Institute isolation:**
  - every query in `HrAttendanceService` filters by the institute, which I re-checked for all 10 endpoints;
  - the new owner lookup (`GetAttendanceEmployeeIdAsync`) is filtered the same way;
  - the filter refuses a token whose institute differs from the caller's.
- **Not changed:**
  - role defaults, permission data and the database schema;
  - self-service check-in, check-out and history (`/api/EmployeeAttendance`);
  - student attendance (`/api/Attendance`, used by mentors);
  - the frontend.

**Files changed:**
- `Services/StaffAttendance/StaffAttendanceAccess.cs` (new);
- `Controllers/HrAttendanceController.cs` (filter and own-record guard);
- `Services/HrAttendanceService.cs` (shared id parser made public; owner lookup);
- `Services/IHrAttendanceService.cs`;
- `Services/StaffAttendance/AttendanceSummaryService.cs` (uses the shared helper);
- `Program.cs` (registration).

**Automated tests:** `backend.Tests/HrmsPhase1StaffAttendanceAccessTests.cs`, 46 tests.
- **All 10 endpoints:** verb, route and permission (View or Edit); `[Authorize]` and the staff check on the controller; no anonymous access; exactly 10 endpoints.
- **Who passes:**
  - HR, HR Recruiter, HR Executive and the Organization-role admin pass, as does the owner sign-in.
  - Mentor, Employee, Operation Associate and Student are refused.
  - A mentor whose token claims HR is refused, because the role comes from the database.
  - A deleted HR user is refused, and so is a token naming another institute or no institute.
- **Filter:**
  - refuses with 403 before the action, so the caller is never stored;
  - 401 when signed out;
  - lets HR through and keeps the caller.
- **Own record:**
  - HR can't mark themselves (`EMP-106`, `emp-106`, `106`, ` EMP-0106 `) or change their own record; nothing is written;
  - HR marks and changes other staff;
  - the admin marks and changes anyone.
- **Institute isolation:**
  - the other institute's HR sees only its own records;
  - it gets 404 on Kini's record, change, mark and history, and nothing is changed;
  - its export has no Kini names;
  - the owner lookup stays inside the institute.
- **Unchanged parts:**
  - self-service check-in, check-out and history are still open to HR and mentors, not students;
  - student attendance keeps its Attendance view, add and edit checks and has no staff filter;
  - the Step 5 board uses the same rule.

### Live verification of the fix (third approved restart)

- **Before the restart:** the read-only safety checks passed (no active real staff sessions, nobody checked in without checking out, no policy row, no saved days).
- **After it:** exactly one backend process listened on port 5148, started 4 seconds after the new build, with no server errors.
- **Test data:** QA punches seeded again (QA employees 17–19, 10–11 Dec).

**Script checks (QA accounts; every write is a valid request, so a 403 really is the authorization):**

| # | Check | Result |
|---|---|---|
| L1 | HR without the Attendance permission (QA HR, all-off row): 8 reads, a valid mark and a valid change all 403 | PASS |
| L2 | Mentor: 8 reads, mark and change on another person, mark and change on own record, all 403 | PASS |
| L3 | Student: the same 12 requests, all 403 | PASS |
| L4 | The refused writes created no row and changed none (values compared) | PASS |
| L5 | Authorized HR (QA HR, temporary View+Edit): all 8 reads 200; the list includes other staff | PASS |
| L6 | Authorized HR marks QA HR NoPerms on 8 Dec (201), then changes it to LATE 09:50 (200) | PASS |
| L7 | HR marks own attendance: 403 `OWN_RECORD`, no row | PASS |
| L8 | HR changes own record: 403 `OWN_RECORD`, unchanged | PASS |
| L9 | HR on the role default (QA HR NoPerms): all 8 reads 200; own record 403, unchanged | PASS |
| L10 | No attendance row created for real staff | PASS |
| L11 | Mentor passes the permission check for student attendance (`/api/Attendance/liveclass/0/dashboard`; the QA mentor has no classes). The 500 for the missing class is how that endpoint already handles it. | PASS (not 403) |
| L12 | Self service, HR and mentor: `my/today`, `my/days` and `my` return 200. Check-in and check-out answered 400 "already checked in today", because both QA accounts did so in this morning's earlier testing (rows in the backup, left alone). So the endpoints are reachable and authorization is unchanged. | PASS (business rule, not 403) |

**Institute admin, in the browser pane (QA records only):**
- all 8 reads 200;
- marked QA Mentor on 8 Dec (201) and changed it (200, LATE);
- changed a QA HR record (200).

**UI (headless browser):**
- QA HR with the grant: the HR attendance page loads; all six HR attendance calls return 200 and 10 records show; no page errors.
- QA Mentor: sent to the unauthorized page.
- The first attempt caught the dev server's first compile after the restart (still loading at 3.5 s). The rerun with 12 s loaded normally.

**Other institutes:** not tested live; no QA account exists there and creating one isn't allowed. Covered by the automated tests above.

## 6c. Teaching review: issue and intended access model (for Step 6)

**Issue (by code reading, not live-tested):**
- The teaching-review endpoints under `/api/v1/teaching` use the `Attendance` permission:
  - `overview` and `mentor-day` (View);
  - `review-queue` (View);
  - the three `…/review` decisions on sessions, corrections and additional work (Edit).
- The service refuses mentors and students (`RequireInstitute`).
- **Any other staff role** that has the permission passes. By role defaults that includes Employee (View) and Operation Associate (View, Add, Edit).
- Class reviews decide which sessions count as taught, which feeds mentor workload and, later, teaching-only mentors' pay.

**Intended access model:**

| Action | Institute admin | HR (granted) | Mentor | Other staff | Student |
|---|---|---|---|---|---|
| See classes, outcomes and workload of all mentors | Yes | Yes | No | No | No |
| See the review queue | Yes | Yes | No | No | No |
| Verify or reject a session, correction or additional work | Yes | Yes (Edit) | No | No | No |
| Decide on their own record | — | No | No | — | — |
| Submit own corrections and additional work | — | — | Yes (LiveClass permission, unchanged) | — | — |

**Proposed for Step 6:**
- apply `IStaffAttendanceAccess` (admin or HR of the same institute) to the six review endpoints;
- keep the no-own-record rule;
- add tests;
- no change to role defaults.

Not changed in Step 5.

**Clean-up:**
- QA summaries, punches and leave deleted;
- QA Mentor joining date restored to NULL;
- QA HR grant row 97 restored to all off;
- the temporary QA Mentor grant deleted;
- QA staff sessions from the tests deleted, and `ActiveStaffSessionId` back to NULL.

**After round 2 and after the fix checks (§6b):**
- the same clean-up again;
- the 3 QA rows created by the fix checks (marks on 8 Dec) deleted;
- row 97 back to all off;
- the QA student's 2 test sessions and 2 sign-in events deleted (ids above the backup's);
- the QA student's `ActiveStudentSessionId` restored to its backup value;
- the database credential files deleted.

| Table | Compared with the backup |
|---|---|
| All 144 tables (row counts) | Identical except `__EFMigrationsHistory` (+1, the migration) |
| `EmployeeAttendances`, `LeaveRequests`, `employeepermissions`, `EmployeeProfiles`, `Users`, `AttendancePolicies`, `AttendanceDaySummaries`, `StaffDevices`, `staff_sessions`, `student_sessions`, `student_login_events` (full contents, after the fix checks) | Identical |

## 7. Regression

| Suite | Result |
|---|---|
| Backend (full) | 1087 / 1087 pass (run alone, 40 s) |
| Frontend build | Passes |
| Frontend lint (new and changed files) | New files clean. Existing findings in `EmployeeAttendance.jsx` and `MentorAttendance.jsx` unchanged (one line lower because of the new import). |
| Frontend suite (full), run 2 (in parallel with the backend suite) | 208 files, 1623 tests: 58 failed, 1562 passed, 3 skipped |
| **Frontend suite (full), run 3 (final, alone, after the security fix)** | 208 files, 1623 tests: **56 failed**, 1564 passed, 3 skipped (646 s) |
| Frontend build and lint | The security fix changed no frontend code, so the earlier passing build and lint results still apply |

**Frontend failures compared by name with the tracked list** ([FRONTEND_TEST_FAILURES_2026-12-13.md](FRONTEND_TEST_FAILURES_2026-12-13.md)):
- **55** are the tracked failures, all still failing (none fixed, none changed). Their cause is still not established.
- **3 are new:**
  - `HrEmployeeBugFixes` › *searches across every server page before applying client pagination*
  - `HrEmployeeBugFixes` › *searches names and roles even if the backend ignores search: HR Person*
  - `StudentEditReturn` › *closing an edit opened from the Student Profile returns to that profile*
- **Evidence on the 3 new failures:**
  - All 19 tests in those two files pass when run alone, including a tracked one in `HrEmployeeBugFixes`.
  - Neither file imports any Step 5 code.
  - The errors are elements not yet rendered or not yet removed.
  - This run took 13 minutes with the backend suite running at the same time.
- **Conclusion after run 2:** most likely timing failures under load. That was not proven.

**Run 3 (final, alone; no frontend change since run 2):**
- **Result:** 56 failed.
- **Compared with run 2:**
  - 3 passed this time (`HrEmployeeActions` › opens Change Status…, `HrEmployeeBugFixes` › searches names and roles…, `StudentEditReturn`);
  - 1 failed for the first time (`HrAddEmployeeModal` › POSTs through the existing module service…);
  - the remaining 55 match by name.
- **Run alone,** all four files whose results changed pass: 47 of 47.
- **Step 5 code:** none of these tests imports any.

**Final reading:**
- No frontend failure is caused by Step 5.
- At least 5 frontend tests are timing-dependent in the full suite.
- The cause of the other long-standing failures is still **not established** and they remain tracked in [FRONTEND_TEST_FAILURES_2026-12-13.md](FRONTEND_TEST_FAILURES_2026-12-13.md).

## 8. Limitations

1. **`mark` requires Attendance Edit, not Add** (§6b), to keep marking for HR on role defaults. Moving it to Add needs the permission split or a role-default change.
2. **Holidays were not tested live.** No QA-only department exists, and an institute-wide test holiday would have changed real staff's calendar. Holiday handling is covered by the backend tests.
3. **The finalizer itself was tested only with automated tests.** Running it live needs a start date, which would apply to real staff. The live checks used the same service through the admin's "Process this day".
4. **Leave pay is provisional** until Phase 3 (leave types and balances).
5. **Teaching-only mentors are not saved** until Step 6.
6. **Absences for staff without joining dates:** 13 of Kini's 15 staff have none. They will be marked absent only from the processing start date. Filling in joining dates in the existing profile screen makes the record complete.
7. **The 6:15 PM late-checkout job still runs** for the existing screens. The Incomplete status comes from the new cut-off (20:30 for Kini).
8. **Overrides don't change punches.** Correcting punch times is the Phase 2 correction workflow.
9. **Staff are not reminded** about a missing check-out (excluded from Step 5 by your decision).
10. **The frontend failures tracked separately** ([FRONTEND_TEST_FAILURES_2026-12-13.md](FRONTEND_TEST_FAILURES_2026-12-13.md)) remain, cause not established. 54–56 fail per full run. At least 5 tests are timing-dependent (§7).
11. **Other institutes weren't tested live:** no QA account exists there. Covered by automated tests.
12. **Teaching-review decisions** still rely on the broad permission (§6c, for Step 6).
13. **Self check-in and check-out were not re-run live:** the QA accounts had already checked in today. Authorization was confirmed (business-rule 400, not 403), and the automated tests confirm the endpoints don't have the new check.

## 9. Final checkpoint

Step 5 stops here.

**State now:**
- daily processing off;
- all three Step 4 switches off (no policy row);
- no saved days;
- QA data restored;
- backend running with both access fixes (the Step 5 endpoints and the 10 existing HR attendance endpoints).

**Step 5 closed on 13 December 2026, with your approval.** Nothing else is open in Step 5. Step 6 waits for your approval of its proposal. The Step 6 proposal is in [HRMS_PHASE_1_STEP_6_PROPOSAL.md](HRMS_PHASE_1_STEP_6_PROPOSAL.md).

**To enable daily processing for real staff later:** choose a start date. The institute admin then turns on "Save daily statuses automatically" in Attendance Setup → Policy. From that date, real staff are marked after each day's cut-off.

**Step 6 readiness (monthly attendance and locking):**

| Prerequisite | State |
|---|---|
| Saved daily statuses with paid fraction, source and override trail | Ready |
| Month lock table, respected by processing and overrides | Ready (table from Step 2; locking UI is Step 6) |
| Staff attendance access limited to HR and the admin | **Ready:** all 14 staff-attendance endpoints (the 10 existing ones and the 4 from Step 5) use one shared rule; own-record changes refused |
| Teaching-only mentors (workload from verified classes) | Step 6 work. First apply the §6c access model to the teaching-review endpoints. |
| Leave pay classification | Provisional until Phase 3 |
| Real staff data | Joining dates missing for 13 of 15; processing not yet on |


**Not done:** Step 6, payroll, commits and deployment.
