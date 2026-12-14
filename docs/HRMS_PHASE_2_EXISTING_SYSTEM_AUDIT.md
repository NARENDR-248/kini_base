# HRMS Phase 2: Existing System Audit (Attendance Corrections and Audit)

**Date:** 13 December 2026
**Type:** Read-only audit. No code, database, employee, permission or setting was changed.
**Scope:** backend (`backend/`), frontend (`frontend/src/`), local database `talentspheredb9` (counts only), automated tests.

## Summary

- **Office attendance corrections barely exist.** There's one "request correction" endpoint, and it only sends a notification. It saves no request, can't be approved or rejected, and isn't checked against the month lock.
- **HR can already change attendance directly**, in two ways:
  - **Raw punch edit.** It overwrites the original check-in and check-out in place, with no reason, no record of the old values and no audit entry. It also doesn't refresh the daily status already saved for that day.
  - **Daily status override.** It requires a reason and records who and when, but keeps only the latest override, not a history.
  - Both refuse an HR user's own record and both respect month locks.
- **Mentor teaching corrections are fully built**, with requests, review, a one-pending-request rule, safe concurrent decisions and an audit log. They are the model to copy for Phase 2.
- **Supporting evidence** exists only for leave requests. The same private file storage can be reused.
- **The HR "Correction Requests" table is demo data.** It shows a hard-coded list and isn't connected to any API.

## 1. Feature classification

Status key: **Full** = fully implemented; **Partial** = partly implemented; **UI only**; **Backend only**; **Missing**; **Not verified** = implemented but not verified live.

| # | Feature | Status | Evidence |
|---|---|---|---|
| 1 | HR attendance correction requests (HR asks for their own record) | **Missing** | `EmployeeAttendanceController` allows HR to call `correction-request`, but HR's "My attendance" view (`features/hr/components/HrLiveBoundary.jsx`) shows the legacy page, which has no working form. |
| 2 | Mentor attendance correction requests | **Missing** for office attendance | `features/mentor/pages/MentorAttendance.jsx` has no correction form. Mentors can only correct *teaching* times (row 11). |
| 3 | Employee correction request (missed check-in / check-out) | **Partial** | `POST /api/EmployeeAttendance/correction-request` (`Controllers/EmployeeAttendanceController.cs:396`, `Services/EmployeeAttendanceService.cs:312`). It needs an existing attendance row, so a day with **no punch at all can't be requested**. It checks the reason, checks out-after-in and checks that the row is the caller's own. It **stores nothing**: it only creates an institute notification. Form: `features/employee/pages/EmployeeAttendance.jsx:174`. |
| 4 | Incorrect punch-time correction | **Partial** | Same endpoint as row 3 (requested check-in/out). No approval path; HR must re-enter the times by hand with the raw edit (row 5). |
| 5 | Manual attendance marking and editing (HR) | **Full, but unsafe for audit** | `POST /api/hr/attendance/mark` and `PUT /api/hr/attendance/{id}` (`Controllers/HrAttendanceController.cs:138,205`; `Services/HrAttendanceService.cs:452,580`). Permission `Attendance` edit; refuses the HR user's own record; month gate + lock check. **The edit overwrites `CheckIn`, `CheckOut` and `Status` in place: no reason, no old values, no audit row, and the saved daily summary isn't refreshed.** |
| 6 | Daily status override | **Full** | `POST /api/hr/attendance/days/{id}/override` (`Controllers/DailyAttendanceController.cs:56`; `AttendanceSummaryService.OverrideAsync`). Statuses Present/Late/HalfDay/Absent/Leave; reason 3–500 characters; refuses own record, non-working days and locked months; stores `OverrideBy`, `OverrideReason`, `OverrideAtUtc` on the row. **Only the latest override is kept; earlier values are lost.** UI: `features/attendance-daily/DailyAttendanceBoard.jsx`. |
| 7 | Correction approval and rejection (office attendance) | **Missing** | No table, service or endpoint. |
| 8 | Notifications | **Partial** | `NotificationType.AttendanceCorrectionRequested = 22` is sent to the whole institute (`NotificationService.CreateOrganizationNotificationAsync`, saved + SignalR). There are **no approved/rejected types for attendance**. Leave has `LeaveApproved`/`LeaveRejected` (20, 21) to copy. Live DB: 1 notification of type 22. |
| 9 | Supporting evidence / attachments | **Missing** for attendance; **Full** for leave | `Models/LeaveRequestAttachment.cs`, `Services/LeaveAttachmentService.cs` (5 MB, PDF/images, SHA-256, private storage via `PrivateFileStorage`, no orphan files). Live DB: 1 leave attachment. Reusable. |
| 10 | Attendance audit history | **Partial** | Step 6 month events (finalize/lock/unlock/export) are audited. Daily overrides keep only the last value. Raw punch edits and HR marks have **no audit**. |
| 11 | Mentor teaching-session corrections | **Full** | `ClassSessionCorrection` (`Models/CoursePlanning/TeachingReviewModels.cs:18`), `TeachingReviewService` (request, withdraw, review), `Controllers/TeachingReviewController.cs` (`my/classes/{id}/corrections`, `corrections/{id}/review`). Reason required; one pending request per class (`CORRECTION_PENDING`); keeps original and requested times; `[ConcurrencyCheck]` on `Status` gives `ALREADY_DECIDED`; every decision is written to `ModuleProgressAuditLogs`. UI: `TeachingHoursPanel.jsx`, `InstituteReview.jsx`. Tests: `backend.Tests/TeachingReviewTests.cs`. Live DB: 0 corrections. |
| 12 | Month-lock restrictions | **Full** for HR edits; **Missing** for the request endpoint | HR mark/edit, override, recompute and teaching reviews go through `AttendanceMonthGate` (`GET_LOCK` per institute and month on MySQL). The employee correction request doesn't check the lock (it changes nothing today). |
| 13 | Monthly statement recalculation | **Partial** | HR "Recompute" on the month page re-saves rule-made days (`AttendanceSummaryService.Month.cs:705`, admin only). Nothing recalculates automatically after an HR punch edit or a correction. Overrides are never changed by a recompute. |
| 14 | Missed-checkout detection | **Backend only** | `EmployeeAttendanceBackgroundService` flags `IsLateCheckout` and adds a remark after 6:15 PM. It doesn't create a correction task or notify anyone. |
| 15 | HR "Correction Requests" table | **UI only (demo data)** | `features/hr/pages/AttendanceManagement.jsx:90,331` reads `HR_ATTENDANCE_CORRECTIONS` from `features/hr/data/hrTime.js:57`. Shown only on the legacy/demo path. |
| 16 | Self-approval protection | **Full** for HR edits and overrides | `HrAttendanceController.IsOwnEmployee` → `OwnRecordRefused`; `OverrideAsync` checks `UserId`. |
| 17 | Institute isolation | **Full** for existing endpoints | Every query filters on the caller's `OrganizationId`. |

