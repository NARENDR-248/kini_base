# Pirnav: HR and Mentor Management Audit (pre-payroll)

**Type:** Read-only source investigation. No code, data, migrations, packages or servers were changed. This file is the only change.
**Scope:** The two employee roles, HR and Mentor, and how the organization admin manages and approves them. No other employee roles are assumed or proposed.
**Date:** 13 December 2026
**Method:** Static reading of the backend (`backend/`), frontend (`frontend/src/`), EF Core model configuration and the test project (`backend.Tests/`). Nothing was executed against the database; see section 16 for limits.

---

## 1. Executive summary

Pirnav already has two well-built halves that do not yet meet:

1. **Office attendance and leave (shared by HR and Mentor):**
   - Backed by `EmployeeAttendance` and `LeaveRequest`.
   - Basic check-in and check-out, HR marking and correction, and leave apply/approve/reject all work.
   - Missing for payroll: shifts, breaks, half-days, holidays and weekly offs in attendance, an approval workflow for corrections, an audit trail, and any link between approved leave and attendance.
2. **Mentor teaching workload:**
   - Backed by `LiveClass`, `ClassSession`, `ClassSessionCorrection`, `MentorWorkLog`, `MentorAvailabilitySlot/Exception` and `TeachingPolicy`.
   - This is the most mature part of the system. It already separates scheduled, actual, credited and verified minutes, prevents overlaps, records device and IP on class start, flags suspicious sessions, has an institute review queue with audit, and has solid tests.
   - A scheduled class is not counted as taught or payable: only a `ClassSession` with `Verification = Verified` contributes `CreditedMinutes`.

**Shared architecture:**
- HR and Mentor are both rows in `Employees`, linked to a login `Users` row.
- A mentor additionally has a `Mentors` row pointing back through `Mentor.EmployeeId`.
- Attendance, leave and profile (including salary structure fields) are therefore already common to both roles. Teaching workload hangs off `MentorId` only.
- This matches the proposed "common employee engine + mentor-only teaching workload" structure. No re-architecture is needed; the work is completing the common engine.

**Blocking issues found (must fix before payroll):**

| # | Issue | Severity |
|---|-------|----------|
| B1 | HR users cannot use self check-in/out: `EmployeeAttendanceController` allows only roles `Employee,Mentor`, but HR logins carry role `HR`. | High (functional) |
| B2 | `MentorController` (`/api/v1/organization/mentors`) has no role or permission check. Any authenticated user of the organization, including a student, can call create, update and delete. | High (security) |
| B3 | The legacy mentor-create path (`MentorRepository.CreateAsync`) inserts a `Mentors` row with `EmployeeId = 0` and no `Employees` row. The database has a non-null foreign key to `Employees`, so this insert should fail. Even if it succeeded, the mentor could not check in, apply for leave or use teaching features. | High |
| B4 | Employee status (`RESIGNED`, `ON_LEAVE`) does not block login or self check-in. Status casing is inconsistent (`Active` vs `ACTIVE`), and `Mentor.Status` is not kept in sync. | High for payroll |
| B5 | Approving leave never touches attendance. `EmployeeAttendanceStatus.OnLeave`, `Holiday` and `WeekOff` exist but are never written. | High for payroll |
| B6 | Leave balances are hard-coded (Sick 12, Casual 10, all others 0) and count calendar days. They are never enforced, and the self-service path accepts any leave-type string, with no overlap check. | High for payroll |
| B7 | Office attendance corrections are only a notification. There is no stored request, no approval, and no record of the old and new values when HR edits attendance. | High for payroll (auditability) |
| B8 | Aadhaar, PAN, bank account and PF numbers are stored and returned in plain text to anyone with `EmployeeProfile:View`. | Medium–High (security / privacy) |
| B9 | Several HR portal pages display mock data, not live data: Payroll, Payslips, Shifts, Holidays, Documents, the HR Mentor Management page, and the leave-balance card on Leave Management. | Medium (misleading UI) |

**Completion summary** (method in section 13):

| Module | Implemented | Pending | Completion |
|---|---|---|---|
| HR management (common employee) | Creation, org mapping, profile, joining date, documents, salary-structure fields, permissions | Status enforcement, unique employee code, employment-type validation, salary history, secure PII | **66%** |
| Mentor management | Same as above, plus automatic `Mentors` row on employee create | Broken legacy mentor endpoint, unsecured controller, status sync | **61%** |
| HR attendance | Check-in/out (blocked for HR role), HR mark/edit, duplicate prevention, report, CSV export | Shifts, breaks, late/early rules, half-day, holidays/week-offs, correction workflow, audit, devices | **30%** |
| Mentor attendance | Office attendance (shared) + teaching sessions with device/IP, corrections and approvals | Same office gaps as HR | **72%** |
| Mentor workload | Scheduling, overlap prevention, actual vs credited minutes, verification, work logs, module progress | Rate-ready period reports, mock-interview/assessment time capture | **87%** |
| Leave management | Apply, approve, reject, history, attachments, overlap check (HR path) | Policy-driven balances, enforcement, half-day, cancellation, attendance link, mentor class impact | **40%** |
| Payroll readiness | Salary-structure fields, verified teaching minutes, approved work logs | Payable days, LOP, rates, period close, incentives, payslips | **35%** |

---

## 2. Existing HR management functionality

**Common model.** `backend/Models/Employee.cs` holds:
- `OrganizationId`, `UserId` (login link)
- `FirstName`, `LastName`, `Email`, `Phone`
- `Role` (string), `Status` (string), `EmployeeType` (string)
- `ProfilePhotoUrl`, `EmployeePermissions`

**Two management APIs over the same entity:**
- `api/v1/organization/employees`: `Controllers/EmployeeController.cs` → `Services/EmployeeService.cs` → `Repositories/EmployeeRepository.cs`. Guarded by `[HasPermission("Employees", …)]`.
- `api/hr/employees`: `Controllers/HrEmployeesController.cs` → `Services/HrEmployeeService.cs`. This is the HR portal façade. Create delegates to `EmployeeService.CreateAsync` (`HrEmployeeService.cs:680-720`), so the two APIs share one creation path.

**Creation** (`EmployeeService.cs` ~280-460, `EmployeeRepository.cs:270-345`):
- Creates the `Employees` row in a transaction.
- For role `Mentor`, also creates the linked `Mentors` row in the same transaction (`EmployeeRepository.cs:303-339`).
- Then creates the `Users` login row with a temporary password, links `Employee.UserId`, emails credentials, saves the joining date and designation on `EmployeeProfiles`, and notifies the organization.
- The `Users` row is created after the repository transaction commits, so a failure there leaves an `Employee` with no login. It is not atomic end to end.

