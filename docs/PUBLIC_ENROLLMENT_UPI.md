# Public Student Enrollment + UPI Payment — Implementation Report

Workflow implemented:

> Public course page → Enroll Now → student details → Continue to Payment → organization UPI QR → student pays → UTR + screenshot → **organization verifies payment** → **organization approves enrollment** → student account provisioned → password setup email → student sets password → existing student login → student dashboard.

No step before login requires the student to sign in.

---

## 1. Existing functionality (analysis summary)

| Area | Found | Used how |
|---|---|---|
| Public catalogue | `GET /api/v1/courses/public` (anonymous, `IsPublic && Status && !IsArchived`) | **Reused** unchanged; added `GET /api/v1/courses/public/{id}` |
| Course | `Course.OrganizationId`, `Course.Price` | Source of truth for fee and ownership |
| Students | `Students` (required `CourseId`/`BatchId`), `StudentEnrollments` (unique active course) | **Reused** at approval; dashboard already reads `StudentEnrollments` |
| Student login | `POST /api/Auth/login` → `Users` (role Student) + `Students` by email | **Reused** unchanged |
| Permissions | `[HasPermission(module, action)]`, `RolePermissions` / `EmployeePermissions`; `OrganizationAdmin` login bypasses checks | **Reused**; two new modules |
| Email / notifications | `IEmailService.SendEmailAsync`, `INotificationService` (org notifications) | **Reused** |
| Payments | `orders`/`payments` + Razorpay stub (`PaymentController`) | **Not reused** (no course/org/UTR link); left untouched |
| Frontend checkout | `EnrollmentPage` (cart, Razorpay/demo), approvals kept in **localStorage only** | **Reused** page; replaced local-only approvals with real APIs |
| Frontend API | `@shared/services/apiClient` (base URL, ngrok header, `skipAuth`, public-page 401 handling) | **Reused** |

Missing before this work: pre-approval enrollment storage, UPI settings, payment proof, verification/approval APIs, secure account provisioning (the existing approve emails a plaintext temporary password), password setup API, status screen.

---

## 2. Status model

| Event | EnrollmentStatus | PaymentStatus | AccountStatus |
|---|---|---|---|
| Enrollment created | PendingPayment | NotSubmitted | NotCreated |
| Proof submitted | PendingPayment | PendingVerification | NotCreated |
| Payment **verified** | PendingApproval | Verified | NotCreated |
| Payment **rejected** (reason required) | PendingPayment | Rejected | NotCreated |
| Enrollment **approved** | Approved | Verified | PendingSetup (new account) / Active (existing account linked) |
| Enrollment rejected (reason required) | Rejected | Verified | NotCreated |
| Password set | Approved | Verified | Active |

`EnrollmentStatus` also has `Cancelled` (reserved; no API sets it yet). Course access is granted only when PaymentStatus = Verified **and** EnrollmentStatus = Approved (`courseAccess` in responses).

The status API also returns `stage` (AwaitingPayment, PaymentSubmitted, PaymentVerified, PaymentRejected, EnrollmentApproved, AccountActive, EnrollmentRejected, Cancelled) and `nextAction` (SubmitPayment, ResubmitPayment, WaitForVerification, WaitForApproval, SetPassword, Login, ContactOrganization).

Every transition is written to `EnrollmentApprovalHistory` (who, when, from → to as `Enrollment|Payment|Account`, remarks). Rejected payment attempts are kept.

---

## 3. APIs

### Reused
- `GET /api/v1/courses/public` — catalogue
- `POST /api/Auth/login` — student login after password setup
- `GET /api/v1/student/courses` — student dashboard courses

