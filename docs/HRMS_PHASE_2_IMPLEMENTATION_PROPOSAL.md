# HRMS Phase 2: Attendance Corrections and Audit — Implementation Proposal

**Date:** 13 December 2026
**Status:** **Proposal. Awaiting your approval.** Nothing has been implemented.
**Based on:** `docs/HRMS_PHASE_2_EXISTING_SYSTEM_AUDIT.md`

## 1. Goal

Staff stop asking HR to edit attendance directly. Instead:
- any HR, Mentor or Employee user requests a correction of their own attendance, with a reason;
- the right reviewer approves or rejects it;
- the original punches are kept, the change is applied safely, and the affected day and month are recalculated;
- every step is permanently audited.

Office attendance corrections stay separate from mentor teaching corrections, which already work (`ClassSessionCorrection`) and aren't changed.

## 2. Phase 1 prerequisites: resolution plan

None of these is done automatically. Each needs your decision or HR's input.

| # | Prerequisite | Plan | Who | Blocks |
|---|---|---|---|---|
| P1 | Live MySQL month-lock lifecycle (lock → snapshot → unlock → relock) | **Recommended:** an automated integration test that runs against a throw-away MySQL server (local Docker container, created and deleted by the test run). It never touches `talentspheredb9` or the remote database. **Needs your approval** because it creates a temporary database (decision D11). Alternative: verify read-only right after Kini's first real lock. | Claude (test), you (approval) | Phase 2 go-live and any payroll use |
| P2 | One-active-snapshot constraint (unique index with a NULL key) | Same integration test: insert two active snapshots for one staff member and month and expect the second to fail; then supersede and insert again. The index's presence on `talentspheredb9` was already confirmed (Step 6 §10). | Claude | Same |
| P3 | Concurrent per-month write lock (`GET_LOCK`) | Same integration test: two connections, one holds the month gate while locking, the other tries an HR edit; expect it to wait, then get `MONTH_LOCKED`. Phase 2 approvals reuse the same gate, so this test covers them too. | Claude | Same |
| P4 | Joining dates for Kini's 9 real staff | HR enters verified dates in the existing employee profile screen. Claude can produce a read-only list (employee ID, name, role) to help, on request. **Claude won't enter or guess any date.** Also decide whether the 3 QA staff stay (D12). | HR | Locking any real month; daily processing |
| P5 | Daily processing activation date | Institute admin sets the start date in Attendance settings after P4. **Recommended:** the first day of a month after P4 is done (for example 1 January 2027), with no backfill. | Institute admin | Automatic daily statuses |
| P6 | No unlock of a month already used by payroll | Design now, build in Phase 6: payroll records which locked snapshot it used; `UnlockAsync` refuses (`MONTH_USED_BY_PAYROLL`) when such a record exists. Phase 2 adds nothing to the database for it unless you choose otherwise (D10). | Phase 6 | Payroll |

## 3. Existing versus missing

| Capability | Today | Phase 2 |
|---|---|---|
| Request a correction | Notification only, needs an existing punch row | Stored request; also for days with no punch |
| Request types | Check-in/out times only | Missed check-in, missed check-out, wrong punch time, wrong day status |
| Review | None | Approve / reject with reason, routed to the right reviewer |
| Evidence | Leave only | Optional attachment, reusing the leave attachment service |
| Original values | Lost on HR edit | Kept on the request and in a change log |
| Month lock | HR edits only | Request, approval and apply all checked inside the month gate |
| Recalculation | Manual recompute | The day's summary recalculated on approval |
| Audit | Step 6 month events only | Append-only log of every attendance change, from any source |
| Notifications | "Requested" to whole institute | Requested to reviewers only; approved / rejected / withdrawn to the requester |
| HR demo corrections table | Hard-coded data | Replaced by the real queue |

## 4. Architecture

- **New service** `AttendanceCorrectionService` in `Services/StaffAttendance/`, beside the daily and monthly services. It follows the pattern of `TeachingReviewService`:
  - one pending request per person and day;
  - optimistic concurrency on `Status` (`ALREADY_DECIDED`);
  - reason checks;
  - an audit entry with every decision, saved in the same transaction.