**Role mapping:** `EmployeeService.IsEmployeeRole` (`:762-771`) and `HrAttendanceService.NormalizeRoleForStorage` (`:1300+`).
- The `UserRole` enum (`Models/UserRole.cs`) also contains `Employee`, `HRRecruiter`, `HRExecutive` and `OperationAssociate`.
- Those enum values exist in code. Per the current business rule, only HR and Mentor are in use, and this audit does not recommend adding or using the others.

**Profile** (`Models/EmployeeProfile/EmployeeProfile.cs`, `Services/EmployeeProfileService.cs`, `Controllers/EmployeeProfileController.cs`, permission `EmployeeProfile`):
- Personal details, address, department, designation, `JoiningDate`.
- Bank details and UAN/PF numbers.
- Education, experience and documents (`EmployeeDocument`, file upload with category and type).
- PDF export.
- **Salary structure fields:** `AnnualCtc`, `BasicSalaryMonthly`, `HraMonthly`, `ConveyanceAllowanceMonthly`, `MedicalAllowanceMonthly`, `SpecialAllowanceMonthly`, `EmployeePfMonthly`, `EmployerPfMonthly`, `ProfessionalTaxMonthly`, `TdsMonthly`, `OtherDeductionMonthly`.

**Employee ID:**
- `EmployeeProfile.EmployeeCode` defaults to `P{EmployeeId}` (`EmployeeProfileService.cs:182-183, 679`). There is no unique index on it.
- The HR API presents and parses `EMP-001`-style IDs derived from the numeric key (`HrAttendanceService.ParseEmployeeId`, `:1112`).
- So "unique employee ID" is effectively the database primary key. There is no organization-scoped, human-readable, guaranteed-unique code.

**Status** (`HrEmployeeService.ChangeStatusAsync`, `:963-1010`):
- Accepts `ACTIVE`, `ON_LEAVE` and `RESIGNED`. Creation writes `Active`.
- A status change only updates the column and notifies. It does not:
  - disable the `Users` login (`AuthService.cs:229` checks only `IsDeleted`);
  - update `Mentor.Status`;
  - record an exit date.

**Data isolation:**
- Every query reviewed filters by `OrganizationId` taken from the token (`Services/Tenancy/TenantContext.cs`, `EmployeeIdentityService.cs`, repository `OrganizationId` properties).
- `TenantRouteFilter` is global (`Program.cs:36`), and `backend.Tests/TenantIsolationTests.cs` has 11 tests.

**Permissions:**
- `HasPermission(module, action)` is evaluated by `Authorization/PermissionAuthorizationHandler.cs`.
- `OrganizationAdmin` bypasses all permission checks; employees get explicit per-module permissions.
- The global fallback policy only requires an authenticated user (`Program.cs:627-628`).

## 3. Existing Mentor management functionality

**Identity chain.** `Users.UserId` → `Employees.UserId` → `Mentors.EmployeeId` → `MentorId`.
- Mentor-only features resolve the current mentor through this join (`Services/Interview/InterviewAccessGuard.cs:64-77`, used by `ProgressActorResolver` in `Services/ModuleProgress/ModuleProgressAccess.cs:60+`).
- A mentor without a correctly linked `Employees` row cannot use the mentor portal's teaching features.

**Two creation paths:**
1. **Common path (correct).** HR/org creates an employee with role `Mentor` through `api/v1/organization/employees` or `api/hr/employees`. This creates linked `Employees`, `Mentors` and `Users` rows.
2. **Legacy path (broken).** `POST api/v1/organization/mentors` → `MentorService.CreateAsync` → `MentorRepository.CreateAsync:183-234`.
   - It creates a `Mentors` row without `EmployeeId` (it stays `0`) plus a `Users` row with role `Mentor`.
   - The schema has `Mentors.EmployeeId NOT NULL` with an FK to `Employees` (`database/backups/talentspheredb9_full_before_certsignatory_20261205.sql:1810-1812`), so the insert should fail with an FK violation.
   - Separately, `MentorService.UpdateAsync` looks up the login user by the *new* email, so an email change never reaches the `Users` row.

**Mentor controller security:**
- `Controllers/MentorController.cs` has no `[Authorize]`, no role and no `HasPermission` attribute.
- It is protected only by the global "authenticated user" fallback, and `TenantContext` scopes it to the caller's organization.
- So any logged-in member of the organization can list, create, update and delete mentors, including students and mentors themselves. The other employee APIs use `HasPermission("Employees", …)`.

**Frontend:**
- Organization admin mentor screens are routed to `@/pages/trainers/TrainersPage` (`AppRoutes.jsx:350, 1444-1452`).
- `shared/services/tutorService.js` calls `/api/v1/organization/tutors…`, including `/credentials` and `/send-credentials`. I found no matching backend route in the controllers I searched; marked NOT VERIFIED.
- The HR portal's `features/hr/pages/MentorManagement.jsx` renders mock data from `features/hr/data/hrEmployees.js` (`HR_MENTOR_STATS`, `HR_MENTOR_EMPLOYEES`, line 20).

## 4. Attendance management findings

### 4.1 Architecture: one engine for HR and Mentor office attendance

| Layer | Item |
|---|---|
| Entity | `Models/EmployeeAttendance.cs`: `OrganizationId`, `EmployeeId`, `AttendanceDate` (DateOnly), `CheckIn`, `CheckOut`, `WorkingHours` (decimal 5,2), `Status` (string, default `Pending`), `IsLateCheckout`, `Remarks` |
| DB | Unique index `(OrganizationId, EmployeeId, AttendanceDate)` (`ApplicationDbContext.cs:491-497`) |
| Self-service API | `api/EmployeeAttendance`: `check-in`, `check-out`, `my`, `my/report`, `correction-request` (roles `Employee,Mentor`); `GET /` and `report` (role `OrganizationAdmin`). File: `Controllers/EmployeeAttendanceController.cs` |
| Self-service logic | `Services/EmployeeAttendanceService.cs`, `Repositories/EmployeeAttendanceRepository.cs` |
| HR API | `api/hr/attendance`: summary, overview, distribution, list, get, `mark`, `PUT {id}`, employee history, `export`, filters. Permission `Attendance:view/edit`. Files: `Controllers/HrAttendanceController.cs`, `Services/HrAttendanceService.cs` |
| Background job | `Services/EmployeeAttendanceBackgroundService.cs` runs every minute and flags open check-ins after 18:15 IST as `LateCheckout` |
| Time zone | `Services/DateTimeService.cs`: India Standard Time |
| Frontend (self) | `features/employee/pages/EmployeeAttendance.jsx`; mentors via `features/mentor/pages/MentorAttendance.jsx` + `features/mentor/services/mentorWorkAttendance.js` (same `/api/EmployeeAttendance` endpoints) |
| Frontend (HR) | `features/hr/pages/AttendanceManagement.jsx` wrapped in `HrLiveBoundary`; live module `features/hr/components/HrApiModule.jsx` ("Team attendance" / "My attendance") |

