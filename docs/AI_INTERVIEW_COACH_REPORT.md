# AI Interview Coach — Final Report (Phases 1–9)

Status date: 2026-12-06. Nothing is committed or deployed. Deployment waits for explicit approval of a deployment plan.

The Interview Coach lets **students** run practice interviews (Technical, Coding, HR, Project), scored per question by a
deterministic rubric plus an optional AI evaluation, and lets their **mentors** review those interviews. It reuses the
existing login, roles, student/mentor IDs and organization (tenant) model. All AI calls go through the backend behind a
provider-independent interface.

Scores are practice feedback. They are **not** a validated measure of job readiness or employability, and every report
and progress view says so.

---

## 1. How it works

| Area | Behaviour |
|---|---|
| Identity | Student and organization come from the JWT (`StudentId`, `OrganizationId`). IDs in request bodies are ignored. The mentor is resolved through `Mentor.EmployeeId → Employee.UserId`. |
| Mentor assignment | A mentor sees a student only if `Student.MentorId` is that mentor **or** the student's batch mentor is, within the same organization, and the student isn't deleted. This is checked on **every** mentor request. |
| Tenant isolation | Every query is scoped by organization. The app-wide `TenantRouteFilter` also returns 404 for `studentId` route values from another organization. |
| Scoring | Rubric = concept coverage + depth + practical example, from 0 to 100. If the AI scored the answer, final = **40% rubric + 60% AI**, and the backend computes the AI score from per-criterion marks; the AI never sets the final score. If the AI fails or is off, the rubric score stands and the answer is labelled. |
| Untrusted answers | Answers go to the AI as a JSON string marked as untrusted data. Steering attempts ("ignore previous instructions…") are detected and kept away from the AI. AI output must match a strict schema with whole marks 0–10, or it is rejected. |
| Coding answers | Reviewed with the rubric and AI and labelled "not executed". No code is run. |
| Follow-ups | An optional adaptive follow-up when an answer scores 20–85 and missed concepts. Limit: about 1 per 3 planned questions. The AI writes it if it passes validation; otherwise a template is used. |
| Insights | Four skill dimensions per report (technical accuracy, problem solving, explanation quality, practical understanding), plus history trends, areas and recurring missed concepts. All derived at read time. |
| Mentor review | One review per mentor per interview: a private comment, a "reviewed" flag, and an optional recommended next interview (mode / difficulty / topic). Students see "Reviewed by …" and the recommendation, never the comment. |
| Rate limits (Phase 9) | Per signed-in user, not per IP, because students in one lab share an IP. Reads: 120 a minute. Starts: 15 an hour. Answers and completions: 40 per 10 minutes. Mentor review saves: 60 per 10 minutes. Over the limit returns 429 `RATE_LIMITED`. |

---

## 2. Files created

### Backend
- `backend/Models/Interview/InterviewModels.cs`: entities and constants (modes, difficulties, statuses, categories).
- `backend/DTOs/Interview/InterviewDtos.cs`
- `backend/Controllers/InterviewControllers.cs`: `InterviewController` (student) and `MentorInterviewController`.
- `backend/Services/Interview/InterviewAccessGuard.cs`: student/mentor identity, assignment checks, `InterviewException`.
- `backend/Services/Interview/InterviewScoringService.cs`: deterministic rubric.
- `backend/Services/Interview/InterviewSessionService.cs`: start, answer, complete, report, history, progress.
- `backend/Services/Interview/InterviewEvaluationService.cs`: hybrid rubric + AI.
- `backend/Services/Interview/InterviewFollowUpService.cs`
- `backend/Services/Interview/InterviewInsights.cs`: dimensions and trends.
- `backend/Services/Interview/InterviewMentorService.cs`: mentor reviews and recommendations.
- `backend/Services/Interview/InterviewRateLimits.cs`: per-user rate-limit policies (Phase 9).
- `backend/Services/Interview/Ai/AIInterviewService.cs`: prompts, schema and output validation.
- `backend/Services/Interview/Ai/AiChatProvider.cs`: `IAiChatProvider` plus the OpenRouter implementation and options.
- `backend/Data/Seed/InterviewQuestionBankSeed.cs`: 90 platform questions with rubrics.
- `backend/Data/Seed/InterviewQuestionBankSeeder.cs`: opt-in, insert-only, idempotent.
- `backend/Migrations/20261205165005_AddInterviewCoachFoundation.cs` and `.Designer.cs`

### Backend tests
- `backend.Tests/InterviewCoachTests.cs`
- `backend.Tests/InterviewAiEvaluationTests.cs`
- `backend.Tests/InterviewFollowUpTests.cs`
- `backend.Tests/InterviewInsightsTests.cs`
- `backend.Tests/InterviewMentorReviewTests.cs`
- `backend.Tests/InterviewQuestionBankSeedTests.cs`
- `backend.Tests/InterviewSecurityTests.cs`

