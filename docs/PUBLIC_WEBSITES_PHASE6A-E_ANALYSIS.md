# Public Websites (Phases 6A–6E): Analysis and Plan

Date: 27 Nov 2026. This is a read-only analysis. No code, data or migrations were changed.

**Goal:** the Application Owner gets its own SaaS landing page that sells Kini EduHub to institutes. Every institute gets its own public website that sells its courses to students. Everything runs on one React frontend, one ASP.NET Core backend and one MySQL database, with tenant isolation.

## 1. What exists today

| Area | Today | Where |
|---|---|---|
| `/` and the landing routes (`/about`, `/programs`, `/placements`, `/contact` …) | **KINI's own institute site.** Branding, hero, mentors (`mentorsData.js`), success stories and placements are hard-coded for KINI | `frontend/src/landing/**`, `landingRoutes.jsx` |
| Course catalogue on that site | `GET /api/v1/courses/public` (anonymous) returns **published courses of every active institute** | `CourseController.GetPublicCourses`, `courseCatalogService.js` |
| In-app `/courses`, `/courses/:id`, wishlist | Mostly sample data (`shared/data/coursesData.js`). The live call goes to `/api/v1/courses`, which needs sign-in, so guests get 401 | `features/courses/**` |
| Guest enrollment and checkout | Works per institute: the server takes the institute from the course. The fee QR / UPI is the institute's own, and online UPI goes to the institute's own YOUPI merchant (Stage 4). The page text is KINI-branded ("Verified by KINI Edutech") | `features/enrollment/**` |
| Institute onboarding | Already built in Phases 1–4: `/subscription-plans` (live plans), `/register-institute`, `/subscription-checkout`, `/subscription-status`, Super Admin approval and activation. Subscription fees go to the Owner's account | `features/subscription/**`, `RegisterInstitute.jsx` |
| Institute identity | `OrganizationId`, `OrganizationCode` (`ORG-0003`), name, logo, description, address, phone, email, website. **No public handle (slug), brand colours, banner, about text, testimonials or publish state** | `Models/Organization.cs` |
| Mentors | Name, email, phone, status. **No public bio, photo or skills**; email and phone must never be public | `Models/Mentor.cs` |
| Contact form | `POST /api/GetInTouch` is anonymous, but it doesn't record **which institute** the lead is for, and replies "Thank you for contacting Kini EdX Hub" | `GetInTouchController.cs` |
| Institute dashboard | Has Payment Settings (UPI and QR) and Online UPI (Stage 4). No Website Management | `features/organization/**` |

## 2. Findings

