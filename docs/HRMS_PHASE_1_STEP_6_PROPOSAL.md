# HRMS Phase 1, Step 6: Monthly Attendance Statements and Month Locking — Proposal

**Date:** 13 December 2026
**Status:** proposal only. Nothing in this document has been implemented. No database, code or configuration has been changed for Step 6.
**Builds on:** [HRMS_PHASE_1_IMPLEMENTATION_PLAN.md](HRMS_PHASE_1_IMPLEMENTATION_PLAN.md) decisions D4–D7 (approved) and [HRMS_PHASE_1_STEP_5_IMPLEMENTATION_REPORT.md](HRMS_PHASE_1_STEP_5_IMPLEMENTATION_REPORT.md).

## 1. What Step 6 delivers

1. **Monthly attendance statement** per staff member and for the whole institute: day counts, minutes, teaching minutes and **provisional payable days**, with a day-by-day breakdown that explains every number. Attendance only, never salary.
2. **Month finalization:** fill in every missing day of a closed month for all tracked staff (the same rules as Step 5), so a month can be complete without waiting for the daily job.
3. **Month lock:** freezes the month's daily statuses and a **snapshot** of each statement. A locked statement is the official input for payroll (Phase 5–6).
4. **Unlock** with a mandatory reason, by the institute admin only (recommended).
5. **Audit trail** of every lock, unlock and finalization, append-only.
6. **Mentor month view:** office attendance and teaching shown side by side (D7), never added together.
7. **CSV export** of statements.
8. **First, the teaching-review access fix** described in the Step 5 report (§6c).

## 2. What already exists (reused, not rebuilt)

| Piece | From | State |
|---|---|---|
| `MonthlyAttendanceCalculator` (counts, minutes, base payable, N-lates rule, sandwich rule, provisional flag) | Step 2 | Implemented and unit-tested, not yet used by any endpoint |
| `AttendanceDaySummaries` (status, payable fraction, source, override trail, `IsFinal`) | Steps 2 and 5 | Written by the Step 5 finalizer and by the admin's "Process this day" |
| `AttendanceMonthLocks` (institute, year, month, locked by, locked at) | Step 2 | Table exists and is empty. Step 3 holiday, shift-assignment and weekly-off changes and Step 5 processing and overrides already refuse locked months. |
| `AttendancePolicies`: `LatesPerHalfDay`, `IncompleteIsPayable`, `HolidayPaid`, `WeeklyOffPaid`, `SandwichRule` | Step 2 | Columns exist; defaults are N-lates off, incomplete not payable, holidays and weekly offs paid, sandwich off |
| Rule engine, work calendar, joining and exit dates, attendance mode (Office / Teaching-only) | Steps 2–3 | In use |
| Workload engine: `ClassSession` with `Verification` and `CreditedMinutes` | Earlier work | Unchanged; read only |
| Shared staff-attendance access rule (`IStaffAttendanceAccess`) | Step 5 | Covers all 14 staff-attendance endpoints |

## 3. Monthly statement

### 3.1 Contents (per staff member, per month)