- **Reused:**
  - `StaffAttendanceAccess` for institute and role checks;
  - `AttendanceMonthGate` for locking;
  - `AttendanceSummaryService` to recompute the affected day;
  - `PrivateFileStorage` and the leave attachment rules for evidence;
  - `NotificationService` for notifications;
  - `[HasPermission("Attendance", …)]` for endpoint permissions.
- **New controller** `AttendanceCorrectionController` at `api/hr/attendance/corrections`. It sits behind the existing `hr.attendance` feature gate and the subscription middleware.
- **Existing HR raw edit and mark** (`PUT /api/hr/attendance/{id}`, `POST /mark`): Phase 2 makes them require a reason, write the change log, and recompute the day (D5). The old `POST /api/EmployeeAttendance/correction-request` is kept for compatibility but saves a real request (D6).

## 5. Proposed database changes (one migration, after a backup and your approval)

**`AttendanceCorrectionRequests`** (new)

| Column | Notes |
|---|---|
| `AttendanceCorrectionRequestId` (PK) | |
| `OrganizationId`, `EmployeeId`, `Date` (DateOnly) | Indexed `(OrganizationId, Status)`, `(OrganizationId, EmployeeId, Date)` |
| `Type` | `MissedCheckIn`, `MissedCheckOut`, `PunchTime`, `DayStatus` |
| `EmployeeAttendanceId` (nullable) | Null when the day had no punch |
| `OriginalCheckIn`, `OriginalCheckOut`, `OriginalStatus`, `OriginalDayStatus` | Copied when the request is made, and checked again at approval |
| `RequestedCheckIn`, `RequestedCheckOut`, `RequestedDayStatus` | |
| `Reason` (3–500, required) | |
| `Status` `[ConcurrencyCheck]` | `Pending`, `Approved`, `Rejected`, `Withdrawn`, `Cancelled` (by the system, for example when the employee leaves) |
| `ReviewerLevel` | `Hr` or `OrganizationAdmin`, fixed when the request is made |
| `PendingKey` (nullable, unique) | `org:employee:date` while pending, NULL after a decision: one pending request per day (same pattern as the Step 6 active-snapshot key) |
| `RequestedByUserId`, `RequestedAtUtc` | |
| `ReviewedByUserId`, `ReviewedBy`, `ReviewedAtUtc`, `DecisionReason` | Rejection reason required |
| `AppliedAtUtc` | When the change was written |

**`AttendanceCorrectionAttachments`** (new): the same columns as `LeaveRequestAttachments`, linked to the request. At most 3 files, 5 MB each, PDF/JPEG/PNG.

**`AttendanceChangeLogs`** (new, append-only, no update or delete in code)

| Column | Notes |
|---|---|
| `AttendanceChangeLogId` (PK), `OrganizationId`, `EmployeeId`, `Date` | |
| `Source` | `Correction`, `HrEdit`, `HrMark`, `DayOverride`, `Recompute` |
| `CorrectionRequestId` (nullable) | |
| `BeforeJson`, `AfterJson` | Check-in, check-out, raw status, day status, payable fraction |
| `Reason`, `ActorUserId`, `Actor`, `AtUtc` | |

**`EmployeeAttendances`** (changed, D3): add `OriginalCheckIn`, `OriginalCheckOut` (set once, the first time a row is corrected, never overwritten) and `Source` (`Punch`, `HrMark`, `Correction`). Existing rows aren't modified; the new columns are NULL / `Punch`.

**Notification types** (enum only, no table change): `AttendanceCorrectionApproved`, `AttendanceCorrectionRejected`, `AttendanceCorrectionWithdrawn`.

No change to Step 6 tables, existing attendance values, overrides or locks.

## 6. API endpoints