## 2. Automated tests

| Area | Tests | Gap |
|---|---|---|
| Correction request endpoint | `HrmsPhase0Tests.SelfServiceAttendance_AllowsHrAndMentor_NotStudents` (role attribute only) | No behaviour test; no frontend test |
| HR mark/edit, own record, month lock | Step 4–6 tests (own-record refusal, `MONTH_LOCKED`) | No test that old values are kept (they aren't) |
| Daily override | Step 5 tests | No history test |
| Teaching corrections | `TeachingReviewTests` (request, duplicate, other mentor, not held, cancelled, review, withdraw) | None significant |
| HR corrections table | None | Demo only |

## 3. Data on the local database (counts only)

| Table / item | Rows |
|---|---|
| Notifications of type 22 (correction requested) | 1 |
| `ClassSessionCorrections` | 0 |
| `MentorWorkLogs` | 0 |
| `ModuleProgressAuditLogs` | 7 |
| `LeaveRequestAttachments` | 1 |

No table holds office attendance correction requests.

## 4. Risks found during the audit

| Risk | Impact |
|---|---|
| HR raw edit overwrites punches with no history | Original punches are lost; nobody can see what changed or why. Conflicts with Phase 2's "preserve original punches" rule. |
| HR raw edit doesn't refresh the saved daily status | After a raw edit the daily board and monthly statement can show the old status until someone recomputes. |
| Correction request stores nothing | Requests exist only as a notification text; they can't be tracked, approved or counted. |
| Notification goes to everyone in the institute group | Request details (name, times, reason) are visible to any institute user who receives organization notifications. |
| No request for a day with no punch | The commonest case ("forgot to check in") can't be requested. |
| Overrides keep only the latest value | Repeated overrides lose earlier decisions. |

## 5. Phase 1 prerequisites (from Step 6 report §16)

The resolution plan for each prerequisite is in `docs/HRMS_PHASE_2_IMPLEMENTATION_PROPOSAL.md` §2. Nothing was changed by this audit.
