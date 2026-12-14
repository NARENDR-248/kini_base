# HRMS Phase 1, Step 6: Monthly Statements, Month Lock and Teaching Review Access — Completion and Readiness Report

**Date:** 13 December 2026
**Institute and database:** Kini (organization 1), local `talentspheredb9`. The remote `TalentSphereDB` was never contacted.
**Approval:** your Step 6 approval of 13 December 2026 (decisions S1–S8, requirements 1–10), plus your approvals of four backend restarts, the refusal-only November 2026 lock test and the role-default permission fix.
**Status:** **Closed: approved by you on 13 December 2026.** The successful lock cycle is accepted as covered by automated tests. The live MySQL check of the one-active-snapshot rule and the per-month write lock is carried into the Phase 2 prerequisites (§16).

One item is still open: the **successful** lock → unlock → relock test on a live database (S6).
- It can't run on Kini without locking real staff's month.
- With your approval it was attempted on Test Institute B, but that institute's trial subscription expired on 10 December, so the server refused every change (402 SUBSCRIPTION_INACTIVE). **Nothing was written.**
- Everything temporary was reverted and verified (§15).
- Neither test institute can run it without changing subscription data, which would trigger billing emails. **The successful cycle is covered by automated tests only.**

**Unchanged throughout:**
- **Still off:** daily processing for Kini and all three Step 4 security switches.
- **Not finalized or locked:** no real employee's attendance month.
- **Not started:** Phase 2, salary and payroll work.
- **Not done:** no commits and no deployment.
- **No real data changed:** no real employee or student record was modified, and no emails, SMS or OTPs were sent.

---

## 1. Features implemented and still pending

### Implemented

| Area | What was delivered |
|---|---|
| Teaching-review security (S8) | The 6 teaching-review endpoints now use the staff attendance access rule. Only the institute admin and HR with Attendance can use them: View to read, Edit to decide. Nobody can review their own records, and other institutes are isolated. |
| Monthly statements | One statement per staff member per month. It gives day counts, worked, late and early-leave minutes, incomplete days, holidays, weekly offs, provisional paid and unpaid leave, base and provisional payable days, and a reason for every day. |
| Day origins | Preview, Saved, HR override, Live, Upcoming and Undecided. Future days are never absent. Days without a joining date are undecided, never absent. |
| Mentor workload | Teaching is shown next to office attendance: scheduled, held, verified, missed and cancelled classes, pending reviews, and scheduled and credited minutes. Teaching is never added to office time or payable days. S4-A applies to teaching-only mentors. |
| Finalize | HR with Attendance Edit, or the institute admin. Idempotent; HR overrides are kept; nothing is saved for staff without a joining date. The admin can also choose staff and recompute. |
| Lock | Institute admin only. Six checks must pass. The snapshots, the lock and the audit event are written in one transaction. |
| Unlock and relock | Institute admin only, with a reason of 3–500 characters. Snapshots are kept as superseded. Recompute is available after an unlock, and relocking saves version 2 and up. |
| Snapshots | Immutable and versioned. Each holds the totals, policy, rule version, full day list, teaching figures and a SHA-256 hash. At most one active snapshot per institute, staff member and month. |
| Audit | An append-only history of Finalize, Lock, Unlock and Export: actor, role, institute, time, reason and version. |
| Locked-month protection | Raw HR marks and edits, overrides, finalize, recompute and teaching-review decisions are refused (409 MONTH_LOCKED). A per-month gate serializes writers against the lock. |
| CSV export | Same permissions and institute scope as the screen. Guarded against formula injection. No salary columns. |
| Frontend | A Monthly Statements view on the HR and institute attendance pages, with the month picker, search, role, shift and status filters, summary cards, table, detail, finalize, lock and unlock dialogs, history and CSV. Staff see their own statement on the employee and mentor attendance pages. Desktop and mobile layouts. |
| Fixes found while verifying | See §14: joining-date handling, scheduled-day count, shared dialog layering and width, the Late card, and the role-default permission mismatch. |

### Still pending