### Frontend (`frontend/src/features/ai-interview-coach/`)
- `pages/`: `InterviewDashboard`, `InterviewSetup`, `ActiveInterview`, `InterviewReport`, `InterviewHistory`
- `mentor/`: `MentorInterviewStudents`, `MentorInterviewStudent`, `MentorInterviewReview`, `MentorInterviewShell`
- `components/`: `AnswerEditor`, `DifficultySelector`, `DimensionScores`, `EvaluationCard`, `FeedbackPanel`,
  `InterviewLayout`, `InterviewModeCard`, `InterviewProgress`, `InterviewProgressPanel`, `InterviewTimer`, `InterviewUi`,
  `MentorFeedback`, `QuestionCard`, `ReportView`, `ScoreTrendChart`
- `constants/interviewOptions.js`
- `hooks/useInterviewData.js` and `hooks/useElementWidth.js`
- `utils/interview.js` and `utils/paths.js`
- `frontend/src/shared/services/interviewService.js` and `mentorInterviewService.js`

### Frontend tests
- `frontend/tests/component/InterviewCoach.test.jsx`
- `frontend/tests/component/MentorInterviewCoach.test.jsx`

### End to end
- `e2e/interview-coach-e2e.mjs`: real-API student and mentor workflow (see section 5).

## 3. Existing files modified (Interview Coach parts only)

Several of these files also have other people's uncommitted changes. Only the lines below belong to this module.

| File | Change |
|---|---|
| `backend/Program.cs` | Registers the Interview services, AI options and the OpenRouter `HttpClient`. Adds the opt-in question-bank seed at startup and the Interview rate-limit policies. **Moves `app.UseRateLimiter()` to just after `app.UseAuthentication()`** so per-user policies can see the user. The existing per-IP policies behave the same. |
| `backend/Data/ApplicationDbContext.cs` | 7 `DbSet`s and their model configuration. |
| `backend/Migrations/ApplicationDbContextModelSnapshot.cs` | Snapshot for the new migration. |
| `frontend/src/app/routes/AppRoutes.jsx` | Student routes under `/student/interview-coach`; mentor routes under `/mentor/interview-coach` (guarded by the `students` permission). |
| `frontend/src/shared/constants/routeConstants.js` | Route constants and page titles. |
| `frontend/src/features/dashboard/components/Sidebar.jsx` | "Interview Coach" entry for students and for mentors (Teaching group). |
| `frontend/src/shared/layouts/DashboardLayout.jsx` | Breadcrumbs. |
| `.claude/launch.json` | Local dev servers on 5149/5181 (development only). |

## 4. Database migrations

**`20261205165005_AddInterviewCoachFoundation`** is additive only: it creates 7 tables and changes no existing table.

- `InterviewQuestionBank`
- `InterviewSessions`
- `InterviewQuestions`
- `InterviewAnswers`
- `InterviewEvaluations`
- `InterviewReports`
- `InterviewMentorReviews`

The unique indexes that stop duplicates are:
- (session, sequence)
- one answer per question
- one evaluation per answer
- one report per session
- one review per (session, mentor)

`InterviewSessions` has a concurrency token.

- Applied to the **local** database (`talentspheredb9`) only, through a generated SQL script.
- **Not** applied to any remote or production database.
- Phases 6–9 added **no** migrations: follow-ups, insights, mentor reviews and rate limits use the existing schema.
- The earlier migration `20261205154909_AddCareerProfiles` belongs to the separate Career Intelligence module. Migrations apply in order, so check `__EFMigrationsHistory` on the target before deploying.

## 5. API endpoints

All endpoints need a JWT. Responses use `{ success, message, data }`; errors use `{ success:false, code, message, errors }`.

### Student: `[Authorize(Roles="Student")]`, base `/api/v1/interviews`

| Method | Path | Notes |
|---|---|---|
| GET | `/options` | Modes, roles, technologies and difficulties the bank actually offers, with counts. |
| POST | `/sessions` | Start. 400 `VALIDATION_FAILED`, 409 `SESSION_IN_PROGRESS` / `NOT_ENOUGH_QUESTIONS`. Rate limit: start. |
| GET | `/sessions?page&pageSize` | Own history; page size capped at 50. |
| GET | `/sessions/{id}` | Own session; 404 otherwise. |
| POST | `/sessions/{id}/answers` | Answer or skip. 400 / 409 `ALREADY_ANSWERED` / `NOT_CURRENT_QUESTION` / `CONCURRENT_UPDATE`. Rate limit: answer. |
| POST | `/sessions/{id}/complete` | Finish (unanswered questions count as 0). 409 if already finished. Rate limit: answer. |
| GET | `/sessions/{id}/report` | Report with dimensions and mentor feedback (no comment). 409 `SESSION_NOT_COMPLETED`. |
| GET | `/progress?limit` | Completed interviews over time with trends (limit capped at 50). |
| GET | `/recommendations` | Mentors' latest recommended interviews (no comments). |