**Conclusion:**
- HR and Mentor office attendance use the same entity, services and endpoints, so this should be kept and extended rather than duplicated.
- Mentor *teaching* time is a separate, mentor-only engine (`ClassSession`). It correctly does not reuse office attendance.

### 4.2 Feature verification (office attendance, both roles)

| Feature | Finding | Evidence |
|---|---|---|
| Check-in / check-out | Works for role `Employee` and `Mentor`. **HR role is rejected (403)** because the attribute omits `HR`, even though leave endpoints include it. The frontend already shows a "not authorized … enable EmployeeAttendance access" message for this case. | `EmployeeAttendanceController.cs:26-27, 56-57`; `LeaveRequestController.cs:28-29`; `EmployeeAttendance.jsx:109,159` |
| Daily working hours | `CheckOut - CheckIn` in hours, gross. No breaks, no shift, no rounding policy. | `EmployeeAttendanceService.cs:126-140` |
| Break time | Not implemented. No break entity or fields. | — |
| Shift timings | Not implemented in the backend. `ShiftManagement.jsx` is mock data (`HR_SHIFTS…` from `features/hr/data/hrTime.js`). | `ShiftManagement.jsx:17` |
| Late arrival / early departure | No automatic detection. Self check-in never sets `Status` (stays `Pending`). HR can manually mark `LATE`. Early departure is not modelled. | `EmployeeAttendanceService.cs:58-75`; `HrAttendanceService.cs:1261-1272` |
| Half-day / absent | `ABSENT` only by HR manual mark. No half-day status. Days with no record are not materialised as absent. | `HrAttendanceService.ValidateStatus` |
| Weekly offs / holidays | Enum values `Holiday` and `WeekOff` exist but are never written. Holidays exist as `HrCalendarEvent` (`EventType`) but attendance never reads them. `HolidayManagement.jsx` is mock. | `EmployeeAttendanceStatus.cs`; `Models/HrCalendarEvent.cs`; `HolidayManagement.jsx:17` |
| Single-device login | Implemented for students only (`StudentSession`, device hash). Not applied to HR or Mentor logins. | `AuthService.cs:258, 342` |
| Multiple-device attendance prevention | Not implemented for office attendance (no IP or device captured). Teaching sessions do capture `StartIp/StartDevice` and flag `DEVICE_CHANGED`. | `MentorAvailabilityModels.cs:194-200, 141` |
| Duplicate check-in prevention | Implemented: service check plus DB unique index. Concurrent requests fall back to the unique index (the exception would surface as a 500, not a friendly 400). | `EmployeeAttendanceService.cs:46-55`; `ApplicationDbContext.cs:491-497` |
| Missed check-out | Partial. After 18:15 the same day, the record is flagged `IsLateCheckout`/`LateCheckout` with a remark. The 18:15 time is hard-coded. Previous days are never closed, and `WorkingHours` stays 0. The next day's check-in is unaffected. | `EmployeeAttendanceBackgroundService.cs:14-15, 70-95` |
| Attendance correction requests | Partial. Validates and checks ownership, then only sends a notification text. Nothing is stored and there is no approve/reject. | `EmployeeAttendanceService.cs:250-325` |
| Organization approval workflow | Not implemented for office attendance. HR edits records directly (`PUT api/hr/attendance/{id}`). | `HrAttendanceService.cs:574-640` |
| Monthly reports | Partial. `report` / `my/report` give days, total and average hours. `TotalWorkingDays = group.Count()` counts every row, including absent / on-leave rows. HR CSV export exists. | `EmployeeAttendanceService.cs:212-245`; `HrAttendanceController.cs:300` |
| Attendance audit logs | Not implemented. HR mark/update overwrites values with no before/after record or editor identity. | `HrAttendanceService.cs:574-640` |

### 4.3 Bugs and inconsistencies in attendance

- **A1 (HR blocked):** see B1.
- **A2 (status vocabulary):**
  - Self check-in writes `Pending`, HR writes `PRESENT/ABSENT/ON_LEAVE/LATE`, and the background job writes `LateCheckout`.
  - Reports compare several spellings (`IsLateStatus`, `HrAttendanceService.cs:1284-1293`).
  - Self-service records are never promoted to `Present`, so HR "present" counts can miss them.
- **A3:** HR `mark` and `PUT` accept any date (past or future) with no lock period. This is risky once payroll periods are closed.
- **A4:** HR mark refuses `RESIGNED`, but self check-in does not check `Employee.Status`.
- **A5:** A concurrent duplicate check-in hits the unique index and becomes an unhandled 500.

## 5. Mentor workload findings

**Implementation (mentor-only, separate from office attendance):**