| Item | Where it belongs |
|---|---|
| Live **successful** lock → unlock → relock cycle on a real database | Attempted on Test Institute B and blocked by its expired subscription (§15). Covered by automated tests only. |
| Joining dates for 9 real Kini staff (and the 3 QA staff) | HR data entry. Until it's done, Kini's months can't be locked. |
| Turning on daily processing | Institute-admin decision; kept off as instructed |
| Refusing to unlock a month that payroll has used | Phase 2 requirement (documented, not built) |
| Final paid and unpaid leave rules | Phase 3; statements say "provisional" |
| Teaching pay rates, salary, payroll, payslips | Later phases; not started |
| Root causes of the tracked frontend test failures | Separate tracking (§11) |

## 2. Decisions S1–S8: final status

| Decision | Approved | Status | Evidence |
|---|---|---|---|
| **S1** Immutable statement snapshots | Yes | **Done** | `AttendanceMonthStatements` with versioning and a unique active key. Locked statements show the snapshot, plus a "Changed after the lock" list (§5). |
| **S2** Block locking while attendance is incomplete (Option A) | Option A | **Done** | Lock checks NO_INCOMPLETE and ALL_DAYS_SAVED (§4). |
| **S3** Unlock by institute admin only, with a reason (Option A) | Option A | **Done** | HR, mentor and student refused, live and in tests. A reason is required, and it is stored in the audit event only. |
| **S4** Day-based attendance for teaching-only mentors, teaching reported separately (Option A) | Option A | **Done** | A verified class makes the day present; classes missed or not verified make it absent; a day with no class isn't counted; a pending review keeps the day pending and blocks the lock (§8). |
| **S5** Refuse raw attendance changes in locked months | Yes | **Done** | 409 MONTH_LOCKED on every writer, serialized by the month gate (§6). |
| **S6** QA-only live lock test, after you confirm the month | Conditional | **Partly done** | The approved refusal-only test (Kini, November 2026) ran and was correctly refused, with nothing written. The successful cycle was attempted on Test Institute B and blocked by its expired subscription; nothing was written (§15). |
| **S7** Paid and unpaid leave provisional until Phase 3 | Yes | **Done** | Leave is split and labelled provisional on screen, in the explanation and in the CSV. |
| **S8** Teaching-review authorization first | Yes | **Done** | Built first. 23 tests, plus live checks T1 (§7). |

## 3. Monthly attendance calculation

**How a statement is built:**
1. **Each day** comes from the existing work calendar and `AttendanceRuleEngine`, in this order: not employed → holiday → weekly off → leave → punches. Saved days (finalized, or HR overrides) win over a fresh evaluation.
2. **Totals** come from `MonthlyAttendanceCalculator`.
3. **Payable days:**
   - base payable = present + late + ½ × half days + paid leave + paid weekly offs + paid holidays;
   - minus the late deduction ("N lates = ½ day");
   - minus the sandwich deduction (if the rule is on).

**Origin of each day:**

| Origin | Meaning |
|---|---|
| Saved | Saved by daily processing or month finalization |
| HR override | Set by HR with a reason |
| Preview | Worked out now; not saved |
| Live | Today |
| Upcoming | A future day: never absent, never counted |
| Undecided | No joining date: never absent, unpaid, blocks the lock |

**Verified by:**

| Check | Result |
|---|---|
| Worked example (test, March 2027, nothing saved) | 23 scheduled days: 1 present, 1 late (20 min), 1 half day, 20 absent; 8 paid weekly offs. Base = 1 + 1 + 0.5 + 8 = **10.5**; with the late and sandwich rules off, payable = **10.5**. Every day reads "(preview, not saved yet)". |
| Lates rule (test) | 3 late days with "3 lates = ½ day" → "−0.5" with its explanation line |
| Sandwich rule (test) | Weekends between final absences lose their pay; each deduction is listed |
| Leave split (test) | Paid and unpaid leave counted separately, both marked provisional |
| Policy change after lock (test) | A locked statement keeps the policy saved in its snapshot |
| Future days (test and live O3) | Upcoming, never absent |
| Missing joining date (test and live) | The QA mentor's November: 21 scheduled days, 9 weekly offs, 0 absent, 0 payable; every day explained |
| Real staff with leave or incomplete punches (live R3) | Employee 1's 3 approved leave days and employees 1 and 7's incomplete punches show correctly. Shown only as a preview; nothing saved. |