### Added — public (no JWT)
| Method | Route | Auth |
|---|---|---|
| GET | `/api/v1/courses/public/{id}` | anonymous |
| POST | `/api/v1/public/enrollments` → 201 | anonymous · rate-limited |
| POST | `/api/v1/public/enrollments/access-link` | anonymous · rate-limited · always 202 |
| GET | `/api/v1/public/enrollments/{id}` (applicant's own details) | `X-Enrollment-Token` |
| GET | `/api/v1/public/enrollments/{id}/payment` | `X-Enrollment-Token` |
| GET | `/api/v1/public/enrollments/{id}/payment/qr` | `X-Enrollment-Token` |
| POST | `/api/v1/public/enrollments/{id}/payments` (multipart) → 201 | `X-Enrollment-Token` · rate-limited |
| GET | `/api/v1/public/enrollments/{id}/payments` (payment history) | `X-Enrollment-Token` |
| GET | `/api/v1/public/enrollments/{id}/status` | `X-Enrollment-Token` |
| POST | `/api/v1/public/password-setup/inspect` | token in body |
| POST | `/api/v1/public/password-setup/complete` | token in body · rate-limited |

### Added — organization (JWT; organization resolved from the DB, not the claim)
The requirement document's paths (`/organization/payments`, `/organization/enrollments`) and the earlier paths (`/organization/enrollment-payments`, `/organization/enrollment-approvals`) are two route prefixes on the **same** controller actions. State changes accept both `PUT` (document) and `POST` (earlier).

| Method | Route | Permission |
|---|---|---|
| GET | `/api/v1/organization/payments?page=&limit=&status=&search=` | Payment Verification · view |
| GET | `/api/v1/organization/payments/pending` | Payment Verification · view |
| GET | `/api/v1/organization/payments/{id}` | Payment Verification · view |
| GET | `/api/v1/organization/payments/{id}/screenshot` | Payment Verification · view |
| PUT/POST | `/api/v1/organization/payments/{id}/verify` | Payment Verification · edit |
| PUT/POST | `/api/v1/organization/payments/{id}/reject` | Payment Verification · edit |
| GET | `/api/v1/organization/enrollments?status=` | Enrollment Approval · view |
| GET | `/api/v1/organization/enrollments/pending-approval` | Enrollment Approval · view |
| GET | `/api/v1/organization/enrollments/approved` | Enrollment Approval · view |
| GET | `/api/v1/organization/enrollments/{id}/history` | Enrollment Approval · view |
| PUT/POST | `/api/v1/organization/enrollments/{id}/approve` | Enrollment Approval · edit |
| PUT/POST | `/api/v1/organization/enrollments/{id}/reject` | Enrollment Approval · edit |
| POST | `/api/v1/organization/enrollments/{id}/resend-setup-link` | Enrollment Approval · edit |
| GET/POST/PUT | `/api/v1/organization/payment-settings` (POST = first-time create, 409 if it exists) | role `OrganizationAdmin` or `Organization` |
| GET/POST | `/api/v1/organization/payment-settings/qr` | role `OrganizationAdmin` or `Organization` |

### Added — student (Student JWT, after account activation)
| Method | Route |
|---|---|
| GET | `/api/v1/student/enrollments?page=&limit=&status=` |
| GET | `/api/v1/student/enrollments/approved` |
| GET | `/api/v1/student/enrollments/{id}/payment-history` |
| GET | `/api/v1/student/payments/{paymentId}` |

Ownership comes from the JWT user id checked in the database: enrollments linked to that user at approval, plus (for a verified email) ones submitted with that email before linking. A client-supplied StudentId is never used.

### Response envelope
All endpoints above return `{ "success": true, "message": "…", "data": … }`; list endpoints add `"pagination": { "page", "limit", "totalRecords", "totalPages" }`. Errors return `{ "success": false, "message": "…", "errorCode": "…" }` (`code` is kept as a copy for earlier clients); validation errors add `"errors": [{ "field", "message" }]`. Internal exception details are never returned. The envelope is scoped to these controllers; other modules keep their formats.

Default role permissions seeded: `Organization` and `SuperAdmin` get view+edit on both modules. Other roles (HR, OperationAssociate, …) get nothing until granted through the existing permission management screen. `OrganizationAdmin` (organization owner login) passes all permission checks, as before.

### Security controls
- Fee and organization are **always** taken from the course in the database; requests contain no amount or OrganizationId.
- Enrollment access token: 256-bit random, only SHA-256 stored, constant-time compare, 30-day expiry, rotated by "resend link". Wrong/other student's token → 404 (no enumeration); expired → 401 `ENROLLMENT_TOKEN_EXPIRED`.
- Emailed links put tokens in the URL fragment (`#token=`), never sent to servers/proxies; the frontend strips it from the address bar.
- Rate limits per client IP (20 writes / 15 min, 120 reads / min) + 5 enrollments per email per day + 5 payment attempts per enrollment.
- Screenshot: JPG/PNG/WebP verified by file signature, ≤ 5 MB, SHA-256 stored, reuse across enrollments refused, stored in `App_Data/PaymentProofs/{orgId}/` (not served statically; path-traversal guarded), viewed only through the authorized endpoint.
- UTR: 12–22 alphanumeric, unique across all payments (existing unique index `IX_CoursePayments_UTRNumber`). After a rejection the student resubmits with the UTR of a new payment; a rejected UTR cannot be reused.
- Submission never verifies. Verify requires `confirmBankTransactionChecked: true`. Approval refused unless payment is verified.
- Approval: one serializable transaction; optimistic concurrency stamp; idempotent (repeat = `alreadyApproved`); reuses existing Student/User/StudentEnrollment; refuses emails owned by non-student accounts or other organizations.
- New accounts get an unusable random password hash until setup. **No password is ever emailed.** Setup token: hashed, single-use (concurrency-checked), 48 h expiry, earlier links revoked on resend.

---

## 4. MySQL migration

### Tables used (the existing CourseEnrollments workflow tables)
The workflow runs on the tables already in the `talentspheredb9` dump (created there by another backend version): `CourseEnrollments`, `CoursePayments`, `EnrollmentApprovalHistory`, `BatchAssignmentHistory`, `OrganizationPaymentSettings`. Column names are mapped as they are (for example `MobileNumber`, `CourseFee`, `CurrentBatchId`, `EnrollmentAccessKeyHash`, `UTRNumber`, `ScreenshotPath`). No duplicate tables are created, and `Organizations` is not changed.

### Migration `20261118090000_AdoptCourseEnrollmentUpiWorkflow`
Idempotent, so the same migration works on both databases:

| | Database that already has the tables (dump) | Database without them (remote) |
|---|---|---|
| 5 workflow tables | kept as they are | created with the dump's definitions |
| Added columns | `CourseEnrollments`: `PaymentStatus`, `AccountStatus`, `UserId` (FK `Users`, SET NULL), `ReviewedBy`, `ReviewedAt`, `RejectionReason`, `ConcurrencyStamp` · `CoursePayments`: `ScreenshotContentType`, `ScreenshotSizeBytes`, `ScreenshotSha256`, `Remarks`, `ReviewedBy` · `EnrollmentApprovalHistory`: `Actor`, `FromStatus`, `ToStatus` · `BatchAssignmentHistory`: `Actor` | same |
| Changed | `EnrollmentApprovalHistory.ActionBy` and `BatchAssignmentHistory.ActionBy` become NULL-able: the organization owner login and public actions have no `Users` row (the label goes to `Actor`). Not destructive. | created NULL-able |
| New table | `PasswordSetupTokens` | same |
| Permissions | "Payment Verification" and "Enrollment Approval" inserted **by name** (no fixed ids, so no clash with `Permissions` 18 / `RolePermissions` 122 in the dump) with view+edit for `Organization` and `SuperAdmin` | same |

Each change is guarded by an `information_schema` check inside a temporary stored procedure (static `IF … END IF` blocks, no dynamic SQL or `@` variables). Reviewable SQL: `backend/MigrationScripts/20261118_AdoptCourseEnrollmentUpiWorkflow.sql`. Rollback: `…_Rollback.sql` drops `PasswordSetupTokens` and the added columns, indexes and permissions; it keeps the five workflow tables because they may predate the migration.

The two unapplied migrations from earlier in this work (`20261117121423_AddPublicEnrollmentUpiPayments`, `20261117160000_AlignPublicEnrollmentRequirements`) and their scripts were removed.

### Migration history on the dump database (one-time step)
Its `__EFMigrationsHistory` comes from the other backend (`20261102043945_InitialCreate` … `20261111122426_AddGuestEnrollmentSupport`). This repo's first two migrations (`20261022092454_InitialCreate`, `20261027123432_AddPublicCourseVisibility`) are missing from it, so `dotnet ef database update` would try to recreate every table. The shared 59 tables were compared column by column with the model and match, so `MigrationScripts/20261118_Baseline_ExistingDatabase.sql` only records those two ids as applied (no table or data change). Run it **only** on that database, after a backup, then apply the migration. Do not run it on the remote database.

### Verified here
- Every dump column of the five tables is mapped, with the same type; the only extra columns are the ones listed above (also checked by `ExistingSchemaMappingTests`).
- Not executed against MySQL: no MySQL server is available on this machine. Run the scripts on a restored copy of the dump first.

**Not applied to any database.**

---

## 5. Files

### Backend — new
- `EnumsFolder/PublicEnrollmentStatuses.cs`
- `Models/CourseEnrollment.cs` (CourseEnrollment, CoursePayment, EnrollmentApprovalHistory, BatchAssignmentHistory, OrganizationPaymentSetting — mapped to the existing tables), `PasswordSetupToken.cs`, `PublicEnrollmentOptions.cs`
- `Helpers/SecureTokenHelper.cs`
- `Services/PrivateFileStorage.cs`, `EnrollmentWorkflow.cs`, `PublicEnrollmentService.cs`, `OrganizationEnrollmentService.cs`, `OrganizationActorResolver.cs`, `PasswordSetupService.cs`, `RateLimitPolicies.cs`, `TrustedProxyConfiguration.cs`
- `Controllers/PublicEnrollmentController.cs`, `OrganizationEnrollmentControllers.cs`, `PasswordSetupController.cs`
- `DTOs/PublicEnrollment/PublicEnrollmentDtos.cs`, `OrganizationEnrollmentDtos.cs`, `DTOs/Course/PublicCourseDetailDto.cs`
- `Validators/CreatePublicEnrollmentDtoValidator.cs`, `OrganizationEnrollmentValidators.cs`
- `Migrations/20261118090000_AdoptCourseEnrollmentUpiWorkflow.cs` (+ `.Designer.cs`); `MigrationScripts/20261118_AdoptCourseEnrollmentUpiWorkflow.sql`, `…_Rollback.sql`, `20261118_Baseline_ExistingDatabase.sql`

### Backend — modified
- `Models/Organization.cs` (navigation to `OrganizationPaymentSettings` only; no new columns)
- `Data/ApplicationDbContext.cs` (DbSets and column mapping; no new permission seeds)
- `Controllers/CourseController.cs` (public course detail endpoint only)
- `Program.cs` (DI, rate limiter, config-driven CORS with existing origins as default, opt-in forwarded headers)
- `Migrations/ApplicationDbContextModelSnapshot.cs`

### Backend tests — new project `backend.Tests/` (58 xUnit test cases)
- `PublicEnrollmentServiceTests.cs`, `OrganizationEnrollmentServiceTests.cs`, `RequirementAlignmentTests.cs`, `ExistingSchemaMappingTests.cs`, `TestSupport.cs`, `backend.Tests.csproj`

### Requirement-alignment additions
- `Services/StudentEnrollmentQueryService.cs`, `Controllers/StudentEnrollmentsController.cs`, `Controllers/EnrollmentApiResponses.cs` (envelope + validation filter)
- `docs/KiniEduHub_Public_Enrollment.postman_collection.json`

### Frontend — new
- `src/shared/services/publicEnrollmentApi.js`
- `src/features/enrollment/pages/UpiPaymentPage.jsx`, `EnrollmentStatusPage.jsx`, `EnrollmentAccessPage.jsx`
- `src/features/enrollment/components/EnrollmentShell.jsx`, `utils/enrollmentUi.js`, `hooks/useEnrollmentToken.js`
- `src/features/organization/pages/PaymentVerification.jsx`, `EnrollmentApprovals.jsx`, `UpiPaymentSettings.jsx`
- `src/features/organization/components/enrollment-review/ReviewDialog.jsx`, `reviewFormat.js`
- `tests/component/PublicEnrollmentApi.test.js`

### Frontend — modified
- `src/features/enrollment/pages/EnrollmentPage.jsx` (UPI mode: create via API → payment page)
- `src/features/enrollment/components/StudentDetailsForm.jsx` (`showCoupon` prop)
- `src/features/auth/pages/ActivateAccount.jsx` (real password-setup API)
- `src/app/routes/AppRoutes.jsx`, `src/shared/constants/routeConstants.js`, `src/api/endpoints.js`
- `src/features/dashboard/components/Sidebar.jsx` (Admissions section)

### Other
- `docker-compose.yml` (frontend base URL, trusted proxy network, persistent `App_Data` volume)
- `e2e/public-enrollment-e2e.mjs` (end-to-end API test)

---

## 6. Environment variables

### Backend (ASP.NET Core; `__` = nested key)
| Variable | Required | Purpose |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | yes (existing) | MySQL |
| `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience` | yes (existing) | JWT |
| `EmailSettings__SmtpServer`, `EmailSettings__Port`, `EmailSettings__Username`, `EmailSettings__Password`, `EmailSettings__From` | yes (existing) | enrollment, rejection, approval and setup emails |
| `PublicEnrollment__FrontendBaseUrl` | **yes (new)** | origin used in emailed links, e.g. `https://kiniedx.com`. If unset, emails with links are skipped (logged) |
| `Cors__AllowedOrigins__0`, `__1`, … | optional (new) | allowed frontend origins; default `https://kiniedx.com`, `https://www.kiniedx.com` |
| `ForwardedHeaders__KnownNetworks__0` / `ForwardedHeaders__KnownProxies__0` | optional (new) | trust `X-Forwarded-For` from nginx/ngrok so rate limits see real client IPs |
| `PublicEnrollment__AccessTokenLifetimeDays` (30), `__MaxScreenshotBytes` (5242880), `__MaxPaymentAttempts` (5), `__MaxApplicationsPerEmailPerDay` (5), `__MaxPaymentAgeDays` (30), `__PasswordSetupTokenLifetimeHours` (48) | optional | tuning |

### Frontend (Vite)
| Variable | Purpose |
|---|---|
| `VITE_API_BASE_URL` (existing) | backend base URL (local, ngrok or production) |
| `VITE_PAYMENT_MODE` | unset → **UPI flow (default)**; `razorpay` → previous gateway checkout; `demo` → dev-only demo gateway |

---

## 7. Build and test results (this machine)

| Check | Result |
|---|---|
| `dotnet build` (backend) | **Passed**, 0 errors |
| `dotnet build` (backend.Tests) | **Passed**, 0 errors |
| `dotnet test` (58 test cases) | **Not executed** — Windows Smart App Control (enforce mode) blocks loading freshly built unsigned DLLs (Code Integrity event 3077) |
| Backend running / live API | **Not executed** — same block applies to `TalentSphereAPI.dll`; no local MySQL; not run against the remote DB |
| `npm run build` (frontend) | **Passed** (pre-existing `@theme` / chunk-size warnings) |
| ESLint on new/changed frontend files | **Clean** (1 pre-existing react-hook-form warning in `EnrollmentPage.jsx`); whole repo has 740 pre-existing errors |
| Vitest — `PublicEnrollmentApi.test.js` | **13/13 passed** (incl. envelope + error format) |
| Vitest — related suites (`OrganizationSidebar`, `StudentEnrollmentPages`, `HrSidebar`) | **Passed** |
| Vitest — full suite | Multiple failures in suites not touched by this work (HR, attendance, landing, `Login` logo/snapshot); not verified as pre-existing because the project has no version history |
| `e2e/public-enrollment-e2e.mjs` | Syntax-checked only; **not run** (needs a running backend) |

### Step 13 checklist
| # | Requirement | Covered by | Verified here |
|---|---|---|---|
| 1 | Enroll without login | e2e §1, unit tests | no |
| 2 | Correct course & organization | unit + e2e §3 | no |
| 3 | Correct UPI QR & fee | unit + e2e §3 | no |
| 4 | UTR & screenshot saved | unit + e2e §4 | no |
| 5 | Org reviews pending payments | unit + e2e §5 | no |
| 6 | Unauthorized users cannot verify | unit (actor resolver, org scoping) + e2e §5 | no |
| 7 | Verified payments appear in approval | unit + e2e §7 | no |
| 8 | Approval provisions account | unit + e2e §7 | no |
| 9 | Secure setup link | unit + e2e §7–8 | no |
| 10 | Set password & log in | unit + e2e §8–9 | no |
| 11 | Approved course in dashboard | e2e §9 | no |
| 12 | Unapproved students can't access content | unit (unusable password) + e2e §8–9 | no |
| 13 | Existing functionality still works | builds pass; related vitest suites pass | partially |

---

## 8. How to run

### Prerequisites
- .NET 8 runtime/SDK (or a newer SDK with `DOTNET_ROLL_FORWARD=Major`), Node 20+, MySQL 8.
- A machine where Smart App Control does not block locally built .NET assemblies (or CI).

### MySQL
1. Create a **local or staging** database (do not use production for testing).
2. Point the backend at it without editing `appsettings.json`:
   ```bash
   cd backend
   dotnet user-secrets init
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=kini_dev;User=kini;Password=<your-password>;"
   ```
3. Apply migrations:
   - Empty database: `dotnet ef database update` (applies all migrations).
   - Database whose history already has `20261027123432_AddPublicCourseVisibility` (the remote one): `dotnet ef database update`, or review and run `MigrationScripts/20261118_AdoptCourseEnrollmentUpiWorkflow.sql`.
   - Database restored from `Dump20261111 (1).sql` (`talentspheredb9`): back up, run `MigrationScripts/20261118_Baseline_ExistingDatabase.sql` once, then `dotnet ef database update` (or the SQL script).
4. Data needed for the flow: a course with `IsPublic = 1`, `Status = 1`, `Price > 0`; an open batch (Upcoming/Active, seats free); the organization's UPI ID/QR set on **Organization → UPI Settings**.

### Backend
```bash
cd backend
dotnet run --launch-profile http
```
Listens on `http://localhost:5148` (Swagger at `/swagger` in Development). Set at least:
```bash
PublicEnrollment__FrontendBaseUrl=http://localhost:5173
Cors__AllowedOrigins__0=http://localhost:5173
```

### Frontend
```bash
cd frontend
npm install
npm run dev
```
`frontend/.env.local`: `VITE_API_BASE_URL=http://localhost:5148` (leave `VITE_PAYMENT_MODE` unset for UPI).

### ngrok
```bash
ngrok http 5148
```
- Frontend: `VITE_API_BASE_URL=https://<sub>.ngrok-free.app` (the client already sends `ngrok-skip-browser-warning`).
- Backend: add the frontend origin to `Cors__AllowedOrigins__N`; if the frontend is also tunnelled, set `PublicEnrollment__FrontendBaseUrl` to that URL.
- Real client IPs for rate limiting behind the ngrok agent: `ForwardedHeaders__KnownProxies__0=127.0.0.1`, `ForwardedHeaders__KnownProxies__1=::1`.

### Docker
`docker-compose.yml` now sets `PublicEnrollment__FrontendBaseUrl=https://${PUBLIC_HOST}`, trusts the compose network for forwarded headers, and persists `App_Data` in the `backend-app-data` volume.

### Tests
```bash
cd backend.Tests
DOTNET_ROLL_FORWARD=Major dotnet test
```
```bash
cd frontend
npx vitest run tests/component/PublicEnrollmentApi.test.js
```
End-to-end (running backend + migrated DB):
```bash
API_BASE_URL=http://localhost:5148 COURSE_ID=<id> ORG_EMAIL=<org login> ORG_PASSWORD=<password> STUDENT_EMAIL=<inbox you can read> node e2e/public-enrollment-e2e.mjs
```
Then, with the token from the setup email:
```bash
SETUP_TOKEN=<token> node e2e/public-enrollment-e2e.mjs
```

---

## 9. Remaining issues and recommendations

1. **Tests not executed on this machine** (Smart App Control). Run the 37 backend tests and the e2e script in CI or on another machine before release.
2. **Existing security gaps found (not changed — outside this feature):**
   - `GET/PUT/DELETE /api/v1/organization/{id}` have no authentication.
   - `PUT /api/v1/organization/students/{id}/approve` emails a plaintext temporary password and has no permission attribute.
   - `PaymentController` (Razorpay stub) endpoints are anonymous and `payments/verify` records success without verifying a signature.
   - `appsettings.json` contains live secrets (DB, JWT, SMTP, MSG91, Zoom, OpenRouter). Move to environment/user-secrets and rotate.
   - The global exception middleware returns `ex.Message` in 500 responses (the new endpoints map their own errors).
3. `Users.Email` has no unique index; approval guards against duplicates in a serializable transaction, but a unique index (after cleaning existing duplicates) is recommended.
4. A student email can belong to one organization only (student login resolves profiles by email); cross-organization enrollment returns `ACCOUNT_CONFLICT`.
5. Refunds for rejected-after-verification enrollments are handled outside the system.
6. No QR-generation library: the payment page shows the organization's uploaded QR (plus UPI ID and deep link). Upload a QR on the UPI Settings page.
7. The sidebar shows the Admissions pages to users who can see Students/Settings; the backend permission check is authoritative.

---

## 10. Alignment with the updated backend requirements document

| Requirement | Status |
|---|---|
| Public enrollment, no login before approval | Done (unchanged) |
| `studentDetails { fullName, email, mobile, qualification, collegeName, address }` | Accepted (flat fields still accepted); `address` stored; College/Address fields added to the form |
| Create returns enrollmentId, enrollmentNumber, PendingPayment, `enrollmentAccessToken`, fee, organization | Done (201) |
| Payment details: UPI ID, payee, server amount, unique `paymentReference`, `qrPayload` | Done; reference = enrollment number (unique), sent as `tr=` and `tn=` |
| Proof: `utrNumber`, `paymentDate`, `screenshot`, optional `amount` (checked, never trusted), `paymentMethod` (UPI only) | Done (201) |
| PaymentStatus `NotSubmitted / PendingVerification / Verified / Rejected` | Done (`Submitted` renamed) |
| EnrollmentStatus stays `PendingPayment` after proof; `Cancelled` exists | Done |
| Status returns `nextAction` | Done |
| Org payments: list (`limit`, `status`, `search`), pending, detail, verify/reject with `remarks` | Done |
| Org enrollments: pending-approval, approved, approve/reject with `remarks`, `courseAccess` | Done |
| UPI settings: GET/POST/PUT, `payeeName`, `isActive`, org from auth context | Done |
| Student enrollments / approved / payment history / payment by id | Done (Student JWT); applicants without an account use the token-protected public endpoints |
| Standard success and error envelopes, `errorCode`, `errors: [{field, message}]` | Done for these endpoints |
| Rollback scripts, Postman collection | Done |
| Actual test results | Frontend: done. Backend unit tests + e2e: **not run here** (Smart App Control) |

Deliberate differences:
- **Verify still requires `confirmBankTransactionChecked: true`.** The document's example body has only `remarks`; the flag records that the reviewer checked the bank credit, which the document requires. Without it the API returns 400.
- `verifiedBy` / `approvedBy` are the reviewer label (for example `OrganizationAdmin:10`), not a numeric user id.
- Lists return flat items with all the document's fields rather than the nested `student / course / payment` objects of some examples.
- Public screenshots are not exposed; `screenshotUrl` is only returned to the organization (`/api/v1/organization/enrollment-payments/{id}/screenshot`).
- 401/403 responses produced by the JWT middleware itself (no or invalid token) keep the existing empty body; errors raised inside these endpoints use the envelope.
- Some UPI apps refuse `tr=` on payments to personal (non-merchant) UPI IDs. If students report that, remove `tr=` in `PublicEnrollmentService.BuildUpiUri` and keep `tn=`.

---

## 11. Guest checkout for Frontend 17 (`/api/v1/guest/...`)

Frontend 17 (`frontend_17_S.zip`, integrated 2026-11-18; previous frontend backed up to `frontend_backup_2026-11-18.zip`) uses these anonymous routes. They share the service, tables and security of `/api/v1/public/enrollments`; only the request/response shapes differ.

| Method / path | Auth | Notes |
|---|---|---|
| `POST /api/v1/guest/enrollments` | anonymous, rate-limited, `Idempotency-Key` | body `{ courseId, batchId, acceptedTerms: true, studentDetails: { firstName, lastName, fullName, email, phone, pincode, state, qualification, experience } }` → `{ enrollmentId, accessToken, amount, createdAt, … }`. Same key + same course/email = same enrollment (fresh token); same key + other data = 409 `IDEMPOTENCY_KEY_REUSED` |
| `GET /api/v1/guest/enrollments/{id}/payment` | `X-Enrollment-Token` | `{ organizationName, payeeName, upiId, qrCodeUrl (data: URI), amount, currency, paymentReference, canSubmitPayment }` |
| `POST /api/v1/guest/enrollments/{id}/payments` | `X-Enrollment-Token`, `Idempotency-Key` | multipart `UTRNumber`, `PaymentScreenshot` (payment date optional) → `PendingVerification`; replay with the same key returns the same payment |
| `GET /api/v1/guest/enrollments/{id}` | `X-Enrollment-Token` | `{ enrollment, payment, accountReady, requiresPasswordSetup, stage, nextAction }` |
| `POST /api/v1/guest/account-activation/inspect` | anonymous | `{ token }` → `{ status: valid | used | expired, email (masked), firstName }` |
| `POST /api/v1/guest/account-activation` | anonymous | `{ token, password }` (same single-use setup tokens) |

Staff routes adapted to Frontend 17: `GET /organization/payments` without a status lists all (and accepts `paymentStatus`); verify accepts `{ remarks }` only (the dialog is the bank-check confirmation; an explicit `confirmBankTransactionChecked: false` is refused); reject accepts `rejectionReason`; payment settings accept multipart `UpiId`, `PayeeName`, `QrCodeImage` and return `qrCodeUrl`.

Emails: the enrollment link is `<frontend>/enrollment#enrollmentStatus=[{…}]` (Frontend 17 format, token in the fragment); the setup link is `<frontend>/activate-account?token=…`.

Schema additions (same migration): `CourseEnrollments.IdempotencyKeyHash` (unique), `CourseEnrollments.TermsAcceptedAt`, `CoursePayments.IdempotencyKeyHash` (unique). UTR length accepted: 12–30.

Not built on purpose: signed-in `/api/v1/enrollments` routes (Frontend 17 still calls them for an already signed-in student).

Results (2026-11-18): `dotnet test` 66/66 passed. Migration applied to the **local** `talentspheredb9` only (baseline + `20261118090000_AdoptCourseEnrollmentUpiWorkflow`). Live check: anonymous create 201 with server fee, idempotent replay, token required (401 missing / 404 wrong), CORS for `http://localhost:5173`.
