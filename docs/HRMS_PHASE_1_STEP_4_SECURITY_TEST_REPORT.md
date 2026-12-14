# HRMS Phase 1, Step 4: Staff Attendance Security Test Report

> **Approved** by you on 13 December 2026, with the documented limitations. All three security switches stay **off by default**. The remaining frontend test failures are tracked separately in [FRONTEND_TEST_FAILURES_2026-12-13.md](FRONTEND_TEST_FAILURES_2026-12-13.md), and their cause is not established.

**Date:** 13 December 2026 (Sunday)
**Scope:** decision D8, plus recording the shift in effect at check-in (D1).
**Environment:**
- Kini institute (organization 1), database `talentspheredb9` (local MySQL);
- backend on port 5148, restarted with your approval; frontend on port 5173.

**Not done:** Step 5 (daily statuses, the daily close, the daily board). No commits, no deployment, no migrations, no emails or SMS.

**Result (final, after the approved maintenance window, §10):**
- **Live enforcement of all three switches:** **PASS**, 44 of 44 automated checks plus 5 browser checks, run with QA accounts only in an approved window with no real staff active (§10).
- **Policy restored exactly:** no `AttendancePolicies` row, as before; QA records removed; real records byte-identical to the backup.
- **Automated:** backend 999 / 999 PASS; 18 new frontend regression tests pass; frontend build passes.
- **Mentor "Not checked in yet" bug:** fixed (§9.1) and confirmed by you on the real mentor's account.
- **Admin screens (Policy and Devices tabs), roles, states and layout:** PASS (§9.2), and both tabs were used live to save switches and to approve and revoke a device (§10).
- **Still NOT VERIFIED:** Google staff sign-in (needs a real Google credential).

## 1. What was built

| Feature | Behaviour |
|---|---|
| **Switches** | Three independent switches on the Policy tab, saved by the institute admin only. All are **off by default**; with all three off, staff attendance works exactly as before. |
| **One active sign-in** (switch 1) | Every HR and mentor sign-in, by password or Google, records a staff session, and the token carries its id. The newest sign-in becomes the user's active session.<br>With the switch on, an older sign-in is refused on its next request (401, `X-Session-Status: replaced` or `ended`), and the sign-in page explains why. Signing out ends that session only. |
| **Approved devices** (switch 2) | Each browser has a random device id (32 hex characters, kept in localStorage; the server issues one if missing).<br>With the switch on:<ul><li>the first check-in from a new device registers it as **Pending** and is refused (`DEVICE_NOT_APPROVED`);</li><li>pending and revoked devices are refused for check-in **and** check-out;</li><li>a staff member can have at most 3 pending devices (`DEVICE_LIMIT`).</li></ul> |
| **Office networks** (switch 3) | An IP address or CIDR list, IPv4 or IPv6, at most 50 entries, validated and normalised on save. Check-in from any other address is refused (`NETWORK_NOT_ALLOWED`). Check-out is not restricted. |
| **Punch records** | Each check-in stores the shift in effect; each punch stores the approved device id (when the rule is on) and the network address. |
| **Device approval** | `GET /api/hr/staff-devices`, `POST …/{id}/approve`, `POST …/{id}/revoke`.<ul><li>Needs `Shifts` view to list and `Shifts` edit to decide; the institute admin can always.</li><li>**Nobody approves their own device.**</li><li>Staff who have left cannot be approved.</li><li>Scoped to the caller's institute.</li></ul> |
| **Staff today view** | `GET /api/EmployeeAttendance/my/today`: today's shift, holiday or weekly off, a live late/early status from the rules engine (not stored), and the device and network state.<br>`POST …/my/device` sends this browser for approval; it does nothing when the device rule is off. |
| **Screens** | <ul><li>**Policy tab:** the security card is now editable and shows the admin's own address, to help fill in the office network.</li><li>**Devices tab:** new.</li><li>**HR / employee and mentor attendance pages:** a notice for today's shift, lateness, and device or network problems, with a "Send for approval" button.</li><li>Device and network refusals now show the server's own message instead of a generic "not authorized".</li></ul> |

