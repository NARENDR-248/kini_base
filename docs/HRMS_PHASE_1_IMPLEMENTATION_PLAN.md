# Pirnav HRMS: Phase 1 Implementation Plan (Attendance, Shifts and Device Security)

**Date:** 13 December 2026
**Status:** Plan only, awaiting approval of the eight decisions (§3). No code, migration or data change has been made for Phase 1.
**Environment:** the existing Kini institute, the `talentspheredb9` database, and the current ASP.NET Core 8 + EF Core (MySQL) + React architecture.
**Scope:** the two employee roles, HR and Mentor. Organization admins configure policies. Students are not affected.
**Out of scope:** salary and payroll (Phases 5–6), leave policies and balances (Phase 3), the correction workflow and audit (Phase 2). Phase 1 produces *provisional payable-day inputs*; it does not compute pay.
**Principle:** reuse the existing employee attendance and mentor workload systems; do not rebuild working functionality.

---

## 1. Goals

1. Every scheduled working day for every active staff member gets **one daily status** (Present, Late, Half-day, Absent, Incomplete, Leave, Holiday, Weekly off), decided by rules rather than by whoever last wrote the row.
2. **Shifts** decide expected hours, late arrival and early departure.
3. **Holidays and weekly offs** decide which days are scheduled at all.
4. **Secure check-in:** approved devices, one active staff session, server time only.
5. **Missing check-out and absence** handled automatically.
6. **Employee exit date**, so days after leaving are not scheduled.
7. A **monthly attendance statement** per employee: scheduled, present, late, half-day, absent, incomplete, leave, holiday and weekly-off days, worked hours, exceptions and provisional payable days.
8. **Mentor teaching workload stays separate** from office attendance. Both feed payroll later, without double-counting hours.

## 2. What exists today (reused, not rebuilt)

| Existing piece | Today | Use in Phase 1 |
|---|---|---|
| `EmployeeAttendance` | One row per employee per day (unique index on organization, employee and date), server-clock check-in/out, `WorkingHours`, `Status` (PRESENT since Phase 0), `IsLateCheckout`, `Remarks` | Remains the **raw punch record**; gains shift, device and IP columns. |
| `AttendanceDayStatus` classifier and report counters (Phase 0) | Present / late / absent / leave / incomplete counted separately; incomplete never counted as attended | Becomes part of the rule engine; the counters become the monthly statement. |
| `EmployeeAttendanceBackgroundService` | Every minute after a **fixed 6:15 PM** (India time) it flags staff without a check-out (`IsLateCheckout`) | Replaced by a policy-driven daily finalizer (per-shift cutoff). |
| `DateTimeService` | Attendance dates use India Standard Time | Kept. The organization `TimeZone` column (already stored, default Asia/Kolkata) is used for cutoffs. |
| `StaffStatus` / `StaffAccessGuard` (Phase 0) | ACTIVE and ON_LEAVE allowed; INACTIVE and RESIGNED blocked everywhere | Only ACTIVE/ON_LEAVE staff are scheduled; the exit date adds the date dimension. |
| Student single session | `StudentSession` rows (session ID, device ID); a new login ends the previous session; the token carries the session; checked in `OnTokenValidated` | **The same pattern** is used for staff. |
| Mentor workload engine | `ClassSession` (start/end time, IP and device, scheduled, actual and credited minutes, verification), `TeachingPolicy` (early start, late grace, minimum duration, missed-checkout grace, **single device**, auto-verify) | **Unchanged.** Its credited minutes are read into the monthly statement as a separate teaching column. |
| `MentorAvailabilitySlot` / `Exception` | Weekly teaching availability | Unchanged; shown next to shifts. |
| `HrCalendarEvent` | General HR calendar events | Display only. Holidays get their own table because they change payable days. |
| `EmployeeProfile.JoiningDate` | Exists | Used as the employment start date. |

## 3. Decisions requiring your approval

Each decision lists the existing implementation, the proposal, the options, a recommendation, and the database, backend, frontend, security, workflow and payroll impact. Approving "as recommended" for all eight is enough to start.

