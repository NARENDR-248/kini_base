# HRMS Phase 2, Step 2: Endpoints, Permissions, Evidence and Migration

**Date:** 13 December 2026
**Status:** Code and automated tests done. Migration applied to the local `talentspheredb9` after a verified backup. **Backend restarted (approved) and the endpoints verified live with QA accounts (29/29); all QA data removed.**

## 1. Endpoints

`backend/Controllers/AttendanceCorrectionController.cs` (new), route `api/hr/attendance/corrections`. The path sits under the `hr.attendance` feature gate and the subscription check, like the rest of staff attendance. The institute always comes from the caller's account.

| Method and path | Who (endpoint) | Further checks (service) |
|---|---|---|
| `POST /api/hr/attendance/corrections` | Roles Employee, Mentor, HR | Own record only |
| `GET …/corrections/my` | Same roles | Own requests |
| `POST …/corrections/{id}/withdraw` | Same roles | Requester only, while pending |
| `POST …/corrections/{id}/attachments` (form field `file`) | Same roles | Requester only, while pending; max 3; 5 MB; PDF/JPEG/PNG by file signature |
| `GET …/corrections/{id}` | Any signed-in user | Requester, or HR / institute admin of the institute; otherwise 404 |
| `GET …/corrections/{id}/attachments` | Any signed-in user | Same as above |
| `GET …/corrections/{id}/attachments/{attachmentId}` | Any signed-in user | Same as above; the file must belong to that request; `nosniff` header |
| `GET /api/hr/attendance/changes?employeeId&from&to` | Any signed-in user | Own days, or HR / institute admin; one year at most |
| `GET …/corrections/queue` | Permission Attendance **View** | HR role or institute admin; HR sees only requests they may decide |
| `POST …/corrections/{id}/approve` (`{ note?, replaceOverride }`) | Permission Attendance **Edit** | Not own; HR can't decide HR requests; month gate and lock; record unchanged |
| `POST …/corrections/{id}/reject` (`{ note }`) | Permission Attendance **Edit** | Same, and a reason is required |

The requester roles are the ones that can check in, the same as the existing self-service attendance endpoints. Errors use the existing `{ success, code, message, details }` body.

## 2. Evidence (D8)

`AttendanceCorrectionService.AddAttachmentAsync` / `ListAttachmentsAsync` / `OpenAttachmentAsync`. These reuse the private file storage used for leave documents:
- the file type is checked by its signature, not by its name;
- files are stored under `App_Data/attendancecorrections/{institute}/`, which isn't served publicly;
- the file name is cleaned (no path parts, no control characters);
- if the row can't be saved, the file is deleted.

## 3. The old endpoint (D6)

`POST /api/EmployeeAttendance/correction-request` (the employee self-service form) now saves a real request through the new workflow, with the same checks. It still accepts full date-times; UTC times from the browser are converted to institute time. The type is worked out from the record:

| Record | Becomes |
|---|---|
| No check-in | Missed check-in |
| Check-in, no check-out, and the check-in is unchanged or not sent | Missed check-out |
| Both punches | Wrong punch time |
| Check-in, no check-out, and a new check-in time | Refused: ask for the check-out first |

Workflow refusals return their status and code (for example 409 `CORRECTION_PENDING`). The existing institute-wide notification is still sent after a successful request; **step 3 replaces it** with notifications to reviewers only.

## 4. Migration

| Check | Result |
|---|---|
| Backup | `talentspheredb9_before_p2.sql` (904 KB), 146 tables, 3,599 rows; dump and live counts match table by table |
| Migrations before | Last applied: `20261213111228_AddHrmsMonthStatements` |
| Applied | `20261213160311_AddHrmsAttendanceCorrections` (SQL generated offline from the migration; host checked as local and database as `talentspheredb9` before running) |
| After | 149 tables (3 new, empty). The 146 existing tables keep their row counts; the only change is 1 new row in `__EFMigrationsHistory`. The 7 attendance rows all have `Source = Punch` and no original punches. Unique index on `PendingKey` confirmed. |

