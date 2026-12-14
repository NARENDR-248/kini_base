# Checkpoint 1 — Live Assessment Verification and Security Audit

Date: 2026-12-07 · Environment: local dev (backend `localhost:5148`, frontend `localhost:5173`, MySQL `localhost/talentspheredb9`)
No application code, schema, commit or deployment was changed. Backend, frontend and ngrok were not stopped or restarted during this checkpoint.

## 1. Verdict

| Area | Status |
|---|---|
| Scoring fix (25/25 case and 10 other scoring scenarios) | **Verified working** |
| Duplicate submission, retake rules, server timer | **Verified working** (one retake-flag bug) |
| Student-side isolation and score manipulation | **Secure in every test run** |
| Cross-organization access to assessments (`AssessmentController`) | **Secure in every test run** |
| Cross-organization access to questions (`AssessmentQuestionController`) | **VULNERABLE — 5 confirmed exploits** |
| Production readiness | **Not ready** — blocked by the question-endpoint vulnerability and the result-integrity bug |

## 2. Main browser test (section 1 of the request)

Test accounts: mentor of "Test Institute A" (org 3) and student `7i.student.a1` (StudentId 17).
Assessment created through the mentor UI: **"CP1 Verify - All Correct (25 marks)"**, AssessmentId 5, 5 MCQ × 5 marks, total 25, pass 18 (70%), 30 min, no negative marking (questions 17–21). Published from the row menu. Student answered all five correctly in the browser (attempt 36).

| Field | Expected | Actual (browser) | Actual (submit API) | Actual (result API) | Actual (DB) |
|---|---|---|---|---|---|
| Score | 25/25 | 25/25 | score 25, totalMarks 25 | 25.00 / 25 | Score 25.00 |
| Percentage | 100% | 100% | 100 | 100.00 | 100.00 |
| Correct | 5 | 5 | 5 | 5 | 5 rows IsCorrect=1 |
| Wrong | 0 | 0 | 0 | 0 | 0 |
| Answered | 5 | 5/5 | 5 | 5 | 5 answer rows |
| Skipped | 0 | 0 | 0 | 0 | 0 |
| Result | Pass | Pass | "Pass" | "Pass" | Result Pass, Status Submitted, SubmittedBy Student |

Submit response (`POST /api/StudentAssessment/submit`):
`{"studentAssessmentId":36,"score":25,"percentage":100,"result":"Pass","totalQuestions":5,"correctAnswers":5,"wrongAnswers":0,"answeredCount":5,"skippedCount":0,"totalMarks":25,"passingMarks":18,"wasAutoSubmitted":false}`

DB: `StudentAssessments` 36 → Submitted / Pass / 25.00 / 100.00; five `StudentAnswers` rows, each `IsCorrect=1`, `MarksAwarded=5.00` (options 55, 53, 65, 54, 69).
Mentor view `GET /api/Assessment/5/students/results` → A1 25 / 100 / Passed, attempt 36.

Screenshot: `checkpoint1-evidence/01-result-25-of-25.jpg`.
Side note: the attempt was flagged NeedsReview with 21 TabHidden events. That is an artifact of running in an embedded browser pane, not a product defect.

## 3. Scoring scenarios (section 2)

Run through the real student API as `7i.student.a2`, each on its own isolated assessment. Only the main all-correct case and one partial-skip case were driven through the browser UI; the rest are API-driven.

| # | Scenario | Result | Status |
|---|---|---|---|
| S01 | All correct | 25 / 100% / Pass | PASS |
| S02 | All incorrect | 0 / wrong 5 / Fail | PASS |
| S03 | 3 correct, 2 wrong | 15 / 60% / Fail | PASS |
| S03b | 4 correct, 1 wrong | 20 / 80% / Pass | PASS |
| S04 | 3 correct, 2 skipped | 15 / wrong 0 / skipped 2 | PASS |
| S05 | All skipped | 0 / answered 0 / skipped 5 / Fail | PASS |
| S06 | Answers cleared (autosave `null`) | 15 / answered 3 / skipped 2 / wrong 0 | PASS |
| S07 | Different marks [1,2,3,4,15] | 18 / 72% / Pass (3 correct, 1 wrong, 1 skipped) | PASS |
| S07b | Different marks, low score | 10 / 40% / Fail | PASS |
| S08 | MCQ + True/False, shuffled | 20 / 80% | PASS |
| — | Multi-select (several correct options) | Not supported: backend enforces exactly one correct option | N/A |
| — | Marked for review | Does not affect scoring; count is client-only (see bug B1) | PASS (scoring) / BUG (count) |
| — | Duplicate submission | 2nd submit 409; 3 concurrent → 200, 409, 409; duplicate question in payload 400; autosave after submit 409; double start returns same attempt | PASS |
| — | Retake | Fail → retake allowed; Pass → 409 "already passed"; old attempt result intact; MaxAttempts=2 → third start 409 | PASS (see bug B3) |
| — | Timer auto-submit | Background job submitted attempt 20 (SubmittedBy Timer, score 10 from 2 saved answers); autosave after deadline + grace → 409 "Time is up"; late submit graded only in-time answers (5/25, wasAutoSubmitted true); nothing saved → 0 / Fail | PASS (API only; browser timer expiry not run) |