**Change during verification:** your brief requires that HR cannot approve their own device. The service didn't enforce that, so it was added before testing.

## 2. Database changes

- **Schema:** none. Step 4 uses tables and columns created by the already-applied `AddStaffSecurity` migration (`StaffDevices`, `staff_sessions`, `Users.ActiveStaffSessionId`, the device and IP columns on `EmployeeAttendances`) and the `AttendancePolicies` switches.
- **Writes:** sign-ins now write `staff_sessions` rows and set `Users.ActiveStaffSessionId`. This happens even with every switch off, so it is a new write on every staff sign-in.

## 3. Automated tests

| Item | Result |
|---|---|
| Full backend suite | **999 / 999 PASS** (956 before Step 4, + 39 security tests, + 4 cases for the device-registration message, §9.2) |
| `HrmsPhase1SecurityTests` | 12 PASS |
| `HrmsPhase1SecurityFlowTests` | 27 PASS |
| Frontend production build | PASS |
| Lint, new files | PASS (`StaffCheckInNotice.jsx`, `DevicesTab.jsx`, `PolicyTab.jsx`, the setup page, the API, client and session services) |

| Area | Tests | Result |
|---|---|---|
| Check-in and check-out validation | Pending device refused and nothing saved; approved device recorded on both punches with `LastSeen`; revoked after check-in → check-out refused and the row unchanged | PASS |
| Approved, pending and revoked devices | Pending → approve → works → revoke → refused; another employee's approved device on the same browser doesn't count; another institute's row is never used | PASS |
| Maximum pending devices | 3 allowed, the 4th refused with `DEVICE_LIMIT`; a browser without an id gets one issued | PASS |
| Device id and address stored | `CheckInDeviceId`, `CheckOutDeviceId`, `CheckInIp`, `CheckOutIp`, `ShiftId` | PASS |
| Network rule | IPv4 address, CIDR, IPv4-mapped IPv6 and IPv6 range; check-in refused outside, check-out allowed outside; a forged `X-Forwarded-For` is not used and forwarded headers are off without configured proxies | PASS |
| Policy save and read | Switches and list saved; duplicates and blanks removed; omitted switches kept; list can be emptied; invalid entries and more than 50 refused; HR refused (403); the settings cache is cleared on save | PASS |
| Today view | Shift, 60 minutes late, Pending until check-out, device and network state; reading never registers a device; with the rule off, register does nothing | PASS |
| Password sign-in | Staff token carries the session id, which equals `ActiveStaffSessionId`; the device id is returned; the staff token can never carry SuperAdmin | PASS |
| Google sign-in | Same code path (`EmployeeService.GoogleLoginAsync`), but it needs a real Google credential | **NOT VERIFIED** (code review only) |
| Session ending and sign-out | Switch on: older session replaced, newest valid, token without a session id ended; switch turned on later → only the newest works; signing out the old session leaves the newer one active; another institute's switch has no effect | PASS |
| Device endpoint permissions | `Shifts:View` to list, `Shifts:Edit` to decide; staff endpoints for HR and Mentor only, with the error filter; under the `hr.attendance` feature | PASS |
| HR approving their own device | Refused (403); a colleague with `Shifts` edit can approve it; the admin can; approving twice → `DEVICE_UNCHANGED` | PASS |
| Cross-institute | Device list, approval (404) and the punch guard all limited to the caller's institute | PASS |
| All switches off (regression) | Check-in unchanged (Present, no device registered); the whole previous suite still passes | PASS |
| Simultaneous sign-ins | The in-memory test database has no row locks, so this is checked live (S5) | see §4 |

## 4. Live verification

### 4.1 Safety check before any switch (BLOCKED decision)

