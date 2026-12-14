# Pirnav HRMS Phase 1, Step 2: Data Model, Migrations and Rules Engine

**Date:** 13 December 2026
**Plan:** `docs/HRMS_PHASE_1_IMPLEMENTATION_PLAN.md`. Decisions D1–D8 were approved as recommended.
**Checkpoint:** engine test report (plan §9, step 2). This step has no endpoints and no screens.

**Update, 13 Dec 2026:** with your approval, `talentspheredb9` was backed up, the six migrations were **applied**, and the backend was restarted. See §7.

**Not done:** no API, UI, background job or check-in change yet; no commits.

---

## 1. Applying the migrations before restarting (done, §7)

The model now maps new columns on existing tables:
- `Employees.ExitDate` and `Employees.AttendanceMode`;
- `EmployeeAttendances.ShiftId`, `CheckInDeviceId`, `CheckOutDeviceId`, `CheckInIp` and `CheckOutIp`;
- `Users.ActiveStaffSessionId`.

If the backend is rebuilt from this code before the migrations are applied, every query on Users, Employees or EmployeeAttendances fails with "Unknown column", and sign-in breaks.

The backend now running on port 5148 is the Phase 0 build. It is unaffected.

**Safe order:** back up `talentspheredb9` → apply the six migrations → restart. This order was followed (§7). Any other environment must apply these migrations before running this code.

## 2. Data model (`backend/Models/StaffAttendance/StaffAttendanceModels.cs`)

| Entity / column | Decision | Notes |
|---|---|---|
| `Shift` | D1 | Fields: start, end, break, grace, early-leave threshold, half-day and full-day minimum minutes, `CrossesMidnight` (data only), default flag. Unique name per institute. |
| `ShiftAssignment` | D2 | One shift per employee per date range (`EffectiveTo` empty means open-ended). |
| `EmployeeAttendance.ShiftId` | D1 | Nullable. Records the shift in effect at check-in. |
| `Holiday` | D3 | Public, optional or restricted; whole institute or one department. |
| `WeeklyOffPolicy`, `EmployeeWeeklyOff` | D3 | A JSON pattern such as `[{"day":"Sunday"},{"day":"Saturday","weeks":[2,4]}]`, plus per-employee overrides for a date range. |
| `AttendancePolicy` | D4–D8 | One row per institute. Defaults reproduce today's behaviour: every new rule off, holidays and weekly offs paid, incomplete days not payable, 120-minute grace for a missing check-out. |
| `AttendanceDaySummary` | D4–D6 | One status per employee per day. Stores minutes, late and early flags, worked-on-off-day flag, payable fraction, source (rule or HR override), whether it is final, and the rule version. |
| `AttendanceMonthLock` | D5 | One lock per institute per month. |
| `StaffDevice` | D8 | Stores only a hash of the device id, plus Pending/Approved/Revoked status and who decided it. |
| `StaffSession`, `Users.ActiveStaffSessionId` | D8 | Copies the existing student single-session design. |
| `EmployeeAttendance` device and IP columns | D8 | All nullable. |
| `Employees.ExitDate` | Goal 6 | Nullable. |
| `Employees.AttendanceMode` | D7 | `Office` (default for every existing row) or `TeachingOnly`. |

The model namespace is `StaffAttendance`, because a class named `Attendance` (student attendance) already exists.

## 3. Migrations (generated, not applied)

| Migration | Creates or adds |
|---|---|
| `20261212211118_AddHrmsShifts` | `Shifts`, `ShiftAssignments`, `EmployeeAttendances.ShiftId`, and the `Shifts` permission module (idempotent insert; default row for the Organization role only, **no HR default**) |
| `20261212211151_AddHrmsWorkCalendar` | `Holidays`, `WeeklyOffPolicies`, `EmployeeWeeklyOffs` |
| `20261212211225_AddHrmsAttendancePolicy` | `AttendancePolicies` |
| `20261212211305_AddHrmsAttendanceDaySummary` | `AttendanceDaySummaries`, `AttendanceMonthLocks` |
| `20261212211404_AddHrmsStaffSecurity` | `StaffDevices`, `staff_sessions`, `Users.ActiveStaffSessionId`, device and IP columns on `EmployeeAttendances` |
| `20261212211449_AddHrmsEmploymentDates` | `Employees.ExitDate`, `Employees.AttendanceMode` (default `Office`) |