| Method and path | Who | Purpose |
|---|---|---|
| `POST /api/hr/attendance/corrections` | HR, Mentor, Employee (own record only) | Submit a request (multipart: fields + optional files) |
| `GET /api/hr/attendance/corrections/my` | Same | Own requests, with status |
| `POST /api/hr/attendance/corrections/{id}/withdraw` | Requester | Withdraw while pending |
| `GET /api/hr/attendance/corrections/queue` | Reviewers | Pending requests the caller may decide |
| `GET /api/hr/attendance/corrections/{id}` | Requester or reviewer | Detail, original vs requested values, history |
| `POST /api/hr/attendance/corrections/{id}/approve` | Reviewer | Apply inside the month gate, recompute the day |
| `POST /api/hr/attendance/corrections/{id}/reject` | Reviewer | Reason required |
| `GET /api/hr/attendance/corrections/{id}/attachments/{aid}` | Requester or reviewer | Download evidence |
| `GET /api/hr/attendance/changes?employeeId&from&to` | HR with Attendance view, institute admin | Change history for a person and range |

Errors use the existing `StaffAttendanceException` codes plus `CORRECTION_PENDING`, `ALREADY_DECIDED`, `OWN_REQUEST`, `MONTH_LOCKED`, `RECORD_CHANGED` (the punch changed since the request; the reviewer must reload), `NOT_A_WORKING_DAY`, `NOT_EMPLOYED`, `FUTURE_DATE`, `TOO_OLD` (D7).

## 7. Permission matrix

| Action | Employee / Mentor | HR (Attendance edit) | HR (view only) | Institute admin |
|---|---|---|---|---|
| Request own correction | Yes | Yes | Yes | No (not an employee) |
| See own requests / withdraw | Yes | Yes | Yes | — |
| Review Employee / Mentor requests | No | **Yes** | No | **Yes** |
| Review HR requests | No | **No** (D2) | No | **Yes** |
| Approve own request | No | No | No | — |
| See change history | Own days only | Yes | Yes | Yes |
| Raw HR edit / mark (with reason, logged) | No | Yes, not own record | No | Yes |

Enforced in the backend for every call; the frontend only hides buttons.

## 8. Approval workflow

1. **Submit.** Checks:
   - the caller is the employee;
   - the date isn't in the future and is inside the allowed window (D7);
   - the person was employed that day (joining and exit dates);
   - the day is a working day, for a status request;
   - the month isn't locked;
   - no pending request for that day exists (unique `PendingKey`);
   - the requested times are valid.

   The original values are copied. Reviewers are notified.
2. **Pending.** The requester can withdraw. Reviewers see the request in their queue.
3. **Approve.** Inside the month gate:
   - check the month isn't locked;
   - check the reviewer isn't the requester (by `UserId`) and has the right level;
   - check the punch hasn't changed since the request (`RECORD_CHANGED` otherwise);
   - set `Status` with a concurrency check;
   - set `OriginalCheckIn` and `OriginalCheckOut` if not already set;
   - write the new values (creating the attendance row for a missed day);
   - write the change log;
   - recompute that day's summary;
   - save it all in one transaction;
   - notify the requester.
4. **Reject.** Reason required. Attendance isn't touched. The decision is logged and the requester notified.
5. **Day with an HR override:** approval doesn't silently replace the override (D4).
6. **Month already finalized but not locked:** statements are recalculated from saved days, so recomputing the day is enough. A locked month refuses with `MONTH_LOCKED`; the admin must unlock first, which Step 6 already audits.

## 9. Frontend screens

| Screen | Who | Where |
|---|---|---|
| "Request correction" dialog (date, type, times or status, reason, files) | All staff | My attendance pages for Employee, Mentor (`MentorAttendance.jsx`) and HR ("My attendance" tab), and from a day in My daily statuses |
| My correction requests (list, status, withdraw) | All staff | Same pages |
| Corrections queue (filters, original vs requested, evidence, approve / reject) | HR, institute admin | HR Attendance → new "Corrections" tab; replaces the demo table in `AttendanceManagement.jsx` |
| Change history drawer (before / after, who, when, why) | HR, institute admin | Daily board row and monthly statement detail |

Uses the existing shadcn components, dialogs and table styles; mobile layouts checked as in Step 6.

## 10. Audit requirements

