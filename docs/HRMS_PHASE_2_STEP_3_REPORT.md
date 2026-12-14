# HRMS Phase 2, Step 3: Reviewer Notifications and the Change Log of HR's Direct Changes

**Date:** 13 December 2026
**Status:** Code and automated tests done. **Backend restarted (approved); HR's reason and change log verified live with QA accounts (9/9); QA data removed.** The correction notifications were not exercised live (see §6). No database schema change, no migration, no commit.

## 1. Correction notifications

The old endpoint `POST /api/EmployeeAttendance/correction-request` no longer sends its own notification. All correction notifications now come from the workflow in `AttendanceCorrectionService`. They go only to the people who need to act or who asked.

| Event | Who is notified | Where it lands |
|---|---|---|
| Request submitted by an Employee or Mentor | The institute admin, plus every active HR user of the same institute whose **effective** Attendance permission has Access and Edit (an employee permission row wins over the role default) | Admin: the institute list (`OrganizationId`). HR: their staff record (`EmployeeId`) |
| Request submitted by HR | The institute admin only (HR requests are decided by the admin) | The institute list |
| Approved | The requester only | Mentors: their mentor list (`MentorId`). Others: their staff record (`EmployeeId`) |
| Rejected | The requester only | Same as approved |
| Withdrawn | Nobody. The request drops out of the review queue, so a message would only add noise | — |

**Rules for every notification:**
- The requester is never notified about their own request. Other institutes are never notified.
- The text gives only the person's name and the date, for example "Asha T asked for an attendance correction for 08 Jun 2027". Times, reasons and reviewer notes are shown only inside the request, to the people allowed to open it.
- Notifications are best effort. A failure, including the live push being down, never undoes the request or the decision. The saved notification stays even when the push fails.

**New enum values (stored as numbers, so no migration is needed):**
- `NotificationType.AttendanceCorrectionApproved = 77`
- `NotificationType.AttendanceCorrectionRejected = 78`
- `ReferenceType.AttendanceCorrection = 35`

Requests keep using the existing `AttendanceCorrectionRequested = 22`.

**Gap for step 4:** the backend has no endpoint for reading notifications addressed to a staff record. There are endpoints only for students, mentors and the institute. So the notifications sent to HR, and the decisions sent to Employee-role staff, are saved and pushed live to the `Employee_{id}` group, but no screen can list them yet. Step 4 needs:
- a "my notifications" endpoint for staff records, with ownership checked from the signed-in user;
- frontend routing for the three new types to the corrections screens.

## 2. HR's direct changes now need a reason and are logged (D5)

`AttendanceChangeRecorder` (new, `Services/StaffAttendance`) is used by HR's raw edit and mark. Inside the month gate and after the lock check, it does the following in one transaction:
1. takes a "before" snapshot of the day;
2. applies the change;
3. decides the day again from the new punches (HR overrides are kept, as in every recompute);
4. takes an "after" snapshot;
5. writes an `AttendanceChangeLogs` row, but only if something actually changed.

| Path | Reason | Change-log source | Day decided again |
|---|---|---|---|
| `PUT /api/hr/attendance/{id}` (raw edit) | **Required**, 3–500 characters (`reason`) | `HrEdit` | Yes (new) |
| `POST /api/hr/attendance/mark` | **Required**, 3–500 characters (`reason`) | `HrMark` | Yes (new) |
| `POST /api/hr/attendance/days/{id}/override` | Already required | `DayOverride` (new); every override is kept, not only the latest | Not applicable |
| Admin recompute, month finalize, daily processing | Not applicable | `Recompute`: only a **decided** day whose status or payable fraction changes. First decisions and provisional days are not logged | Not applicable |
| Approved correction | The request's reason plus the reviewer's note | `Correction` (step 1) | Yes (step 1) |

**Details:**
- A missing or too-short reason returns 400 `REASON_REQUIRED`, with `details.reason`. It is checked before anything is read for writing, so nothing changes.
- The existing checks are unchanged: own record, month lock, resigned staff, duplicates, and 404 for other institutes.
- A day is decided again only for tracked staff, and the rule from Phase 1 still holds: a staff member without a joining date is never given an absence before processing started.
- Daily processing for the institute stays off. Like an approved correction, an HR edit or mark now stores that one day's decided status. This is the same open point raised in step 2 (see §5).

**Frontend:** the HR "Edit Attendance" and "Add Attendance" forms are generated from `hrApiContract.js`. Both schemas now have a required `reason` field, shown as a text area. `HrApiForm` now checks a schema's `minLength` and `maxLength` before sending, so the 3–500 rule is enforced in the form too.

## 3. Files

**Backend:**
- New: `Services/StaffAttendance/AttendanceChangeRecorder.cs`.
- Changed:
  - `Services/StaffAttendance/AttendanceCorrectionService.cs`: notifications, plus the shared snapshot and log entry;
  - `Services/StaffAttendance/AttendanceSummaryService.cs`: override and recompute logging;
  - `Services/StaffAttendance/AttendanceSummaryService.Month.cs`: finalize logs as the admin;
  - `Controllers/HrAttendanceController.cs`;
  - `Controllers/EmployeeAttendanceController.cs`: the old notification is removed;
  - `DTOs/HR/HrAttendanceDtos.cs`: `Reason`;
  - `EnumsFolder/NotificationType.cs` and `EnumsFolder/ReferenceType.cs`;
  - `Program.cs`: recorder registration.

