# HRMS Phase 2, Step 4: Correction Screens and the Staff Notification Reader

**Date:** 13 December 2026
**Status:** Done and live. The backend was restarted with your approval on 14 December 2026, and the new endpoints were checked live with QA accounts (10 of 10 pass, §5).

No database change, no migration, no commit.

## 1. Screens

All screens reuse the existing attendance components (the `SetupUi` dialog, form fields, pills and table; the billing `Card` and its loading, error and empty panels), so they match the daily board and monthly statements.

| Screen | Who | Where |
|---|---|---|
| **Request correction** dialog | All staff | Employee and HR "My Attendance" (`/employee/attendance`): the header button now opens it. Mentor "My Attendance" (`/mentor/attendance`): from the new section |
| **Correction requests** section | All staff | Same pages, below the monthly statement |
| **Corrections** review tab | HR | HR Attendance (`/employee/hr-attendance?view=corrections`): a fourth tab next to Daily board and Monthly statements |
| **Corrections** review tab | Institute admin | Organization Attendance (`/organization/attendance?scope=corrections`) |
| **Change history** | HR and institute admin | Inside each review dialog: the person's recorded changes for the 3 days before the requested day, through that day |
| **Notifications** page | Staff (Employee and HR portals) | `/employee/notifications`: real data instead of the sample list. The header bell now shows the unread count for staff too |

### The Request correction dialog
- **Fields:** the day, what is wrong, the times or the status, a reason, and optional evidence.
- **"What is wrong" options:** Missed check-in, Missed check-out, Wrong punch time, or Day status.
- **Times and status:** only the relevant time fields are shown for the chosen type. A Day status request offers Present, Late, Half day or Absent.
- **Checks in the form, matching the server:**
  - the day must be within the last 30 days and not in the future;
  - the time each type requires must be filled in;
  - check-out must come after check-in;
  - the reason must be 3–500 characters;
  - files must be PDF, JPEG or PNG, up to 3 files of 5 MB each.
- **Errors:** the server's own refusals are shown as returned, for example a pending request for the same day, or a locked month.
- **Evidence:** files are uploaded after the request is saved. If a file fails, the request stays and the staff member is told.

### The Correction requests section
- Each request shows the day, the type, what was recorded and what was asked, the reason, the reviewer's note and the status.
- Pending requests have **Withdraw**, with a confirmation.

### The Corrections review tab
- Search by name and filter by type.
- Each row has **Review**, which opens a dialog showing:
  - the recorded values beside the requested ones;
  - the reason;
  - evidence download;
  - the change history;
  - a note box.
- **Approve:** the note is optional.
- **Reject:** a note is required, and the staff member sees it.
- **Replace the HR decision:** this checkbox appears only after the server reports the day was set by HR (`DAY_OVERRIDDEN`), so it can't be ticked by accident.
- **View-only:** without the Attendance edit permission, or when the request is HR's own (which the institute admin decides), the dialog says why and offers no decision buttons.

### The old correction form
The old form on the Employee page is removed. That form chose an attendance row and sent full date-times to the legacy endpoint; the page now uses the new workflow. The legacy endpoint itself stays, as D6 says, for any other caller.

The demo-mode "Correction Requests" table in `AttendanceManagement.jsx` shows only in demo mode (`isDemo`). Live HR sees the real tabs, so it was left as is.

## 2. Backend

**Staff notification reader** (`NotificationController`). The staff record always comes from the sign-in, never from the browser:

| Endpoint | What it does |
|---|---|
| `GET /api/v1/notifications/employee/me?pageNumber&pageSize&isRead` | The caller's own notifications, newest first. Page size 1–100 |
| `GET /api/v1/notifications/employee/me/unread-count` | The caller's unread count |
| `PUT /api/v1/notifications/employee/me/read-all` | Marks only the caller's own notifications read |

- A caller with no staff record in their institute gets 403. This includes the institute admin and a token for another institute.
- The existing mark-read and delete endpoints now also accept the owner of a staff-record notification. Anyone else still gets 403.