**Checks:**
- **Additive only:** every migration only creates tables or adds nullable or defaulted columns. Nothing is altered or dropped.
- **Script:** the idempotent SQL script `database/hrms_phase1_migrations.sql` creates 10 tables and contains no `DROP` or `DELETE`. Each migration's `Down` removes exactly what it added; the Shifts `Down` also removes that module's permission rows.
- **No missing changes:** before generating, an empty test migration confirmed the model matched the snapshot. After generating, a second test migration was also empty, so the six migrations cover every model change.
- **Isolated generation:** migrations were generated in a scratch copy of the backend, so the running server's build folder was not touched.
- **Holiday uniqueness:** the index is unique on (institute, date, department). MySQL does not enforce uniqueness when the department is empty, so the Step 3 holiday service must check institute-wide duplicates itself.

## 4. Rules engine (`backend/Services/StaffAttendance/`)

- **`AttendanceRuleEngine.Evaluate(DayInput)`** is pure: no database and no clock.
  - **Precedence:** not employed → holiday → weekly off → approved leave → TeachingOnly mentor's verified teaching → punches.
  - **With punches:**
    - late = check-in after shift start + grace, with minutes counted from the shift start;
    - early leave = check-out before shift end − threshold;
    - worked minutes = attended time minus the break;
    - below the half-day minimum → Absent;
    - below the full-day minimum → Half-day;
    - otherwise Present, or Late if late.
  - **Missing punches:** before the day closes, a day without punches is **Pending** (not final). Once closed, no check-in → **Absent**, and no check-out → **Incomplete**, payable only if the policy says so (D5).
  - **Mentors (D7):** for Office mentors, teaching minutes are reported but never mark presence and are never added to worked minutes.
  - Every result carries `RuleVersion` (1).
- **`WeeklyOffPattern`:** validates and evaluates patterns, including the nth weekday of the month (for example 2nd and 4th Saturday).
- **`MonthlyAttendanceCalculator.Calculate`** produces the monthly statement:
  - counts for every status, plus late, early and worked-on-off days;
  - scheduled, worked, late, early and teaching minutes;
  - base payable days (final days only);
  - the lates deduction (D4: N lates = half a day, off by default);
  - the sandwich deduction (D6: off by default; applies only to final absences on both sides);
  - payable days, and the provisional flag (set when the month is unlocked or any day is pending).

## 5. Test results

| Item | Result |
|---|---|
| New tests (`HrmsPhase1RuleEngineTests`) | **63 cases**, all passing |
| Full suite | **884 / 884 passing** (821 existing + 63 new), 0 failures, 0 skipped |
| Build | Clean (isolated artifacts folder) |

**Coverage:**

| Area | Cases |
|---|---|
| Shift timing | On-time full day; late at and past the grace boundary (09:40 on time, 09:41 late by 11 minutes); early-leave boundary; half-day and absent thresholds at their exact minutes; late but full day; late and short |
| Missing punches (D5) | Open day pending and not final; closed day absent; check-in only pending (lateness already known); incomplete, payable on and off |
| Calendar (D3) | Holiday paid on and off; holiday over weekly off; work on a holiday recorded only; weekly off paid on and off; leave over a missing punch; weekly off over leave |
| Employment dates | Before joining; joining day; after exit; exit day; not employed takes precedence over a holiday |
| Mentors (D7) | Office mentor: teaching is neither presence nor worked minutes. TeachingOnly mentor: verified teaching → present; none → absent or pending |
| Night shift (D1 option B) | 22:00–06:00 across midnight: scheduled 450, worked 445, present |
| Robustness | No shift; check-out before check-in; rule version stamped |
| Weekly-off patterns | Sunday; 1st, 2nd, 4th and 5th Saturdays; combined rules; empty pattern; validation (unknown day, week 6, invalid JSON) |
| Monthly statement | All counts and the payable total (5.5 for the mixed sample); pending days not payable and the month provisional; unlocked month always provisional; lates rule off and at 3 (2, 3 and 7 lates); sandwich on and off; sandwich needs a final absence on both sides; teaching reported separately |

