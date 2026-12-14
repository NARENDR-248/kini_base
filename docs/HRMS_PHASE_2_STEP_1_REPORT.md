# HRMS Phase 2, Step 1: Correction Data Model, Service and Tests

**Date:** 13 December 2026
**Status:** Code and automated tests done. **The migration is written but not applied.** No endpoints yet (step 2).

## 1. What was built

| Part | File |
|---|---|
| Correction request, attachment and change-log models | `backend/Models/StaffAttendance/AttendanceCorrectionModels.cs` (new) |
| Original punches and source on attendance rows (D3) | `backend/Models/EmployeeAttendance.cs` (`OriginalCheckIn`, `OriginalCheckOut`, `Source`) |
| Database mapping | `backend/Data/ApplicationDbContext.cs` (3 tables, indexes, `Source` default `Punch`) |
| DTOs | `backend/DTOs/StaffAttendance/AttendanceCorrectionDtos.cs` (new) |
| Correction service | `backend/Services/StaffAttendance/AttendanceCorrectionService.cs` (new) |
| One-day recompute for an approved correction | `AttendanceSummaryService.RecomputeDayInGateAsync` (runs inside the caller's month gate) |
| Service registration | `backend/Program.cs` (one line) |
| Migration (not applied) | `backend/Migrations/20261213160311_AddHrmsAttendanceCorrections.cs` + Designer + snapshot |
| Tests | `backend.Tests/HrmsPhase2CorrectionTests.cs` (new, 17 tests) |

## 2. How the service works

**Submit** (`SubmitAsync`): the caller must be a staff member of the institute (the institute admin can't make requests). Checks, in order:
- the fields: date, type, reason 3–500 characters, times as HH:MM;
- not a future day and not more than 30 days back (D7);
- the month isn't locked;
- the person was employed that day (joining and exit dates, through the work calendar);
- the type matches the record:

| Type | Allowed when | Requests |
|---|---|---|
| Missed check-in | No check-in recorded (the day may have no record at all) | Check-in, optional check-out |
| Missed check-out | Check-in but no check-out | Check-out only |
| Wrong punch time | Both punches recorded | New check-in and/or check-out; must differ |
| Day status | Past, scheduled working day with a decided status | Present, Late, Half day or Absent (not Leave) |

- times not later than now; check-out after check-in;
- no other pending request for that person and day (also enforced by a unique index);
- at most 10 pending requests per person (D7).

The record's current values are copied onto the request. Reviewer level: **HR requests go to the institute admin only (D2)**; all others go to HR or the admin.

**Withdraw:** the requester only, while pending.

**Reject:** a reviewer, with a reason (3–500). Attendance isn't touched.

**Approve:**
- Reviewer checks: HR role or institute admin; not the requester or the person the request is about (`OWN_REQUEST`); HR can't decide HR requests (`ADMIN_REVIEW_REQUIRED`).
- Inside the month gate: re-read the request (another reviewer may have decided), refuse a locked month, refuse if the record changed since the request (`RECORD_CHANGED`).
- An HR override on that day blocks approval unless the reviewer asks to replace it (`DAY_OVERRIDDEN`, D4).
- In one transaction:
  - the first time a row is corrected, its punches are copied to `OriginalCheckIn` / `OriginalCheckOut` and never overwritten afterwards;
  - the new punches are written, or a new attendance row is created for a day with none;
  - the day is decided again by the rules;
  - a day-status correction is stored as an override with the reason "Correction #id: …";
  - one `AttendanceChangeLogs` row is written with before, after, actor and reason;
  - the request is marked Approved.
- Two reviewers deciding at once: one wins, the other gets `ALREADY_DECIDED` (concurrency check on Status).

**Read:** own requests; the reviewer queue (HR sees only HR-level requests that aren't theirs; the admin sees all); one request (requester or HR/admin, otherwise 404); change history (own days, or HR/admin).

Every query is limited to the caller's institute.

## 3. Decisions applied

Your approval of the proposal was taken to include its recommendations. Each is a constant or one check, so it's easy to change:

| # | Applied as |
|---|---|
| D2 | HR requests: institute admin only |
| D3 | Original punches kept on the attendance row, on the request and in the change log |
| D4 | Override blocks approval unless the reviewer chooses to replace it |
| D7 | 30 days back; 10 pending per person |

D5, D6, D8 and D9 come in later steps. D10–D13 aren't used yet.

## 4. Migration (not applied)

`AddHrmsAttendanceCorrections`, generated offline against a scratch copy with no database connection:
- adds `OriginalCheckIn`, `OriginalCheckOut` (nullable) and `Source` (`varchar(20)`, default `Punch`) to `EmployeeAttendances` — existing rows aren't otherwise changed;
- creates `AttendanceCorrectionRequests`, `AttendanceCorrectionAttachments` and `AttendanceChangeLogs` with their indexes and foreign keys (restrict delete);
- has a matching `Down`.

It contains nothing else, which confirms the model snapshot was in step with the database.

**The running backend doesn't need it yet:** nothing calls the new service until step 2 adds endpoints. But the backend can't be started with this code until the migration is applied, because EF would query the new `EmployeeAttendances.Source` column. **The backend must not be restarted before the migration is applied** (decision D13).

## 5. Tests

`HrmsPhase2CorrectionTests` (17, all passing), in-memory database with a fixed clock:

| Area | Covered |
|---|---|
| Request types | Missed check-out, missed check-in with no record, wrong punch time (twice, original kept), day status |
| Validation | Wrong type, no change, bad times, future day/time, too old, field errors, leave not allowed, weekly off, undecided day, open day, worked weekly off allowed |
| Employment and roles | Before joining refused; institute admin can't request |
| Duplicates and limits | One pending per day, withdraw frees it, other person's day independent, 10-pending limit, unique index and concurrency token present |
| Reviewer routing | HR request → admin only; own request refused; mentors refused; other institute gets 404 |
| Reject | Reason required, attendance untouched, can't approve afterwards |
| Safety | Locked month refuses submit and approve but allows reject; record changed since request; override needs explicit replace |
| Concurrency | Two reviewers: only the first decision counts |
| History | Own, HR and admin can read; other mentor refused; other institute sees nothing |

**Full backend suite:** see §6.

## 6. Regression

Full backend suite: **1169 / 1169 passed**, 0 failed. That's the previous 1152 plus the 17 new tests. The frontend is unchanged in this step, so it wasn't rerun.

## 7. Not in this step

- Endpoints, permission attributes, file upload (step 2).
- Change log for HR's direct edit, mark and override, a required reason for the edit, and notifications (step 3).
- Screens (step 4); live QA (step 5).
- Open point for step 2: whether a month lock should be refused while corrections for that month are pending. Today, approval in a locked month is refused and the reviewer rejects instead.

## 8. Unchanged

- Database, employee records, permissions and settings: unchanged. The migration is not applied.
- Daily processing and the three security switches: off.
- No month finalized or locked; no restart, commit or deployment.