| Concern | Implementation | Evidence |
|---|---|---|
| Assigned courses / batches | `Mentor.Courses`, `Mentor.Batches`, `Batch.MentorId`, per-module assignment `AssignedMentorId` | `Models/Mentor.cs`; `Services/ModuleProgress/ModuleProgressService.cs:156, 205` |
| Module-wise syllabus | Course modules/topics, `BatchModuleCompletion`, module progress service (37 tests) | `Models/ModuleProgress/`; `backend.Tests/ModuleProgressTests.cs` |
| Availability / free time | `MentorAvailabilitySlot` (weekly, kinds Available/Break) + `MentorAvailabilityException` (Unavailable/Leave/ExtraAvailability) | `Models/CoursePlanning/MentorAvailabilityModels.cs:30-67` |
| Class scheduling | `ClassSchedulingService` blocks outside free time, during breaks, on leave/unavailable exceptions, and on mentor or batch clashes | `ClassSchedulingService.cs:384-420`; 15 tests in `ClassSchedulingTests.cs` |
| Overlap prevention | Mentor clash and batch clash queries; correction overlap guard | `ClassSchedulingService.cs:398-410`; `TeachingReviewService.cs:230-240` |
| Scheduled duration | `LiveClass.StartTime/EndTime`; `ClassSession.ScheduledMinutes` | `LiveClass.cs:27-33`; `MentorAvailabilityModels.cs:177` |
| Actual duration | `ClassSession.StartedAtUtc/EndedAtUtc/ActualMinutes` | `MentorAvailabilityModels.cs:173-180` |
| Credited (payable-candidate) minutes | `CreditedMinutes = min(actual, scheduled + OvertimeAllowanceMinutes)`; set to 0 on rejection | `ClassSessionService.cs:217, 326`; `MentorAvailabilityModels.cs:238` |
| Completion status | `ClassSession.Status` (Active/Ended/MissedCheckout) + `Verification` (Pending/Verified/Flagged/Rejected) + flags (LATE_START, SHORT_CLASS, MISSED_CHECKOUT, NO_ATTENDANCE, DEVICE_CHANGED) | `MentorAvailabilityModels.cs:120-141` |
| Policy | `TeachingPolicy` per organization: early start, late grace, minimum duration %, minimum minutes, missed-checkout grace, overtime allowance | `MentorAvailabilityModels.cs:217-238` |
| Org verification | `api/v1/teaching/review-queue`, `sessions/{id}/review`, `corrections/{id}/review`, `work/{id}/review`. Audit-logged; mentors cannot decide their own records; concurrency token on status | `TeachingReviewController.cs`; `TeachingReviewService.cs:30-35, 316-330`; `TeachingReviewModels.cs` |
| Corrections | `ClassSessionCorrection` keeps the original times and needs approval | `TeachingReviewModels.cs:14-40` |
| Non-teaching activities | `MentorWorkLog`: AssessmentEvaluation, DoubtClarification, ContentPreparation, Other. Minutes count only after approval | `TeachingReviewModels.cs:43-84` |
| Cancellation / rescheduling | `LiveClassScheduleChange` history (Scheduled/Rescheduled/Cancelled, from/to, reason, actor) | `MentorAvailabilityModels.cs:76-111` |
| Student attendance | `Models/Attendance.cs`, `LiveClassAttendance`, Jitsi attendance controller | NOT VERIFIED in depth |
| Mock interviews | Interview module with mentor review (`InterviewControllers.cs`, `InterviewMentorReviewTests.cs`). Review time is not captured as workload | Partial |
| Daily / weekly / monthly hours | `TeachingReviewService.OverviewAsync` over an arbitrary range up to 92 days, with verified and pending minutes; `MentorDayAsync` for a single day | `TeachingReviewService.cs:40, 99, 486-560` |
| Tests | ClassSession 11, ClassScheduling 15, TeachingReview 10, CoursePlanning 15, MentorPortalFixes 12 | `backend.Tests/` |

**The five hour types, as they exist today:**

| Hour type | Source | Status |
|---|---|---|
| Office working hours | `EmployeeAttendance.WorkingHours` | Gross, no breaks, unapproved |
| Scheduled teaching hours | `LiveClass` start/end, `ClassSession.ScheduledMinutes` | Available |
| Actual teaching hours | `ClassSession.ActualMinutes` | Available |
| Approved payable teaching hours | `ClassSession.CreditedMinutes` where `Verification = Verified` | Available; the strongest payroll input in the system |
| Non-teaching activities | `MentorWorkLog.Minutes` where `Status = Approved` | Available (self-reported, then approved) |

A scheduled class is never treated as completed or payable: credit comes only from a verified `ClassSession`.

**Gaps:**
- No period close or lock: approved minutes can still change after a month is reported.
- No per-class count report by type (Regular/Revision), and no rate fields.
- Assessment evaluation and mock-interview time only count if the mentor logs them manually.
- No "doubt session" class type: `ClassType` is only `Regular` or `Revision`, per the `LiveClass.cs:114-117` comments.

## 6. Leave management findings

**Architecture:**
- Entity `Models/LeaveRequest.cs`: type (string), start/end (DateOnly, whole days), reason, `Status` (Pending/Approved/Rejected/Cancelled), `ApprovedBy`, `ApprovedOn`, `RejectionReason`.
- Attachments: `LeaveRequestAttachment`, `Controllers/LeaveAttachmentsController.cs` (5 tests).

**Two parallel workflows on the same table:**
1. **Self-service:** `api/v1/leave-requests` (`LeaveRequestController.cs`, `LeaveRequestService.cs`). Apply and `my` allow roles `Employee,Mentor,HR,…`; list, approve and reject are `OrganizationAdmin` only.
2. **HR portal:** `api/hr/leave` (`HrLeaveController.cs`, `HrLeaveService.cs`). Summary, list, get, create, approve, reject, employee history, `balance/{employeeId}`, `types`. Permission `Leave Management`.

**Feature verification:**

| Feature | Finding | Evidence |
|---|---|---|
| Submission | Works on both paths. The self-service path validates only "type present" and "start ≤ end": any type string, no overlap check, no balance check, past dates allowed. The HR path validates type and overlap. | `LeaveRequestService.cs:36-95`; `HrLeaveService.cs:411-520` |
| Casual / Sick / Earned / Unpaid | Types `SICK, CASUAL, EARNED, UNPAID, MATERNITY, PATERNITY` are hard-coded in three places | `HrLeaveService.cs:808-830, 884-905, 1081-1100` |
| Half-day leave | Not implemented (DateOnly range, whole days) | `LeaveRequest.cs` |
| Leave balances | Computed on read for the calendar year: Sick 12, Casual 10, every other type 0. Counts calendar days, including weekends and holidays. No carry-forward, accrual, pro-rating by joining date, or policy table. Not enforced on apply or approve. | `HrLeaveService.cs:746-880, 1110-1135` |
| Approval / rejection | HR path: overlap check against approved leave, notifications. Org-admin path: no overlap check. Neither path prevents an HR user approving their own leave. Approver stored as a user id only. | `HrLeaveService.cs:582-640`; `LeaveRequestService.cs` approve |
| Cancellation | `Cancelled` status exists; no endpoint sets it | `LeaveRequestStatus.cs` |
| Holiday calendar | `HrCalendarEvent` with `api/hr/calendar/holidays` (live). The HR Holidays page uses mock data | `HrCalendarController.cs:288`; `HolidayManagement.jsx:17` |
| Weekly offs | Not implemented | — |
| Attendance integration | Not implemented. Approval writes nothing to `EmployeeAttendance`. `LeaveRequestRepository.GetApprovedLeaveForDateAsync` exists but has no callers. | `LeaveRequestRepository.cs:19`; search of `backend/` |
| Mentor class rescheduling during leave | Partial. The scheduler blocks classes on a mentor `Leave` availability exception, but approving a `LeaveRequest` does not create that exception or flag already-scheduled classes. Staff must enter it separately in course planning. | `ClassSchedulingService.cs:384-386`; `CoursePlanningService.cs:442` |
| Leave history | Implemented (`my`, HR employee history) | `HrLeaveController.cs:250` |
| Monthly leave reports | Partial: summary and filtered list only, no monthly report or export | `HrLeaveService.cs:42-140` |
| Frontend | `features/hr/pages/LeaveManagement.jsx` uses the live HR module for HR users, but its balance card is a hard-coded demo employee (`DEMO_EMPLOYEE = 'Ananya Rao'`, line 27). The employee page `features/employee/pages/EmployeeLeaveRequests.jsx` uses `/api/v1/leave-requests`. | — |

