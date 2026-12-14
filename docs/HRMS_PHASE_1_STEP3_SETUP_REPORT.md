# Pirnav HRMS Phase 1, Step 3: Shifts, Calendar and Policy Setup (Checkpoint B)

**Date:** 13 December 2026
**Plan:** `docs/HRMS_PHASE_1_IMPLEMENTATION_PLAN.md`, step 3, implementing decisions D1–D6 as approved.
**Checkpoint B:** a configuration demo on Kini test data. It was run with your approval and then removed (§5).
**Not done:** check-in changes, daily statuses, the closing job and device security (Steps 4–6). No migrations, no data kept, no commits.

## 1. Backend

| Area | What it does |
|---|---|
| Shifts (D1) | Create, edit, set default, remove. The first shift becomes the default; staff without an assignment follow it. **Day shifts only:** a shift ending at or before its start, or flagged as crossing midnight, is refused. A shift that past attendance used is retired, not deleted. The default shift, or one assigned now or in future, cannot be removed. Name unique per institute (case-insensitive). |
| Assignments (D2) | One shift per person per date range, for one or up to 200 staff at once. A new open-ended range ends an earlier open-ended one the day before. A range with an end date is a temporary change: the earlier assignment resumes the next day. Any other overlap is refused for the whole batch. Only active staff of the institute can be assigned (statuses compared case-insensitively, e.g. `RESIGNED`). |
| Holidays (D3) | Add, edit, remove, and CSV import (up to 366 rows, all or nothing, with a reason per bad row). Types: Public, Optional, Restricted. **Only public holidays are days off**; optional and restricted ones stay working days until leave (Phase 3). The service refuses an institute-wide duplicate that MySQL's unique index would let through, and refuses a department holiday on a date that already has an overlapping holiday. |
| Weekly offs (D3) | Patterns such as "Sunday; 2nd and 4th Saturday", built from day-and-week rules (not raw JSON). The first pattern becomes the default; per-person overrides use the same date-range rules as shifts. The default pattern, or one in use, cannot be deleted. |
| Policy (D4–D6) | Anyone with `Shifts` view can see it; **only the institute admin can save it**, even if HR has `Shifts` edit. Until saved, the defaults reproduce today's behaviour. Device, session and network settings are read-only until the device step. |
| Work calendar | `WorkCalendarService.ResolveAsync`: for each employee and day (at most 62 days), works out employment (joining and exit dates), public holiday (institute-wide or the employee's department), weekly off (override, else default) and shift (assignment, else default). Step 4 will reuse it for check-in and the rules engine. Exposed read-only as the calendar preview. |
| Locked months (D5) | Any change touching a locked month is refused (`MONTH_LOCKED`). Locks in another institute are ignored. |
| Who changed what | Each change records who made it; the screens show names ("Institute admin", or the user's name). Full audit log is Phase 2. |

**API:** `/api/hr/shifts`, `/api/hr/shift-assignments`, `/api/hr/holidays` (and `/import`), `/api/hr/weekly-offs` (and `/assignments`), `/api/hr/attendance-policy`, and `/api/hr/attendance-setup/{overview,employees,calendar}`.
- Every action requires a `Shifts` permission: view for reads; add, edit or delete for changes. The organization admin always passes; HR has no default.
- The institute always comes from the caller's account, never the request.
- Subscription feature gating: shifts, assignments, policy and setup belong to `hr.attendance`; holidays and weekly offs to `hr.holidays`.

## 2. Screens

**Staff Attendance Setup**, with six tabs: Shifts, Staff assignments, Holidays, Weekly offs, Calendar preview, Policy.
- **Institute admin:** under Operations (`/organization/attendance-setup`).
- **HR:** "Shifts & Holidays" in the HR menu, shown only with the `Shifts` permission. The old `/employee/hr-shifts` and `/employee/hr-holidays` routes, which showed sample data (Phase 0 finding B9), now open this page. The old page files are left in place, unused.
- **Permissions in the UI:** buttons follow the user's `Shifts` grants; the server enforces them regardless.
- **Frontend permission hook:** now recognises the `Shifts` module, so a grant made in Employee Access takes effect.

**Fixed during the demo:**
- **Sidebar highlight:** on non-HR portals the active-link rule matched a plain text prefix, so "Attendance" lit up on the Staff Attendance Setup page. It now matches whole path segments, as the HR sidebar already did.
- **Dialog focus:** the dialogs focused their close button first; they now focus the first field.

## 3. Tests

| Item | Result |
|---|---|
| New tests (`HrmsPhase1SetupTests`) | **72 cases**, all passing |
| Full suite | **956 / 956** (884 before + 72), 0 failures |
| Frontend | Production build passes; lint clean on all new and changed files |

**Coverage:**
- **Shifts:** validation (night, zero-length, break, half/full-day bounds, grace), duplicate names, default handling, retire versus delete.
- **Assignments:** bulk, change-from-date, temporary change with resume, overlap refusal with nothing saved, staff of other institutes and resigned staff, locked months.
- **Holidays:** institute-wide duplicate (the MySQL index gap), department clashes, other institutes' departments, update clash, locked-month delete, import all-or-nothing.
- **Weekly offs:** rule validation, description text, default and in-use protection, overrides.
- **Policy:** defaults, admin-only save, validation.
- **Calendar:** December 2026 totals; assignment and override ranges; optional versus department holidays; joining and exit dates.
- **Authorization:** the real permission handler (HR without a grant, view-only HR, admin, Organization role); every controller action carries a `Shifts` permission; feature-gate mapping.

## 4. Checkpoint B: live demo on Kini (backend restarted with your approval)

Done through the screens, signed in as the Kini admin in the browser pane.

| Step | Result |
|---|---|
| Page loads with live data (14 active Kini staff; resigned test mentor excluded) | PASS |
| Create "General" 09:30–18:30; becomes the default | PASS |
| Night shift 22:00–06:00 refused, with the reason shown on the field | PASS |
| Create "[QA] Morning" 07:00–15:00 | PASS |
| Create "Sunday" weekly off; becomes the default | PASS |
| Import 5 holiday rows with one duplicate and one unknown department: refused, reason per row, nothing saved | PASS |
| Import the 3 valid `[QA]` 2027 holidays | PASS |
| Assign [QA] Morning to the 3 active test staff for March 2027 | PASS ("shift today" still General, correctly) |
| Calendar preview, test mentor, March 2027: Morning shift daily, Holi on 22 Mar, 4 Sundays off, 26 working days | PASS |
| April 2027 returns to General 09:30–18:30 | PASS |
| Policy tab shows today's defaults, editable for the admin | PASS |
| Employee Access editor lists the new `Shifts` module | PASS |
| Test HR, test HR NoPerms, test mentor, test student without the grant: refused (403) | PASS (4) |
| HR cannot create a shift without the grant | PASS |
| Grant `Shifts` view to test HR through Employee Access | PASS |
| View-only HR: lists shifts, sees the March preview; cannot add shift or holiday; cannot save the policy | PASS (5) |
| HR NoPerms still refused | PASS |

**API checks:** 11 / 11 pass. One more check, for the permission catalogue, could not run because that endpoint needs the admin's sign-in; it was checked through the admin screen instead.

**Not verified in the browser:** the HR view of the page. Signing in as test HR in the pane would replace your admin session there, so HR access was verified through the API only. The admin-only rule for saving the policy was hit live only by view-only HR (refused by the permission check first); the rule for HR *with* `Shifts` edit is covered by the automated test.

## 5. Clean-up

After the demo, these rows were deleted in one transaction:
- the 2 shifts;
- the 3 March 2027 assignments;
- the 3 `[QA]` holidays;
- the Sunday pattern;
- test HR's `Shifts` grant (EmployeePermissions row 111, created during the demo).

These tables were empty before the demo, and all of them are empty again. No real employee record changed. Test HR is refused again.

## 6. Open point: two holiday lists

The HR Calendar (`HrCalendarEvents`, type `HOLIDAY`) already holds holidays, and course planning and teaching reviews use them to block classes. The approved plan gives attendance its own `Holidays` table, so a holiday added in one place is not seen by the other. Kini has no calendar holidays today, so nothing conflicts yet.

**Suggested for a later step:** course planning reads both lists, and the HR Calendar shows attendance holidays. Not changed in Step 3.

## 7. Next: Step 4

Check-in records the shift in effect, on-the-fly daily status from the rules engine, and the `AttendanceDaySummary` writer, using `WorkCalendarService`.