**Simulated versus relational:** these are pure unit tests. The new tables and indexes have not been created on MySQL yet, because the migrations are not applied.

## 6. Next (Step 3, after your approval)

1. **Build Step 3:**
   - shift, assignment, holiday, weekly-off and policy services and APIs;
   - the `Shifts` permission check, including the institute-wide holiday duplicate check;
   - the configuration screens.
2. **Checkpoint B:** a configuration demo on Kini test data.

## 7. Migration apply and restart (13 Dec 2026)

### 7.1 Backup

`mysqldump --single-transaction --routines --triggers --events` of `talentspheredb9`:
- **File:** `database/backups/talentspheredb9_before_hrms_phase1_20261213_024939.sql` (~860 KB, 134 tables, ends with "Dump completed").
- **Git:** the `database/backups/` folder is git-ignored, because it contains real people's data.
- **Restoring:** loading this file brings the database back to its pre-Phase-1 state.

### 7.2 Apply, including one corrected failure

1. **First attempt:** the generated idempotent script (`database/hrms_phase1_migrations.sql`) was applied with the MySQL client. It **stopped partway through migration 1**.
   - **Cause:** the two permission `migrationBuilder.Sql(...)` statements had no closing semicolon. That is harmless when EF applies a migration directly, but invalid inside the stored procedure that EF's idempotent script wraps each statement in.
   - **Left behind:** MySQL cannot roll back schema changes, so migration 1's tables, column, indexes and foreign keys were already created. The permission inserts and the history row were not.
   - **Impact:** none on the running backend, because the only new column on an existing table is nullable.
2. **Fix:**
   - the semicolons were added to the migration source;
   - migration 1 was finished in one transaction by running exactly its two remaining statements (the idempotent `Shifts` permission insert and the Organization role default) and recording it in `__EFMigrationsHistory` (product version 8.0.18);
   - the script was regenerated and applied. It skipped migration 1 and applied 2–6 cleanly.
3. **Result:**

| Check | Result |
|---|---|
| `__EFMigrationsHistory` | All six `AddHrms*` migrations recorded |
| Tables | 144 (134 + 10 new) |
| `Shifts` permission | One module (ID 22); one default row, for the Organization role only, with view/add/edit/delete; no HR default |
| `Employees.AttendanceMode` | All 20 existing employees = `Office` |
| Temporary script procedures | None left behind |
| Existing data | Only columns were added; no existing row was changed apart from the defaulted `AttendanceMode` |

### 7.3 Restart and smoke test

The backend on port 5148 was restarted on the Phase 1 build:
- startup was clean (`Hosting environment: Development`);
- queries include the new columns (for example `Users.ActiveStaffSessionId`);
- the log shows no "Unknown column" or other errors.

| Check | Result |
|---|---|
| Sign-in: test HR, HR NoPerms, Mentor, Student | PASS (200) |
| Resigned test mentor sign-in | PASS (still refused, 401) |
| HR employee list and detail; mentor own record; mentor profile masked | PASS |
| Mentor attendance history; HR report counters | PASS |
| Fresh check-in by test HR NoPerms (writes a row with the new columns), duplicate refused, check-out | PASS |
| HR leave list; student still denied HR pages | PASS |
| Kini organization-admin dashboard (your session in the browser pane) | Loads |

**16 / 16 smoke checks pass.** The automated suite remains 884 / 884.

**Seen on the admin dashboard:**
- **Test records visible to the Kini admin:** the `[QA] Phase 0 Test Batch` appears under "Batch capacity alerts", and `[QA] Phase 0 Resigned Mentor Class` under "Upcoming Classes". The dashboard does not filter out the archived test course or cancelled test batch.
- **Older frontend gap:** the browser console shows 404s for `GET /api/v1/organization/students/{id}/progress`. The frontend calls this route but the backend has never had it. It is unrelated to Phase 1.
