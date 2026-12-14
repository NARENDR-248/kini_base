# Frontend test failures (run of 13 December 2026)

**Status: open, cause NOT established.** These are recorded separately from the HRMS Step 4 report, as you asked. They are **not** classified as pre-existing: that needs a baseline run of the same tests without the Step 4 changes, which hasn't been done.

## The run

- **Command:** `npx vitest run` in `frontend/`, after the Step 4 maintenance window (backend and frontend running locally).
- **Totals:** 1614 tests: 1555 passed, 3 skipped, 56 failed in 23 files.
- **Already fixed:** 1 failure in `MentorAttendanceFeedback.test.jsx`, caused by the Step 4 mentor fix (Check In now waits for today's attendance to load). The test was updated and passes.
- **Remaining:** **55 failures in 22 files**, listed below.

## What is and isn't known

| Evidence | Finding |
|---|---|
| Step 4 page code | None of these files imports the Step 4 pages or components (mentor attendance, the staff notice, attendance setup, `attendanceSetupApi`, `studentSession`). |
| `apiClient` | Step 4 changed it (the device header on staff sign-in and attendance paths). 9 of these files import it: AssessmentIntegration, HrBatchDetails, HrCalendarIntegration, HrEmployeeActions, HrEmployeeBugFixes, HrEmployeeLeavesTab, HrLeaveManagementRegression, Login, PublicEnrollmentApi. No failure message mentions device or session code. |
| Kind of failure | Mostly missing page text or roles, incomplete mocks, or a snapshot. These fit page changes made outside Step 4, but **that is not proven**. |
| Baseline | **Not run.** The working tree has a large amount of other uncommitted work, so the committed version is not a fair baseline. |

**To establish the cause:** run these 22 files with only the Step 4 frontend changes reverted, in a separate copy of the working tree, and compare. Any test that then passes is a Step 4 regression; the rest predate it.

## Failures by file

### `tests/component/AssessmentIntegration.test.jsx` (1)

| Test | First error |
|---|---|
| Assessment API integration > edits and reorders existing questions without replacing their backend IDs | Error: expect(element).toHaveValue(Original) |

### `tests/component/AttendanceDateSearch.test.jsx` (1)

| Test | First error |
|---|---|
| finds attendance by ISO date and the displayed month-name date | TestingLibraryElementError: Unable to find an element with the text: Asha Rao. This could be because the text is broken up by multiple elements. In this case, you can pro |

### `tests/component/GuestUpiCheckout.test.jsx` (4)

| Test | First error |
|---|---|
| creates a guest application, loads institute UPI details, and submits proof without marking it verified | Error: [vitest] No "isYoupiPaymentMode" export is defined on the "@shared/services/upiPaymentService" mock. Did you forget to return it from "vi.mock"? |
| keeps the creation idempotency key when retrying a lost response | Error: [vitest] No "isYoupiPaymentMode" export is defined on the "@shared/services/upiPaymentService" mock. Did you forget to return it from "vi.mock"? |
| reopens status with a fragment token and supports rejected proof correction with a new key | Error: [vitest] No "isYoupiPaymentMode" export is defined on the "@shared/services/upiPaymentService" mock. Did you forget to return it from "vi.mock"? |
| continues checking approval until password setup makes the account ready | Error: [vitest] No "isYoupiPaymentMode" export is defined on the "@shared/services/upiPaymentService" mock. Did you forget to return it from "vi.mock"? |

### `tests/component/HrBatchDetails.test.jsx` (1)

| Test | First error |
|---|---|
| opens the correct backend ID for AL&ML 1 | TestingLibraryElementError: Unable to find role="heading" and name "AL&ML 1" |

### `tests/component/HrCalendarIntegration.test.jsx` (2)

| Test | First error |
|---|---|
| reads details, edits and deletes with a refresh after each mutation | TestingLibraryElementError: Unable to find an accessible element with the role "button" and name "Save" |
| creates through the documented DTO and reloads endpoint data | TestingLibraryElementError: Unable to find a label with the text of: /^Start Date Time/ |

### `tests/component/HrEmployeeActions.test.jsx` (1)

| Test | First error |
|---|---|
| opens Change Status and submits the numeric directory ID for 42 | TestingLibraryElementError: Unable to find role="button" and name "Test Mentor" |

### `tests/component/HrEmployeeBugFixes.test.jsx` (1)

| Test | First error |
|---|---|
| prefills Edit from the saved directory record when HR only supplies a display name | TestingLibraryElementError: Unable to find role="button" and name "Test Mentor" |

### `tests/component/HrEmployeeLeavesTab.test.jsx` (5)

| Test | First error |
|---|---|
| shows EMP-009 internal-ID leaves and filtered KPIs without the broken request | TestingLibraryElementError: Unable to find role="heading" and name "Selected Mentor" |
| does not carry employee A leaves into employee B | TestingLibraryElementError: Unable to find role="heading" and name "Selected Mentor" |
| distinguishes successful empty data from request errors | TestingLibraryElementError: Unable to find role="heading" and name "Selected Mentor" |
| keeps HTTP 403 as an error with retry | TestingLibraryElementError: Unable to find role="heading" and name "Selected Mentor" |
| keeps HTTP 500 as an error with retry | TestingLibraryElementError: Unable to find role="heading" and name "Selected Mentor" |

### `tests/component/HrLeaveManagementRegression.test.jsx` (1)

| Test | First error |
|---|---|
| resolves the directory ID for Balance when the public employee code returns 404 | TestingLibraryElementError: Unable to find an element with the text: 8. This could be because the text is broken up by multiple elements. In this case, you can provide a  |

### `tests/component/LandingPage.test.jsx` (1)

| Test | First error |
|---|---|
| Landing page — popular courses > shows an error with a working retry | TestingLibraryElementError: Unable to find an element with the text: Courses are unavailable right now. This could be because the text is broken up by multiple elements.  |

### `tests/component/Login.test.jsx` (2)

| Test | First error |
|---|---|
| Login component > renders the login surface and key controls | TestingLibraryElementError: Unable to find an accessible element with the role "img" and name `/kini edx hub logo/i` |
| Login component > captures the initial render snapshot | Error: Snapshot `Login component > captures the initial render snapshot 1` mismatched |

### `tests/component/MentorActions.test.jsx` (2)

| Test | First error |
|---|---|
| closes the actions menu after an action, outside click, and Escape | TestingLibraryElementError: Unable to find an accessible element with the role "button" and name "More mentor actions" |
| dispatches Manage Schedule separately from selecting the Schedule tab | TestingLibraryElementError: Unable to find an accessible element with the role "button" and name "Manage schedule" |

### `tests/component/MentorWorkspace.test.jsx` (1)

| Test | First error |
|---|---|
| selects with a click and moves the selection with the arrow keys | AssertionError: expected last "vi.fn()" call to have been called with [ 2 ] |

### `tests/component/NotificationDropdown.test.jsx` (1)

| Test | First error |
|---|---|
| closes on outside pointer input without consuming the clicked action, and preserves inside and bell interactions | TestingLibraryElementError: Unable to find an accessible element with the role "button" and name "Outside action" |

### `tests/component/OrganizationCourseCodes.test.jsx` (9)

| Test | First error |
|---|---|
| Organization course codes > maps API codes into a dedicated column, handles missing codes and reloads | TestingLibraryElementError: Unable to find role="columnheader" and name "Course Code" |
| Organization course codes > supports exact, partial and case-insensitive code search while retaining name/category search | TestingLibraryElementError: Unable to find an element with the text: WEB-101. This could be because the text is broken up by multiple elements. In this case, you can prov |
| Organization course codes > preserves row mapping across pagination, category/status filters and module-free tables | TestingLibraryElementError: Unable to find an element with the text: WEB-101. This could be because the text is broken up by multiple elements. In this case, you can prov |
| Course bulk actions > shows actions for selected rows, supports select/deselect all and clearing | TestingLibraryElementError: Unable to find an element with the text: WEB-101. This could be because the text is broken up by multiple elements. In this case, you can prov |
| Course bulk actions > sends complete course data for status updates and reloads after success | TestingLibraryElementError: Unable to find an element with the text: WEB-101. This could be because the text is broken up by multiple elements. In this case, you can prov |
| Course bulk actions > reports partial failures accurately and retains failed courses for retry | TestingLibraryElementError: Unable to find an element with the text: WEB-101. This could be because the text is broken up by multiple elements. In this case, you can prov |
| Course bulk actions > clears selection when changing search, filters or pages | TestingLibraryElementError: Unable to find an element with the text: WEB-101. This could be because the text is broken up by multiple elements. In this case, you can prov |
| Course bulk actions > does not update a course when its detail request is unauthorized | TestingLibraryElementError: Unable to find an element with the text: WEB-101. This could be because the text is broken up by multiple elements. In this case, you can prov |
| Course bulk actions > confirms existing bulk deletion and reports partial failures | TestingLibraryElementError: Unable to find an element with the text: WEB-101. This could be because the text is broken up by multiple elements. In this case, you can prov |

### `tests/component/OrganizationDiscard.test.jsx` (1)

| Test | First error |
|---|---|
| X and Escape keep unsaved mentor data; discard closes the form | TestingLibraryElementError: Unable to find an accessible element with the role "button" and name "Close" |

### `tests/component/OrgDashboardPanels.test.jsx` (1)

| Test | First error |
|---|---|
| renders the hero with the user name, date chip and working actions | TestingLibraryElementError: Unable to find an accessible element with the role "button" and name `/Create Course/` |

### `tests/component/PublicEnrollmentApi.test.js` (8)

| Test | First error |
|---|---|
| public enrollment API > creates enrollments anonymously and never sends an amount or organization | TypeError: Cannot read properties of undefined (reading 'create') |
| public enrollment API > sends the enrollment token as a header, not a JWT | TypeError: Cannot read properties of undefined (reading 'status') |
| public enrollment API > uploads payment proof as multipart with UTR, date and screenshot | TypeError: Cannot read properties of undefined (reading 'submitPayment') |
| public enrollment API > sends the password setup token in the body | TypeError: Cannot read properties of undefined (reading 'passwordSetupComplete') |
| public enrollment API > organization verify always confirms the bank check | TypeError: Cannot read properties of undefined (reading 'verifyPayment') |
| standard response envelope > unwraps { success, message, data } responses | TypeError: Cannot read properties of undefined (reading 'status') |
| standard response envelope > maps paged envelopes to data + totalRecords | TypeError: Cannot read properties of undefined (reading 'payments') |
| standard response envelope > keeps the envelope message for actions the UI reports | TypeError: Cannot read properties of undefined (reading 'approve') |

### `tests/component/PublicEnrollmentFlow.test.jsx` (3)

| Test | First error |
|---|---|
| allows guests into UPI payment without sign-in and preserves details going back | TestingLibraryElementError: Unable to find an element with the text: UPI payment. This could be because the text is broken up by multiple elements. In this case, you can  |
| lets signed-in students continue to the existing UPI step | TestingLibraryElementError: Unable to find an element with the text: UPI payment. This could be because the text is broken up by multiple elements. In this case, you can  |
| resumes the payment step after student sign-in using the saved course and details | Error: [vitest] No "isYoupiPaymentMode" export is defined on the "@shared/services/upiPaymentService" mock. Did you forget to return it from "vi.mock"? |

### `tests/component/sessionLifecycle.test.js` (1)

| Test | First error |
|---|---|
| deriveSessionStatus > returns completed after the end time | AssertionError: expected 'scheduled' to be 'completed' // Object.is equality |

### `tests/component/StudentAttendance.test.jsx` (5)

| Test | First error |
|---|---|
| checks in to the authenticated student live class and refreshes authoritative attendance | TestingLibraryElementError: Unable to find role="button" and name "Check In" |
| checks out of an active class and refreshes the server state | TestingLibraryElementError: Unable to find role="button" and name "Check Out" |
| downloads a valid empty week report and keeps period tabs dimensionally consistent | AssertionError: expected '' to contain 'h-10' |
| shows unavailable values on server failure and loads real data on Retry | Error: expect(element).not.toBeInTheDocument() |
| shows nested live-class attendance in the correct week and counts each class once | AssertionError: expected [ <span …(1)></span>, …(5) ] to have a length of 2 but got 6 |

### `tests/component/StudentProfilePaymentsFallback.test.jsx` (3)

| Test | First error |
|---|---|
| falls back to payment history when the invoice list is empty, instead of surfacing the students/{id}/payments 404 | TestingLibraryElementError: Unable to find an element with the text: INV-1. This could be because the text is broken up by multiple elements. In this case, you can provid |
| shows an honest empty state (not the old 404 error) when the student genuinely has no payment records anywhere | AssertionError: expected "vi.fn()" to be called once with arguments: [ '5' ] |
| only requests each student sub-resource once per mount and always with the route's real studentId, never batch/course/org ids | TestingLibraryElementError: Found multiple elements with the text: INV-9 |

## Later run: Step 5 final verification (13 December 2026, 13:37)

Full suite: 208 files, 1623 tests. **58 failed**, 1562 passed, 3 skipped.

- **All 55 failures listed above failed again.** None were fixed and none were added to that list.
- **3 failed that are not listed above:**

| File | Test | First error |
|---|---|---|
| `HrEmployeeBugFixes.test.jsx` | searches across every server page before applying client pagination | Unable to find role="button" and name "HR Person" |
| `HrEmployeeBugFixes.test.jsx` | searches names and roles even if the backend ignores search: HR Person | expected document not to contain element |
| `StudentEditReturn.test.jsx` | closing an edit opened from the Student Profile returns to that profile | Unable to find `[data-testid="student-form"]` |

- **These 3 pass when run alone.** All 19 tests in the two files pass, including the listed `HrEmployeeBugFixes` failure "prefills Edit…".
- **They don't involve Step 5:** neither file imports Step 5 code.
- **They ran under load:** the full run took 13 minutes while the backend suite ran at the same time.
- **Likely cause:** timing under load, which is not proven.
- **Also not proven:** some of the 55 listed failures may be timing failures too.

## Third run: after the HR attendance security fix (13 December 2026, run alone)

**Conditions:** full suite with nothing else running. No frontend code changed since the second run; only the backend changed.

**Result:** 208 files, 1623 tests: **56 failed**, 1564 passed, 3 skipped. Duration 646 s.

**Compared with the second run (58 failed):**
- **3 passed this time:**
  - `HrEmployeeActions` › opens Change Status… (one of the 55 listed above);
  - `HrEmployeeBugFixes` › searches names and roles…;
  - `StudentEditReturn` › closing an edit….
- **1 failed for the first time:** `HrAddEmployeeModal` › *POSTs through the existing module service and refreshes the table and summary on success* ("Unable to find role=button Ada Lovelace").
- **The other 55 match by name.**

**Compared with the 55 listed above:** 54 failed again and 1 passed. The 2 others are `HrEmployeeBugFixes` › searches across every server page… (also in the second run) and the new `HrAddEmployeeModal` one.

**Run alone,** the four files whose results changed (`HrAddEmployeeModal`, `HrEmployeeBugFixes`, `HrEmployeeActions`, `StudentEditReturn`) pass completely: 47 of 47. None of them imports Step 5 code.

**Reading:**
- The same code gives different results from run to run.
- At least these 5 tests are timing-dependent under the full suite.
- Whether the other listed failures are real or also timing-related is **not established**. No root cause is assumed.

## Fourth run: after Step 6 (monthly statements), 13 December 2026, run alone

**Conditions:** the full suite ran after the backend suite finished, with nothing else running. Step 6 added `src/features/attendance-monthly/`, `monthlyAttendanceApi`, the monthly views on the HR, organization, employee and mentor attendance pages, and `tests/component/MonthlyStatements.test.jsx` (12 tests).

**Result:** 209 files, 1635 tests: **55 failed**, 1577 passed, 3 skipped.

**Compared with the third run (56 failed):**
- **53 of the 55 listed tests failed again.**
- **2 listed tests passed:** `HrEmployeeActions` › opens Change Status… and `HrEmployeeBugFixes` › prefills Edit….
- **2 unlisted tests failed:** `HrAddEmployeeModal` › POSTs through the existing module service… and `HrEmployeeBugFixes` › searches across every server page…. Both are among the timing-dependent tests recorded in the second and third runs.
- **All 12 new Step 6 tests passed.**

**Run alone:** `HrAddEmployeeModal`, `HrEmployeeBugFixes` and `HrEmployeeActions` passed 44 of 44, twice. None of these tests renders a component that imports Step 6 code (checked by import search).

**Reading:** no failure is attributable to Step 6 on this evidence. The causes of the 53 remaining listed failures are still not established.

## Fifth run: after the Step 6 dialog fix, 13 December 2026, run alone

**Change since the fourth run:** the shared `SetupUi` `Dialog` now renders into `<body>` with explicit widths, and one hint on the monthly Late card is conditional.

**Result:** 209 files, 1635 tests: **53 failed**, 1579 passed, 3 skipped.

**Compared with the 55 listed tests:**
- **52 failed again.**
- **3 passed:** `HrBatchDetails` › opens the correct backend ID for AL&ML 1; `HrEmployeeActions` › opens Change Status…; `HrEmployeeBugFixes` › prefills Edit….
- **1 unlisted failure:** `HrEmployeeBugFixes` › searches across every server page…. It is already recorded as timing-dependent (second, third and fourth runs) and passes when run alone.

**Reading:** no failure is attributable to Step 6 on this evidence. The causes of the remaining listed failures are not established.

## Sixth run: after the role-default permission fix, 13 December 2026, run alone

**Changes since the fifth run:**
- the backend permissions endpoint returns effective rows (backend only; no frontend source change);
- one new test file, `EffectivePermissionMerge.test.js` (4 tests).

**Result:** 210 files, 1639 tests: **53 failed**, 1583 passed, 3 skipped.

**Compared with the fifth run:** the set of failing tests is identical.
- 52 listed tests failed again.
- The same 3 listed tests passed.
- The same 1 unlisted, timing-dependent `HrEmployeeBugFixes` search test failed.

All 4 new tests pass.

**Reading:** no failure is attributable to Step 6 on this evidence. The causes of the remaining listed failures are not established.