Kini's state before testing:

| Item | State |
|---|---|
| `AttendancePolicies` | No row (defaults: every switch off) |
| `StaffDevices` / `staff_sessions` | 0 / 0 |
| Shift and weekly off | Your own setup from 12 Dec 21:52–21:54 UTC (shift "general" 09:30–18:30, default; weekly off Saturday and Sunday, default). Kept untouched. |
| Test HR grant | Your view-only `Shifts` grant for test HR (row 112). Kept. |
| Real staff activity | **Employee 1 (a non-test mentor) checked in today at 03:33 and has not checked out.** |

Turning on any switch would have affected real staff:
- **One active sign-in:** every real staff member signed in now holds a token with no session id, and would be signed out at once.
- **Approved devices:** employee 1's check-out would be refused until their device was approved.
- **Office networks:** check-in from outside the list would be refused.

Your rule says not to turn on institute-wide restrictions while real employees are using the system. So **no switch was turned on**, and every check that needs one is **BLOCKED** below.

The browser pane was also signed in as that real mentor account, not the institute admin. I did nothing in it except read one page, so the admin-screen checks are BLOCKED as well.

### 4.2 Restart

| Check | Result |
|---|---|
| Backend restarted on port 5148; no startup errors in the log | PASS |
| Connected to the local database `talentspheredb9` | PASS |
| Frontend on port 5173 serves the app | PASS |
| Sign-in still works for test HR, HR NoPerms, mentor and student (password) | PASS (4) |
| Institute admin sign-in | **NOT VERIFIED** (no admin session or test admin login available; covered by the unchanged suite) |

### 4.3 Live results (API, test accounts only)

| ID | Check | Result |
|---|---|---|
| L-sid | Staff tokens carry a session id; the student token keeps its own | PASS |
| L-dev | Staff sign-in returns the device id it was given | PASS |
| S1 (HR, mentor) | The newest sign-in is the active session | PASS (2) |
| S2 (HR, mentor) | With the switch off, both sign-ins keep working (behaviour unchanged) | PASS (2) |
| S3 / S4 (HR, mentor) | Signing out the **old** session ends only it; the newer one stays active and open | PASS (4) |
| S5 | 6 simultaneous HR sign-ins: all 6 recorded, exactly one active | PASS |
| T1 | Mentor today view: 200; all switches off; shows your "general" shift; today is a weekly off | PASS |
| T2 | "Send for approval" with the device rule off creates nothing | PASS |
| T3 | A student cannot use the staff today endpoint (403) | PASS |
| D-* | HR NoPerms, mentor and student cannot list devices (403); view-only HR **can** list them (it has your grant), as intended | PASS (4)* |
| D-hr-approve | View-only HR cannot approve (403) | PASS |
| P1 | Test HR check-in works as before (Present) | PASS |
| P2 | A forged `X-Forwarded-For: 10.9.9.9` is ignored; the real connection address (`::1`) is recorded | PASS |
| P3 | Shift in effect recorded (`ShiftId` 3, your default); no device recorded while the rule is off | PASS* |
| P4 | Check-out records its address | PASS |
| G1 | HR with `Shifts` view lists devices | PASS |
| G2 | **HR cannot approve their own device** (403, clear message) | PASS |
| G3 / G4 | HR with `Shifts` edit approves, then revokes, a mentor's device | PASS |
| G5 / G6 | HR NoPerms and the mentor cannot approve (403) | PASS |

\* In two places my script's first expectation was wrong; I've reclassified both after checking the data:
- **D-hr:** it assumed test HR had no `Shifts` grant.
- **P3:** it assumed no shift was configured.

Both "failures" were the correct behaviour, given the setup you made last night.

**How the approval checks were set up:**
- **Device rows:** two pending test rows (labelled `[QA]`) were inserted for test HR and the test mentor, because devices register only when the rule is on.
- **Edit permission:** test HR's grant was given edit for the test only (row 112), then set back to view-only.