### D1. Shift model and night (cross-midnight) shifts

- **Existing:** no shift concept. Every staff member is implicitly on one day pattern; "late check-out" is a fixed 6:15 PM for everyone. Attendance is keyed to one calendar date.
- **Proposed:** a `Shift` master (start, end, break, grace, late threshold, early-leave threshold, half-day and full-day minimum hours) with date-ranged assignments and one organization default shift.
- **Options:**
  - A. Day shifts only (start before end, same date).
  - B. Day shifts now, with the data model ready for cross-midnight (a `CrossesMidnight` flag, attendance date = shift start date), but no night-shift UI.
  - C. Full night-shift support now.
- **Recommended:** **B.** It costs little now and avoids a later migration. Night shifts are rare in an institute.
- **Database:** `Shifts` and `ShiftAssignments` tables; `EmployeeAttendance.ShiftId` (nullable).
- **Backend:** `ShiftService`, `ShiftsController`, assignment overlap check, default-shift fallback; check-in records the shift in effect.
- **Frontend:** shift master list and form; assignment screen (single and bulk by department); today's shift shown on the check-in card.
- **Security:** a new permission module `Shifts` (view/add/edit/delete), so shift management can be granted separately from employee management. Organization admins keep full access.
- **Impact:** staff with no assignment get the default shift, so nobody is blocked on day one. The fixed 6:15 PM rule is replaced by each shift's end time.
- **Payroll:** a shift's scheduled minutes become the basis for worked-hours, overtime and shortfall in Phase 5.

### D2. Shift assignment: fixed date ranges or rotating rosters

- **Existing:** none.
- **Proposed:** each employee has one shift per date range; changing shift means ending one assignment and starting another.
- **Options:**
  - A. Date-ranged assignments only.
  - B. A, plus a weekly roster (a different shift per weekday).
  - C. Full rotating rosters (repeating cycles, swaps).
- **Recommended:** **A** now, B later if needed. It covers office HR and mentors with steady hours; rosters add complexity without a current need.
- **Database:** `ShiftAssignments` (EmployeeId, ShiftId, EffectiveFrom, EffectiveTo, AssignedBy, AssignedAt). B would add a weekday column later without breaking A.
- **Backend:** overlap prevention; "shift on date" lookup used by check-in, the rule engine and reports.
- **Frontend:** an assignment history per employee; bulk assign by department or role.
- **Security:** assignments need `Shifts:edit`; every change records who made it and when (a full audit log is Phase 2).
- **Impact:** none until assignments exist (the default shift applies). Past days keep the shift recorded at check-in.
- **Payroll:** the effective shift per day is stored, so later pay rules use the right expected hours even after reassignment.

### D3. Holidays, weekly offs, and work on those days

- **Existing:** no holiday or weekly-off rules. `HrCalendarEvent` holds events but does not affect attendance. Every day without a punch looks the same.
- **Proposed:** an organization holiday calendar (public, optional and restricted types, optionally per department) and weekly-off patterns (for example "Sunday", "Sunday + 2nd and 4th Saturday") with per-employee overrides.
- **Options for work on a holiday or weekly off:**
  - A. Record only ("Holiday – worked"), no compensation.
  - B. Grant comp-off credit.
  - C. Mark it for extra pay.
- **Recommended:** **A** in Phase 1. Comp-off belongs to leave management (Phase 3); extra pay belongs to Phase 5. The flag recorded now lets either be added without reprocessing.
- **Database:** `Holidays` (unique on organization, date, department); `WeeklyOffPolicies` (pattern JSON) and `EmployeeWeeklyOffs` (date-ranged override).
- **Backend:** `WorkCalendarService.IsScheduledDay(employee, date)`; holiday CRUD and CSV import; the rule engine reads it.
- **Frontend:** holiday calendar (month view plus list, import); weekly-off pattern editor; holidays shown on staff attendance pages.
- **Security:** editing needs `Shifts:edit` (or the organization admin). Deleting a past holiday changes past statuses, so it is allowed only for non-finalized months (finalization is in D5).
- **Impact:** holidays and weekly offs stop showing as "absent" or "no record"; staff can see upcoming holidays.
- **Payroll:** holidays and weekly offs become separate statement columns; whether they are paid is the D6 formula.