Note on the timer: within the 30-second grace period after the deadline, answers and submit are still accepted (attempt 21 scored 25). That is the designed behaviour in `ExamAttemptService`, but worth knowing.

## 4. Result persistence (section 3)

| Check | Result |
|---|---|
| Refresh result page | Same 25/25 result — PASS (`05-result-after-refresh-direct-url.jpg`) |
| Direct URL | Same result — PASS |
| Direct URL while logged out | Redirects to `/login` — PASS |
| Logout, login, reopen | Score persists; **title becomes generic "Assessment" and the Marked card disappears** — BUG B2 |
| Navigate away and reopen from list | **No "View result" link; every assessment shows "Pending / Start Assessment"** — BUG B4 |
| Re-start a passed assessment | Server refuses: "You have already passed this assessment. Retest is not required." — PASS |
| Previous attempt history | **No UI and no API listing a student's attempts.** Older attempts are reachable only by typing the attempt id — BUG B5 |

## 5. Security audit (section 4)

### 5.1 Confirmed vulnerabilities — missing tenant validation on `questionId`

Root cause: `backend/Authorization/TenantRouteFilter.cs` (switch at ~lines 43–50) auto-checks route parameters named `assessmentId`, `courseId`, `batchId`, … but has no case for `questionId`. `backend/Controllers/AssessmentQuestionController.cs` and `backend/Services/AssessmentQuestionService.cs` contain no organization check of their own.