### Mentor: `[Authorize(Roles="Mentor")]`, base `/api/v1/mentor/interviews`

| Method | Path | Notes |
|---|---|---|
| GET | `/students` | Assigned students with sessions, scores, change and how many await review. |
| GET | `/students/{studentId}/sessions` | 403 `STUDENT_NOT_ASSIGNED`; 404 for another organization. |
| GET | `/students/{studentId}/progress` | Same checks. |
| GET | `/sessions/{id}` | The session; 404 if the student isn't assigned. |
| GET | `/sessions/{id}/report` | Full report including the AI feedback. |
| GET | `/sessions/{id}/review` | This mentor's own review (empty if none). |
| PUT | `/sessions/{id}/review` | Upsert. 400 validation, 409 `SESSION_NOT_COMPLETED` / `CONCURRENT_UPDATE`. Rate limit: mentor write. |

## 6. Tests

| Suite | Result |
|---|---|
| Backend (whole solution, `dotnet test -c Release`) | **543 passed, 0 failed**. Interview Coach: 82 tests in 7 files. |
| Frontend Interview Coach (`InterviewCoach.test.jsx`, `MentorInterviewCoach.test.jsx`) | **37 passed, 0 failed**. ESLint clean. |
| Frontend whole suite (`npx vitest run`) | 1448 passed, **58 failed in 23 files outside this module**. The same 23 files failed before Phase 9 (56 failures). The 2 extra are in `HrEmployeeBugFixes.test.jsx`, which passes 16/16 when run alone (load-related timing). They come from other uncommitted work and were not changed here. |

What the tests cover, against the Phase 9 list:
- **Authentication and authorization:** both controllers require their role and have no anonymous actions. Identity comes only from the token. A student token on mentor routes gets 403, and the reverse also gets 403.
- **Student ownership / IDOR:** another student's or another organization's session returns 404; history and progress only list the student's own interviews.
- **Mentor access:** direct or batch assignment within the organization only. An unassigned mentor gets 403 or 404. Two mentors keep separate private reviews.
- **API validation:**
  - Modes, difficulties and roles must be known values; question count 3–10; up to 10 technologies.
  - Answer up to 5,000 characters; comment up to 4,000; topic up to 120.
  - Paging is clamped. Phase 9 fixed a 32-bit overflow: a huge `page` value made the offset negative.
- **Persistence:** answers, evaluations, reports and reviews are stored once and re-read identically; seeding is idempotent.
- **AI failures:** HTTP errors, timeouts, malformed or out-of-range output and steering text all fall back to the rubric, with the status recorded.
- **Duplicate submissions:** answering twice and completing twice return 409; reviews are upserted.
- **Concurrent requests:**
  - Two simultaneous answers to one session: one wins and the other gets 409.
  - **Two simultaneous starts (Phase 9 fix):** the later session removes itself and returns 409, so exactly one interview stays open.
- **Prompt injection:** an answer that tries to steer the grader can't raise its score and isn't used for an AI follow-up.
- **AI output validation:** a strict schema with whole marks 0–10 per criterion; the backend computes the score.
- **Rate limiting (Phase 9):** policy wiring checked by reflection; a real HTTP pipeline shows per-user 429 while another user behind the same IP is unaffected.
- **Frontend:**
  - setup (including mentor prefill and invalid prefill);
  - question navigation, submit/skip and follow-ups;
  - interruption: the draft survives a reload; a dropped connection keeps the answer and the retry works; 429 is explained;
  - losing a start race links to the open interview;
  - report, history and charts;
  - mentor list, student page, review save and validation, 403/404 handling.

### Live end-to-end runs (local API on 5149 + frontend on 5181, local MySQL)
- **Student:** set up and ran interviews, including a follow-up. Resumed an interview left open for hours, answered it and finished it. Report: 58.0 overall, rubric only, because the AI key is invalid. History charts and dimensions checked against the database.
- **Mentor (MAHESH MAHI):**
  - The list showed 9 assigned students (3 deleted ones correctly excluded), with figures matching the database.
  - Saved a review, which was stored once, and the review status updated.
  - Unassigned student: 403. Other-institute student: 404. Invalid recommendation: 400. Unfinished interview: 409. Student endpoints with a mentor token: 403.
- **Student sees the review:** "Reviewed by MAHESH MAHI" and the recommendation, with no comment in the page or the API response. The recommendation link prefills the setup page.
- **Rate limit:** with the real token, requests 1–118 succeeded and the next returned 429 `RATE_LIMITED`, because the page had already made 2 reads in that minute.
- **`e2e/interview-coach-e2e.mjs` has not been run yet.** It needs real logins, which only you can provide:

```
API_BASE_URL=http://localhost:5149 STUDENT_EMAIL=… STUDENT_PASSWORD=… MENTOR_EMAIL=… MENTOR_PASSWORD=… node e2e/interview-coach-e2e.mjs
```

## 7. Known limitations

1. **AI evaluation was verified live on 2026-12-06** with `openai/gpt-oss-120b` through OpenRouter, using a new key the user supplied:
   - Three real answers were scored (status `Scored`): AI 13, 94 and 0. Each final score equals 40% rubric + 60% AI.
   - The answer that tried to instruct the grader got AI 0 and was flagged in the feedback.
   - Cost: about $0.00004 per answer.
   - **The OpenRouter account shows 0 purchased credits.** Add credits, or evaluations may start failing; they then fall back to the rubric, labelled "AI evaluation unavailable".
   - **One automatic retry** (added 6 Dec 2026, `InterviewCoach:Ai:MaxRetries`, default 1). It covers HTTP 408/429/500/502/503/504, an OpenRouter error body with one of those codes, and network errors. It waits `RetryDelayMilliseconds` (1 s) or the provider's `Retry-After`, capped at `MaxRetryDelayMilliseconds` (5 s).
     - Not retried: 400/401/402/403/404, unreadable bodies, other provider errors, and timeouts. `TimeoutSeconds` (25 s) covers all attempts, and the retry is skipped if under 2 s would be left after the wait.
     - If both attempts fail, that answer still gets the rubric score (status AiUnavailable).
     - Covered by 15 tests in `InterviewAiEvaluationTests`. Live check: session 8, answer 28 was scored by `openai/gpt-oss-120b` with rubric 100, AI 85.5 and final 91.30 on the first attempt.
   - The reason an AI call failed is logged but not stored with the evaluation.
2. **Plaintext AI key on disk (local development only).** `backend/appsettings.json` (`OpenRouter:ApiKey`) holds the working key in plain text. The file is git-ignored and was never committed; the Interview Coach and the Kini Assistant both use it. On any server, use environment variables or secrets instead. The key was also pasted into a chat, so rotate it after testing.
3. **Coding answers are not executed.** They are reviewed by rubric and AI only, and labelled so.
4. **The question bank is a starter set.** 90 platform questions aimed at frontend and JavaScript roles. Institutes can't yet author their own questions in the UI.
5. **Rate limits are in memory, per server instance.** Several API instances would each count separately and would need a distributed limiter. The sliding-window read limit sends no `Retry-After` header.
6. **The start race is handled in code, not by a database constraint.** A DB-level guarantee would need a migration (a unique index on an "open" generated column).
7. **"Took" is wall-clock time** from start to finish, including time away from the page.
8. **No notifications.** Mentors aren't notified when an interview finishes, and students aren't notified when it's reviewed.
9. **Theme:** on the student portal, the recommendation box renders solid orange (the student theme overrides the tint). It's readable but heavier than intended.
10. **AI scores are not a validated measure** of employability; the UI states this.

## 8. Deployment requirements

Do not deploy until the deployment plan is approved.

1. **Back up** the target database.
2. **Migration:**
   - Check `__EFMigrationsHistory` on the target.
   - Generate an idempotent script: `dotnet ef migrations script --idempotent --project backend`.
   - Review it, then apply `AddInterviewCoachFoundation`, and `AddCareerProfiles` first if it's missing.
   - It is additive only: 7 new tables.
3. **Question bank:**
   - Start once with `InterviewCoach__SeedQuestionBank=true`; it is insert-only and safe to repeat.
   - Then leave it on or set it to false.
4. **AI (optional, the module works without it):**
   - `InterviewCoach__Ai__Enabled=true`
   - `InterviewCoach__Ai__Model=<chosen model>`
   - `InterviewCoach__Ai__ApiKey=<key>`, set as environment variables or secrets, never in `appsettings.json`.
   - Optional: `TimeoutSeconds` (25), `MaxOutputTokens` (700), `Temperature` (0.1), `UseJsonSchema` (true), `MinAnswerWords` (3).
5. **Pipeline change:** `app.UseRateLimiter()` now runs after `app.UseAuthentication()`. Behind a proxy, keep `UseForwardedHeaders` configured as before so the per-IP public limits see the real client IP.
6. **Frontend:** a normal build. Mentors need the `students` permission to see the Interview Coach menu entry.
7. **Smoke test:** run `e2e/interview-coach-e2e.mjs` against staging with a real student and their assigned mentor, plus optionally an unassigned mentor. It starts up to 3 interviews per run against the 15-per-hour limit.