### D4. Late arrival and early departure rules

- **Existing:** self check-in always records PRESENT (Phase 0); "late" is never computed. HR can set LATE manually. `IsLateCheckout` flags a missing check-out, not early departure.
- **Proposed:** late = check-in after shift start + grace; early departure = check-out before shift end − early threshold; minutes late and early are stored. Below the half-day minimum hours = Half-day.
- **Options for repeated lateness:**
  - A. Record late and early only (counts and minutes), no deduction.
  - B. A, plus a configurable rule: every N lates in a month = one half-day.
  - C. Deduct per minute late.
- **Recommended:** **B, switched off by default** (N configurable). Institutes can turn it on deliberately; nothing changes silently. Per-minute deductions belong to payroll rules, if ever.
- **Database:** `AttendanceDaySummaries` columns `IsLate`, `LateMinutes`, `IsEarlyLeave`, `EarlyMinutes`; `AttendancePolicies.LatesPerHalfDay` (null = off).
- **Backend:** the rule engine computes these from the shift and punches (server time only); the monthly statement applies the late rule if enabled.
- **Frontend:** late and early badges on the daily board and staff history; policy setting for N.
- **Security:** times come only from the server clock; clients cannot send check-in times (already true). Changing a decided status is Phase 2 (corrections with audit).
- **Impact:** staff begin to see "Late" where they saw "Present". Communicate the grace period before go-live. HR's manual LATE stays possible.
- **Payroll:** late counts, minutes and any half-day conversions are exported per month; payroll decides whether they cost money.

### D5. Missing check-out, automatic absent marking, and finalization

- **Existing:** a missing check-out is flagged after 6:15 PM, and Phase 0 counts it as "incomplete" (never attended). Days with no punch are not recorded at all, so absence is invisible except by omission. Nothing is ever "final".
- **Proposed:** a daily finalizer, after each shift's cutoff (shift end + missed-check-out grace, in the organization's time zone), writes one summary per scheduled employee: Absent if no punch, Incomplete if no check-out, otherwise the computed status. Summaries are provisional until the month is **locked** by HR or the admin.
- **Options for an incomplete day's payable value:**
  - A. Not payable until resolved.
  - B. Half-day.
  - C. Full day.
- **Recommended:** **A**, with a clear "needs correction" flag. Resolving it is the Phase 2 correction workflow; until then HR can apply an override (recorded with who and when).
- **Database:** `AttendanceDaySummaries` (status, payable fraction, source Rule/HROverride, IsFinal, RuleVersion); `AttendancePolicies.MissedCheckoutGraceMinutes`, `IncompleteIsPayable`; `AttendanceMonthLocks` (organization, month, lockedBy, lockedAt).
- **Backend:** `DailyAttendanceFinalizer` replaces the 6:15 PM job (idempotent; catches up on missed days after downtime). Recompute never overwrites HR overrides or locked months.
- **Frontend:** daily board with provisional/final status, an "incomplete days" queue for HR, a month-lock action, and in-app reminders to staff who forgot to check out.
- **Security:** locking is admin/HR with permission only; locked months are read-only; every override records its author.
- **Impact:** HR finally sees absences explicitly. Staff are reminded about missing check-outs. The old `IsLateCheckout` flag stays for existing screens.
- **Payroll:** a locked month is the official input to payroll; provisional months are never paid from.

### D6. Scheduled days and the provisional payable-day formula