### 4.4 BLOCKED (need a switch on, or the admin's sign-in)

The Policy-tab and Devices-tab rows below were run in the final verification and now **PASS** (§9.2), except saving a switch on, which stays BLOCKED.

| Check | Why blocked |
|---|---|
| One active sign-in: device A refused after sign-in on device B, for HR and mentor; refused at check-in, check-out and other APIs; the sign-in page message | Turning the switch on would sign out real staff |
| Simultaneous sign-ins leave only one **valid** session with the switch on | Same. Live S5 shows exactly one active session, and the check accepts only the active one (automated test), but enforcement wasn't seen live. |
| Pending device refused; approved device checks in and out; revoked refused; the 3-device limit (all live) | The device rule would affect employee 1's open day |
| Allowed network checks in; other networks refused; check-out allowed outside (all live) | The network rule is institute-wide |
| Policy tab: save the switches and network list; invalid-address message | No institute admin session in the browser |
| Devices tab: list, approve, revoke dialog; admin managing approvals in the UI | No institute admin session |
| HR attendance page; device and network messages in the UI; session-expired notice | Signing in as test HR in the pane would replace the signed-in account |

**NOT VERIFIED:** Google staff sign-in (needs a Google credential).

### 4.5 Screens checked

- **Mentor attendance page (read-only, as the signed-in real mentor):** the new notice shows "Today: Weekly off", and the `my/today` request returns 200. No buttons were pressed. **PASS**
- **Unrelated bug noticed on that page:** it says "Not checked in yet", while `GET /api/EmployeeAttendance/my` returns this mentor's 03:33 check-in for today. **Fixed in the final verification (§9.1).**

## 5. Security limitations

| Control | What it does | What it does **not** do |
|---|---|---|
| One active sign-in | Stops two devices using one staff account at the same time (switch on) | Doesn't stop someone who has the password from signing in, which then signs out the real user |
| Approved browser device | Limits attendance to browser profiles HR approved | **Not hardware identity.** The id is a random value in the browser's localStorage, sent in a header. Anyone who copies it (developer tools, a copied browser profile, a script) passes as that device. Clearing storage makes a new pending device. |
| Office network list | Limits check-in to listed addresses | Doesn't prove physical presence: VPNs into the office network, shared public addresses and mobile hotspots on an allowed address all pass |
| Forwarded headers | `X-Forwarded-For` is ignored unless `ForwardedHeaders:KnownProxies` or `KnownNetworks` is configured; none is configured here | Behind a production proxy those settings must name that proxy exactly, or every request will appear to come from the proxy |
| Server clock | Punch times come from the server only | — |
| HR approval | Every approval records who and when; nobody approves their own device | No approval history beyond the latest decision (full audit is Phase 2) |

**Other behaviour to know about:**
- **Switch off:** signing out ends the session record, but the token keeps working until it expires, exactly as before Step 4. With the switch on, a signed-out token is refused.
- **Session records:** staff sessions have no idle timeout, and with the switch off they stay open. Rows grow by one per sign-in.
- **Turning the switch on:** everyone signed in before that moment, or before this deployment, is signed out once.

## 6. Remaining bugs and notes

1. **Mentor page, today's check-in:** fixed (§9.1).
2. **Lint errors that predate Step 4** (none on lines Step 4 changed; identical to the committed version):
   - `EmployeeAttendance.jsx` lines 119 (set-state in an effect) and 138 (impure call in render);
   - `MentorAttendance.jsx` line 435 (ref read in render; line 428 in the committed file) and a warning at line 217 (unneeded `period` dependency).
   - **New lint errors:** none.
