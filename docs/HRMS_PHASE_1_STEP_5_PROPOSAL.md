# HRMS Phase 1, Step 5: Daily Attendance Processing — Proposal for Approval

**Date:** 13 December 2026
**Status:** proposal only. No code, migration or database change has been made for Step 5.
**Plan reference:** [HRMS_PHASE_1_IMPLEMENTATION_PLAN.md](HRMS_PHASE_1_IMPLEMENTATION_PLAN.md), §9 Step 5 ("Finalizer, daily board, incomplete queue"), decisions D4–D6.

## 1. What Step 5 delivers

1. **A daily finalizer.** After each employee's shift cut-off, it writes one status per staff member per day: Present, Late, Half day, Absent, Incomplete, Leave, Weekly off, Holiday, or Not employed.
2. **A daily attendance board** for HR and the institute admin. It shows today live and earlier days as stored, with counts per status and filters.
3. **An incomplete-days queue.** HR can resolve a missing check-out with a recorded override (who, when, why).
4. **Staff day statuses.** HR and mentors see their own daily status in their attendance history.

It changes nothing in the raw attendance records (`EmployeeAttendances`), the existing screens, or the security switches.

## 2. What is reused (not rebuilt)

| Existing piece | Created in | Use in Step 5 |
|---|---|---|
| `AttendanceRuleEngine.Evaluate` | Step 2 | The only place statuses are decided: late (after grace), early leave, half day, incomplete, absent, leave, holiday, weekly off, worked-on-off-day, payable fraction |
| `WorkCalendarService.ResolveAsync` | Steps 2–3 | Shift, holiday, weekly off and joining/exit dates per employee per day |
| `AttendanceDaySummaries` table | Step 2 (applied, empty) | Stored daily statuses; unique per institute, employee and date |
| `AttendanceMonthLocks` table | Step 2 (applied, empty) | Respected: a locked month is never recomputed (locking itself is Step 6) |
| `AttendancePolicies` | Step 2 | Grace for missed check-out (default 120 min), incomplete payable rule, paid holidays and weekly offs |
| Shift recorded at check-in | Step 4 | The shift in force at check-in wins over a later reassignment |
| `LeaveRequests` (Approved) | Existing | An approved leave covering the day → Leave |
| `StaffTodayService` | Step 4 | Today's live status on the board uses the same inputs |

## 3. Proposed database changes (need your approval)

**No new tables.** Both tables Step 5 needs already exist and are empty.

| # | Change | Why | Required? |
|---|---|---|---|
| S1 | `AttendancePolicies.DailyProcessingFrom` `DATE NULL` | Per-institute start date for automatic daily processing. **Null = off**, so nothing runs until the admin sets a date. It also stops the finalizer marking every day before the institute's set-up as Absent. | **Yes** |
| S2 | `AttendanceDaySummaries.OverrideAtUtc` `DATETIME(6) NULL` | When an HR override was made. Today only who and why are stored. | Recommended |

- **One additive migration** (`AddHrmsDailyProcessing`): two nullable columns. Nothing is dropped, renamed or rewritten, and the `Down` removes only these two columns.
- **Applied only with your approval, after a database backup**, then a backend restart (which also needs your approval).
- **No backfill.** Existing rows are untouched, and null means the feature is off.

## 4. How processing works

1. **Cut-off:** an employee's day closes at **shift end + missed-check-out grace** (policy, default 120 minutes) in IST. For Kini's "general" shift that is 18:30 + 2 h = **20:30**.
2. **Finalizer:** a background job runs every 5 minutes. For each institute with `DailyProcessingFrom` set, it finalizes every employee whose cut-off has passed and who has no final summary for that day.
3. **Catch-up:** after downtime it fills in missed days, up to 7 days back and never before `DailyProcessingFrom`. Running it twice gives the same result (an upsert on the unique index).
4. **Never overwritten:** HR overrides, and days in a locked month.
5. **Today:** shown live on the board (Pending, Present, Late…) and not stored until the cut-off.
6. **Raw records:** `EmployeeAttendances` is read, never written. Absent days exist only as summaries.

**Your scenarios mapped to the engine:**

| Scenario | Stored status |
|---|---|
| Normal check-in and check-out | Present |
| Check-in after shift start + grace | Late (with minutes) |
| Worked less than the half-day minimum | Half day |
| No check-in on a scheduled day | Absent |
| Check-in, no check-out by the cut-off | Incomplete (not payable until resolved, policy D5-A) |
| Approved leave covering the day | Leave |
| Configured weekly off (Saturday, Sunday) | Weekly off. A punch on that day is kept and flagged "worked on off day" (D3-A). |
| Institute holiday | Holiday (same rule for punches) |
| Before joining or after exit | Not employed |