- **Existing:** only `TotalWorkingDays` (= recorded days, documented as not payable) plus the Phase 0 counters. No scheduled-days or payable concept.
- **Proposed:** scheduled days = days with a shift that are not holidays or weekly offs, between the joining and exit dates. Provisional payable days = present + late + half-day × 0.5 + approved paid leave + paid holidays + paid weekly offs, with each "paid" part configurable.
- **Options:**
  - A. Fixed formula (holidays and weekly offs always paid).
  - B. Configurable per organization (paid holidays, paid weekly offs, incomplete rule from D5, lates rule from D4), with the sandwich rule available but **off**.
  - C. B with the sandwich rule on by default (a weekly off or holiday between two absences becomes unpaid).
- **Recommended:** **B.** Sandwich rules are contentious, so they should be a deliberate institute choice.
- **Database:** `AttendancePolicies` columns `HolidayPaid`, `WeeklyOffPaid`, `SandwichRule`; summary `PayableFraction`; no salary data.
- **Backend:** `MonthlyAttendanceReportService` computes scheduled, payable and each component, labelled **provisional** until the month is locked; CSV export.
- **Frontend:** monthly statement per employee and organization-wide with a breakdown that explains each payable day; staff see their own.
- **Security:** statements show attendance only, never salary; staff see only their own; HR needs `Attendance:view`.
- **Impact:** `TotalWorkingDays` stays for existing screens; new screens use the new figures.
- **Payroll:** payable days × daily rate (Phase 5) gives gross pay. The formula and its inputs are versioned, so a payslip can explain itself.

### D7. Mentor office attendance versus teaching workload

- **Existing:** mentors check in and out like other staff (`EmployeeAttendance`). Teaching is recorded separately by the workload engine (`ClassSession`, credited minutes, `TeachingPolicy`). Nothing links the two.
- **Proposed:** **keep them separate.** Office attendance follows the shift rules; teaching minutes appear as their own column in the monthly statement. Hours are never added together.
- **Options:**
  - A. Separate; a verified class never marks office presence.
  - B. Separate, plus a per-mentor **attendance mode**: "Office" (default, shift rules) or "Teaching-only" (for online-only mentors, whose payable days come from verified teaching days instead of office punches).
  - C. Teaching automatically counts as office presence for everyone.
- **Recommended:** **B.** It keeps the separation you asked for and avoids double-counting, while still handling mentors who never come to the office. C would double-count hours and blur payroll.
- **Database:** `Employees.AttendanceMode` (default `Office`); the summary's `TeachingMinutes` is informational for Office mode; no change to workload tables.
- **Backend:** the rule engine reads verified `ClassSession` days only for Teaching-only mentors. The statement adds scheduled vs credited teaching minutes and missed classes from the existing engine. The engine itself is unchanged.
- **Frontend:** the mentor monthly view shows office and teaching side by side; HR sets attendance mode on the employee record.
- **Security:** only HR/admin with `Employees:edit` change attendance mode; teaching verification rules stay as they are.
- **Impact:** office mentors see no change in teaching. Online-only mentors stop appearing absent.
- **Payroll:** office payable days and teaching credited minutes are separate inputs, so Phase 5 can pay salaried mentors by days and hourly mentors by credited teaching time without double-counting.

### D8. Device security and single active session for staff

- **Existing:** staff can sign in on any number of devices; check-in accepts any device or network. Students already have single-session enforcement (`StudentSession`), and class sessions already record IP and device and can enforce a single device (`TeachingPolicy.SingleDevice`).
- **Proposed:** three independent switches per organization:
  1. **Single active staff session:** a new sign-in ends the previous session (the student pattern).
  2. **Approved devices for check-in:** first use registers the device as Pending; HR approves; check-in from an unapproved device is refused.
  3. **Optional office IP allow-list** for check-in.
- **Options:**
  - A. Single session only.
  - B. Single session + approved devices.
  - C. B + IP allow-list.
  - D. C + browser geolocation.