| ID | Severity | Request (as org B) | Target (org A) | Response | Code |
|---|---|---|---|---|---|
| V1 | High | Mentor B `GET /api/AssessmentQuestion/127` | Question of a **published** exam | 200 with all options and `isCorrect` — the answer key | Controller line 45; service `GetByIdAsync` 78–125 |
| V2 | High | Mentor B `PUT /api/AssessmentQuestion/137` | Draft question | 200; text became "TAMPERED BY ORG B", correct answer flipped (confirmed by mentor A, and seen in mentor A's editor) | Controller line 110; service `UpdateAsync` 187 |
| V3 | High | Mentor B `POST /api/AssessmentQuestion` with `assessmentId: 29` in the body | Draft assessment | 200; question 139 "INJECTED BY ORG B" added | Controller line 71; service `CreateAsync` 131 |
| V4 | High | Owner B `DELETE /api/AssessmentQuestion/138` | Draft question | 200, deleted | Controller line 159; service `DeleteAsync` 250–269 |
| V5 | **Critical** | Owner B `DELETE` question of **published** assessment 28 that has submitted attempt 32 | Student's existing result | 200; result changed from 5 questions / 5 correct / 25 total marks to **4 / 4 / 20 while Score stays 25.00**; the answer row cascaded away | `DeleteAsync` has no Draft-status check and no org check |

Notes:
- Mentor B got 403 on DELETE only because the Mentor role lacks the delete permission, not because of tenancy. An org-B owner succeeds.
- PUT on a published question is blocked (400), but by the Draft-status check, not by tenancy.
- V5 also applies inside one organization: any user with delete permission can delete questions of a published assessment and silently corrupt historical results.

### 5.2 Tested and found secure

| Test | Result |
|---|---|
| Cross-org `AssessmentController`: get, put, publish, security, students/results, monitor, timeline, review, performance, delete | all 404 |
| Create assessment with another org's course | 400 |
| Cross-org `GET /api/AssessmentQuestion/assessment/{assessmentId}` | blocked by TenantRouteFilter |
| Student calling mentor question/assessment endpoints | 403 |
| Correct-answer exposure before submission | None. In-progress payload keys: questionId, questionText, questionType, difficulty, marks, orderNo, options{optionId, optionText} |
| Result of an in-progress attempt | 404 |
| Other student's result or attempt (same org and cross org) | 404 / 403 |
| Cross-org start | 403 |
| Start a draft assessment | 409 |
| Unauthorized retake (after pass, or after MaxAttempts) | 409 |
| Score manipulation: option from another question | 400 |
| Score manipulation: question from another assessment | 400 |
| Score manipulation: forged `score`/`result` fields in submit body | ignored (graded 0 / Fail) |
| Forged JWT | 401 |
| Anonymous access, including `MentorAssessmentImportController` (no `[Authorize]` attribute, covered by global auth) | 401 |

## 6. Investigated issues (section 5)

| ID | Issue | Finding |
|---|---|---|
| B1 | Marked-for-review count disappears after refresh | **Confirmed.** Count went 1 → 0 after refresh while answers persisted (2/5). `frontend/src/features/student/pages/LiveAssessment.jsx` line 31 keeps it in `useState(new Set())`; nothing is stored server-side. Screenshots 02 and 03. |
| B2 | Result page loses title and Marked card | `frontend/src/pages/student/assessments/AssessmentResult.jsx` (lines 31, 43, 72, 127) reads title and marked count from `location.state`, which is lost on reload/login. |
| — | Retake button only after failure | **By design, consistent with server.** Result page lines 185–192 show it only on Fail; `ExamAttemptService.StartAsync` (line 140) allows a retake only if the latest result is Fail. Screenshot 04. |
| B3 | `canRetake` ignores MaxAttempts | `StudentAssessmentService.GetAvailableAssessmentsAsync` (27–148) returns `canRetake: true` after attempts are exhausted; the start call then fails with 409. |
| B4 | Student list never shows completion | `frontend/src/features/student/pages/AssessmentsList.jsx` line 79 derives status from the assessment's status ("Published"), not `alreadySubmitted`. |
| B5 | No attempt history | No endpoint lists a student's attempts; `available` exposes only the latest attempt id. |
| B6 | Missing answer review | Confirmed absent. Result page shows totals only. Plan in section 9. |
| B7 | Duplicate `AssessmentResults.jsx` | `frontend/src/features/student/pages/AssessmentResults.jsx` (338 lines) is **not imported anywhere** — dead code. `frontend/src/pages/assessments/AssessmentResults.jsx` (509 lines) is the mentor/org page in use. The routed student page is `pages/student/assessments/AssessmentResult.jsx`. |
| B8 | Failing mentor question-editor test | `frontend/tests/component/AssessmentIntegration.test.jsx` line 100: `getAllByText('Edit')[0]` now matches the dialog heading — `ModalHero` renders title "Edit" plus accent "Assessment" (`CreateAssessment.jsx` 275–276) — so the click never reaches the question's Edit button. **The test is stale; the feature works**: in the live editor, clicking Edit populated the text, options and correct answer. Suite: 72 passed, 1 failed. |
| B9 | Impact on previously submitted results | Stored Score/Percentage/Result are consistent with the sum of `MarksAwarded` for all earlier attempts checked (1, 7, 8, 9). But `GetResultAsync` (459–562) recomputes TotalQuestions, TotalMarks and SkippedCount from the **live** question set, so any later question delete changes old results (see V5). |

Other bugs found along the way:

| ID | Issue |
|---|---|
| B10 | Student UI has no way to clear an answer (API `null` works; UI has no Clear button and re-clicking does nothing). |
| B11 | Builder rules are not saved: UI Attempts=1 and randomize on → DB `MaxAttempts` NULL, Shuffle 0; no `/security` call is made (`CreateAssessment.jsx` defaults lines 37–42). |
| B12 | Builder "Schedule assessment" saves as Draft; publishing is a separate menu action. |
| B13 | Builder shows "Marks Status ✓ Match" with 0 questions. |
| B14 | Mentor list shows start time in UTC (entered 14:00 local, shows 08:30 AM). |
| B15 | Mentor row menu shows Delete although the role lacks delete permission. |
| B16 | A mentor with no `EmployeePermissions` rows lands on `/unauthorized` after login; `/mentor/assessments` itself has no guard. |
| B17 | Clicking the backdrop of the create-assessment dialog discards an unsaved draft without confirmation. |

## 7. Test tally

- **Passed:** main browser 25/25 test; S01–S08 scoring; duplicate submission (5 checks); retake rules (4); timer (4, API); score manipulation (4); student isolation (8); cross-org assessment endpoints (11); persistence on refresh / direct URL / logged-out redirect / re-login score.
- **Failed:** V1–V5 (security); B1–B5, B9–B17 (bugs); 1 frontend unit test (stale test, B8).
- **Blocked / not executed:**
  - Backend `dotnet test` — not run, because building would disturb the running backend.
  - Timer expiry watched in the browser UI — verified through the API and background job only.
  - Multi-select questions — feature does not exist.
  - Most scoring scenarios were not repeated through the browser UI (API-driven).

## 8. Recommended fixes (not implemented)

1. **Question tenancy (V1–V4):** add a `questionId` case to `TenantRouteFilter` (resolve question → assessment → `OwnsAssessmentAsync`), and check ownership of the body `assessmentId` in `AssessmentQuestionController` POST/PUT. Return 404 on mismatch.
2. **Published-question delete (V5):** make `DeleteAsync` enforce the same Draft-only rule as `ValidateQuestion`.
3. **Result integrity (B9):** snapshot TotalQuestions and TotalMarks on the attempt at submit time (needs a schema change), or as an interim step compute them from the attempt's stored answers and block question deletes once attempts exist.
4. **B3:** `canRetake` should also require attempts < MaxAttempts.
5. **B4/B5:** drive list status from `alreadySubmitted`/latest result, add "View result", add an attempts-history endpoint and view.
6. **B1/B2:** persist marked-for-review per answer; have the result page load title from the result API.
7. **B11:** save attempts and shuffle rules from the builder.
8. **B8:** select the question's Edit button by role within the question row.
9. Remove the dead `features/student/pages/AssessmentResults.jsx` (B7).

## 9. Proposed answer review plan (not implemented)

1. **Policy:** per-assessment setting for when review is available: never / after submission / after the assessment end date. Default to "after end date" so answers cannot leak to students who have not yet sat the exam.
2. **API:** `GET /api/StudentAssessment/result/{studentAssessmentId}/review`, student-only, own attempt only, Submitted only, policy enforced server-side. Returns per question: text, options, the student's selection, the correct option, marks awarded, status (correct / wrong / skipped).
3. **Integrity:** depends on fix 2/3 above, so reviewed questions cannot be deleted or edited after attempts exist.
4. **UI:** "Review answers" section on `AssessmentResult.jsx` with filter chips (All / Correct / Wrong / Skipped), colour plus icon cues, hidden with an explanatory note when the policy does not yet allow it.
5. **Tests:** other student's attempt → 404; in-progress attempt → 404; policy "never" → 403; cross-org → 404; component test for the review list.
6. **Schema:** one new column for the policy (requires approval — schema changes were out of scope here).

## 10. Test data and changes made to the local dev database

Everything is in the local `talentspheredb9` database only. No existing student record was modified.

- **Direct inserts (needed because the fixture mentors had no login rows):** `Users` 34 and 35 (test mentors for org 3 and org 4), with the password hash copied from the fixture student a1's row; `Employees` 12 and 13 `UserId` set to 34 / 35 (previously NULL).
  Revert: `update Employees set UserId=null where EmployeeId in (12,13); delete from Users where UserId in (34,35);`
- **Created through the app's own UI/API:** 26 test assessments, ids 5–31, all titled "CP1 …", with their questions and student attempts 10–38 for fixture students a1/a2/b1 (26 submitted; 2 still in progress and will be auto-submitted when their timers end).
- Org-A draft assessment 29 intentionally still contains the tampered and injected questions (137, 139) as evidence; published assessment 28 has one question deleted (V5).
- The browser pane is still signed in as the org-A test mentor.

## 11. Evidence

- `checkpoint1-evidence/01-result-25-of-25.jpg`
- `checkpoint1-evidence/02-live-exam-marked-for-review-1.jpg`
- `checkpoint1-evidence/03-live-exam-after-refresh-marked-0.jpg`
- `checkpoint1-evidence/04-fail-result-with-retake-button.jpg`
- `checkpoint1-evidence/05-result-after-refresh-direct-url.jpg`