## 7. Complete implemented feature list

- Common employee creation for HR and Mentor (`Employees` + `Mentors` + `Users`, credentials email).
- Organization-level data isolation on every reviewed query; global tenant route filter.
- Permission framework (`HasPermission`) for Employees, Attendance, Leave Management, Calendar, EmployeeProfile.
- Employee profile: personal details, address, department, designation, joining date, bank/PF, education, experience, documents, PDF.
- Duplicate check-in prevention (service + unique index).
- HR attendance mark, edit, list, history, summary, distribution and CSV export.
- Leave apply, approve, reject and history; leave attachments.
- Mentor availability (weekly slots and exceptions).
- Class scheduling with free-time, leave and clash checks.
- Class session check-in/out with device and IP, actual and credited minutes, flags.
- Teaching-session corrections and non-teaching work logs with an institute approval queue and audit.
- Module-wise syllabus progress and completion.
- Class cancellation and rescheduling history.

## 8. Partially implemented feature list

- Self check-in/out (works for Mentor; blocked for HR role).
- Working hours (gross only).
- Missed check-out (same-day flag only, hard-coded 18:15).
- Office attendance corrections (notification only).
- Attendance reports (day count includes absent rows).
- Late marking (manual only).
- Absent marking (manual only).
- Employee status (not enforced).
- Employee code (default `P{id}`, not unique-indexed).
- Employment type (free text).
- Salary structure (fields only: no effective dates, history, revision or mentor rate fields).
- Leave balances (hard-coded, not enforced, calendar days).
- Leave approval (two inconsistent paths, no self-approval guard).
- Holiday calendar (live API, mock HR page; not used by attendance or leave).
- Mentor leave → class impact (manual availability exception only).
- Mock interview and assessment workload (not time-captured unless logged).
- Period teaching reports (range ≤ 92 days, no period lock).

## 9. Missing feature list

- Shift master and assignment (office).
- Break tracking.
- Automatic late arrival and early departure.
- Half-day attendance and half-day leave.
- Weekly-off policy.
- Holiday and week-off materialisation in attendance.
- Absent materialisation for no-show days.
- Office attendance correction entity with approval workflow.
- Attendance audit trail (before/after, actor).
- Device and IP capture and single-device rules for staff.
- Leave policy table (allotment, accrual, carry-forward, pro-rating).
- Balance enforcement.
- Leave cancellation.
- Approved leave → attendance `OnLeave`.
- Approved mentor leave → availability exception plus affected-class list.
- Monthly leave report.
- Payroll period close or lock.
- Login disable on resignation; exit date.
- Mentor compensation model (rates per hour or class, hybrid).
- Incentives and bonuses.
- Payslip generation. The current pages are mock (`PayrollManagement.jsx:19-32`, `PayslipManagement.jsx:18, 179` "Sample · mock").

## 10. Existing bugs and security issues

| ID | Type | Description | Evidence | Severity |
|---|---|---|---|---|
| B1 | Bug | HR role excluded from self check-in/out, `my` and correction endpoints | `EmployeeAttendanceController.cs:26-27, 56-57, 117, 220, 289` | High |
| B2 | Security | `MentorController` has no role or permission check; any authenticated org user can create, update or delete mentors | `MentorController.cs:8-11` (no `[Authorize]`); `Program.cs:627-628` | High |
| B3 | Bug | Legacy mentor create inserts `EmployeeId = 0` (FK violation); `UpdateAsync` syncs the login user by the new email | `MentorRepository.cs:183-234`; `MentorService.cs:153-175` | High |
| B4 | Bug | Resigned or on-leave status does not block login or self check-in; mixed casing; `Mentor.Status` not synced | `HrEmployeeService.cs:963-1010`; `AuthService.cs:229` | High |
| B5 | Bug / gap | Approved leave does not affect attendance; unused repository method | `LeaveRequestRepository.cs:19` | High |
| B6 | Bug | Self-service leave accepts any type, overlaps and past dates; balances not enforced; org-admin approve has no overlap check | `LeaveRequestService.cs:36-95` | High |
| B7 | Gap | No correction workflow and no audit on HR edits | `EmployeeAttendanceService.cs:250-325`; `HrAttendanceService.cs:574-640` | High |
| B8 | Security / privacy | Aadhaar, PAN, account and PF numbers in plain text, returned unmasked | `EmployeeProfile.cs`; `EmployeeProfileService.cs:168, 229-233, 688-714` | Medium–High |
| B9 | UX / trust | Mock data shown as if real on the Payroll, Payslips, Shifts, Holidays, Documents, HR Mentor Management and leave-balance cards | files cited in sections 3, 4 and 6 | Medium |
| B10 | Bug | `TotalWorkingDays` counts all rows, including absent and leave | `EmployeeAttendanceService.cs:230` | Medium |
| B11 | Bug | Self check-in never sets status; vocabulary differs across writers | sections 4.2 and 4.3 | Medium |
| B12 | Robustness | Concurrent duplicate check-in surfaces as a 500 (unique index) | `ApplicationDbContext.cs:491-497` | Low |
| B13 | Consistency | Employee and login creation not in one transaction | `EmployeeService.cs` ~300-345 | Low–Medium |
| B14 | Gap | HR can approve their own leave (no self-approval guard) | `HrLeaveService.cs:582-617` | Medium |
| B15 | Unverified | Frontend `tutorService` calls `/api/v1/organization/tutors/*` (incl. `/credentials`) with no backend route found | `shared/services/tutorService.js:6, 75-140` | NOT VERIFIED |

## 11. Frontend, backend and database architecture

```
Organization admin ──(OrganizationAdmin role: bypasses HasPermission)──┐
HR user (role HR, HasPermission grants) ───────────────────────────────┤
                                                                        ▼
            Users (login, Role) ── Employees (OrganizationId, Role, Status, EmployeeType)
                                        │            └── EmployeeProfiles (joining date, bank, salary structure, documents)
                                        │
           ┌────────────────────────────┼─────────────────────────────┐
           ▼                            ▼                             ▼
   EmployeeAttendance            LeaveRequests (+attachments)     Mentors (EmployeeId FK)   ← mentor only
   (office, HR + Mentor)         (HR + Mentor)                        │
                                                                     ├── MentorAvailabilitySlot / Exception
   HrCalendarEvents (holidays, not linked)                           ├── LiveClasses (scheduled) ── LiveClassScheduleChange
                                                                     ├── ClassSession (actual / credited / verified)
                                                                     ├── ClassSessionCorrection (approval)
                                                                     ├── MentorWorkLog (approval)
                                                                     └── TeachingPolicy (per organization)
```