- **Recommended:** **B for Kini, with C available as a switch.** Geolocation (D) is deferred: browser location is easy to fake and raises privacy concerns. Default for other institutes: all switches off until they opt in.
- **Database:** `StaffSessions` (like `StudentSession`); `StaffDevices` (hashed device fingerprint, label, status, approver); `EmployeeAttendance` + `CheckInDeviceId`, `CheckOutDeviceId`, `CheckInIp`, `CheckOutIp`; `AttendancePolicies` switches and IP list.
- **Backend:** the session check in `OnTokenValidated`, next to the existing student and staff checks. Check-in validation returns clear 403 codes (`DEVICE_NOT_APPROVED`, `NETWORK_NOT_ALLOWED`, `SESSION_ELSEWHERE`). Device approval and revoke APIs.
- **Frontend:** "this device is pending approval" state on the check-in card; HR device-approval screen; a "signed out because you signed in elsewhere" message.
- **Security:** fingerprints are stored only as hashes; IPs only on attendance rows; revoking a device takes effect on the next check-in; session replacement takes effect on the next request.
- **Impact:** staff need a one-time device approval and can no longer stay signed in on two devices. Roll out with a notice and an HR approval period.
- **Payroll:** attendance from verified devices and sessions is the trustworthy input payroll needs; disputes can be checked against the device and IP on each punch.

## 4. Database changes (migrations, after approval)

All additive; no existing column is dropped or rewritten. One migration per group, each reviewed and reversible.