## 4. Month finalization, locking, unlocking and relocking

**Finalize:**
- Refused while the month is locked (MONTH_LOCKED), or before the month and every shift cut-off have ended (MONTH_NOT_ENDED).
- Saves every unsaved day with the daily rules. HR overrides are never changed.
- Idempotent.
- Recompute is admin-only.

**Lock: six checks, all required:**

| Code | Check |
|---|---|
| NOT_LOCKED | The month isn't already locked |
| MONTH_ENDED | The month has ended and every shift cut-off has passed |
| EMPLOYMENT_RESOLVED | No active staff member lacks a joining date, and nobody inactive with attendance lacks an exit date |
| ALL_DAYS_SAVED | Every staff day is saved |
| NO_INCOMPLETE | No incomplete days |
| NO_PENDING_TEACHING | No teaching reviews pending |

**Unlock:** the active snapshots become superseded, the lock is removed, and an Unlock event is written. **Relock** saves version + 1.

| Verification | How | Result |
|---|---|---|
| Finalize rules: idempotent, overrides kept, chosen staff, recompute admin-only, running month refused | Tests; live W1–W5 | Pass |
| Finalize never saves days for staff without a joining date | Live W3 (0 saved, 90 skipped); test | Pass |
| Lock admin-only; each precondition | Tests; live W1, R2 | Pass |
| Lock refused on Kini November 2026 (approved S6 refusal test) | Admin's browser session: Lock button disabled; POST → **409 LOCK_PRECONDITIONS** (EMPLOYMENT_RESOLVED: 12 staff; ALL_DAYS_SAVED: 420 days) | Pass; 0 rows written |
| Lock → snapshot → unlock (reason) → recompute → relock v2 | Automated tests (in-memory database) | Pass |
| A second concurrent lock | Unique index → ALREADY_LOCKED (test) | Pass |
| **Same cycle on MySQL** | Attempted on Test Institute B: the admin signed in, the overview showed only the test staff member with every check passing except ALL_DAYS_SAVED, and then every write was refused 402 SUBSCRIPTION_INACTIVE (§15) | Not completed |

## 5. Snapshots and audit history

**Each snapshot stores:**
- every count and minute;
- the teaching figures;
- base, deductions and payable days;
- the rule version;
- the policy (JSON);
- the full day list (JSON);
- a SHA-256 hash of the days;
- who locked it, and when.

**Database (verified live):**
- Unique (Org, Employee, Year, Month, Version).
- Unique (Org, Employee, Year, Month, ActiveKey). ActiveKey is `true` while active and `NULL` once superseded, so only one active version can exist.
- Foreign key to `Employees` with restrict.

**No update or delete path:**
- There is no API that updates a snapshot's figures or deletes any event. The only change ever made to a snapshot is marking it superseded at unlock.
- Events are append-only through the application. There are no database triggers (0 triggers in the schema, as approved).

| Verification | Result |
|---|---|
| Snapshot contents; snapshot vs a later policy change; "Changed after the lock" list without altering the snapshot (tests) | Pass |
| Unlock keeps v1 as superseded; relock creates v2; only one active (tests) | Pass |
| Unlock event records actor, role, institute, time, reason and version (test) | Pass |
| History endpoint and dialog: permissions (live R6, screenshot 03) | Pass |
| Finalize and Export events written with the HR actor (live W5, C1) | Pass; removed in clean-up |

## 6. Locked-month protection

**Refused in a locked month (409 MONTH_LOCKED):**
- HR raw marks and edits;
- HR overrides;
- finalize and recompute;
- the daily finalizer;
- teaching-review decisions on sessions, corrections and work.

The existing holiday, shift and weekly-off lock protections are unchanged.

**Concurrency:** one gate per institute and month (MySQL `GET_LOCK`). Every writer and the lock or unlock run inside it, and a writer re-checks the lock once inside, so it can't slip past. A gate wait over 15 s returns 409 MONTH_BUSY.