| Group | Figures |
|---|---|
| Days | Scheduled, present, late, half day, absent, incomplete, leave (paid and unpaid shown separately; provisional until Phase 3), holiday, weekly off, not employed, pending |
| Exceptions | Worked on a day off, early-leave days, HR overrides (count, with who and why in the breakdown) |
| Minutes | Scheduled, worked, late, early; teaching minutes (credited, verified only) as a **separate** column |
| Payable | Base payable days (sum of each day's payable fraction), minus the N-lates deduction (if switched on), minus the sandwich deduction (if switched on), giving **payable days** |
| State | Provisional / Final (locked), the policy values used, the rule version |

### 3.2 How each day is sourced

- **Stored day** (`AttendanceDaySummaries`): used as stored, including HR overrides.
- **Day not stored yet:**
  - **past days:** evaluated live with the Step 5 rules and marked *preview*;
  - **today and future days:** *pending*.
- **Any preview or pending day makes the statement provisional.** A month can only be locked when every day is stored (§4).
- **Missing joining date:** the Step 5 rule applies, so no absence is created before the processing start date. Those days show "No record — no joining date".

### 3.3 Calculation (D6, configurable per institute)

```
base payable = Σ PayableFraction of final days
  Present, Late            1.0
  Half day                 0.5
  Absent                   0
  Incomplete               0  (or 1.0 if IncompleteIsPayable)
  Leave                    1.0 if the leave type is paid, else 0   (provisional until Phase 3)
  Holiday                  1.0 if HolidayPaid, else 0
  Weekly off               1.0 if WeeklyOffPaid, else 0
  Not employed             0
late deduction     = floor(late days / N) × 0.5        (only when LatesPerHalfDay = N is set)
sandwich deduction = paid holidays/weekly offs between two final absences   (only when SandwichRule is on)
payable days       = max(0, base − late deduction − sandwich deduction)
```

**Every figure links to the days it came from**, so payroll and staff can see why.

### 3.4 Teaching (D7)

**Office-mode mentors:**
- office attendance as above;
- teaching minutes come from **verified** class sessions in the month: credited minutes, scheduled minutes and missed classes;
- teaching is shown next to office attendance and is **never** added to worked minutes or payable days.

**Teaching-only mentors** (no Kini employee uses this mode today). Decision S4 below:

| Option | Rule |
|---|---|
| A (recommended, as approved in D7) | A scheduled day with at least one verified class is Present (1.0); a day with a scheduled class that was missed or rejected is Absent; a day with no class is not counted. Credited minutes are reported alongside. |
| B | Payable days are not used for this mode; the statement reports credited hours only and Phase 5 pays per hour. |

- **Pending reviews:** a class still awaiting review makes its day *pending*, which blocks the lock.
- **Reviews must be secured first:** this depends on the teaching-review access fix (§7).

## 4. Finalizing and locking a month

### 4.1 Finalize month (admin, and HR with Attendance Edit)

- **What it does:** writes every missing day of a **closed** month (all cut-offs passed) for all tracked staff, using the Step 5 recompute rules:
  - HR overrides are never overwritten;
  - staff without a joining date are skipped as in Step 5;
  - days already stored are left alone.
- **Safe to repeat:** it is idempotent.
- **Audit:** recorded in the audit trail with counts.

**Note for Kini:** daily processing is off. Finalizing a past month would create the first saved statuses for real staff, including **absences** for the 2 staff with joining dates. So the first finalization for real staff should only happen after you decide the processing start date. Statements stay *preview* until then.

### 4.2 Lock month

**Preconditions, each shown to the user when not met:**
1. The month is closed: today is after the last day and all cut-offs have passed.
2. Every tracked staff member has a stored day for every day of the month (run *Finalize month* first).
3. **No Incomplete day is left.** Option S2:
   - A (recommended): block the lock until HR resolves them;
   - B: allow the lock and count them as unpaid.
4. No day is *pending* (for example teaching days awaiting review).

**What locking does, in one transaction:**
- writes the `AttendanceMonthLocks` row (already respected by Step 5 processing and overrides);
- writes **one statement snapshot per staff member**: all figures from §3.1, the policy values and the rule version used, and a hash of the day rows;
- writes an audit event.

**Why a snapshot (decision S1):**
- Without it, changing a policy (for example switching on the N-lates rule) or a leave type later would silently change a locked month's payable days.
- With it, payroll reads the snapshot, and the live calculation can be compared against it to detect any drift.

### 4.3 What a lock blocks

| Action on a date inside a locked month | Today | After Step 6 |
|---|---|---|
| Step 5 daily processing, recompute, HR override | Refused | Refused |
| HR mark or change raw attendance (`/api/hr/attendance` mark, update) | **Allowed** | **Refused (409, "month is locked")** |
| Holiday add, edit, delete or import | Refused (Step 3) | Unchanged |
| Shift assignment or weekly-off change effective inside the month | Refused (Step 3) | Unchanged |
| Attendance-mode change, exit or joining date inside the month | Allowed | Allowed, but shown as "changed after lock" on the statement (the snapshot is unchanged) |
| Leave approved or cancelled for a date inside the month | Allowed | Allowed (Phase 3 will refuse); shown as "changed after lock" |
| Self check-in | Only today | Unchanged |

### 4.4 Unlock

**Who unlocks (option S3):**

| Option | Who |
|---|---|
| A (recommended) | Institute admin only, with a mandatory reason |
| B | Admin, plus HR with Attendance Edit, with a mandatory reason |
| C | Admin, then a second approver (two-person rule); better done in Phase 6 |

**What unlocking does:**
- removes the lock row;
- keeps the old snapshots, marked *superseded*;
- records who, when and why;
- the next lock writes new snapshots.

**After payroll (Phase 6, noted now):** once payroll has used a month, unlocking it should require payroll to be reversed first. Phase 6 adds that check.

## 5. Audit requirements

**New append-only table `AttendanceMonthEvents`:**
- **Columns:** institute, year, month, event (Finalize, Lock, Unlock, Export), actor (user id and role), time (UTC), reason (required for Unlock), counts, snapshot hash.
- **No updates or deletes:** enforced in code. There are no triggers, as you asked earlier.

**Day-level audit (already in place from Step 5):**
- each override's who, when and why on the summary;
- raw punches never changed by overrides.

**Read access:** admin and authorized HR see the month history on the statement page. Staff see only that their own month is locked, and when.

## 6. Access model

| Action | Institute admin | HR (granted) | Mentor | Other staff | Student |
|---|---|---|---|---|---|
| Institute-wide statements, breakdown, CSV | Yes | Yes (Attendance View) | No | No | No |
| Own statement and breakdown | — | Yes | Yes | Yes (if tracked) | No |
| Finalize month | Yes | Yes (Attendance Edit) | No | No | No |
| Lock month | Yes | Yes (Attendance Edit) | No | No | No |
| Unlock month | Yes | No (option S3-A) | No | No | No |
| See the month's audit history | Yes | Yes | No | No | No |

- **Shared rule:** every staff-wide endpoint uses the Step 5 `IStaffAttendanceAccess` helper, and the own-record rule applies.
- **No salary figures anywhere.** Statements show days and minutes only.

## 7. Teaching-review fix (first task of Step 6)

**Scope:** apply `IStaffAttendanceAccess` (admin or HR of the same institute) to the six teaching-review endpoints:
- `overview`, `mentor-day`, `review-queue`;
- the three `…/review` decisions.

**Other parts:**
- keep the rule that nobody decides on their own record;
- tests for every role;
- a live check with the QA accounts.

**Why first:** Step 6 teaching figures depend on these reviews. Role defaults are not changed.

## 8. Proposed implementation

**Database (one additive migration, after a verified backup):**
- `AttendanceMonthStatements`: per institute, staff member and month. Holds every §3.1 figure, the policy JSON, the rule version, the day hash, `SupersededAtUtc`, and a unique key over institute, employee, year, month and the active row.
- `AttendanceMonthEvents`: append-only audit (§5).
- **Also:** possibly a `Reason` column on `AttendanceMonthLocks`. Otherwise the reason lives on the event.
- **Not changed:** no columns are dropped and existing rows are not changed.

**Backend:**

| Piece | Purpose |
|---|---|
| `MonthlyStatementService` | Builds statements from summaries and live previews using `MonthlyAttendanceCalculator`; teaching minutes from verified sessions; finalize, lock, unlock, snapshot, drift check |
| `MonthlyAttendanceController` (`/api/hr/attendance/month…`) | Institute list and filters, one staff member's breakdown, CSV, finalize, lock, unlock, history |
| `EmployeeAttendanceController` | `GET my/month?year&month` (own statement) |
| Lock guard | HR mark and update refuse dates in a locked month (§4.3), reusing the Step 3 lock check; the holiday and shift checks already exist |
| Teaching review | The §7 fix |

**Frontend:**

| Screen | Who |
|---|---|
| Monthly statements: month picker, institute table, filters, totals, CSV, provisional/locked banner | Admin (organization attendance page) and HR (third view on the HR attendance page) |
| Statement breakdown: calendar of days with status, source, override note, teaching column, explanation of payable days | Same |
| Finalize, lock and unlock dialogs listing every unmet precondition; unlock requires a reason | Admin; HR for finalize and lock |
| Own statement: HR and mentor attendance pages; mentors see office and teaching side by side | Staff |
| Month history (audit) | Admin, HR |

## 9. Testing and verification plan

**Automated tests:**
- **Calculator:** already tested; extended for the leave split and Teaching-only option A.
- **Statement service:**
  - stored, preview and pending days;
  - no joining date;
  - joining and exit inside the month;
  - overrides;
  - every policy switch;
  - teaching minutes, verified only;
  - drift detection.
- **Finalize:** idempotent; overrides kept; staff without a joining date skipped; open days skipped.
- **Lock:**
  - every precondition;
  - the snapshot matches the statement;
  - a locked month refuses processing, override and HR mark and update, and the Step 3 holiday and shift refusals still hold;
  - unlock requires the admin and a reason, and supersedes the snapshots;
  - relock writes new snapshots;
  - audit rows are written and never updated.
- **Access:** the full role matrix (§6) for every endpoint, own record, another institute, and the teaching-review fix.

**Live checks (QA accounts only):**
- seed a QA-only **past month**, for example January 2026, which is before any real staff data matters;
- statement, finalize, lock, the refusals while locked, unlock with a reason, relock and the audit trail;
- **the lock is per institute.** Locking a test month would also lock that month for Kini's real staff. So the live test uses a month with no real-staff data, is shown to you first, and is unlocked and removed afterwards (decision S6).

**Regression:** full backend and frontend suites, run one after the other, compared with the tracked frontend failures.

**Clean-up:** remove all QA rows, snapshots, locks and events, then compare with the backup.

### 9.1 Estimated effort

Working sessions of the size used for Steps 4 and 5. Each figure includes tests for that part.

| Part | New or reused | Estimate |
|---|---|---|
| Teaching-review access fix (§7) | Reuses `IStaffAttendanceAccess` | 0.5 session |
| Migration (2 tables), with backup and verification | New | 0.5 session |
| Statement service: stored days, live preview and teaching minutes, using the existing calculator and rule engine | Mostly reuse; new aggregation | 1 session |
| Finalize, lock, unlock, snapshots, audit, HR mark/update lock guard | New, reusing the Step 3 lock check and the Step 5 recompute | 1 session |
| Endpoints, CSV and own statement | New | 0.5 session |
| Frontend: statements, breakdown, dialogs, own view, mentor side-by-side, history | New | 1.5 sessions |
| Live QA verification, clean-up and backup comparison | Same pattern as Step 5 | 0.5 session |
| Full regression (run one after the other) and report | Same pattern | 0.5 session |
| **Total** | | **about 6 sessions** |

**What would change the estimate:**
- Teaching-only option B (S4) saves about half a session.
- A two-person unlock (S3-C) adds about one session.

## 10. Decisions for you

| # | Decision | Recommended |
|---|---|---|
| S1 | Lock writes a statement snapshot per staff member | **Yes** |
| S2 | Incomplete days at lock time | **A:** block the lock until resolved |
| S3 | Who unlocks | **A:** institute admin only, reason required |
| S4 | Teaching-only mentors | **A:** day-based, as approved in D7, with credited minutes reported |
| S5 | HR raw mark and update inside a locked month | **Refuse (409)** |
| S6 | Live lock test on a QA-only past month (January 2026), unlocked and removed afterwards | **Yes**, shown to you before it runs |
| S7 | Leave paid/unpaid split shown as provisional until Phase 3 | **Yes** |
| S8 | Teaching-review access fix as the first Step 6 task | **Yes** |

## 11. Risks

- **Locking real months:**
  - Kini's real staff have no saved days (processing is off), and 13 of 15 have no joining date.
  - Their statements stay *preview*, and no real month can be locked until processing starts and the month is finalized.
  - That is deliberate.
- **Policy changes after lock** would change live figures. Snapshots and the drift check make this visible instead of silent.
- **Leave types** are free text until Phase 3, so the paid/unpaid split is provisional.
- **Per-institute lock:** any live lock test affects that institute's month. This is handled by S6.

## 12. Checkpoints and what needs approval

1. Approve the decisions S1–S8 and this proposal.
2. Approve the migration (backup first, verified) and one backend restart.
3. **Implementation order:**
   - teaching-review fix;
   - statement service and endpoints;
   - finalize, lock and unlock with audit;
   - lock guards;
   - frontend;
   - tests;
   - live QA verification;
   - regression;
   - report.
4. **Stop at checkpoint D:** statements reviewed, before any real month is finalized or locked.

**Not part of Step 6:**
- payroll and salary;
- enabling daily processing for real staff;
- commits and deployment.