- Every change to a punch or a day status, from any source, writes an `AttendanceChangeLogs` row with before, after, actor, time and reason. This covers corrections, HR edit, HR mark, override and recompute.
- Request rows are never deleted; decisions are final (no "un-approve": a new request is needed).
- No code path updates or deletes change-log rows. A database-level block is possible later, but you asked for no triggers.
- Change history is visible to HR and the institute admin and exportable as CSV, with the Step 6 export audit.

## 11. Security requirements

- Institute isolation on every query (`OrganizationId` from the token, never from the request).
- Own-record rules checked by `UserId` and `EmployeeId`, not by name or role text.
- Concurrency:
  - one pending request per day through the unique key;
  - decisions use optimistic concurrency on `Status`;
  - approvals take the month gate (prevents double approval and lock races).
- File uploads use the leave rules:
  - type sniffing, size limit, SHA-256;
  - private storage, downloaded only through an authorized endpoint;
  - a clean file name;
  - no orphan files.
- Notifications go only to reviewers and the requester, never the whole institute. The old request notification is replaced.
- Rate limit: at most 10 open requests per person (D7).
- Reasons are length-limited and shown as text (no HTML).

## 12. Testing strategy

| Layer | Tests |
|---|---|
| Backend unit / in-memory (xunit) | Each request type; validation; duplicate; withdraw; reviewer routing (HR → admin only); self-approval refused; other institute refused; locked month refused at submit and at approve; `RECORD_CHANGED`; double approve → one wins; override interaction; day recomputed; change log written for every source; attachments |
| Backend MySQL integration (P1–P3, if D11 approved) | Lock cycle, active-snapshot index, concurrent gate, concurrent approvals |
| Regression | Full backend suite; existing HR edit tests updated for the new required reason |
| Frontend (vitest) | Dialog validation, list, queue actions, permission-based hiding, error codes shown |
| Live QA | QA accounts only (QA HR, QA mentor, QA employee), dates in a QA-only unlocked month; screenshots; no real staff |

## 13. Estimated effort

| Part | Estimate |
|---|---|
| Migration, models, service, controller | 4–5 days |
| HR edit/mark change log + reason, notifications | 1–2 days |
| Frontend: dialog, my requests, queue, history | 4–5 days |
| Automated tests (incl. MySQL integration if approved) | 3–4 days |
| Live QA, screenshots, report | 1–2 days |
| **Total** | **About 13–18 working days**, in steps with a checkpoint after each |

Suggested steps: (1) data model + service + tests; (2) endpoints + permissions; (3) HR edit change log; (4) frontend; (5) live QA and report.

## 14. Decisions requiring your approval

| # | Decision | Recommendation |
|---|---|---|
| D1 | Approve this proposal and the step order in §13 | Yes |
| D2 | Can an HR user review another HR user's request, or only the institute admin? | Institute admin only, as you specified |
| D3 | Keep original punches as new columns on `EmployeeAttendances` (plus request + change log) | Yes |
| D4 | Approving a correction on a day with an HR override | Show a warning; the reviewer chooses to keep the override or replace it (logged either way) |
| D5 | Make the existing HR raw edit and mark require a reason and write the change log | Yes |
| D6 | Keep the old `correction-request` endpoint, now saving a real request | Yes, until the new screens replace it |
| D7 | Allowed window and limits | Requests up to 30 days back and never into a locked month; max 10 pending per person |
| D8 | Evidence | Optional; 3 files, 5 MB each, PDF/JPEG/PNG |
| D9 | Missing check-out flagged at 6:15 PM: prompt the employee to request a correction? | Yes, a notification to the employee only; no automatic change |
| D10 | Add the payroll-unlock column now or in Phase 6 | Phase 6 |
| D11 | Disposable MySQL container for P1–P3 integration tests (never touches `talentspheredb9`) | Yes |
| D12 | Keep or remove the 3 QA staff in Kini before real months are locked | Decide with HR; they currently block nothing |
| D13 | Database migration for §5, after a fresh backup | Approve when step 1 is ready |

## 15. What stays unchanged

- Daily processing and the three Step 4 security switches stay off.
- No real month is finalized or locked.
- No real employee, permission or attendance record is changed during development.
- Live checks use only the dedicated QA accounts.
- Phase 3+ (leave rules, salary, payroll) are not started.
- No commit or deployment without your instruction.