| Migration | Contents | Decision |
|---|---|---|
| `AddShifts` | `Shifts`, `ShiftAssignments`, `EmployeeAttendance.ShiftId`, `Shifts` permission module seed | D1, D2 |
| `AddWorkCalendar` | `Holidays`, `WeeklyOffPolicies`, `EmployeeWeeklyOffs` | D3 |
| `AddAttendancePolicy` | `AttendancePolicies` (defaults reproduce today's behaviour; all new rules off) | D4–D8 |
| `AddAttendanceDaySummary` | `AttendanceDaySummaries`, `AttendanceMonthLocks` | D4–D6 |
| `AddStaffSecurity` | `StaffSessions`, `StaffDevices`, device and IP columns on `EmployeeAttendance` | D8 |
| `AddEmploymentDates` | `Employees.ExitDate` / `LastWorkingDay`, `Employees.AttendanceMode` | Goal 6, D7 |

**Backfill:** none required. Summaries are computed going forward; an optional, idempotent recompute covers an earlier month on request. Migrations run only with your approval, after a database backup.

## 5. Backend components

| Component | Responsibility |
|---|---|
| `ShiftService` + `/api/hr/shifts`, `/api/hr/shift-assignments` | Shift CRUD, default shift, assignments with an overlap check, bulk assign |
| `WorkCalendarService` + `/api/hr/holidays`, `/api/hr/weekly-offs` | Holidays, weekly offs, `IsScheduledDay` |
| `AttendancePolicyService` + `/api/hr/attendance-policy` | Organization policy (admin only) |
| `AttendanceRuleEngine` | Pure function: shift, calendar, leave, punches, teaching data and policy in; one daily summary out; versioned |
| `AttendanceSummaryService` | Builds inputs, writes summaries, recomputes, respects overrides and locks |
| `DailyAttendanceFinalizer` | Replaces the 6:15 PM job; per-shift cutoff; idempotent catch-up |
| `StaffSessionService`, `StaffDeviceService` + `/api/staff/devices`, `/api/hr/staff-devices` | Single session, device registration and approval |
| `EmployeeAttendanceService` (extended) | Check-in validations, records shift, device and IP; server clock only |
| `MonthlyAttendanceReportService` + `/api/hr/attendance/monthly`, `/api/EmployeeAttendance/my/monthly` | Statement, CSV, mentor teaching column from the existing workload engine |

**Unchanged:** the workload engine's rules and endpoints, student attendance, and the Phase 0 status, permission and masking guards.

## 6. Daily flow

1. Check-in → status, device, network and session checks → raw row with shift, device and IP.
2. Check-out → worked minutes.
3. During the day the board shows a provisional status computed on the fly.
4. After the cutoff the finalizer writes summaries for every scheduled employee (Absent, Incomplete, etc.).
5. At month end, HR reviews exceptions and locks the month. The statement becomes the official payroll input.

## 7. Frontend

| Screen | Who |
|---|---|
| Shift master and assignments | Organization admin, HR with `Shifts` |
| Holiday calendar and weekly offs | Organization admin, HR with `Shifts` |
| Attendance policy | Organization admin |
| Device approvals | HR with permission |
| Check-in card (shift, grace, device state, clear refusals) | HR, Mentor |
| Daily attendance board and incomplete-days queue | HR, organization admin |
| Monthly statement + month lock + CSV | HR, organization admin; staff see their own |
| Mentor month view (office and teaching side by side) | Mentor (own), HR |

The HR pages that still show mock data (Phase 0 finding B9) are replaced where Phase 1 touches them.

## 8. Testing

- **Rule engine:** table-driven tests for every status, the exact grace boundary, half-day thresholds, holiday worked, weekly off and leave, joining and exit days, sandwich on/off, the lates rule on/off, Teaching-only mode, and the time-zone midnight boundary.
- **Services:** assignment overlap, finalizer idempotence and catch-up, overrides and locks respected, device states, IP list, single session.
- **Relational tests on MySQL:** a documented script against `talentspheredb9` test records, for unique indexes and concurrency. This also addresses the Phase 0 limitation.
- **Live verification:** the existing Kini test accounts, under the same rules: test records only, no real emails or SMS.
- **Regression:** the full suite (821 today) stays green.

## 9. Delivery order and checkpoints

| Step | Deliverable | Checkpoint |
|---|---|---|
| 1 | Approval of D1–D8 and of the migrations | **A**: decisions approved |
| 2 | Migrations, models and rule engine with tests (no UI) | Engine test report |
| 3 | Shifts, calendar and policy APIs and screens | **B**: configuration demo on Kini test data |
| 4 | Check-in validations, devices, single staff session | Security test report |
| 5 | Finalizer, daily board, incomplete queue | **C**: one full day finalized on test accounts |
| 6 | Monthly statement, month lock, mentor view, CSV, exit date | **D**: statement reviewed |
| 7 | `docs/HRMS_PHASE_1_IMPLEMENTATION_REPORT.md`, full regression, live verification | Phase 1 closure |

Each checkpoint stops for your review. No commits or deployment unless you ask.

## 10. Risks

| Risk | Mitigation |
|---|---|
| Statuses change on existing dashboards | Additive fields; old counters stay until the screens move over; all new rules off by default |
| Staff surprised by "Late" or device approval | Notice before go-live; a grace period; an HR approval window |
| Device fingerprints imperfect or privacy-sensitive | Hash only; HR approval; no geolocation; easy revoke |
| Single session locks out two-device users | Per-organization switch; a clear message |
| Time-zone errors near midnight | Organization time zone everywhere; boundary tests |
| Finalizer misses days after downtime | Idempotent catch-up on startup |
| Mentor hours double-counted | Teaching is a separate column; Teaching-only mode only by explicit setting (D7) |

## 11. Expected completion after Phase 1 (audit method)

| Module | Now | After Phase 1 (estimate) |
|---|---|---|
| HR attendance | 35% | ~75% |
| Mentor attendance | 72% | ~85% |
| Mentor workload | 87% | 87% (unchanged by design) |
| Payroll readiness | 35% | ~55% (locked payable days available; pay rules are Phase 5) |

## 12. Summary of recommendations

| Decision | Recommended |
|---|---|
| D1 Shift model | Day shifts now; data model ready for cross-midnight; new `Shifts` permission |
| D2 Assignment | Date-ranged assignments; rosters later |
| D3 Holiday/weekly-off work | Record only; comp-off in Phase 3, extra pay in Phase 5 |
| D4 Late/early | Record minutes; "N lates = half-day" available but off |
| D5 Missing check-out | Finalizer; incomplete not payable until resolved; month lock |
| D6 Payable formula | Configurable per institute; sandwich rule off |
| D7 Mentors | Office and teaching separate; optional Teaching-only mode per mentor |
| D8 Device security | Single session + approved devices for Kini; IP list optional; no geolocation |