3. **Frontend test suite, other failures (cause not established):** after the window, the full suite ran 1614 tests: 1555 passed, 3 skipped, 56 failed in 23 files. (My earlier count of "10 files" came from a truncated list.)
   - **One was Step 4's:** `MentorAttendanceFeedback` clicked Check In before today's attendance had loaded, which the mentor fix now deliberately prevents. The test was updated to wait for the button, and its second case now also confirms the request was sent; it was passing without checking anything. Both cases pass.
   - **The other 55 failures in 22 files** look like outdated UI text or structure, incomplete mocks and a Login snapshot. None of these files imports Step 4 page code; nine import `apiClient`, which Step 4 changed, and no failure message mentions the device or session code.
   - **They are not classified as pre-existing:** no baseline run without the Step 4 changes has been done. The full list and how to settle the question are in [FRONTEND_TEST_FAILURES_2026-12-13.md](FRONTEND_TEST_FAILURES_2026-12-13.md).
4. **Test helper:** the live script's database helper needed a parser fix. A tooling issue, not an app issue.

## 7. Restoring the original state and cleaning up

| Item | Status |
|---|---|
| Attendance policy | **Never changed**: there was no row before and none after. No switch was turned on. |
| Your shift, weekly off and test HR's view-only grant | Untouched (grant edit set for the test only, then restored to view-only; checked) |
| Test device rows (2), and row 3 from the final UI check | Removed (0 device rows now) |
| Test mentor attendance row 4 (QA, employee 19) | Its check-out was cleared twice for a few seconds to reproduce an open day, then restored exactly (`02:12:37.793152`; checked) |
| Temporary attendance grant for the test mentor (row 113) | Added for the reproduction, then removed (the test mentor has no grants, as before) |
| Test staff sessions (46 rows for test users 37, 38 and 39) and their active-session pointers | Removed and cleared. No real staff session existed or was touched. |
| Test HR's attendance for today | Original row 7 backed up, removed for the check-in test, then restored with identical values; the test row was removed |
| Student test account | Its sign-in added its usual session and sign-in event rows (existing behaviour since Phase 7I); left in place |
| Real employee records | Not modified |
| Emails / SMS / OTP | None sent |
| Database credentials file | Deleted after use |

## 8. Step 5 readiness

The Step 4 code is complete, and everything that can be tested without affecting real staff has passed, automated and live. Live checks with a switch turned on are **BLOCKED**.

**Recommended before Step 5 or go-live:** choose a quiet window when no real Kini staff are signed in or mid-day, with an institute admin signed in. Then:

1. turn each switch on in turn;
2. run the blocked checks in §4.4 with the test accounts;
3. turn each switch off again.

Step 5 doesn't depend on the switches being on. It can start once you approve this report.

## 9. Final verification and bug fix

### 9.1 Mentor attendance: "Not checked in yet" despite a check-in

**Reproduced** with the test mentor (employee 19) in a separate browser profile, set to India time, with an open check-in on Sunday 13 December (a weekly off). The server data was always correct. Three faults in the mentor page and its loader:

| # | Cause | Effect | Fix |
|---|---|---|---|
| 1 | **Period boundary.** The Week and Month ranges end at 00:00 on their last day, but rows were compared at 12:00 on their own date. | The last day of every period dropped out of the records table and showed as a "Weekend" placeholder. Sunday is the last day of the week, so on a Sunday today's real check-in was hidden under "Weekend". | Rows are compared by date (`fromDate` to `toDate`), so the last day is included. |
| 2 | **No loading state.** Before the first load finished, the page treated "unknown" as "no punch". | "Not checked in yet", "Start your attendance for today" and an enabled Check In button were shown until the data arrived (seen on a slowed request). | "Loading…" until the first load ends, and Check In stays disabled meanwhile. |
| 3 | **Report rows treated as days.** The loader also turned the report's per-employee totals (which have no date) into a record dated today, and date-only values were parsed as UTC midnight. | Whenever the list request failed and the report succeeded, an empty "today" row meant "Not checked in yet". West of UTC, every date moved back one day. | Rows without a date are ignored, and the server's calendar date is used as sent. |