**Verified by tests:**
- HR mark and edit → 409 in a locked month;
- teaching review → 409;
- finalize and override → 409;
- gate serialization (a write queued behind a lock is refused afterwards).

**Limitation:** a process that writes to the database directly, outside the application, bypasses the gate (§13).

## 7. Teaching-review authorization (S8)

| Endpoint | Before | Now |
|---|---|---|
| `GET overview`, `GET mentor-day`, `GET review-queue` | LiveClass permission (mentors included) | Institute admin; HR with Attendance View |
| `PUT sessions/{id}/review`, `PUT corrections/{id}/review`, `PUT work/{id}/review` | LiveClass Edit | Institute admin; HR with Attendance Edit. Own record → 403 OWN_RECORD. Locked month → 409. |
| Mentors' own `my/*` endpoints, scheduling, class completion, student attendance | — | Unchanged |

**Results:**
- **Tests:** 23 pass. They cover endpoint attributes, mentors' own endpoints unchanged, allowed and refused roles, review of own records refused, other institutes isolated, and HR and admin reviews.
- **Live T1:** the review queue refused the mentor and HR without Attendance, and allowed HR with Attendance. The mentor's own work endpoint was unchanged.
- No role defaults were changed and no new roles were added.

## 8. Mentor workload

**Shown separately from office attendance:**
- scheduled, held, verified, missed and cancelled classes;
- pending reviews;
- scheduled and credited teaching minutes;
- class completion.

The statement states that teaching hours are never added to office hours or payable days.

**Teaching-only mentors (S4-A):**
- a day with a verified class is present;
- a day whose classes were all missed, rejected or not verified is absent;
- a day with no class isn't counted (No class);
- a class awaiting review keeps the day pending, which blocks the lock.

**Verified by:**
- **Tests:** office mentor with teaching; teaching-only mentor; pending teaching blocking the lock; credited minutes kept apart from office minutes.
- **Live:** S1 and O1, plus screenshots 02 and 06b. The QA mentor's teaching block is present, with 0 classes in November.

No teaching pay rates were added.

## 9. CSV export and permissions

**The export:**
- `GET /api/hr/attendance/month/export` writes one header row and one row per staff member.
- It uses the same filters, permissions and institute scope as the screen.
- No salary columns.
- Any cell starting with `=`, `+`, `-`, `@`, tab or carriage return is prefixed with `'` to block formula injection.

**Who can do what:**

| Endpoint | Institute admin | HR with Attendance | HR without Attendance | Mentor / employee | Student |
|---|---|---|---|---|---|
| `GET /month`, `/month/employee/{id}`, `/month/history`, `/month/export` | ✔ | ✔ (View) | 403 | 403 | 403 |
| `POST /month/finalize` | ✔ (+ recompute) | ✔ (Edit; recompute → 403) | 403 | 403 | 403 |
| `POST /month/lock`, `/month/unlock` | ✔ | 403 | 403 | 403 | 403 |
| `GET /api/EmployeeAttendance/my/month` | — | own | own | own | 403 |

**Other institutes:** a statement returns 404 and finalize returns 400 INVALID_EMPLOYEES. Their staff never appear in lists or the CSV (live X1–X2).

**Verified by:**
- **Live:** C1–C3. The header and rows were right, no cell started with a formula character, and there were no salary columns. The mentor and HR without Attendance were refused.
- **Tests:** CSV injection test, and filter tests.

## 10. Database migration and integrity

**Migration:** `20261213111228_AddHrmsMonthStatements`. SQL copy: [database/hrms_phase1_step6_migration.sql](../database/hrms_phase1_step6_migration.sql).
- **Additive only:** 2 `CREATE TABLE`, 5 `CREATE INDEX` and 1 history insert. No `ALTER`, `DROP`, `UPDATE`, `DELETE` or triggers.
- **Generated offline** in a scratch copy with a dummy connection, so it could never reach the remote database.