**Tests:**
- New: `backend.Tests/HrmsPhase2Step3Tests.cs`.
- Changed: `HrmsPhase1MonthStatementTests.cs` (adds a new controller test), `HrmsPhase1StaffAttendanceAccessTests.cs` (reason added), and `HrmsPhase2CorrectionTests.cs` and `HrmsPhase2CorrectionEndpointTests.cs` (expectations updated for step 3).

**Frontend:**
- `src/features/hr/services/hrApiContract.js`
- `src/features/hr/components/HrApiForm.jsx`
- Three HR attendance component tests.

`EmployeeAttendanceService.RequestCorrectionAsync` is still in the code, but nothing calls it now. Removing it can wait for clean-up.

## 4. Tests

**Backend:** 1,187 tests, all pass (1,173 before this step). That is 14 new tests: 13 in `HrmsPhase2Step3Tests.cs` and 1 controller test. The existing tests were updated to send a reason.

The new tests cover:
- reviewer targeting: the admin, plus HR with Edit only; HR with Edit off is skipped; the requester is skipped;
- HR requests notifying the admin only;
- no notifications to other institutes;
- decisions going to the requester (the mentor list for mentors);
- withdrawal sending nothing;
- message text not leaking the reason or times;
- a failed push keeping the request and the saved rows;
- override logging, two overrides giving two entries;
- recompute logging only real changes to decided days;
- the recorder: re-deciding the day, keeping an override, skipping a log when nothing changed, and the reason rules;
- the controller: mark and edit without a reason change nothing, and with a reason they write `HrMark` and `HrEdit` entries.

**Frontend:** the HR attendance component tests pass, 19 of 19, including a new test for the required reason. Lint is clean on the changed files.

The full frontend suite has 55 failures that come from before this step. I confirmed this by running the suite with this step's two frontend edits removed: the same 55 tests fail, for example the guest UPI checkout mocks. This step adds no new failures.

## 5. Open points for you

1. **Day status written while daily processing is off.** An HR edit or mark, like an approved punch correction, now stores the decided status of that one day. Keep this, or store only the raw change until processing is switched on?
2. **Staff notification reader:** add it in step 4 (recommended), or keep HR notifications in the institute list for now?
3. **Withdrawn requests send nothing** (the plan listed a "withdrawn" notification type). Say if you want reviewers told.
4. Carried over from step 2: should a month lock be refused while that month still has pending corrections? And does qa.hr's saved "Attendance off" row stay as the "no permission" case?

## 6. Live check

The backend restarted with no errors. The script is `p3live.py` in the scratch `p0rt` folder. It used qa.hrnoperm (employee 18, which has Attendance edit through the HR role default) and qa.hr (employee 17, which has Attendance saved off), working on the QA mentor's record (employee 19) on 8 December.

| # | Check | Result |
|---|---|---|
| M1 | Mark without a reason: 400 `REASON_REQUIRED`, nothing saved | Pass |
| M2 | Mark with a reason: 201, one `HrMark` entry with the reason and the actor (user 38) | Pass |
| M3 | Edit without a reason: 400, record unchanged | Pass |
| M4 | Edit with a reason: 200, an `HrEdit` entry (before 09:30, after 10:15) | Pass |
| M5 | Day decided again after the edit: Late, Rule, final (informational) | Pass |
| M6 | HR with Attendance saved off cannot edit: 403 | Pass |
| M7 | HR cannot mark their own attendance: 403 `OWN_RECORD` | Pass |
| M8 | Change history returns both entries | Pass |
| M9 | No notifications created | Pass |

**Clean-up:**
- QA change-log rows, the marked record, the day status and the QA sessions were removed.
- The database is equal to the baseline (149 tables, 3,600 rows).
- The temporary `db.cnf` file was deleted.

**Not run live: the correction notifications.** On the live institute, any QA correction request would notify the real Kini institute admin. A QA mentor's request would also notify the real HR user employee 5, who has Attendance edit on a saved row. This would happen through a saved notification and a live push, which would break the rule that QA tests don't reach real users. These paths are covered only by the automated tests (§4). To check them live, one of these is needed:
- a QA-only institute (not allowed under the current rules);
- turning off employee 5's Attendance edit for the duration (a permission change, which needs your approval);
- your agreement that the admin and employee 5 receive a clearly labelled QA notification, which is deleted right after.

## 7. Next

Step 4: the frontend screens, plus the staff notification reader (§1).

## 8. Unchanged

- All three security switches are off.
- Automatic daily processing is off for real employees.
- No joining dates changed; no policies enabled.
- No real employee, student or permission records changed.
- No month locked or finalized.
- No database change and no migration in this step.
- The remote TalentSphereDB was not touched.
- No real emails, SMS or OTPs sent.
- No payroll work, no commit, no deployment.
- Existing uncommitted changes are preserved.