**Weekly offs and holidays:** the notice now shows the day and the real punch separately, for example "Today: Weekly off · Attendance recorded on a non-working day: checked in 03:33 AM, not checked out yet". The time is read from the server's institute-local clock, so the browser's time zone can't shift it.

**Changed files:**
- `MentorAttendance.jsx`: loading state; date-based period filter.
- `mentorWorkAttendance.js`: drop dateless rows; keep the server's date.
- `StaffCheckInNotice.jsx`: weekly-off and holiday punch line.
- `shared/utils/punchTime.js`: new.

Backend, routes and attendance records are unchanged.

**Regression tests** (`tests/component/MentorTodayAttendance.test.jsx`, 18 pass):
- working day, weekly off and public holiday keep the real check-in;
- report summaries never become a day;
- a check-in at 00:05 stays on its date;
- a browser in New York keeps the server's date;
- the time format;
- the notice on a weekly off (with punch), a holiday (with name and both times), a working day (shift and lateness, no non-working-day line), and a weekly off without a punch;
- Week, Month and Last Week ranges include their last day.

| Check | Result |
|---|---|
| Test mentor, open day on a weekly off: notice, "You are currently working", Check In 02:12 am, Check Out pending, Sunday's table row shows the check-in and PRESENT | PASS |
| While the list is still loading: "Loading today's attendance…" instead of "not checked in" | PASS |
| Same page for the real mentor (employee 1) | **PASS**: confirmed by you on the real account (in 03:33 AM, out 12:01 PM, 8 h 28 min, PRESENT). |

### 9.2 Admin screens (institute admin in the browser pane; test HR in a separate headless browser)

| Check | Result |
|---|---|
| Staff Attendance Setup loads; summary cards; tabs, including Policy and Devices | PASS |
| Policy tab: three security controls shown, all **off**; office network list empty; "Your current address" hint | PASS |
| Invalid network entry: the server refuses (400), the field says "Not an IP address or range: not-an-ip.", and **no policy row is created** (checked in the database) | PASS. Fixed: the field now also turns red and sets `aria-invalid`. |
| Saving with a switch turned on | **BLOCKED** (not to be turned on yet) |
| Devices tab: empty state, filters with counts, explanation that the rule is off | PASS |
| Approve a pending device (one QA row for the test mentor), then revoke it via the confirmation dialog; toast; counts update; decided by "Institute admin" | PASS (row removed afterwards) |
| HR with view-only `Shifts`: sees the device list, no Approve or Revoke buttons, policy switches and network field disabled, no Save | PASS |
| HR without `Shifts`: the page is refused (`/unauthorized`) | PASS |
| Loading ("Loading devices…") and server error (message and Try again) | PASS. Fixed: while loading or after an error, the header no longer claims approved devices are required. |
| Phone width (375 px): no sideways scrolling on Devices or Policy | PASS. Fixed: the "Only the institute admin can change this" note now wraps instead of running off the card. |
| Narrow widths (pane about 660 px): no page overflow; the device table scrolls inside its card | PASS |
| API: "Send for approval" with the device rule off answered "sent to HR for approval" although nothing was stored | **Fixed in code** (message now says the device was not registered; 4 tests). The running backend shows the old wording until its next approved restart. The page never offers the button while the rule is off. |

### 9.3 Live tests with switches on (Task 3)

~~BLOCKED~~ **Completed in §10.** At the time of §9 no window had been approved and employee 1 still had an open day. You then approved an immediate window once the mentor had checked out.

### 9.4 Final state

| Item | State |
|---|---|
| `AttendancePolicies` for Kini | No row (all switches off), as before |
| `StaffDevices` | 0 rows |
| Test HR grant 112 | View-only (`CanEdit` 0) |
| Real mentor's attendance (row 16) | Unchanged (check-in 03:33:36, no check-out) |
| Backend | Not restarted in this round |
| Commits, deployment, payroll, Step 5 | None |