| Check | Result |
|---|---|
| Backup before migration | Full `mysqldump` (single transaction, routines, triggers). 144 tables and 3,598 rows, matching the live database table by table. Script guard: local host and `talentspheredb9` only. SHA-256 starts `8c37ae50eb8d29f4`. |
| After migration | 146 tables; both new tables empty; all indexes present |
| **Final integrity check (today, after all testing)** | All 144 original tables: row counts equal the backup (3,598). The only difference is `__efmigrationshistory` 46 → 47. New tables: 0 snapshots, 0 events, 0 locks; 0 day summaries; 0 triggers. Latest migration: `AddHrmsMonthStatements`. |
| Guarded-table checksums | After every live round, `CHECKSUM TABLE` of 14 attendance, employee, permission, leave, class, policy, shift and organization tables, plus real users and sessions: unchanged |
| Restarts | Four, each approved and each after read-only safety checks: no real staff active in the last 30 minutes, no open punches today, no real punch writes. Each left exactly one backend process, with no server errors. |
| Clean-up | Only rows created after a recorded baseline were removed: QA day summaries, QA Finalize and Export events, and QA sessions and login events. One early leftover was found and removed by ID. |

## 11. Full regression results (latest)

**Backend:** **1152 / 1152 pass**, run alone in the scratch copy.
- 1087 before Step 6.
- +23 teaching-review access.
- +32 monthly statements.
- +6 effective permissions.
- +4 permission tests across all modules.

**Frontend:** **53 failed, 1583 passed, 3 skipped** (210 files, 1639 tests), run alone after the backend suite.
- The failing set is **identical to the previous run**: 52 tracked failures failed again, 3 tracked tests now pass, and 1 known timing-dependent test failed (`HrEmployeeBugFixes` search; it passes when run alone).
- No new failure appeared.

**Step 6 frontend tests:** 16, all pass.
- `MonthlyStatements.test.jsx` (12): overview, checklist, filters, role-based buttons, detail, dialogs, history, error states, own statement.
- `EffectivePermissionMerge.test.js` (4).

**Tracked failures** (the 56 from before Step 6, run by run, in [FRONTEND_TEST_FAILURES_2026-12-13.md](FRONTEND_TEST_FAILURES_2026-12-13.md)):
- **No failure is attributable to Step 6 on this evidence:** the failing files render no Step 6 code, and the Step 6 tests pass. That is evidence, not proof.
- Their root causes have not been established.

## 12. Regression tests for the role-default permission fix

**The fix:** `GET /api/Permission/employees/{id}` and its single-module variant now resolve each module in the same order as the backend's authorization check:
1. the employee's own row;
2. else the institute's row for the employee's role;
3. else the global role default;
4. else no access.

Each row carries `source` (`Employee`, `InstituteRole`, `RoleDefault` or `None`). There was no frontend change, and no database change.

| Test | Covers | Result |
|---|---|---|
| `EffectivePermissionCrossModuleTests` (4) | The **real seeded module list (21 modules) and role defaults**. For **every staff role** (Mentor, HR, Employee, HRExecutive, HRRecruiter, OperationAssociate) and **every module × View/Add/Edit/Delete**, the endpoint agrees with `PermissionAuthorizationHandler`: with no saved rows; with partial saved rows and an institute override; and after the admin editor's read-then-save round trip, which used to revoke every default. Also asserts the exact default modules per role. | Pass |
| `EffectiveEmployeePermissionTests` (6) | The order of precedence; another institute's role rows ignored; inactive modules hidden; other-institute employee 404; employee without a user account; single-module endpoint; handler agreement for Mentor and HR | Pass |
| `EffectivePermissionMerge.test.js` (4, frontend) | The frontend merge with the new rows: a mentor with no saved rows gets all 9 defaults; an explicit "off" beats a default; an explicit grant beyond the default is kept; a test documenting the old all-false behaviour | Pass |
| Existing permission suites (`HrPermissionFlow`, permission guards, `FeatureAccessTests`, authorization tests) | No change in behaviour | Pass in the full runs |
| **Live (QA only, after the 4th restart)** | Mentor: Attendance and 8 more modules from the role default. HR NoPerms: Attendance from the default, with its saved Employees "off" kept. QA HR: deliberate Attendance "off" kept. Server decisions unchanged. HR team view and mentor's own statement open in the browser (screenshots 05, 06b). | Pass |