## 5. Backend scope

| Component | Responsibility |
|---|---|
| `AttendanceSummaryService` | Builds engine inputs for an institute and date range (calendar, recorded shift, punches, approved leave, attendance mode), evaluates, and upserts summaries. Skips overrides and locked months. |
| `DailyAttendanceFinalizer` (background job) | Every 5 minutes: cut-off check and catch-up, as in §4. Errors are logged per institute; one bad institute doesn't stop the others. |
| `GET /api/hr/attendance/daily?date=&status=&departmentId=&search=` | Board rows and counts per status. Today is live; other days are stored. `Attendance:View`. |
| `GET /api/hr/attendance/incomplete?from=&to=` | Incomplete-days queue. `Attendance:View`. |
| `POST /api/hr/attendance/days/{id}/override` | Set status and payable fraction, reason required. `Attendance:Edit`. Refused for your own record, for a locked month, and across institutes. |
| `POST /api/hr/attendance/days/recompute` | Institute admin only. Recomputes a date range (at most 62 days), optionally for chosen employees; skips overrides and locks. |
| `GET /api/EmployeeAttendance/my/days?from=&to=` | Staff see their own statuses (HR, Mentor). |

**Unchanged:**
- **The 6:15 PM `IsLateCheckout` job** keeps running, because existing screens use its flag. The plan's "replace" is deferred until those screens move to summaries.
- **Workload engine, student attendance and the Step 4 security switches:** not touched.

## 6. Frontend scope

| Screen | Who | Notes |
|---|---|---|
| **Daily board** (new tab, "Daily", on the existing HR attendance page and the admin's employee attendance view) | HR with `Attendance:View`, institute admin | Date picker; status counts as cards; table with name, shift, check-in and check-out, worked time, late minutes and status badge; Live / Provisional / Final tag; filters; loading, empty and error states; responsive |
| **Incomplete queue** (on the same page) | HR with `Attendance:Edit`, institute admin | List with a Resolve dialog (status, reason) |
| **My attendance** (HR and mentor) | Own record | A status badge per day from `my/days`, next to the existing punch times |
| **Policy tab** | Institute admin | "Daily processing from" date field (off when empty) |

Existing pages keep working; the new data is added alongside.

## 7. Decisions for you

| # | Question | Recommendation |
|---|---|---|
| Q1 | Approve the schema (S1 required, S2 recommended)? | Approve both |
| Q2 | Start date for Kini | Off until the checkpoint passes, then the date you choose (for example the day after review). Earlier days stay without statuses unless recomputed on request. |
| Q3 | Checkpoint C ("one full day finalized") | Run the recompute for **QA employees only** (17, 18, 19) for a past day, then review the board. Writing statuses for real staff waits for your go-ahead. |
| Q4 | Keep the 6:15 PM job for now | Yes; nothing changes for existing screens |
| Q5 | Leave pay until Phase 3 | All approved leave is treated as paid, except a type named "Unpaid" or "LOP" |
| Q6 | Reminders to staff for a missing check-out | **Not in Step 5.** In-app reminders reach real staff, so they're better as a separate, switchable item. |

## 8. Testing

- **Service tests (EF InMemory):** cut-off per shift (before, exactly at, after); idempotence (run twice); catch-up after a gap and never before the start date; leave, holiday and weekly-off precedence; a punch on a weekly off; incomplete; joining and exit days; the shift recorded at check-in versus a later reassignment; overrides and locked months never overwritten; cross-institute isolation; IST midnight boundary.
- **Endpoint tests:** permissions (view, edit, admin-only recompute, own-record override refused), validation, and 404 across institutes.
- **Frontend tests:** board states, filters, the override dialog, and the status badges.
- **Live (Kini, QA accounts only):** recompute a past day for the QA employees, check every status on the board, override an incomplete day, then remove the QA summaries.
- **Regression:** full backend suite; frontend build and lint; the frontend suite compared with the separately tracked 55 failures.

## 9. Risks

| Risk | Mitigation |
|---|---|
| A flood of "Absent" for days before set-up | Start date (S1); off by default |
| Real staff see "Late" or "Absent" | Shown only on the board and in their own history; no notifications; enabled by your chosen date |
| Finalizer runs twice or overlaps a restart | Unique index plus upsert; overrides and locks skipped |
| Missing joining dates (2 of 15 Kini staff have one) | Treated as employed (current rule). HR can fill dates in the existing profile. |
| Midnight and time-zone errors | IST everywhere (`DateTimeService`); boundary tests |

## 10. Not in Step 5

Monthly statement, month lock, mentor month view and CSV (Step 6); the correction workflow and audit history (Phase 2); leave balances (Phase 3); payroll (Phases 5–6); staff reminders; commits and deployment.