**Links on correction notifications:**
- The institute admin's request notification opens `/organization/attendance?scope=corrections`.
- HR's request notification opens `/employee/hr-attendance?view=corrections`.
- Decisions open the requester's own attendance page: `/mentor/attendance` for mentors, `/employee/attendance` for everyone else.

The frontend follows a link only when it belongs to the viewer's own portal, as before.

**Display names:**
- A request now carries `reviewedByName`, and a change carries `actorName`.
- Stored user keys like "User:38" show the person's name. The admin shows as "Institute admin", and daily processing as "Automatic processing".
- The stored keys are unchanged.
- Change times are now marked UTC.

**Categories:** the institute's notification list puts the new Approved and Rejected types under "Attendance", like the existing Requested type.

## 3. Files

**Backend:**
- `Controllers/NotificationController.cs`
- `Services/StaffAttendance/AttendanceCorrectionService.cs`
- `DTOs/StaffAttendance/AttendanceCorrectionDtos.cs`

**Frontend, new:**
- `src/shared/services/attendanceCorrectionsApi.js`
- `src/features/attendance-corrections/`: `correctionFormat.js`, `RequestCorrectionDialog.jsx`, `MyCorrections.jsx`, `CorrectionsQueue.jsx`, `ChangeHistory.jsx`

**Frontend, changed:**
- `features/employee/pages/EmployeeAttendance.jsx`
- `features/mentor/pages/MentorAttendance.jsx`
- `features/hr/components/HrAttendanceViews.jsx`
- `features/organization/pages/OrganizationAttendance.jsx`
- `features/employee/pages/EmployeeNotifications.jsx`
- `shared/layouts/DashboardLayout.jsx`
- `shared/utils/organizationNotifications.js`

**Tests:**
- `backend.Tests/HrmsPhase2Step4Tests.cs`
- `frontend/tests/component/AttendanceCorrections.test.jsx`
- `frontend/tests/component/EmployeeNotificationsLive.test.jsx`

**Screenshots:** `docs/screenshots/phase2-step4/`

## 4. Tests

**Backend:** 1,193 tests, all pass (1,187 before). The 6 new tests cover:
- staff see only their own notifications, newest first, with the unread filter and count;
- read-all touches only their own;
- 403 without a staff record in the token's institute;
- mark-read and delete are allowed only for the owner;
- the links on each notification kind;
- reviewer and actor names.

**Frontend:** the 2 new test files pass (15 tests). Lint is clean on every new file and on the shared files changed. The two attendance pages already had lint errors in code this step didn't touch.

The 15 tests cover:
- **Staff screen:**
  - the request list;
  - the form's checks and the exact request sent;
  - Day status requests;
  - the future-day refusal;
  - a server refusal kept on screen;
  - a refused file type;
  - withdraw.
- **Review tab:**
  - filters;
  - approve with a note;
  - reject needing a note;
  - the Replace option appearing only after `DAY_OVERRIDDEN`;
  - view-only without edit, with change history by name.
- **Notifications page:**
  - real data, not sample data;
  - open and mark read;
  - mark all read;
  - an empty page without a staff record, and retry after an error.

**Full frontend suite:** 1,581 passed and 71 failed. That run overlapped the browser checks, and 17 failures appeared that are not in the 55-failure baseline. Rerun alone:
- 5 of those were already failing before this step;
- 1 (HrBatchDetails) passed twice in a row on its own, so it is timing-sensitive;
- the other 11 passed.

None of those test files load anything this step changed.

## 5. Browser check (read-only, QA accounts)

**Before the restart.** The frontend dev server reloaded the new screens. Headless Edge was signed in as qa.hrnoperm and qa.mentor. Nothing was submitted.

| Check | Result |
|---|---|
| HR Attendance: Corrections tab selected, empty queue shows "Nothing to review" | Pass (`hr-corrections-tab.png`) |
| HR "My Attendance": Correction requests section present; header button opens the dialog | Pass (`request-dialog-desktop.png`) |
| Mentor "My Attendance": Correction requests section with "Request correction" | Pass (`mentor-correction-requests.png`) |
| Mobile (390 px): the dialog fits, Wrong punch time shows both time fields, no sideways scrolling | Pass (`request-dialog-mobile.png`) |
| No page errors | Pass |