| Feature | Frontend | Backend controller / service | API | Entity | Permission | Tests |
|---|---|---|---|---|---|---|
| Employee CRUD | `features/hr/pages/EmployeeManagement.jsx`, `features/organization/pages/EmployeeManagement.jsx` | `HrEmployeesController`/`HrEmployeeService`, `EmployeeController`/`EmployeeService` | `api/hr/employees`, `api/v1/organization/employees` | `Employees`, `Users`, `Mentors` | `Employees:*` | `EmployeeJoiningDateTests` (3) |
| Mentor CRUD (legacy) | `pages/trainers/TrainersPage`, `shared/services/tutorService.js` | `MentorController`/`MentorService`/`MentorRepository` | `api/v1/organization/mentors` | `Mentors`, `Users` | **none** | `MentorPortalFixesTests` (12) |
| Profile | `features/employee/pages/EmployeeProfile.jsx`, HR `EmployeeDetails.jsx` | `EmployeeProfileController`/`EmployeeProfileService` | `api/…/profile` | `EmployeeProfiles`, documents | `EmployeeProfile:*` | — |
| Office attendance (self) | `EmployeeAttendance.jsx`, `MentorAttendance.jsx` | `EmployeeAttendanceController`/`EmployeeAttendanceService` | `api/EmployeeAttendance/*` | `EmployeeAttendances` | roles `Employee,Mentor` | **none** |
| Office attendance (HR) | `AttendanceManagement.jsx` → `HrApiModule` | `HrAttendanceController`/`HrAttendanceService` | `api/hr/attendance/*` | `EmployeeAttendances` | `Attendance:*` | **none** (`AttendanceUpdateTests` covers student attendance; NOT VERIFIED) |
| Leave | `LeaveManagement.jsx`, `EmployeeLeaveRequests.jsx` | `HrLeaveController`/`HrLeaveService`, `LeaveRequestController`/`LeaveRequestService` | `api/hr/leave/*`, `api/v1/leave-requests/*` | `LeaveRequests`, attachments | `Leave Management:*` / roles | `LeaveAttachmentTests` (5) only |
| Calendar / holidays | `HolidayManagement.jsx` (mock), HR calendar | `HrCalendarController`/`HrCalendarService` | `api/hr/calendar/*` | `HrCalendarEvents` | `Calendar:*` | — |
| Teaching workload | `features/course-planning/components/ClassroomPanel.jsx`, `InstituteReview.jsx` | `CoursePlanningController`, `TeachingReviewController` + CoursePlanning services | `api/v1/teaching/*`, course-planning routes | `ClassSession`, `MentorWorkLog`, … | institute vs mentor actor checks | 63 tests across 5 files |
| Payroll / payslip / shifts | `PayrollManagement.jsx`, `PayslipManagement.jsx`, `ShiftManagement.jsx` | — | — | — | — | — (mock UI) |

## 12. Payroll readiness assessment

| Salary model | Inputs available now | Missing inputs | Readiness |
|---|---|---|---|
| **HR – fixed monthly** | Salary-structure fields on `EmployeeProfile`; joining date | Effective-dated salary history, exit date, period lock, payable-days definition | Partial |
| **HR – attendance-based** | Daily records with gross hours | Shifts, holidays/week-offs, half-day, absent materialisation, approved corrections, status consistency, HR self check-in (B1) | Not ready |
| **HR – unpaid leave deduction** | `UNPAID` leave type, approved leave rows | Working-day calendar, half-days, leave → attendance link, LOP-day calculation | Not ready |
| **HR – incentives / bonuses** | None (mock UI only) | Entity, approval, period assignment | Not ready |
| **Mentor – fixed monthly** | Same as HR fixed | Same as HR fixed | Partial |
| **Mentor – hourly teaching** | Verified `CreditedMinutes` per session, overtime cap policy | Hourly rate (per mentor, course or type), period lock | Mostly ready (needs rate + lock) |
| **Mentor – per class** | Verified sessions countable by `LiveClass`, `ClassType` | Per-class rate, rules for short or flagged classes | Mostly ready (needs rate) |
| **Mentor – hybrid** | Both of the above | Compensation-plan entity combining base + variable | Not ready |
| **Mentor – approved teaching hours** | `ClassSession.Verification = Verified` + `CreditedMinutes`, audited review | Period close | Ready as an input |
| **Mentor – additional activities** | Approved `MentorWorkLog.Minutes` by activity | Activity rates; mock-interview and assessment auto-capture | Partial |

**What payroll can rely on today:**
- verified teaching minutes;
- approved non-teaching minutes;
- the salary-structure fields;
- approved leave rows, as raw data only.

**What payroll cannot rely on yet:**
- office attendance and payable days;
- leave balances;
- employee status and exit;
- any audit of attendance changes.

## 13. Module-wise completion percentages

**Method:**
- Each module is broken into the features listed in sections 2–6. Each feature is scored by its classification:
  - FULLY IMPLEMENTED = 100
  - PARTIALLY IMPLEMENTED = 50
  - BUG FOUND (works only partly or for some users) = 25
  - UI ONLY / BACKEND ONLY = 25
  - NOT IMPLEMENTED = 0
- NOT VERIFIED features are excluded from the average.
- Module completion is the mean of its feature scores.
- These figures measure readiness against the features requested in this audit, not code volume.

### Implementation status matrix