**W1. (High, live today) KINI's public site shows other institutes' courses.**
- `/api/v1/courses/public` has no institute filter. KINI's landing catalogue lists all 11 published courses, including "Stage6 Course A" (Test Institute A) and "Stage6 Course B" (Test Institute B).
- A student on KINI's site can enrol into another institute. The payment then goes to that institute, and the student never meant to buy from it.
- **Fix without a migration:** give the public catalogue an institute scope chosen by the server (a site handle, or KINI's id from configuration), and make KINI's site request only its own courses.

**W2. (High, for 6B) There is no public handle per institute.**
- `/institute/abc`, and later `abc.kinieduhub.com`, need a unique, URL-safe, reserved-word-checked slug. That needs a new column, which means a migration with your approval.
- `OrganizationCode` (`ORG-0003`) works as an internal code, but it isn't a brand.

**W3. (Medium) The KINI site is hand-built.**
- Its pages are bespoke components with hard-coded content. They can't become the generic institute template without rebuilding them.
- **Recommendation:** keep KINI's bespoke site as it is. Build a new dynamic template for every other institute, and move KINI onto the template later only if you want that.

**W4. (Medium, privacy) Mentor profiles.**
- A public mentor card needs separate, opt-in public fields: display name, photo, headline, bio and skills.
- It must never expose the mentor's login email or phone.

**W5. (Medium) Contact leads aren't tied to an institute.**
- Each institute site needs its own enquiry inbox. The SaaS site needs "Book a Demo" leads that go to the Owner.
- The current `GetInTouch` table has no institute field.

**W6. (Low) The checkout and guest pages say "KINI Edutech".**
- On an institute's site they should show that institute's name and logo.
- The server already knows the institute from the course.

**W7. (Info) Things that already work per institute and can be reused:**
- the course fee UPI and QR;
- the YOUPI merchant;
- enrollment approval;
- Super Admin approval and suspension;
- the subscription plans API.

## 3. Proposed architecture

```
kinieduhub.com /            → 6A  Kini EduHub SaaS landing (Owner)   → plans → register institute → pay Owner → SA approval
kinieduhub.com /institute/{slug}/…  (local + fallback)
{slug}.kinieduhub.com /…            (6E, host-based)               → 6B  institute site (published content only)
                                                                     → courses → enrol → pay the institute's own UPI → institute approval
Organization dashboard → Website Management (6C) → draft → preview → publish
```

**Tenant resolution**
- The **server** resolves the institute from the slug or host. A public request never carries a trusted `organizationId`.
- Public endpoints return **published** content only, for **Active** institutes only. A suspended or archived institute's site goes offline.

**New public API (anonymous, rate-limited):**
- `GET /api/v1/public/sites/{slug}`: branding, home sections, about, contact.
- `/courses` and `/courses/{id}`: only that institute's public courses.
- `/mentors`: opt-in public profiles only.
- `/batches`: upcoming, open batches.
- `/testimonials`: approved testimonials only.
- `POST /enquiries`: a lead for that institute.

**Content safety**
- Text is stored and shown as plain text, or a small sanitised markdown subset; no raw HTML.
- Images go through the existing private storage checks (type and size) and are served only once published.
- Colours are validated hex values.

## 4. Phases

### 6A: Application Owner SaaS landing (no migration)
- **Pages:** Home, Features, Solutions, Pricing, About, Contact, Book a Demo, Register Your Institute, Login.
- **Pricing:** comes from the existing `/api/v1/public/subscription-plans`, so there are no hard-coded prices.
- **Book a Demo / Contact:** store leads for the Owner. This reuses the `GetInTouch` table with a "platform" source if its columns allow it; otherwise it needs a small migration.
- **Placement:** this needs **decision D1**.

### 6B: Dynamic institute sites
- Add the `Slug` column (migration) and resolve institutes by slug.
- Build the public site API above and a responsive institute template:
  - home with banner, about, courses, course details, mentors, upcoming batches, testimonials and contact;
  - "Enroll now" into the existing guest checkout, carrying the institute's name and logo.
- Fix W1 here, or immediately; see §6.

### 6C: Website Management (institute dashboard)
- **Sections:**
  - landing page settings;
  - logo and brand colours;
  - banners;
  - which courses are public;
  - mentor public profiles (opt-in);
  - testimonials (add, approve or hide);
  - contact information;
  - payment configuration (links to the existing Payment Settings and Online UPI);
  - domain settings (6E);
  - preview and publish.
- **Storage:** a website row per institute holding draft and published content, plus testimonial and mentor-profile tables. This is a migration and needs approval.
- **Rules:** only the institute's admins can edit, and publishing is audited.

### 6D: Onboarding integration
- The SaaS landing links to plans, registration and payment; this wiring reuses Phases 1–4.
- **New:** the institute picks its slug at registration (unique; Super Admin can change it).
- The site starts **unpublished** until the institute publishes it.
- Super Admin can take a site offline. The site follows the institute's status, and plan expiry follows **decision D4**.

### 6E: Subdomains and custom domains
- **Host-based tenant middleware:** `{slug}.kinieduhub.com` resolves the institute.
- **Custom domains:** verified with a DNS TXT record before they work. CORS and the allowed hosts come from verified domains only.
- **Infrastructure:** wildcard DNS and TLS certificates, plus sign-in sessions and cookies scoped per host.
- **Local testing:** `abc.localhost:5173`, which Chrome resolves without any DNS change.
- The deployment and infrastructure parts overlap Phase 7.

## 5. Decisions needed

**D1. What `/` becomes.**
- **(a) Recommended for now:** keep `/` as KINI's site and put the SaaS landing at `/platform`. Later, when `kinieduhub.com` (Owner) and KINI's own domain are separate, the host decides.
- **(b)** Make `/` the SaaS landing now and move KINI's site to `/institute/kini`. This breaks KINI's existing URLs unless redirects are added.

**D2. KINI's site.**
- **(a) Recommended:** keep KINI's bespoke pages and build the template for other institutes.
- **(b)** Rebuild KINI onto the template.

**D3. Who sets the slug.**
- **Recommended:** the institute proposes it at registration, and Super Admin can change it. It is unique, lowercase, 3–30 characters, and checked against reserved words (`admin`, `api`, `www`, `super-admin` …).

**D4. Plans and the website.**
- Is a public website available on every plan, or only some? Are custom domains Professional/Enterprise only?
- When a subscription expires, should the site stay online, or go offline after the grace period?

**D5. Testimonials.**
- Entered by the institute (**recommended**), or submitted by students and approved by the institute?

## 6. W1: fixed (27 Nov 2026)

**What changed:**
- `GET /api/v1/courses/public` now returns only the published courses of the institute the main site belongs to. That institute is set by the new server setting `PublicSite:OrganizationId`, which defaults to 1 (KINI).
- The browser can't change the scope.
- No migration was needed.

**Files:**
- `backend/Models/PublicSiteOptions.cs`
- `CourseController.GetPublicCourses`
- `Program.cs` (`Configure<PublicSiteOptions>`)
- the comment in `courseCatalogService.js`

**Tests:** new `backend.Tests/PublicCatalogueScopeTests.cs`. All 268 backend tests pass.

**Live check:** after restarting the backend, the catalogue returns KINI's 9 courses only; Stage6 Course A and Stage6 Course B are gone. KINI's home page loads its course cards from it.

**Not changed:** `GET /api/v1/courses/public/{id}` (single course details). The frontend doesn't use it, and each course still belongs to its own institute. Phase 6B gives each institute site its own scoped endpoints.

## 7. Confirmed decisions (27 Nov 2026)

| | Decision |
|---|---|
| **D1** | `/` stays KINI's existing website. The Kini EduHub SaaS landing goes at **`/platform`**. Registration and plans stay at `/register-institute` and `/subscription-plans`. |
| **D2** | KINI's custom pages, layout, branding and behaviour stay unchanged. New institutes use the shared dynamic template. |
| **D3** | The institute chooses a unique slug at registration (`/institute/{slug}`). Super Admin can change it. An old slug keeps redirecting to the new one. |
| **D4** | Every plan includes a hosted website and the shared Kini address. Custom domains are for Professional and Enterprise. Customisation and SEO follow plan permissions (Basic / Advanced / Full). The site stays online during the plan's grace period (7 days on the current plans); after that it shows a renewal message. Website content and institute data are never deleted. |
| **D5** | Institute Admins add, edit and delete testimonials. A testimonial appears only once it's published. Student-submitted testimonials are a possible later addition. |

## 8. Implementation plan (6A and 6B first, in small tested stages)

**Ground rules:**
- Reuse the existing pieces:
  - the plans API;
  - `PlatformFeatures` / `PlanFeatures` for plan gating;
  - `SubscriptionStatus` and `GraceDays` for the expiry rule;
  - `GetInTouch` for enquiries;
  - private file storage for images;
  - the existing guest enrollment and checkout.
- No new payment gateway or duplicate tables.
- The **enrollment and YOUPI payment flows are not modified.** "Enroll now" on an institute site uses the existing cart and `/enrollment` exactly as KINI's site does.
- Every migration is shown first (SQL, affected tables, backfill, rollback) and waits for your approval. Nothing is committed or deployed.

### Stage 6A.1: `/platform` SaaS landing (frontend only; no migration)

**Sections:** Home (hero), Features, Solutions, Pricing, About, Contact, Book a Demo.

**Pricing:** comes from the live `GET /api/v1/public/subscription-plans`, so there are no hard-coded prices. Plan cards link to `/register-institute?plan=…&cycle=…`, the existing flow.

**Navigation:**
- Home, Features, Solutions, Pricing, About and Contact are anchors on the page.
- "Register your institute" → `/register-institute`.
- Login → the institute login.
- "Book a Demo" opens the form from stage 6A.2. Until then it's a mailto link to the Owner's support email from Platform Settings.

**Design:** follows the existing public pages and design tokens; KINI's pages are untouched.

**Tests:** a frontend build plus a browser check at desktop and mobile widths.

### Stage 6A.2: Demo and contact leads (migration M1)

**M1** adds two nullable columns to `GetInTouch`:
- `OrganizationId` (`NULL` = Kini EduHub platform);
- `Source` (`platform-demo`, `platform-contact`, `institute-site`).

Existing rows stay as they are, so no backfill.

**API:** `POST /api/v1/public/platform/enquiries` (anonymous, rate-limited, validated).

**Super Admin:** a read-only "Leads" list (permission `organizations.view`).

**Copy:** the confirmation text becomes "Kini EduHub" for platform leads.

### Stage 6B.1: Institute slug (migration M2)

**M2:**
- `Organizations.Slug`: unique, nullable, 3–30 characters of `a-z 0-9 -`, with reserved words refused.
- New table `OrganizationSlugRedirects`: `OldSlug` (unique), `OrganizationId`, `CreatedAt`.

**No automatic backfill:**
- Existing institutes (KINI, narsh it, Test A, Test B) get a slug only when an institute admin or Super Admin sets one.
- KINI doesn't need one, because its site is `/`.

**APIs:**
- Registration gets a "Website address" field with a live availability check (`GET /api/v1/public/organizations/slug-available?slug=`, rate-limited).
- Super Admin gets "Change website address" on Organization details. The old slug is stored as a redirect.

### Stage 6B.2: Public site API (read-only)

**Endpoints:**
- `GET /api/v1/public/sites/{slug}`: name, logo, description, address, phone, email and website. This is the profile data that already exists.
- `GET …/{slug}/courses`, `…/courses/{id}` and `…/batches`: only that institute's public courses and open batches. A course of another institute returns 404.

**Resolution:** by slug on the server, never by an id from the browser.

**Old slugs:** the response is `{ redirectTo: "<new slug>" }`, and the frontend replaces the URL.

**Visibility rule:**

| Institute state | Public result |
|---|---|
| Not Active (pending, suspended, archived) | 404 |
| Subscription Active, Trial or GracePeriod, or institute on the Legacy policy | Online |
| Past the grace period (Expired) | `{ status: "unavailable", message: renewal text }`; no content is sent, nothing is deleted |

**"Published" control:** arrives with the website settings in 6C. Until then a site is visible once it has a slug, because only an institute admin or Super Admin can set one.

### Stage 6B.3: Institute template (frontend)

**Routes:** `/institute/:slug`, `/institute/:slug/courses`, `/institute/:slug/courses/:courseId` and `/institute/:slug/contact`.

**Layout:**
- the institute's logo and name;
- a hero built from the description;
- course cards with live prices;
- upcoming batches;
- contact details;
- "Enroll now", which adds the course to the existing cart and opens the existing `/enrollment?courseId=…`.

**Not yet:** mentors, testimonials, banners and colours come in 6C, after the 6C data exists.

### Stage 6B.4: Tests

**Backend tests:**
- slug rules and uniqueness;
- redirects;
- tenant isolation (A's slug never returns B's courses);
- suspended or archived institute → 404;
- expired past grace → unavailable;
- grace period → online.

**Browser:** check Test Institute A and Test Institute B side by side, and that KINI's `/` is unchanged.

### Later stages (planned now, built after 6A/6B are approved and tested)

**6C, Website Management:**
- An `OrganizationWebsites` table holding draft and published content, banners, colours, SEO fields and the publish state.
- An `OrganizationTestimonials` table.
- Opt-in public mentor profile fields.
- Image uploads.
- Preview and publish, with an audit entry.
- Plan gating through new feature codes, seeded by a migration:
  - `website.customization.advanced` (Professional, Enterprise);
  - `website.customization.full` (Enterprise);
  - `website.seo.advanced` (Professional, Enterprise).

**6D, Onboarding:**
- Slug chosen at registration (from 6B.1).
- The site stays unpublished until the institute publishes it.
- Super Admin can take a site offline.

**6E, Domains:**
- Host-based tenant resolution for `{slug}.kinieduhub.com`.
- Custom domains: feature `website.custom-domain` (Professional, Enterprise), verified with a DNS TXT record. CORS and the allowed hosts come from verified domains only.
- Wildcard DNS and TLS certificates; this deployment work overlaps Phase 7.

### Order and approval points

| Stage | Migration? | Needs your approval |
|---|---|---|
| 6A.1 `/platform` page | No | Start |
| 6A.2 Leads | M1 (2 columns on `GetInTouch`) | M1 |
| 6B.1 Slug | M2 (1 column + 1 table) | M2 |
| 6B.2–6B.4 Public site API, template, tests | No | Start |

## 9. Stage 6A.1 done (27 Nov 2026): `/platform` SaaS landing

**What was built** (frontend only; no backend change, no migration):
- `frontend/src/features/platform/pages/PlatformLanding.jsx` and `platform.css`, with all styles scoped under `.kp`.
- Route `ROUTES.PLATFORM = "/platform"` in `AppRoutes.jsx`.
- KINI's `/` and its landing pages are unchanged.

**Sections, in order:**
1. **Hero.** "Run your institute." beside an example of the UPI payment verification queue, with a "₹0 of your students' fees passes through Kini EduHub" panel.
2. **Fees.** "Your UPI, your fees." The visitor types an institute's details and sees the student's payment card update.
3. **Find your plan** (the live part of the page). Controls for students, centres, HR & payroll and billing cycle pick a plan from the **live plans API**. It shows the price and the yearly saving, and links to `/register-institute?plan=…&cycle=…`.
4. **From sign-up to first class.** The four real steps, each with a small product screen.
5. **Pricing.** A table built from the live plans API; on narrow screens, one block per plan.
6. **About.**
7. **Questions.** Eight answers taken from the real rules: fees go to the institute, UTR verification, approval, plan changes, grace period then read-only, data kept apart, logins.
8. **Book a demo.** A `mailto:` link with the email pre-filled, until 6A.2. It uses the support email from Platform Settings, or `hello@kinieduhub.com` while that setting is empty.
9. **Footer.** Includes the photo credits.

**Design:**
- Direction "The printed annual" (seed 1719948373), with the brand colours and font kept from Platform Settings and the app (navy #0B2A5B, orange #F97316, Sora).
- Two section blueprints were swapped for honest reasons:
  - pricing → "Plans as a large table", because there are 3 plans, not 2;
  - about → "Side facts, wide paragraph", because there is no founder portrait.

**Checks:**
- **Inspector:** 0 FAIL at 1440, 768 and 390 px. One WARN: no video. No honest clip fits a software product, whose pictures are its own interface.
- **Lint:** clean.
- **Build:** `vite build` passes.
- **Live controls**, verified in the browser: 60 students → Basic; 600 → Enterprise; HR on → Professional; yearly → ₹49,990, saving ₹9,998.
- **Network:** the page calls only the public plans and platform-info APIs, both 200.

**Photos** (open licence, credited in the footer, files in `frontend/public/platform/`, credits in `credits.json`):
- "Students inside of a classroom of a local college in Howrah district of West Bengal, India" by Billjones94, CC BY-SA 4.0, Wikimedia Commons: <https://commons.wikimedia.org/w/index.php?curid=122479799>
- "Bangalore street trees 4" by T. R. Shankar Raman, CC BY-SA 4.0, Wikimedia Commons: <https://commons.wikimedia.org/w/index.php?curid=72609332>

**Sample content to confirm before launch:**
- The example institute "Sai Tech Academy" / `saitech@okaxis`.
- The student names, courses, amounts and UTRs in the example screens.
- Invoice `KINI-2026-00014`.
- The fallback email `hello@kinieduhub.com`. Set the real support email in Super Admin → Platform Settings.
- "In daily use at KINI, our own institute" and the About paragraph.

**Notes:**
- The public plans API also returns `activeSubscribers` for each plan. The page doesn't show it, but it's public business data and should probably be removed from that API.
- The app-wide Kini Assistant button floats over this page too. It isn't part of this page.
- Design working files are in `frontend/.taste-skill/` (direction, screenshots). They aren't git-ignored.

## 10. Stage 6A.2 prepared (27 Nov 2026): demo and contact leads, migration M1 (NOT applied)

**Code (written, built, tested; the running backend has not been restarted on it):**
- `backend/Services/PlatformLeadService.cs`: validates and stores /platform enquiries in the existing `get_in_touches` table with `OrganizationId = NULL` and `Source = platform-demo | platform-contact`. A hidden spam-trap field stores nothing and answers the same as success.
- `backend/Controllers/PlatformLeadControllers.cs`:
  - `POST /api/v1/public/platform/enquiries`: anonymous, rate-limited (`PublicEnrollmentWrite`), 16 KB body limit.
  - `GET /api/v1/super-admin/leads?source=&search=&page=&pageSize=`: Super Admin with `organizations.view`. It lists only platform leads, never an institute's enquiries or older rows with no source.
- `GetInTouch` model: `OrganizationId`, `Source`, `EnquirySources`. The main-site contact form now stores `PublicSite:OrganizationId` (KINI) with `Source = institute-site`.
- **Security fix:** `GET /api/GetInTouch` and `/api/GetInTouch/{id}` were readable by any signed-in user, including students. They now need Super Admin with `organizations.view`. The frontend never called them.
- Frontend:
  - The /platform contact section now has a "Book a demo / Ask a question" form, with email kept as an alternative.
  - New Super Admin page **Leads** (`/super-admin/leads`), listed under Institutes and needing `organizations.view`.
- Tests: `backend.Tests/PlatformLeadTests.cs` (8). The full suite passes 276/276. Lint and build pass, and the inspector shows 0 FAIL.

**Migration M1** `20261127082216_AddEnquirySourceAndOrganization`; review SQL is in `database/phase6a2_enquiry_source.sql`.
- Table: `get_in_touches` only. It gains `OrganizationId int NULL`, `Source varchar(30) NULL` and an index on (OrganizationId, Source, CreatedDate).
- Backfill: none. Existing rows stay NULL, because their owner can't be verified (0 rows locally).
- Data loss: none.
- Rollback: `dotnet ef database update 20261126154534_AddOrganizationYoupiMerchants`, or the manual SQL in the review file.
- No foreign key on `OrganizationId`, because NULL means Kini EduHub. The server sets it; it never comes from the browser.

## 11. /platform refinement to the reference brief (27 Nov 2026)

Frontend only, plus one optional field on the (not yet migrated) demo endpoint. `/`, registration, subscription checkout, YOUPI and student payments are unchanged.
- Header: Features, Pricing, About, FAQs, Login and an orange "Register institute" button.
- Hero:
  - The brief's sentence, with "Register your institute" and "Explore plans" buttons.
  - The preview is now an institute overview (students, batches, admissions, verified fees) plus the fee verification table, labelled "Sample data".
- UPI section:
  - Explains that course fees go to the institute's own UPI and the subscription is billed separately.
  - Explains verification by UTR. Where Online UPI is set up, payments are detected but still confirmed by the institute.
  - Adds a sample payment history.
- Find your plan: the brief's intro sentence. The button reads "Choose {plan}" and preselects that plan and billing cycle.
- Steps: 6 numbered steps in a real ordered list. Step 6 says honestly that hosted websites come later.
- Pricing:
  - New rows: Batches, HR & payroll and Support. These are derived from each plan's own feature list, including inherited "Everything in X".
  - No plan is marked as recommended, because the plans have no such setting.
- FAQ: 13 answers, each checked against the code. Websites and custom domains are answered as "Not yet".
- Demo form:
  - Fields: institute name, contact person, email, mobile, institute type and message.
  - `InstituteType` is checked against a fixed list on the server and added to the message text, so no schema change is needed.
  - Submitting still needs migration M1.
- Footer: description and links to Product, Institutes and Contact. The support email appears only when one is set in Platform Settings; the invented `hello@kinieduhub.com` fallback is removed. There are no Privacy or Terms links because those pages don't exist.
- Palette: the brief's navy #102F5B, orange #FF790F and backgrounds. The muted text is #5F6A7D instead of #667085, so it meets 4.5:1 contrast.

Screenshots are in `frontend/.taste-skill/platform-shots/`.

## 12. /platform restyled to the owner's second mockup (27 Nov 2026)

Frontend only (`PlatformLanding.jsx` and `platform.css` rewritten). Data sources are unchanged: plans API, platform info, and the demo endpoint (which still needs M1).
- **Layout:** sticky header; split hero with a sample dashboard (sidebar, stats, admissions chart, recent payments); navy/orange "Your UPI, your fees" band with a student fee card; three plan cards with a Monthly/Yearly switch; 5 icon steps; centred pricing table; About with photo; two-column FAQ accordion; form plus photo; navy footer.
- **Where the mockup differs from the data:**
  - "Most Popular" is shown as "Recommended" on Professional. This is a page setting (`RECOMMENDED_PLAN_CODE`), because no plan has subscribers yet.
  - Website, customization and SEO rows and bullets are left out, because the plans don't have those settings until 6B.
  - Social icons and Privacy/Terms links are left out, because no verified accounts or pages exist.
  - "Use YOUPI securely" became "Pay by UPI".
  - The QR on the fee card is a decorative sample, not a payable code.
- **Removed:** the scroll-reveal animations and the plan-finder slider, since the mockup replaces them with cards.

## 13. Plan: website template chosen at registration (proposed 27 Nov 2026, NOT started)

### What exists today (inspected)
- **Registration:** `/register-institute` is one page (institute details plus plan and cycle). It calls `POST /api/v1/public/subscription-checkout` (`PublicCheckoutDto : OrganizationApplicationDto` plus `PlanId` and `BillingCycle`).
  - The server first validates the plan (`ValidatePublicSelectionAsync`), then creates the institute (`ApplyAsync`), then creates the order (`CreatePublicCheckoutAsync`). It returns a checkout key.
  - The browser then goes to `/subscription-checkout`, or `/subscription-status` for a trial. Nothing is kept if the page is refreshed.
- **Plan entitlements are real data, managed by Super Admin:**
  - `PlatformFeatures` (code, category, active) and `PlanFeatures` (plan ↔ feature), plus per-institute overrides and a change history.
  - They are edited in Super Admin → Features → "Plan features".
  - Categories are stored as text, so a new `Website` category needs no schema change.
  - `adv.custom-branding` already exists (Enterprise).
  - `SubscriptionPlan.FeaturesJson` is display text only and is not used for permissions.
- **Website data:** no website configuration model exists. `Organizations` has `LogoUrl`, `Description`, address and phone fields, and `Website`, which is the institute's own external URL. So one new table is needed; it is not a duplicate.

### Proposed design
**Templates are features.** Each template is a `PlatformFeature` in category `Website`, seeded by the migration:

| Feature code | Basic | Professional | Enterprise |
|---|---|---|---|
| `website.template.modern-academy` (default) | ✓ | ✓ | ✓ |
| `website.template.professional-institute` | | ✓ | ✓ |
| `website.template.tech-academy` | | ✓ | ✓ |
| `website.template.premium-education` | | | ✓ |
| `website.customization.advanced` | | ✓ | ✓ |
| `website.customization.full` | | | ✓ |

Super Admin can change any tick later in Features → Plan features. The code only knows the template ids and reads permissions from `PlanFeatures`, plus any institute override.

**Migration M2** replaces the slug-only M2 from section 8 and pulls part of 6C forward:
- `Organizations.Slug`: unique, nullable; the rules are in section 8.
- New table `OrganizationSlugRedirects`.
- New table `OrganizationWebsites`, one row per institute:
  - `OrganizationId` (unique, FK), `TemplateCode`, `Status` (`Draft` / `Published` / `Offline`);
  - `DraftJson`, `PublishedJson`, `PublishedAt`, `PublishedBy`;
  - `UpdatedAt`, `ConcurrencyStamp`.
- Seed rows for the 6 features above, plus the `PlanFeatures` ticks shown.
- No backfill:
  - Existing institutes get a website row only when their admin opens Website settings, starting on the plan's default template.
  - KINI keeps `/` (D2).

**APIs:**
- `GET /api/v1/public/website-templates?planId=` returns each template's id, name, description and preview image, plus `available` for that plan. The server works this out from `PlanFeatures`.
- `POST /api/v1/public/subscription-checkout` gains `WebsiteTemplate`, and `Slug` (D3).
  - The server checks that the template feature is active and included in the chosen plan. For a trial, the trial's plan counts.
  - It refuses anything else with a field error, and never trusts what the browser says is allowed.
- The institute, its order and its website row (`Status = Draft`) are created in **one database transaction**. A half-registered institute can't be left behind.
- Institute Admin (6C):
  - `GET`/`PUT /api/v1/organization/website`, gated by the customization features;
  - `POST …/website/preview`, which only the admin can see;
  - `POST …/website/publish`.
- Public site: `GET /api/v1/public/sites/{slug}` (6B.2). It shows content only when **all** of these are true:
  - the institute is Active (verified and approved);
  - the subscription is Active, Trial or in its grace period;
  - the website is Published.

  Otherwise it returns 404, or "unavailable" after the grace period. Courses are filtered by that institute's id on the server.

**Registration page (frontend), a 3-step wizard before payment:**
1. Institute details.
2. Plan and cycle.
3. "Choose Your Institute Website":
   - Four cards, each with a real screenshot of our own template, its name, a description, Preview and Select, and a selected state.
   - Templates that aren't available show which plan unlocks them.
   - The website-address (slug) field with an availability check.
   - "Continue to payment" calls the existing endpoint. Steps 4–6 stay as they are: YOUPI checkout, verification and approval, then activation.

Plan, cycle and template are kept in the URL (`?plan=&cycle=&template=`). The details form is kept in `sessionStorage`, which belongs to the tab and is cleared after a successful submit. So going back or refreshing keeps everything, and no personal data goes into the URL.

**Preview:** `/website-templates/:id/preview` shows the template full screen with **sample** institute data, plus the name typed in step 1 (kept in the browser only). It never shows another institute's data.

**Templates:** four original React templates built for Kini EduHub, each using the same data:
- logo and name;
- hero and banner;
- about;
- courses with live prices;
- upcoming batches;
- mentors (opt-in, 6C);
- contact;
- "Enroll now" through the existing cart and `/enrollment`.

The reference images (Colorlib, Bistank, a personal portfolio, a Dribbble shot) are only a guide to style. They are other people's designs and will not be copied. Card screenshots are taken from our own templates by a script.

**Plan changes:** if an institute later moves to a plan without its template, its site switches to the plan's default template. The chosen template is kept, so upgrading restores it. Nothing is deleted.

### Stages (each tested before the next; migrations wait for approval)
1. **6B.1, M2** (above): migration, models, seed, tests. Needs your approval to apply.
2. **6B.2:** template catalogue API; registration validation and transaction; wizard steps 1–3 with saved progress; tests.
3. **6B.3:** the four templates, the preview route and the card screenshots.
4. **6B.4:** public site API, `/institute/:slug`, and the visibility rules and tests (A and B side by side, suspended → 404, past grace → unavailable).
5. **6C:** Institute Admin website settings (permitted sections only), preview and publish.

KINI `/`, subscription checkout, YOUPI and student payment flows are not changed.

## 14. Exact changes: "Choose Your Default Landing Page" on /register-institute (proposed 27 Nov 2026, NOT started)

Replaces the separate-wizard idea in section 13. The new section goes on the same page, directly below "Choose your plan". The institute details and plan UI stay as they are.

### Current page (inspected)
`frontend/src/features/auth/pages/RegisterInstitute.jsx` is one form:
- "Institute details" (`OrganizationDetailsFields`);
- "Choose your plan" (plan cards, billing cycle, summary);
- "Continue to payment".

`plan` and `cycle` are read from the URL once, but not written back when changed. Typed details are lost on refresh. Submit calls `POST /api/v1/public/subscription-checkout`, or `/organizations/register` when there are no plans.

There is no website model, API or template anywhere yet, so the pieces below are new and don't duplicate anything. Template permissions use the existing `PlatformFeatures` / `PlanFeatures`, which Super Admin edits in Features → Plan features.

### Backend
1. **Migration M2** (shown for approval before applying):
   - New table `OrganizationWebsites`, one row per institute: `OrganizationId` (unique FK), `TemplateCode`, `Status` (`Draft` / `Published` / `Offline`), `DraftJson`, `PublishedJson`, `PublishedAt`, `PublishedBy`, `CreatedAt`, `UpdatedAt`, `ConcurrencyStamp`.
   - `Organizations.Slug` and `OrganizationSlugRedirects` (from 6B.1). They're included so a second migration isn't needed later; no slug field is added to registration in this step.
   - Seed rows: features `website.template.modern-academy`, `…professional-institute`, `…tech-academy`, `…premium-education`, `website.customization.advanced` and `website.customization.full`, with the plan ticks from section 13.
   - No backfill. Existing institutes and KINI are not touched.
2. **Template catalogue in code:** id, name, description, preview image and feature code for the 4 templates. The templates are React code, so their list lives with them. **Who may use which comes only from `PlanFeatures`.**
3. **`WebsiteTemplateService`:**
   - `ListForPlanAsync(planId)` returns each template with `available`, the plan that unlocks it, and the plan's default (its first available template).
   - `EnsureAllowedAsync(planId, templateId)` requires the template's feature to be active and ticked for that plan.
4. **`GET /api/v1/public/website-templates?planId=`:** anonymous and rate-limited (`PublicEnrollmentRead`).
5. **`PublicCheckoutDto.WebsiteTemplate`** (required whenever plans exist):
   - `Start` checks the plan, cycle and template before anything is created.
   - It then creates the institute, the order and the `OrganizationWebsites` row (`Draft`) in one transaction.
   - The no-plans path (`/organizations/register`) gets the default template.
6. **Approval and payment are unchanged.** The row stays `Draft` and nothing is public. Super Admin's organization details show the chosen template, read-only.
7. **Tests:**
   - catalogue availability per plan, and after a Super Admin tick change;
   - a template not allowed on the plan is refused with a field error;
   - an unknown template is refused;
   - nothing is created when validation fails;
   - the website row is created as `Draft`;
   - the approval flow is untouched.

### Frontend
1. **The section in `RegisterInstitute.jsx`, below "Choose your plan":**
   - Title "Choose Your Default Landing Page" and the description you gave.
   - A new `TemplatePicker` shows 4 cards. Each has a thumbnail, name, description, "Preview website", "Select template", and a clear selected state (ring, check and "Selected"). Only one can be selected.
   - Templates not allowed on the chosen plan are greyed out and say "Available on Professional" (or whichever plan unlocks them).
2. **Preselect and plan changes:**
   - The plan's default (Modern Academy, marked "Recommended") is preselected.
   - When the plan changes, the list is reloaded. If the current choice is no longer allowed, it switches to the new plan's default and shows a visible note, for example: "Premium Education isn't included in Basic, so Modern Academy is selected."
   - The server validates the choice again on submit.
3. **Kept on back and refresh:**
   - `plan`, `cycle` and `template` are written to the URL with `replace`.
   - The typed details are kept in `sessionStorage` for that tab only, and cleared after a successful submit. No personal data goes in the URL.
4. **Submit sends `websiteTemplate`.** "Continue to payment" leads to the existing YOUPI checkout, unchanged.
5. **Preview route `/website-templates/:id/preview`:** opens in a new tab and shows the template full screen with sample institute content and a "Preview" ribbon. It never shows real institute data.
6. **Templates:** four original templates, sharing one data shape and sample data, in the general style of your references (online-education, academy, tech-learning and university layouts). The Dribbble and theme designs themselves are not copied.

   Thumbnails are screenshots of our own templates, generated by a script into `frontend/public/website-templates/`. The same components later render the live institute site in 6B.4.

### Order
1. Backend and migration M2 written and tested; M2 shown, **not applied**.
2. After your approval: apply M2, then the templates, thumbnails, preview, the section on the registration page and the saved-progress handling.
3. Browser check: pick each plan, switch plans to see the reset note, refresh mid-way, and complete a trial registration with a test institute.

## 15. Step 1 done (27 Nov 2026): website template backend and migration M2 prepared (NOT applied)

**Code:**
- **Models:**
  - `Models/OrganizationWebsite.cs`: `OrganizationWebsite` (template, `WebsiteStatus` Draft/Published/Offline, draft and published JSON) and `OrganizationSlugRedirect`.
  - `Organization.Slug`.
  - The `FeatureCategory.Website` category.
- **`Services/Websites/WebsiteTemplateService.cs`:**
  - The catalogue (4 ids, names, descriptions, preview image paths, feature codes).
  - `ListForPlanAsync`: availability per plan from `PlanFeatures` (active features only), the plan's default, and the cheapest plan that unlocks each locked design.
  - `ResolveForPlanAsync`: server-side check, with field error `websiteTemplate`.
- **`GET /api/v1/public/website-templates?planId=`** (anonymous, rate-limited).
- **`POST /api/v1/public/subscription-checkout`:** new `websiteTemplate` field. It is checked against the plan before anything is created, and saved as a Draft website **in the same `SaveChanges` as the institute**.
  - The checked value travels in `ResolvedWebsiteTemplate`, marked `[JsonIgnore]` and `[BindNever]`, so a request body can't set it.
  - Emails and the order are created afterwards, as before.
- **No-plans registration** saves the default design. Institutes created by Super Admin get no website row until they set one up.
- **Super Admin institute details** (`GET …/organizations/{id}`) now return `websiteTemplate`, `websiteStatus` and `slug`.
- **Super Admin Features page:** the "Website" category was added to its fixed category list, so the new features appear there and their plan ticks can be changed.
- **Tests:** `backend.Tests/WebsiteTemplateTests.cs` (12). The full suite passes 288/288.

**Migration M2** `20261127101846_AddInstituteWebsites`; review SQL is in `database/phase6b_institute_websites.sql`.
- New tables `OrganizationWebsites` and `OrganizationSlugRedirects`; `Organizations.Slug` with a unique index.
- Seeds 6 `Website` features and their plan ticks.
- No backfill and no data loss.
- `Down` removes only what M2 added.
- **M2 comes after M1:** applying it applies M1 first.

## 16. M1 and M2 applied; step 2 done (27 Nov 2026)

**Migrations M1 and M2** were applied to the local `talentspheredb9` with a guarded script, after a state check.
- Backups are in `database/backups/*_before_m1m2_20261127_155351.json`.
- Plan ticks are as reviewed.
- The backend now runs the new build in test mode (terminal "backend test mode").

**Templates** (`frontend/src/features/institute-site/`):
- **`templates/`:** `ModernAcademy`, `ProfessionalInstitute`, `TechAcademy` and `PremiumEducation`. They are original designs that take one `site` data shape. `shared.jsx` holds the `EnrollLink`, `LogoMark` and `PhotoCredit` components; `siteFormat.js` holds the formatting helpers and sample photos. `index.js` is the registry.
- **`sampleSite.js`:** a fictional "Sai Tech Academy" that is only ever shown as sample content.
- **`pages/WebsiteTemplatePreview.jsx`:** the route `/website-templates/:templateId/preview` shows a template full screen with sample content and a "Preview" bar. It never loads real institute data.
- **Sample photos:** two openly licensed photos in `public/website-templates/photos/`, credited in `credits.json` and in each template footer. Tech Academy uses no photo.
- **Thumbnails:** `public/website-templates/*.webp`, made by `frontend/scripts/capture-website-templates.mjs` (rerun it after a template changes).

**Registration** (`RegisterInstitute.jsx`, `components/TemplatePicker.jsx`, `shared/services/websiteTemplatesApi.js`):
- "Choose Your Default Landing Page" sits below the plan section. Each card has a thumbnail, name, description, Preview, Select, a selected state, and "Available on <plan>" when locked.
- The plan's default is preselected. If a plan change makes the choice unavailable, the default is selected with a visible note.
- Plan, cycle and template are kept in the URL; the details in `sessionStorage`, cleared on success. `websiteTemplate` is sent with the registration.

**Browser checks:**
- Basic shows 1 of 4 available.
- Enterprise, then Premium, then back to Basic shows the note and resets to Modern Academy.
- A refresh keeps the name, plan and template.
- Desktop and phone layouts are fine.
- A trial registration with a test institute ("Website Template Test Institute", id 11, `.test` email) was saved as `PendingApproval` with a `Draft` website using `professional-institute`; Super Admin details show it.

Lint and build pass.

**Not yet:** the live institute site at `/institute/:slug` (6B.4) and Institute Admin website settings and publishing (6C).

## 17. Stage 6B.4 done (27 Nov 2026): live institute sites at /institute/:slug

**Backend** (no migration; uses M2's tables):
- **`Services/Websites/InstituteSiteService.cs`:**
  - `SlugRules`: 3–30 characters of `a-z 0-9` and single hyphens, with reserved words refused.
  - `GetPublicSiteAsync`: finds the institute by address on the server. It returns **online only if** the institute is Active, the website is Published, and the subscription isn't past grace (Legacy or no subscription counts as online). Past grace it returns "unavailable" with no content; anything else is not found, and an old address returns a redirect.
  - Courses are that institute's public, active, non-archived ones. Batches are open (Upcoming or Active, not full, not ended), at most 12.
  - The effective template is the chosen one while the current plan includes it, otherwise the plan's first included design. The choice is kept.
- **Super Admin actions:**
  - `SetSlugAsync`: duplicate addresses get a 409, including another institute's old address. The old address becomes a redirect, and going back to it removes that redirect. Audited.
  - `SetOfflineAsync`: take offline needs a reason; restore returns to how the institute left it. Audited.
- **`Controllers/InstituteSiteControllers.cs`:**
  - `GET /api/v1/public/sites/{slug}` (anonymous, rate-limited).
  - `GET /api/v1/super-admin/organizations/{id}/website` (`organizations.view`).
  - `PUT …/website/address` (`organizations.edit`).
  - `POST …/website/offline` and `…/restore` (`organizations.suspend`).
- **Tests:** `backend.Tests/InstituteSiteTests.cs` (21) cover isolation, draft/offline/inactive → not found, grace versus past grace versus Legacy, template fallback, redirects, address rules, and offline/restore. The full suite passes 309/309.

**Frontend:**
- **`pages/InstituteSitePage.jsx`** (route `/institute/:slug`):
  - Maps the API data to the template shape and follows redirects.
  - Shows "Website not found" or the "unavailable" notice.
  - "Enroll now" writes the same enrollment draft KINI's course cards use and opens the existing `/enrollment?courseId=…`. The enrollment and YOUPI flows are unchanged.
- **Templates** now handle real data:
  - Optional city, year, contact, level and duration; course duration is free text.
  - Highlights, mentors and batches are hidden when empty, and menu links appear only for sections that exist.
  - **Live sites don't show the sample photos**; they get a brand-colour hero until institutes upload a banner (6C).
- **Super Admin → Organization → "Website" tab** (`OrganizationWebsiteCard.jsx`): live status and the reason when not live, the chosen and shown design, the address editor, old addresses, and take offline/restore.

**Checked live:** Test Institute A (`/institute/test-institute-a`, Basic) and B (`/institute/test-institute-b`, Professional trial). Each shows only its own course, and A falls back from Premium to Modern Academy. Also checked:
- duplicate (409) and reserved (400) addresses;
- the rename redirect, in the API and the browser;
- offline making B's site not found, and restore bringing it back;
- "Enroll now" opening the existing enrollment page for A's course and institute;
- the unknown-address page;
- the Super Admin tab.

**Test data:**
- Orgs 3 and 4 now have addresses, plus Published website rows inserted directly (publishing is the institute's own step in 6C).
- Org 3 has a redirect row `test-academy-a`.

**Next: 6C**, Institute Admin website settings: banner, about, contact, section choices, preview and publish.

## 18. Stage 6C.1 done (28 Nov 2026): Institute Admin website settings (no migration)

**Backend:**
- **`Services/Websites/OrganizationWebsiteService.cs`:** the institute always comes from the token (`ITenantContext`), and plan features are checked with `IEntitlementService`, so Super Admin overrides count.
  - `WebsiteContent` is stored as JSON in `DraftJson` / `PublishedJson`: design, headline, about, show/hide batches, "How to join", phone, email and address, banner, and SEO title and description.
  - **Draft only until Publish.** Publish copies the draft, including the design, to the live site; it needs an address and refuses a site Kini EduHub took offline. Unpublish hides the site. Both are audited.
  - **Gating (server-side):**
    - Designs follow their template features.
    - The banner needs `website.customization.advanced` (403 otherwise).
    - SEO needs `website.customization.full`.
    - Publish strips anything the plan no longer includes.
  - **Address:** the institute sets it once (D3); later changes go through Super Admin, and the old address redirects.
  - **Banner:** PNG, JPG or WebP detected from the file content, up to 3 MB, stored in `wwwroot/uploads/website-banners/`.
  - **Stale edits** are refused with a 409, using `ConcurrencyStamp`.
- **`InstituteSiteService`:** the live site now uses the published content. `GetDraftPreviewAsync` renders the draft the same way, for that institute only.
- **`Controllers/OrganizationWebsiteController.cs`:** `/api/v1/organization/website` supports GET and PUT (draft), PUT `address`, POST/DELETE `banner`, GET `preview`, POST `publish` and POST `unpublish`. Roles are `OrganizationAdmin,Organization`.
- **Tests:** `backend.Tests/OrganizationWebsiteTests.cs` (11). The suite passes 320/320.

**Frontend:**
- **Organization → System → "Website"** (`/organization/website`): status and live link, the address (once), design cards with locks, content and visibility, the banner (locked below advanced), SEO (locked below full), Save/Discard (sticky), Preview draft, Publish/Unpublish.
- **`/organization/website/preview`:** a full-screen draft with a "Draft preview" bar, using the same route protection as the organization portal.
- **`siteData.js`:** the shared API-to-template mapping (institute text wins over profile text; uploaded images go through `resolvePhotoUrl`) and `useSiteHead` (title and meta description).
- **Templates:** use the institute's banner when present (sample photos only in samples), and hide "How to join" when turned off.

**Checked live** with each test institute's own admin:
- A (Basic): the draft stayed hidden until publish, then the live headline changed and the hidden phone was removed. Tech Academy, SEO and a banner were refused.
- B (Professional trial): a banner was uploaded, published and served, and the design was switched to Professional Institute.
- The admin page and the draft preview both render.

**Test data:** A and B now have published content, and B has a test banner file in `wwwroot/uploads/website-banners/`.

## 19. Proposed 6C.2: testimonials and opt-in mentor profiles (needs migration M3, NOT started)

- **`OrganizationTestimonials`** (new table): `Id`, `OrganizationId` (FK), `AuthorName` (100), `AuthorDetail` (100, e.g. "Full Stack .NET, 2025 batch"), `Quote` (600), `IsPublished` (default false), `SortOrder`, `CreatedAt`, `UpdatedAt`, `CreatedBy`, `ConcurrencyStamp`.
  - The Institute Admin adds, edits, orders and publishes them (D5). Only published ones are shown.
  - There are no star ratings and no invented quotes. Student-submitted testimonials are a later option.
- **Mentors** (3 new nullable or defaulted columns): `ShowOnWebsite` (default false), `PublicTitle` (100), `PublicBio` (500).
  - Only mentors the institute opts in appear, with name, title, bio and their existing photo. No email or phone ever.
- **No backfill.** Every existing mentor stays hidden.

## 20. Stage 6C.2 prepared (28 Nov 2026): testimonials and opt-in mentor profiles; migration M3 NOT applied

**Backend (written and tested; the running backend is still the previous build and must stay so until M3 is applied):**
- **Models:**
  - `OrganizationTestimonial` (in `Models/OrganizationWebsite.cs`).
  - New Mentor fields: `ShowOnWebsite` (default false), `PublicTitle` and `PublicBio`.
- **`Services/Websites/WebsitePeopleService.cs`:** always the signed-in institute's own records (another institute's id gives 404).
  - **Testimonials:** list, add (up to 30), edit with a stale check, delete. A name and quote are required, within the length limits. Only published ones are public (D5).
  - **Mentors:** list the institute's mentors and set show-on-website, title (required when shown) and bio.
- **Public site and draft preview:** published testimonials in their order, up to 12, and **active, opted-in** mentors, up to 12, with name, title and bio only. Email and phone are never sent.
- **Endpoints under `/api/v1/organization/website`:** `testimonials` (GET, POST, PUT `{id}`, DELETE `{id}`) and `mentors` (GET, PUT `{mentorId}`).
- **Tests:** `backend.Tests/WebsitePeopleTests.cs` (6). The full suite passes 326/326.

**Migration M3** `20261128155243_AddWebsiteTestimonialsAndMentorProfiles`; review SQL is in `database/phase6c2_testimonials_mentors.sql`.
- `Mentors` gets 3 columns: `ShowOnWebsite` NOT NULL DEFAULT 0, `PublicTitle` and `PublicBio` (nullable).
- New table `OrganizationTestimonials` with an FK to Organizations (RESTRICT) and one index.
- No backfill (all 9 existing mentors stay hidden) and no data loss.
- Rollback: `dotnet ef database update 20261127101846_AddInstituteWebsites`.

**After approval:** apply M3, restart the backend, then the frontend. That means a "Testimonials" and "Mentors on your website" section on the Website page, and testimonial and mentor sections in the four templates (sample content included).

## 21. M3 applied, 6C.2 UI done, and 6D done (29 Nov 2026)

**M3** (`20261128155243_AddWebsiteTestimonialsAndMentorProfiles`) was applied locally after backing up `Mentors` and `__EFMigrationsHistory` to `database/backups/*_before_m3_20261128_235147.json`. All 9 mentor rows were unchanged, and none is shown on a website.

**6C.2 UI:**
- **Organization → Website, "People on your website"** (`components/WebsitePeoplePanels.jsx`). These save immediately and need no Publish.
  - **Testimonials:** add, edit, show or hide, set the order and delete, up to 30. A stale edit gets a 409 and the list reloads.
  - **Mentors on your website:** each mentor can be switched on, which needs a title; a bio is optional.
- **Templates:**
  - All four have a testimonials section, shown only when there are published testimonials.
  - Mentor sections use the opted-in mentors.
  - The sample content has no testimonials, since quotes are never invented.

**6D, onboarding.** Everything else in 6D already existed: the `/platform` links, sites starting unpublished, and Super Admin take-offline (6B.4). New is D3, choosing the address at registration:
- **Backend:**
  - `OrganizationApplicationDto.WebsiteAddress`.
  - `RequireWebsiteAddress` is `[JsonIgnore][BindNever]` and is set to true only by the two public registration endpoints. Super Admin create may leave the address empty.
  - The address is checked in `NewOrganizationAsync`: format and reserved words give a 400, and an address used by another institute (current or old) gives a 409. It is stored as `Organization.Slug` in the same save as the institute. A registration racing for the same address is caught by the unique index and returned as a 409.
  - The site stays not-found until the institute is approved and publishes.
  - `GET /api/v1/public/site-address-availability?address=` (anonymous, rate-limited) returns `{ address, available, message, suggestion }`. It never says which institute holds an address.
  - The shared `SlugRules.IsTakenAsync` and `SuggestAsync` are reused by the Super Admin and institute address setters.
  - The approval/activation email now includes the website address and how it goes live.
- **Frontend:** a "Your website address" section on `/register-institute` (`components/WebsiteAddressField.jsx`, `siteAddress.js`):
  - It is suggested from the institute name until the owner edits it.
  - A debounced availability check offers a one-click alternative when the address is taken.
  - The address is kept in the session draft and sent with both registration paths.
- **Tests:** 10 new tests in `WebsiteTemplateTests`. The suite passes 336/336.
- **Checked live:**
  - The availability API, and the suggestion, reserved and spaces→hyphens cases on the page at desktop and phone width.
  - Server refusal for taken, old, reserved and missing addresses on both endpoints. No institute was created and no emails were sent.