## 10. Maintenance window: live switch-on tests

**Window:** 13 December 2026, about 12:16–12:30 PM IST, approved by you to replace the 10 PM window, including a backend restart.

### 10.1 Safety checks before anything was changed

| Check | Result |
|---|---|
| Real staff with an open attendance day (last 3 days) | None. The real mentor checked out at 12:01 PM. |
| Real staff sign-ins | The real mentor's sign-ins ended with Logout (12:11 PM and 12:15 PM IST). **No real staff sign-in was open.** The window was held twice until this was true. |
| Browser pane | Signed in as the Kini organization admin |
| Students active in the last hour | 0 |
| Policy and devices before the window | No policy row; 0 devices |
| Backups | Policy, devices, staff sessions, active-session pointers, attendance for the last 2 days, QA grants; exact `mysqldump` of QA attendance and QA user rows |

### 10.2 Results (QA accounts only)

**Restart and backend fix**

| ID | Check | Result |
|---|---|---|
| F1 | Backend restarted on port 5148, no startup errors. "Send for approval" with the rule off now says "Approved devices are not required, so this device was not registered." | PASS |
| F2 | It still creates no device row | PASS |
| F3 | Sign-ins made before a switch is on carry a session id | PASS |

**One active sign-in** (turned on by the institute admin in the Policy tab, "Attendance policy saved.")

| ID | Check | Result |
|---|---|---|
| C1 | An older sign-in made before the switch was turned on is refused (401, `replaced`) | PASS |
| C2, C3 | The newest sign-in from before the switch keeps working, without signing in again | PASS |
| S1 | A second sign-in reports that the earlier one was ended (HR, mentor) | PASS (2) |
| S2–S5 | The older sign-in is refused on its next request, at check-in (nothing recorded), at check-out, and on other APIs (HR, mentor) | PASS (8) |
| S6 | The newer sign-in works (HR, mentor) | PASS (2) |
| S7 | After signing out, that token is refused (401, `ended`) (HR, mentor) | PASS (2) |
| S8 | 6 simultaneous HR sign-ins: exactly one token stays valid | PASS |
| UI | Browser A is sent to the sign-in page: "Signed in on another device… Only one device can use your account at a time. Sign in again to continue here." Browser B gets a toast saying the other device was signed out. | PASS |

**Approved devices** (single session off)

| ID | Check | Result |
|---|---|---|
| D1, D2 | Check-in from a new device (HR, mentor): refused `DEVICE_NOT_APPROVED`, nothing recorded, device pending | PASS |
| D3 | Today view shows the device as Pending | PASS |
| D4 | "Send for approval" with the rule on: "sent to HR for approval", no duplicate row | PASS |
| D5 | **The institute admin approved it in the Devices tab** (toast; decided by `OrganizationAdmin:1`) | PASS |
| D6 | The approved device checks in; device id, address and last-used time recorded | PASS |
| D7 | Check-out from another, new device is refused; that device becomes pending; the day stays open | PASS |
| — | **The institute admin revoked it** in the Devices tab, through the confirmation dialog | PASS |
| D8 | The revoked device's check-out is refused; the day is unchanged | PASS |
| D9, D10 | 3 pending devices allowed; a 4th is refused with `DEVICE_LIMIT`, no row added | PASS |
| D11 | A browser without a device id is issued one and refused as pending | PASS |
| UI | QA HR's attendance page shows "Your institute allows attendance only from approved devices…" with **Send for approval**; after pressing it, "This device is waiting for HR approval…" | PASS |

**Office networks** (devices off; list saved by the institute admin in the Policy tab)

| ID | Check | Result |
|---|---|---|
| N1 | Check-in from an address outside `10.0.0.0/24`: refused `NETWORK_NOT_ALLOWED`, nothing recorded | PASS |
| N2 | A forged `X-Forwarded-For: 10.0.0.5` does not help | PASS |
| N3 | Today view: network restricted, not allowed here | PASS |
| N4 | List `::1`: check-in works and records the address | PASS |
| N5 | List back to `10.0.0.0/24`: check-out from outside the list is still allowed | PASS |