| Module | Feature | HR | Mentor | Frontend | Backend | Database | Status | Pending work | Priority |
|---|---|---|---|---|---|---|---|---|---|
| Employee | HR/Mentor creation | ✔ | ✔ (common path) / ✘ (legacy) | ✔ | ✔ | ✔ | PARTIALLY IMPLEMENTED | Remove or fix legacy mentor create; single transaction | P1 |
| Employee | Unique employee ID | ✔ | ✔ | ✔ | Partial | No unique index | PARTIALLY IMPLEMENTED | Org-scoped unique code | P2 |
| Employee | Joining date | ✔ | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Employee | Employment type | ✔ | ✔ | ✔ | Free text | string | PARTIALLY IMPLEMENTED | Fixed list + validation | P2 |
| Employee | Active/inactive status | ✔ | ✔ | ✔ | Not enforced | string | BUG FOUND | Enforce at login/check-in, sync mentor, exit date | P1 |
| Employee | Organization mapping | ✔ | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Employee | Documents | ✔ | ✔ | Profile ✔ / HR page mock | ✔ | ✔ | PARTIALLY IMPLEMENTED | Wire HR Documents page to API | P3 |
| Employee | Profile management | ✔ | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Employee | Salary fields | ✔ | ✔ (no rates) | ✔ | ✔ | ✔ | PARTIALLY IMPLEMENTED | Effective dating, mentor rates | P1 (payroll) |
| Employee | Role permissions | ✔ | ✘ (mentor controller open) | ✔ | Partial | ✔ | PARTIALLY IMPLEMENTED | Secure `MentorController`; add HR to self endpoints | P1 |
| Employee | Data isolation | ✔ | ✔ | — | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Attendance | Check-in/out | ✘ (403) | ✔ | ✔ | Partial | ✔ | BUG FOUND | Allow HR role | P1 |
| Attendance | Daily hours | ✔ | ✔ | ✔ | Gross | ✔ | PARTIALLY IMPLEMENTED | Net of breaks, rounding policy | P2 |
| Attendance | Break time | ✘ | ✘ | ✘ | ✘ | ✘ | NOT IMPLEMENTED | Break entries | P3 |
| Attendance | Shift timings | ✘ | ✘ | Mock | ✘ | ✘ | UI ONLY | Shift master + assignment | P1 |
| Attendance | Late / early | Manual | Manual | ✔ | Manual | ✔ | PARTIALLY IMPLEMENTED | Rule-based from shift | P1 |
| Attendance | Half-day / absent | Manual absent | Manual absent | ✔ | Partial | Partial | PARTIALLY IMPLEMENTED | Half-day status, absent materialisation | P1 |
| Attendance | Weekly off / holidays | ✘ | ✘ | Mock | ✘ | Enum only | NOT IMPLEMENTED | Policy + materialisation | P1 |
| Attendance | Single-device login | ✘ | ✘ | — | Students only | — | NOT IMPLEMENTED | Extend session model to staff | P3 |
| Attendance | Multi-device prevention | ✘ | Teaching only | — | ✘ | ✘ | NOT IMPLEMENTED | Capture IP/device on office check-in | P3 |
| Attendance | Duplicate prevention | ✔ | ✔ | ✔ | ✔ | Unique index | FULLY IMPLEMENTED | Friendly error on race | P3 |
| Attendance | Missed check-out | ✔ | ✔ | ✔ | Same-day flag | ✔ | PARTIALLY IMPLEMENTED | Auto-close prior days, policy time | P2 |
| Attendance | Correction requests | ✔ | ✔ | ✔ | Notification only | ✘ | PARTIALLY IMPLEMENTED | Stored request entity | P1 |
| Attendance | Approval workflow | ✘ | ✘ | ✘ | ✘ | ✘ | NOT IMPLEMENTED | Approve/reject corrections | P1 |
| Attendance | Monthly reports | ✔ | ✔ | ✔ | Partial | ✔ | PARTIALLY IMPLEMENTED | Payable-day breakdown | P1 |
| Attendance | Audit logs | ✘ | ✘ | ✘ | ✘ | ✘ | NOT IMPLEMENTED | Change history | P1 |
| Mentor att. | Office check-in/out | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | (inherits gaps above) | — |
| Mentor att. | Office hours | — | ✔ | ✔ | Gross | ✔ | PARTIALLY IMPLEMENTED | As HR | P2 |
| Mentor att. | Availability | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Mentor att. | Teaching vs non-teaching | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Mentor att. | Daily records | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Mentor att. | Monthly reports | — | ✔ | ✔ | Partial | ✔ | PARTIALLY IMPLEMENTED | Combined monthly statement | P1 |
| Mentor att. | Device / session verification | — | Teaching ✔ / office ✘ | ✔ | Partial | ✔ | PARTIALLY IMPLEMENTED | Office capture | P3 |
| Mentor att. | Corrections | — | Teaching ✔ / office ✘ | ✔ | Partial | Partial | PARTIALLY IMPLEMENTED | Office correction entity | P1 |
| Mentor att. | Org approval | — | Teaching ✔ / office ✘ | ✔ | Partial | Partial | PARTIALLY IMPLEMENTED | Office approval | P1 |
| Workload | Courses / batches | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Workload | Module syllabus | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Workload | Availability / free time | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Workload | Class scheduling | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Workload | Overlap prevention | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Workload | Scheduled duration | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Workload | Actual duration | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Workload | Completion status | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Workload | Module completion | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Workload | Student attendance | — | ✔ | ✔ | ✔ | ✔ | NOT VERIFIED | Verify | — |
| Workload | Assessment evaluation | — | ✔ | ✔ | Via work log | ✔ | PARTIALLY IMPLEMENTED | Auto-capture | P3 |
| Workload | Mock interviews | — | ✔ | ✔ | Not counted | ✔ | PARTIALLY IMPLEMENTED | Count review time | P3 |
| Workload | Doubt sessions | — | ✔ | ✔ | Via work log | ✔ | PARTIALLY IMPLEMENTED | Optional class type | P3 |
| Workload | Cancel / reschedule | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Workload | Daily/weekly/monthly hours | — | ✔ | ✔ | ≤92-day range | ✔ | PARTIALLY IMPLEMENTED | Period statement + lock | P1 |
| Workload | Org verification | — | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Leave | Submission | ✔ | ✔ | ✔ | Weak validation (self path) | ✔ | PARTIALLY IMPLEMENTED | Unify validation | P1 |
| Leave | Leave types | ✔ | ✔ | ✔ | Hard-coded | string | PARTIALLY IMPLEMENTED | Policy table | P1 |
| Leave | Half-day | ✘ | ✘ | ✘ | ✘ | ✘ | NOT IMPLEMENTED | Half-day field | P1 |
| Leave | Balances | ✔ | ✔ | Mock card | Hard-coded | ✘ | PARTIALLY IMPLEMENTED | Policy, accrual, enforcement | P1 |
| Leave | Approve / reject | ✔ | ✔ | ✔ | Two paths, no self-guard | ✔ | BUG FOUND | Unify, guard, overlap | P1 |
| Leave | Cancellation | ✘ | ✘ | ✘ | ✘ | Enum only | NOT IMPLEMENTED | Endpoint + reversal | P2 |
| Leave | Holiday calendar | ✔ | ✔ | Mock page | ✔ | ✔ | PARTIALLY IMPLEMENTED | Wire page; use in counts | P1 |
| Leave | Weekly offs | ✘ | ✘ | ✘ | ✘ | ✘ | NOT IMPLEMENTED | Policy | P1 |
| Leave | Attendance integration | ✘ | ✘ | ✘ | ✘ | ✘ | NOT IMPLEMENTED | Write `OnLeave` | P1 |
| Leave | Mentor class rescheduling | — | Manual | ✔ | Partial | ✔ | PARTIALLY IMPLEMENTED | Auto exception + affected classes | P2 |
| Leave | History | ✔ | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |
| Leave | Monthly reports | ✔ | ✔ | Partial | Partial | ✔ | PARTIALLY IMPLEMENTED | Monthly report/export | P2 |
| Leave | Attachments | ✔ | ✔ | ✔ | ✔ | ✔ | FULLY IMPLEMENTED | — | — |