The remote database wasn't touched. The backup is kept in the scratch folder (`p0rt/p2_backup/`).

## 5. Tests

| File | Tests |
|---|---|
| `HrmsPhase2CorrectionTests.cs` (step 1) | 17 |
| `HrmsPhase2CorrectionEndpointTests.cs` (new) | 4: endpoint roles, permissions and feature gate; evidence (sanitised name, wrong type, missing file, other user, limit, read by reviewers, cross-request access, after decision); old endpoint mapping incl. UTC conversion; old controller stores before notifying and returns the workflow's code on refusal |

**Full backend suite: 1173 / 1173 passed.** The frontend isn't changed in this step.

## 6. Live check (QA accounts only)

The backend was restarted with your approval; it started with no errors. The checks ran on Kini with qa.mentor (employee 19), the two QA HR accounts (17, 18) and qa.student, on 8–9 December 2026. No real staff member's data was read or changed.

**Permission data found:**
- **qa.hr (employee 17)** has a saved Attendance permission row with everything off, so it is correctly refused the queue and decisions.
- **qa.hrnoperm (employee 18)** has no Attendance row of its own and inherits the HR role default (view and edit on), so it acts as the reviewer.

This is existing permission data, not a code problem. I didn't change it. The first run assumed the opposite, failed those checks, was cleaned up and re-run.

| # | Check | Result |
|---|---|---|
| L1–L5 | Mentor submits a missed check-in; duplicate day `CORRECTION_PENDING`; status correction of an undecided day `DAY_NOT_PROCESSED`; future day `FUTURE_DATE`; own list | Pass |
| L6–L8 | PDF evidence uploaded; fake PDF refused `INVALID_FILE`; HR downloads the file | Pass |
| L9–L10 | Student can't read a request (403) or submit (403) | Pass |
| L11–L14 | Reviewer HR's queue shows the request with evidence count; HR with Attendance off gets 403 for queue and approve; mentor can't approve | Pass |
| L15–L18 | HR approves: an attendance row is created with 09:20–18:30, `Source = Correction`; the day is decided Present; one change-log row by the reviewer | Pass |
| L19–L20 | Second decision `ALREADY_DECIDED`; mentor reads own change history | Pass |
| L21–L24 | Wrong-punch-time request; reject without reason `REASON_REQUIRED`; rejected with reason and record unchanged; withdraw | Pass |
| L25–L28 | HR's own request goes to the institute admin; HR can't approve it (`OWN_REQUEST`); HR's queue excludes it; withdraw | Pass |
| L29 | No notifications sent by the new endpoints | Pass |

**Not checked live:**
- **Institute admin approval of an HR request:** there's no QA institute admin account for Kini, and I didn't use the real admin. Covered by automated tests.
- **Old form endpoint:** it would send its institute-wide notification to real Kini users. Covered by automated tests.
- **Locked month:** no month is locked. Covered by automated tests.

**Clean-up, verified:**
- Removed the QA requests, the evidence row and its file, the change log, the created attendance row and day status, and the QA login sessions (staff and student).
- All 149 tables equal the pre-check baseline: 3,600 rows. The new tables are empty again.

**Note:** an approved punch correction stores that day's status straight away, even though automatic daily processing is off (L17). This matches the admin's recompute; tell me if approvals should leave undecided days alone until processing starts.

## 7. Next

- **Step 3:** reviewer-only notifications, replacing the old institute-wide one; change log and required reason for HR's direct edit, mark and override (D5).
- **Open point:** should a month lock be refused while correction requests for that month are pending?
- **For step 5 QA:** decide whether qa.hr's saved Attendance-off row should stay as the "no permission" case.

## 8. Unchanged

- No employee, attendance or permission data changed. The only database change is the approved migration; all QA test data was removed.
- Daily processing and the three security switches are off.
- No month finalized or locked; no commit or deployment.