The QA sign-in sessions were removed afterwards. The database is equal to the baseline (149 tables, 3,600 rows), and the temporary `db.cnf` was deleted.

**After the restart (14 Dec): live API check, QA accounts only** (scratch script `p4live.py`):
- The only staff-record notifications in the database are 2 unread for qa.mentor (employee 19) and 2 unread for the real mentor (employee 1).
- The check marked qa.mentor's two read, then put both back exactly as they were.

| # | Check | Result |
|---|---|---|
| L1 | qa.mentor lists only its own 2 notifications, newest first | Pass |
| L2 | qa.mentor unread count is 2 | Pass |
| L3 | the read filter returns none yet | Pass |
| L4 | qa.hr sees none of the mentor's or the real mentor's notifications | Pass |
| L7 | QA student gets 403 | Pass |
| L8 | qa.hr cannot mark qa.mentor's notification read (403, unchanged) | Pass |
| L9 | qa.mentor marks its own notification read | Pass |
| L10 | qa.mentor's read-all marks its own two read and **leaves the real mentor's two unread** | Pass |
| L11 | the unread count is then 0 | Pass |
| L12 | no notification sent | Pass |

Two cases weren't run live, and the automated tests cover both:
- **The institute admin getting 403:** the QA institute admin account's sign-in is refused.
- **The other-institute case:** the second QA institute's HR account's sign-in is refused too.

I didn't try to work around either sign-in.

**Staff Notifications page (qa.hrnoperm, desktop and 390 px):**
- The page and the header bell call the new endpoints (200).
- It shows the real, empty list ("0 unread · 0 total"), with no sample data, no page errors and no sideways scrolling.
- Screenshots: `staff-notifications-desktop.png`, `staff-notifications-mobile.png`.

**Cleanup:**
- qa.mentor's notifications were restored.
- The QA sign-in sessions were removed (staff, and the QA student's 2 session and login-event rows).
- The database is equal to the baseline (149 tables, 3,600 rows). The real mentor's notifications were never changed.

**Layout bug found (not from this step):** on phones, HR portal pages start 88 px from the left edge. The cause is an existing rule in `src/styles/dashboard-polish.css` (around line 5857, "Give the compact mentor rail enough room"). It sets `margin-left: 88px` on the content whenever the mentor-style sidebar is collapsed, with no screen-size limit. On a phone the sidebar is hidden, so the content is pushed right for nothing. The likely fix is to limit that rule to wide screens (`min-width: 1024px`), like the other sidebar rules. It's left unchanged here.

## 6. Open points for you

1. ~~Restart~~: done 14 Dec.
2. **The correction notifications still can't be checked live without reaching real people** (step 3 report, §6). Options:
   - turn off employee 5's Attendance edit for the test;
   - agree to one labelled QA notification to the admin and employee 5, deleted right after;
   - leave it to the automated tests.
3. **D9 (prompt the employee after a missed check-out at 6:15 PM)** is not built. Once live, it would send real notifications to real staff every evening, so it should wait until you decide when automatic processing starts for real employees.
4. Carried over:
   - Should a month lock be refused while that month still has pending corrections?
   - Should HR edits store the day's status while daily processing is off?
   - Does qa.hr's saved "Attendance off" row stay as the "no permission" case?

## 7. Next

Step 5: a live end-to-end check and the Phase 2 report. This depends on your answer to §6.2.

## 8. Unchanged

- All three security switches are off.
- Automatic daily processing is off for real employees.
- No joining dates, policies, permissions or real employee or student records changed.
- No month locked or finalized.
- No database change or migration.
- The remote TalentSphereDB was not touched.
- No real emails, SMS, OTPs or notifications sent.
- No payroll work, no commit, no deployment.
- Existing uncommitted changes are preserved.