### Calculation

| Module | Scores | Completion |
|---|---|---|
| HR management (11 features) | 50+50+100+50+25+100+50+100+50+50+100 = 725 | **66%** |
| Mentor management (same 11 features; mentor-specific scores: creation BUG 25 because of the legacy endpoint, permissions BUG 25 because `MentorController` is open) | 25+50+100+50+25+100+50+100+50+25+100 = 675 | **61%** |
| HR attendance (15) | 25+50+0+25+50+50+0+0+0+100+50+50+0+50+0 = 450 | **30%** |
| Mentor attendance (9) | 100+50+100+100+100+50+50+50+50 = 650 | **72%** |
| Mentor workload (15 scored, 1 not verified) | 11×100 + 4×50 = 1300 | **87%** |
| Leave management (13) | 50+50+0+50+25+0+50+0+0+50+100+50+100 = 525 | **40%** |
| Payroll readiness (10 models/inputs, section 12; Ready = 100, Mostly ready / Partial = 50, Not ready = 0) | 50+0+0+0+50+50+50+0+100+50 = 350 | **35%** |

## 14. Recommended implementation sequence

Each phase builds on the previous one and reuses the existing common engine. No new employee roles are needed.

1. **Phase 0: Fix blockers (no new features).**
   - B1: add `HR` to the self-attendance role lists.
   - B2: secure `MentorController` with `HasPermission("Employees", …)` or retire its write endpoints.
   - B3: route mentor creation only through the common employee path and fix the email sync.
   - B4: enforce status at login and check-in, normalise values, sync `Mentor.Status`.
   - B10, B11: one status vocabulary; self check-in sets `Present`; report counts by status.
   - B14: block self-approval.
2. **Phase 1: Attendance policy foundation.**
   - Organization attendance policy (office start/end, grace minutes, half-day threshold, weekly-off days, missed-checkout close time), replacing the hard-coded 18:15.
   - Shift master + assignment (optional per employee; defaults to the org policy).
   - Holiday list from `HrCalendarEvent` (wire the HR Holidays page to the existing API).
   - Daily materialisation job: Present / Late / Half-day / Absent / Holiday / WeekOff / OnLeave.
3. **Phase 2: Corrections and audit.**
   - `AttendanceCorrectionRequest` entity, approve/reject by HR or organization admin, mirroring `ClassSessionCorrection`.
   - An audit row for every HR edit (who, when, before, after).
4. **Phase 3: Leave policy.**
   - Leave policy table (types, allotment, accrual, carry-forward, paid/unpaid flag).
   - Half-day leave; working-day counting that excludes holidays and week-offs.
   - Balance enforcement; cancellation.
   - Unify the two approval paths on one service.
   - Approved leave writes `OnLeave` to attendance. For mentors, it also creates the `Leave` availability exception and lists affected classes for rescheduling.
5. **Phase 4: Period close and statements.**
   - Monthly attendance + leave statement per employee (payable days, LOP days).
   - Monthly teaching statement per mentor (verified minutes, class counts by type, approved work-log minutes).
   - A period lock that freezes attendance, leave, sessions and work logs for that month.
6. **Phase 5: Compensation data (still not payroll processing).**
   - Effective-dated salary structure.
   - Mentor compensation plan: fixed, hourly, per-class, hybrid, activity rates.
   - Incentive and bonus entries with approval.
7. **Phase 6: Payroll** (separate approval, out of scope here). Run, payslip, deductions; replace the mock Payroll and Payslip pages.

Lower priority, any time:
- PII encryption and masking (B8).
- Staff device and session capture.
- Wiring the HR Documents and HR Mentor Management pages to live APIs.
- The NOT VERIFIED `tutorService` endpoints (B15).

## 15. Estimated development effort

These estimates are for one full-stack developer familiar with the codebase. They include backend, frontend, migrations and tests, and assume no change to the existing architecture.

| Phase | Scope | Estimate |
|---|---|---|
| 0 | Blocker fixes B1–B4, B10, B11, B14 + tests | 4–6 days |
| 1 | Attendance policy, shifts, holidays/week-offs, daily materialisation | 8–12 days |
| 2 | Correction workflow + audit trail | 5–7 days |
| 3 | Leave policy, half-day, balances, cancellation, unification, attendance + mentor integration | 10–14 days |
| 4 | Monthly statements + period lock | 6–9 days |
| 5 | Salary history + mentor compensation plans + incentives | 7–10 days |
| Misc | PII encryption/masking, staff device capture, wiring mock HR pages | 6–9 days |
| **Total before payroll processing** | | **≈ 46–67 developer-days** |

## 16. Source-code evidence and verification limitations

- **Evidence:**
  - Every conclusion above cites the file and, where useful, the line numbers read during this audit.
  - Line numbers refer to the working tree on 13 December 2026, which has uncommitted changes relative to commit `614f3db`.
- **Not executed:**
  - No API calls, no test runs, no database queries.
  - Runtime behaviour, for example the FK failure in B3 and the 403 in B1, is inferred from code and schema dumps, not observed. Both are high-confidence but should be confirmed with one request each before fixing.
- **Database:**
  - Schema facts come from EF configuration (`Data/ApplicationDbContext.cs`) and the SQL dumps in `database/`.
  - The live database could differ if manual changes were made. The dumps show existing mentors linked to employees 1–3, which suggests mentors are currently created through the common path or fixed by hand.
- **Frontend:**
  - Pages were classified as mock or live by their imports and data sources (`features/hr/data/*`, `HrLiveBoundary`).
  - Rendering was not tested in a browser for this audit.
- **NOT VERIFIED:**
  - Student attendance depth (`Attendance`, `LiveClassAttendance`, Jitsi).
  - The `tutorService` `/api/v1/organization/tutors/*` endpoints.
  - Whether `AttendanceUpdateTests` touches employee attendance (by name it appears to cover student attendance).
- **Out of scope by instruction:**
  - Payroll implementation.
  - Any additional employee roles. The `UserRole` enum contains `Employee`, `HRRecruiter`, `HRExecutive` and `OperationAssociate` as legacy values. They are reported here only because the code references them; this audit does not recommend using them.