**Affected modules:**
- **Mentors:** Dashboard, Courses, Batches, Attendance, Assessments, Reports, LiveClass, EmployeeProfile, Students.
- **Employees:** the same, without Reports and Students.
- **HR:** 15 modules, including Leave Management, Performance, Resources, Announcements, Settings and Calendar.

**Affected people:**
- 6 real Kini mentors (employees 2, 3, 4, 6, 9 and 10), 7 test-institute staff and QA 18–20. They now see the modules the backend already allowed them.
- Staff with saved permissions see no change.

## 13. Remaining bugs, limitations and security risks

### Limitations

| Item | Impact |
|---|---|
| **Kini can't be locked** while 9 real staff and 3 QA staff have no joining date | Expected and approved. HR must enter joining dates; they are never invented. |
| **No QA institute-admin account** (the fixture's org-admin entries match no account) | Admin-only paths are verified by tests and the one approved live refusal. A live admin cycle needs §15. |
| **Successful lock cycle not run on MySQL** | The unique-index behaviour with a NULL active key and `GET_LOCK` are only exercised against MySQL. The in-memory tests can't prove them. The attempt in §15 was blocked by subscription state. |
| Real staff with joining dates show **preview absences** for past unsaved days (daily processing is off) | Previews only; nothing is saved until finalize |
| Paid leave provisional | Until Phase 3 |
| Payroll unlock rule not built | Phase 2 must refuse an unlock (or require a reversal) once payroll has used a statement |
| On phones, the staff table scrolls sideways inside its card | By design; the page doesn't overflow |
| Pre-existing lint errors on untouched lines of `EmployeeAttendance.jsx` and `MentorAttendance.jsx` | New Step 6 files lint clean |

### Security risks

| Risk | Severity | Note |
|---|---|---|
| A direct database write bypasses the month gate and lock | Medium | Application writes are protected; DB access must stay restricted. No triggers, as approved. |
| Unlock is a single-admin action (reason required, audited) | Low–Medium | Acceptable now. Phase 2 should add the payroll block and possibly a second approver. |
| The role-default fix reveals modules to staff with no saved permissions (6 real mentors) | Low | The access already existed on the server, so nothing was widened. The admin should review those mentors' permissions if narrower access was intended. |
| The permission editor now saves effective values | Low | Saving pins today's defaults for that person; later changes to the role default won't reach them. Same as for staff already saved. |
| CSV leaves the system with personal data | Low | Permission-gated, institute-scoped, audited (Export event), no salary data |

### Known open bugs outside Step 6

- The tracked frontend test failures (§11).
- `TEMPORARY DIAGNOSTIC` logging blocks in `usePermission.js`, `PermissionGuard.jsx` and `EmployeeManagement.jsx` are still in place from earlier work. They were added for a mentor "/unauthorized" report, which the role-default fix most likely explains; they can be removed once that report is confirmed resolved.

## 14. Changes made during verification

1. **Finalize** saves nothing for staff without a joining date. Found live: the first QA run saved 27 weekly-off days; they were removed.
2. **Month view:** for staff without a joining date, unpunched weekly offs and holidays are unpaid and undecided (found live, R3).
3. **Scheduled days:** those weekly offs keep their status, so scheduled days aren't inflated (30 → 21 for the QA mentor). Checked live after the 3rd restart.
4. **Shared dialog** (`SetupUi` `Dialog`): it now renders into `<body>` with explicit widths. Before, it sat under the sidebar and was 1024 px wide, because of the page's stacking context and the theme's `--container-lg`. This also fixes the Step 5 daily-board dialogs.
5. **Late card:** shows "N min in all" only when there are late days.
6. **Role-default permission mismatch:** §12. Found while taking screenshots, fixed at your request, checked live after the 4th restart.

**Screenshots** in [docs/screenshots/step6/](screenshots/step6/), QA records only, November 2026:

| File | Shows |
|---|---|
| `01` | Admin overview filtered to QA: 2 lock checks to resolve, 63 scheduled days |
| `02` | QA mentor statement detail |
| `03` | History dialog |
| `04` | Lock dialog refused |
| `05` | HR team view as QA HR NoPerms |
| `06` | QA HR's own statement |
| `06b` | QA mentor's own statement |
| `07`, `08` | Mobile, 375 px |

## 15. Live lock test on Test Institute B (S6): attempted, blocked by subscription

**Approved by you:** Test Institute B (organization 4), January 2026, using a temporary admin password restored afterwards.

### What ran

| Step | Result |
|---|---|
| Safety checks | No real staff active in the last 30 minutes; no open punches; 0 locks, snapshots, events and saved days |
| Fresh full backup | 146 tables, 3,599 rows; dump and live match table by table |
| Temporary changes | Profile row for employee 16 (joining date 1 January 2026); org 4's original password hash saved, temporary hash set (password kept only in the local fixture file) |
| L0 Admin sign-in | 200, organization 4 |
| A1 January 2026 overview | Only employee 16 in scope. NOT_LOCKED, MONTH_ENDED, EMPLOYMENT_RESOLVED, NO_INCOMPLETE and NO_PENDING_TEACHING pass; ALL_DAYS_SAVED fails, as expected; the admin can't lock yet |
| Every write (finalize, lock, HR mark) | **402 SUBSCRIPTION_INACTIVE**: the institute's Professional trial expired on 10 December 2026. Changes are paused for lapsed institutes (decision D3, `SubscriptionAccessMiddleware`). **Nothing was written.** |

I stopped at that point, as the stop rule requires.

### Clean-up (verified)

- Removed: the temporary profile (1 row). There were no month rows, day summaries, attendance rows or sessions to remove.
- Org 4's original password hash restored, confirmed by comparison. The temporary fixture entry and hash file were deleted.
- Checksums of 17 tables (attendance, month tables, employees, profiles, permissions, role permissions, leave, classes, sessions, policies, shifts, organizations, users, holidays) equal the baseline.
- Row counts of all 146 tables equal the backup taken before the test (3,599).

### Why the cycle can't be completed elsewhere

| Option | Problem |
|---|---|
| Kini | A lock covers the whole institute, so it would lock real staff's month. It also fails EMPLOYMENT_RESOLVED (12 staff without a joining date). |
| Test Institute A (organization 3) | Active subscription, but its Basic plan doesn't include Employee Attendance: the month endpoints return 403 FEATURE_DISABLED. |
| Test Institute B, with its trial reactivated | `SubscriptionExpiryBackgroundService` would send "trial ends in N days" reminder emails and in-app notices to the owner, then expire the trial again. That breaks the no-emails rule and changes billing data. **Not recommended.** |

**Conclusion:**
- The successful lock → snapshot → unlock → recompute → relock path is covered by automated tests (in-memory database) only.
- What's proven live on MySQL: the Step 6 migration's indexes are present (§10); the precondition checks evaluate correctly on real data (Kini November 2026 and Test Institute B January 2026); lock refusals; sign-in and scoping.
- **Not proven live:** the unique active-snapshot index's NULL behaviour and the `GET_LOCK` gate under a real lock. These should be checked in the first real lock, or in a staging copy of the database, before Phase 2 uses snapshots.

## 16. Phase 2 readiness

**Ready:**
- Locked, versioned, hashed statements per staff member and month, recording the policy and rule version used. Payroll can read the active snapshot and must not recompute attendance.
- An append-only audit of finalize, lock, unlock and export.
- Teaching kept separate, with credited minutes and no pay rates.
- Permissions aligned between frontend and backend.

**Before Phase 2 can use real data:**
1. Enter joining dates for Kini's 9 real staff (HR) and decide what happens to the 3 QA staff.
2. Decide when to turn on daily processing (institute admin).
3. Prove the full lock cycle on MySQL, in a staging copy of the database or an institute with an active plan that includes Employee Attendance (§15).
4. Phase 2 design must include the payroll unlock rule.
5. Phase 3 must finalize the paid-leave rules.

**Assessment:** the Step 6 code is complete and tested. **Phase 2 can be designed now.** It shouldn't consume real statements until items 1–3 are done.