**All three on, and other users**

| ID | Check | Result |
|---|---|---|
| X1, X2, X4 | Student sign-in and student APIs unaffected (single session on; all three on) | PASS |
| X3, X5 | A fresh staff sign-in works; the today view reports all three rules | PASS |
| Admin | The organization admin's pages (Attendance, Dashboard, Staff Attendance Setup) kept working with all three on; no 401s | PASS |

**Restore**

| ID | Check | Result |
|---|---|---|
| R1 | After deleting the policy row: two sign-ins both work again | PASS |
| R2 | Today view reports every rule off | PASS |

**Total: 44 automated checks, all PASS**, plus the 5 browser checks above (admin save, approve, revoke, staff device notice, replaced sign-in).

### 10.3 Restore and clean-up

| Item | State after the window |
|---|---|
| `AttendancePolicies` | **No row**, exactly as before (the admin's saves created it; it was deleted at the end) |
| `StaffDevices` | 0 (7 QA devices removed) |
| QA staff sessions (users 37, 38, 39) | All removed, including this morning's; their active-session pointers cleared |
| QA student (user 41) | 2 sessions and 2 sign-in events from the window removed; its original active session restored |
| QA attendance today (rows 4, 7, 15) | Removed for the punch tests, then re-inserted from an exact dump; the 2 test rows removed |
| Real attendance and QA grants | **Byte-identical to the backup** taken at the start (attendance for the last 2 days, all employees) |
| Real mentor's sign-ins (66, 67) | Untouched (both ended by your Logout) |
| Test HR grant 112 | View-only, unchanged |
| Emails, SMS, OTP | None sent |
| Scratch token file and database credentials file | Deleted |

### 10.4 Regression after the window

| Item | Result |
|---|---|
| Full backend suite | 999 / 999 PASS |
| Frontend build | PASS |
| New frontend regression tests | 18 / 18 PASS (plus the 5 `MentorAttendanceFeedback` tests) |
| Full frontend suite | 1555 pass, 56 fail in 23 files. One Step 4 test fixed (`MentorAttendanceFeedback`, now passing). The other 55 are tracked separately, with their cause **not established** (§6, item 3). |
| Lint on Step 4 files | No new findings. The old findings in `EmployeeAttendance.jsx` and `MentorAttendance.jsx` are unchanged. |

### 10.5 Remaining limitations

1. **The browser device id is not hardware identity.** It's a random value in localStorage; anyone who copies it passes as that device (§5).
2. **The office network rule checks the address the server sees.** VPNs, shared public addresses and hotspots on an allowed address pass. Behind a production proxy, `ForwardedHeaders:KnownProxies` must name that proxy, or every request appears to come from it.
3. **Turning on "One active sign-in"** signs out, once, every staff member whose newest sign-in isn't the one they're using.
4. **Settings take up to 30 seconds** to apply when changed outside the Policy tab (the cache). Saves in the Policy tab apply at once.
5. **Staff sessions never time out** and add one row per sign-in. There's no approval history beyond the latest decision; full audit is Phase 2.
6. **NOT VERIFIED:** Google staff sign-in (same code path; needs a real Google credential).
7. **Frontend suite:** 55 failures, cause not established (no baseline run); listed separately in [FRONTEND_TEST_FAILURES_2026-12-13.md](FRONTEND_TEST_FAILURES_2026-12-13.md).

### 10.6 Step 4 closure

Every Step 4 requirement is implemented and verified, automated and live, with switches off and on, except Google staff sign-in (NOT VERIFIED). The institute is back to its original state: all switches off, no policy row. **Step 5 hasn't started** and waits for your approval of this report. Nothing has been committed or deployed, and no payroll work has been done.
