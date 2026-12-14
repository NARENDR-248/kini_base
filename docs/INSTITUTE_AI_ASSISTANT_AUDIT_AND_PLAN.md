# Institute AI admission assistant: audit and plan

**Date:** 7 Dec 2026. **Scope:** local only (`talentspheredb9`). Nothing committed, pushed or deployed.

Kini EduHub is the parent SaaS. Each institute gets its own branded public assistant for visitors. The signed-in
assistant stays the Kini AI Copilot and is not changed.

---

## 1. Audit

### 1.1 Public pages and how the institute is found

| Page | Institute | How it is resolved |
|---|---|---|
| `/institute/{slug}` (`InstituteSitePage.jsx`) | The institute with that address | `InstituteSiteService.GetPublicSiteAsync(slug)` on the server. Shown only when the institute is Active, the website is Published and the subscription is not past grace. Old addresses redirect. |
| `/`, `/courses`, … (KINI's own site) | `PublicSite:OrganizationId` (default 1) | `PublicSiteOptions`, read on the server. |
| `/platform`, `/subscription/*` | None (SaaS marketing) | Not an institute. |

- `PublicSiteDto` already holds exactly the public data the assistant may use: published public courses (name, level,
  duration, fee), open batches with seats left, mentors with `ShowOnWebsite` (name, title, bio only), published
  testimonials and the contact details the institute chose to show.
- Institute sites have no course detail page. "Enroll" goes to `/enrollment?courseId=…` after writing an enrollment
  draft. Courses are listed in the page's `#courses` section.

### 1.2 Chatbots that exist today

| Component | Who sees it | Finding |
|---|---|---|
| `features/kini-assistant/KiniAssistant.jsx` → `AssistantSession` → `ChatWindow.jsx` | **Guests on every page**, plus employees, HR, super admin | This is the public chatbot. Branded "Kini", up to 72rem wide, with a sidebar of "Session snapshot", "Assistant memory", "Recommended actions" and "API health". The prompt is built in the browser (`shared/services/kiniAssistantService.js`) and sent to the anonymous `POST /api/AI/chat`. It is not tied to any institute. |
| `KiniAssistant.jsx` → `CopilotSession` → `CopilotWindow.jsx` | Students, mentors, org admins | Kini AI Copilot (`/api/v1/assistant`, `AssistantService`, tools, SSE). **Must not change.** |
| `landing/components/home/components/Kinichatbot.jsx` + `chatbot/` | Nobody | Not imported anywhere. Dead code with hardcoded course data. |

### 1.3 AI provider

- `IAiChatProvider` / `OpenRouterChatProvider` (`Services/Interview/Ai`): per-request auth header, one timeout budget
  shared by all attempts, retry on temporary failures, token and cost usage, no prompt logging. The Copilot and the
  Interview Coach both use it. **Reused as is.**
- `IAssistantModelSettings` picks the model (`KiniAssistant:Model`, else `InterviewCoach:Ai:Model`) and says why the
  AI is unavailable. **Reused.**
- `OpenRouterService` (`POST /api/AI/chat`) is the old anonymous proxy. Not used by the new assistant.

### 1.4 Leads and enquiries

- `GetInTouch` rows (`get_in_touches`) with `OrganizationId` and `Source` are the lead system. `Source` is
  `institute-site`, `platform-demo` or `platform-contact`.
- `WebsiteEnquiryWorkService` gives institutes a full workspace over those rows: list, status, assignment,
  follow-ups, history, conversion to an admission and analytics. It filters by `OrganizationId` only, so a row with a
  new source appears there with no extra work.
- **Decision:** counselor requests from the assistant are stored as `GetInTouch` rows with the new source
  `ai-assistant`. No second lead table.

### 1.5 Subscription and plans

- `EntitlementService` gates features by plan through `PlatformFeatures` / `PlanFeatures`. `UsageLimitInterceptor`
  limits record counts (students, mentors, …) per plan.
- There is no AI usage limit per plan. The Copilot has config-only daily token budgets.
- **Decision:** the public assistant gets config limits (`PublicAssistant` section) with an optional override per
  plan code. No new feature code, price or charge.

### 1.6 Permissions and tenancy

- Institute settings endpoints use `[Authorize(Roles = "OrganizationAdmin,Organization")]`, take the institute from
  `ITenantContext` (token claim), and use `[HasPermission("Settings", "view" | "edit")]`.
- Public endpoints live under `api/v1/public/…`, are `[AllowAnonymous]`, and use the IP rate-limit policies in
  `RateLimitPolicies`.

### 1.7 Risks found in existing code (not changed here)

- `POST /api/AI/chat` remains an anonymous general-purpose proxy to the paid key. Guests stop using it after this
  work, but employees, HR and two other features still do.
- The old guest assistant's code stays in the repo because employees and HR still use it.

---

## 2. Plan

### 2.1 Backend

**One engine:** `Services/PublicAssistant/PublicAssistantService`. It reuses `InstituteSiteService` for the institute
and its public data, `IAiChatProvider` for the AI, and `GetInTouch` for leads.

**New tables (one migration, `AddPublicAssistant`):**

| Table | Purpose |
|---|---|
| `PublicAssistantSettings` | One row per institute (unique `OrganizationId`): enabled, name, subtitle, welcome, placeholder, primary and accent colour, logo, suggested questions, admission information, lead capture on/off. No row = defaults from the institute's name and logo. |
| `PublicAssistantFaqs` | Institute's questions and answers; only published ones are used. |
| `PublicAssistantSessions` | A guest session bound to one institute. Stores a hash of the session token and of the visitor address, and the lead it produced. |
| `PublicAssistantMessages` | Messages with cards, intent, model, tokens, cost, failure code and feedback. Usage and analytics are computed from here. |

**Public endpoints** (anonymous; institute from the address or `PublicSite:OrganizationId`, never from the body):

```
GET  /api/v1/public/sites/{slug}/assistant/config      (main site: /api/v1/public/assistant/config)
POST …/assistant/sessions      start or resume a session
POST …/assistant/chat          one question, one answer with cards
POST …/assistant/leads         counselor callback request
POST …/assistant/feedback      thumbs up or down on an answer
```

**Institute endpoints** (`api/v1/organization/ai-assistant`, institute from the token): settings (GET, PUT), FAQs
(CRUD), conversations (list, detail), leads (list), analytics.

**Safety rules built into the engine:**

1. The institute id comes only from the slug or server config. The request DTOs have no `OrganizationId` field.
2. Every session, message, FAQ and lead query filters on the resolved `OrganizationId`. A session token from
   institute A is "not found" at institute B.
3. The prompt contains only that institute's public data. There are no tools and no access to private records, so
   a successful prompt injection has nothing private to reveal.
4. Cards (courses, fees, batches, mentors) are built on the server from data, never by the model.
5. Obvious injection attempts get a fixed reply without calling the AI. User text is delimited as data.
6. Answers are cleaned: HTML and links are removed, length is capped.
7. Limits: per-IP policies (existing), per-visitor and per-institute burst limits (in memory), per-session message
   cap, daily request and token caps per institute (config, optional per plan code).
8. When the AI is off, failing or over budget, the answer is a plain summary of the institute's data. Nothing is
   invented.

### 2.2 Frontend

- `features/public-assistant/`: one `PublicAssistant` component (launcher, panel, welcome screen with six quick
  actions, cards, counselor form) driven entirely by the config endpoint.
- `KiniAssistant.jsx` decides: `/institute/{slug}` → that institute's assistant; guests elsewhere → the main site's
  assistant; signed-in students, mentors and org admins → Copilot (unchanged); other signed-in roles → existing
  assistant (unchanged).
- Organization portal: **Settings → AI Assistant** (`/organization/ai-assistant`) with tabs for settings with live
  preview, FAQs, conversations, leads and analytics.

### 2.3 Tests

Backend (xUnit, in-memory DB, fake AI provider): branding per institute, slug resolution, enabled/disabled, settings
updates, session isolation, cross-tenant and manipulated-id attempts, prompt injection, lead isolation, rate limits,
usage limits, AI failure, Copilot regression. Frontend (vitest): rendering from config, quick actions, cards and
links, counselor form, error states, routing between public assistant and Copilot.

### 2.4 Order of work

1. Entities, service, controllers, tests (no database change needed to run tests).
2. **Ask before adding and applying the migration.**
3. Frontend component, organization page, tests.
4. End-to-end check on local servers against two institutes.

## Delivered: API reference

Public (anonymous). The institute comes from the address only; no request carries an institute id.
`{base}` is `/api/v1/public/sites/{slug}/assistant` for an institute website, or `/api/v1/public/assistant` for the main site.

| Method | Path | Body | Returns |
|---|---|---|---|
| GET | `{base}/config` | – | name, subtitle, welcome, placeholder, colours, logo, suggested questions, six quick actions, course titles. 404 `ASSISTANT_NOT_FOUND` when the site is not published or the assistant is off |
| POST | `{base}/sessions` | `{ sessionToken? }` | `{ sessionToken, messages }` (resumes the session only if the token belongs to this institute) |
| POST | `{base}/chat` | `{ sessionToken, text? , actionId? }` | `{ message: { id, content, cards[] }, quickReplies[] }` |
| POST | `{base}/leads` | `{ sessionToken, name, email?, phone?, courseId?, preferredTime?, consent }` | saved as a Website Enquiry with source `ai-assistant` |
| POST | `{base}/feedback` | `{ sessionToken, messageId, value: -1/0/1 }` | – |

Errors: 400 `VALIDATION_ERROR`, 404 `SESSION_NOT_FOUND` / `FORM_CLOSED`, 429 `RATE_LIMITED` / `SESSION_LIMIT` / `DAILY_LIMIT_REACHED` / `LEAD_LIMIT`.

Organization admin (signed in; the institute comes from the token; needs the Settings permission), under `/api/v1/organization/ai-assistant`:
`GET/PUT settings`, `GET/POST faqs`, `PUT/DELETE faqs/{id}`, `GET conversations`, `GET conversations/{id}`, `GET leads`, `GET analytics?range=7d|30d|90d`.

Limits are set in configuration section `PublicAssistant` (per visitor, per institute, per day, optional `PlanLimits` by plan code). No pricing or charges were added.

## Delivered: migration

`20261207055654_AddPublicAssistant`: creates `PublicAssistantSettings`, `PublicAssistantFaqs`, `PublicAssistantSessions`, `PublicAssistantMessages` and their indexes. No existing table is changed. Applied to the local database only.

## Delivered: verification (local, 7 Dec 2026)

- Backend: `dotnet test -c Release` 697 of 697 pass, including 40 in `PublicAssistantTests`.
- Frontend: assistant test files (`PublicAssistant`, `OrganizationAiAssistant`, `KiniAssistantPublic`, `KiniCopilot`) 50 of 50 pass. The full `npx vitest run` has 83 failing tests in 27 other files; none of those files uses the assistant.
- Live, on this session's servers (backend 5150, frontend 5183) with the real AI model:
  - `/institute/test-institute-a`: "Test Institute A Assistant", default colour `#133B5D`, only "Stage6 Course A" (₹1,499).
  - `/institute/test-institute-b`: "Beta Guide", colour `#7C3AED`, own welcome text and suggested questions, only "Stage6 Course B" (₹2,499), answers the placement question from its own FAQ; institute A has no such FAQ and says it has no information.
  - `/`: "KINI Assistant" with KINI's logo and nine courses.
  - A session token from institute A is refused on institute B (404). A forged `organizationId` in the body is ignored. A prompt-injection message gets the fixed refusal with no AI call.
  - Counselor form: validation messages shown, then the request is saved to `get_in_touches` with `OrganizationId = 4` and `Source = ai-assistant`.
- Institute B's settings row and FAQ were inserted directly into the local database for this check (`UpdatedBy = local-verification`), because no organization-admin login was available. The organization AI Assistant page is therefore covered by automated tests only, not by a signed-in browser check.
