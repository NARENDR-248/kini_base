# Super Admin Phase 4 — Analysis & Proposal (awaiting approval)

Nothing in this document has been applied. No migration has run, no organization's access has changed, and nothing is committed.

## 1. What exists today

### Backend

| Area | Current state | Verdict |
|---|---|---|
| `Subscriptions` table | Columns: PlanName (text), Price, DurationInMonths, MaxUsers, Start/Expiry, IsActive. **0 rows.** No plan link, status, billing cycle or history | **Extend** (don't duplicate) |
| `/api/v1/subscriptions` (SubscriptionController) | Super Admin CRUD, including hard **DELETE** | Keep for compatibility; the new UI moves to the new endpoints |
| Subscription plans | **No table.** Plans exist only as free-text `PlanName` | **Missing** |
| Platform payments, checkout, proof, verification | None | **Missing** |
| Platform payment settings (owner UPI, bank, invoice prefix) | None. `OrganizationPaymentSettings` holds each *institute's* UPI for student fees and must not be used | **Missing** |
| `Invoices` + InvoiceService/PDF | **Student course invoices** (StudentId, CourseId), scoped per organization. 4 rows | Leave unchanged; platform invoices need their own table |
| `CoursePayments` + `CourseEnrollments` | Student UPI flow: UTR, private screenshot with SHA-256, idempotency key, concurrency stamp, hashed expiring access key | Good pattern to **mirror** for platform payments |
| Dashboard revenue (`SuperAdminPlatformService`) | Sums `Subscriptions.Price`, an estimate rather than money collected. Currently ₹0 (no rows) | **Replace** with verified platform payments |
| Organization lifecycle | Phase 2/3: Pending → Active / Rejected / Suspended / Archived, with an activation email | Reuse. Subscription status stays separate |
| Audit | `IPlatformAuditLogger` → `PlatformAuditLogs` | Reuse |
| Expiry job / reminders | None | **Missing** |

### Frontend (`/super-admin/...`)

| Page | Current state |
|---|---|
| `SuperAdminPricePlans` (`/super-admin/price-plans`) | Edits the legacy free-text subscriptions; no real plan entity |
| `SuperAdminSubscriptions` / `SubscriptionDetails` | Legacy CRUD with some sample-data fallbacks |
| `SuperAdminRevenue` | **Imports `subscriptionMockData`, so it is mock data.** Must be replaced |
| `PaymentDetails`, `RevenueTransactionDetails` | Not wired to any platform-payment API |
| `SuperAdminSettings` | Local state only; **saves nothing** |
| `/organization/subscription`, `/subscription-plans`, `/subscription-checkout`, `/subscription-status` | Don't exist. `/register-institute` exists (Phase 2) |

### Database snapshot (local `talentspheredb9`)

| Table | Rows |
|---|---|
| Organizations | 1 (KINI, ORG-0001, Active) |
| Subscriptions | 0 |
| Orders | 0 |
| Payments | 0 |
| Coupons | 0 |
| CoursePayments | 6 |
| Invoices | 4 |

## 2. Guest checkout security: what's actually wrong

`PaymentController` (legacy card-gateway endpoints; no gateway is integrated on the backend):

1. `POST /api/v1/orders/create` is **anonymous** and stores the browser's `userId` **and amount**.
2. `POST /api/v1/payments/verify` is **anonymous** and records a payment as **`Success` for any order id, without checking any signature**. Anyone can mark any order paid. This is worse than the user-id issue.
3. The order and history reads were fixed in Phase 3.

Who uses these endpoints:

- The live student flow is **UPI/YOUPI** (`VITE_PAYMENT_MODE=youpi`). It uses `CourseEnrollments` with a hashed, expiring enrollment access key, and it is **not affected**.
- Only the non-UPI fallback branch of `EnrollmentPage` and the old `CheckoutPage` call the endpoints above.
- Orders and Payments hold 0 rows, so the endpoints have never been used here.

**Fix plan (no migration needed):**

- `orders/create` requires a signed-in user, and the user id comes from the token. A body `userId` that doesn't match is refused, and anonymous callers get 401.
- `payments/verify` requires sign-in and ownership of the order. It **refuses to mark anything paid** (503 "Online card payments are not configured") until a real gateway signature check exists. Nothing is recorded as paid without proof.
- `coupons/validate` stays anonymous, since it is read-only.
- The guest UPI enrollment keeps using its existing access token. I'll add regression tests for anonymous, authenticated, foreign-user and cross-organization attempts, plus the existing UPI flow.

## 3. Proposed schema (additive only; nothing dropped or overwritten)

All money columns are `decimal(18,2)` and all timestamps are UTC `datetime(6)`. Every new table has a primary key, foreign keys to `Organizations`, `CreatedAt`/`UpdatedAt` and a `ConcurrencyStamp` where rows are updated.

### 3.1 New table: `SubscriptionPlans`

| Group | Columns |
|---|---|
| Identity | `PlanId` PK, `Code` (unique, 30), `Name`, `Description` |
| Pricing | `Currency`, `MonthlyPrice`, `AnnualPrice`, `DiscountPercent` decimal(5,2) |
| Durations | `TrialDays`, `GraceDays` |
| Limits | `MaxStudents`, `MaxMentors`, `MaxEmployees`, `MaxBranches`, `MaxCourses`, `MaxBatches`, `MaxStorageMb`. NULL means unlimited |
| Other | `FeaturesJson` (list shown to buyers; module enforcement is Phase 5), `Status` (Active / Inactive / Archived), `SortOrder` |

- Archive instead of delete when any subscription or order uses the plan.
- Basic, Professional and Enterprise are offered as **one-click suggested defaults** on the Plans page. They are not seeded automatically.

### 3.2 Extend `Subscriptions` (currently empty)

New columns:

- `PlanId` FK, `BillingCycle` (Monthly / Annual / Trial)
- `Status`: PendingPayment, PendingVerification, Trial, Active, GracePeriod, Expired, Suspended, Cancelled
- `Currency`, `GraceEndsAt`
- `CancelledAt`, `CancelReason`
- `ScheduledPlanId` and `ScheduledChangeAt` (for downgrades)
- `CreatedAt`, `UpdatedAt`, `ConcurrencyStamp`

Existing columns stay, and `IsActive` is kept in sync for old code. "Expiring soon" is calculated, never stored.

### 3.3 New table: `SubscriptionOrders` (checkout with an immutable price snapshot)

| Group | Columns |
|---|---|
| Identity | `OrderId`, `OrderNumber` (unique), `OrganizationId` FK, `SubscriptionId` FK NULL, `PlanId` FK |
| What was bought | `Kind` (New / Renewal / Upgrade / Trial), `BillingCycle`, `PeriodMonths` |
| Snapshot | `PlanCode`, `PlanName`, `BaseAmount`, `DiscountAmount`, `TaxLabel`, `TaxPercent`, `TaxAmount`, `TotalAmount`, `Currency` |
| State | `Status` (AwaitingPayment / PendingVerification / Paid / Rejected / Expired / Cancelled), `ExpiresAt` |
| Security | `AccessKeyHash` (guest applicant token, SHA-256, never stored raw), `IdempotencyKeyHash` |

The server computes every price. A later plan price change never touches existing orders.

### 3.4 New table: `SubscriptionPayments` (one row per proof submission; history kept)

| Group | Columns |
|---|---|
| Links | `PaymentId`, `OrderId` FK, `OrganizationId` FK |
| Payment | `Utr`, `Amount`, `PaidOn` |
| Proof | `ProofPath` (private storage), `ProofContentType`, `ProofSizeBytes`, `ProofSha256` |
| Review | `Status` (PendingVerification / Verified / Rejected), `RejectionReason`, `VerifiedBy`, `VerifiedAt`, `SubmittedAt` |

Two unique guard columns provide idempotency at the database level:

- **`ActiveUtrKey`** is set to the UTR while a payment is pending or verified, and NULL once rejected. A unique index on it means one UTR can never be counted twice, but a rejected payer can resubmit.
- **`VerifiedOrderKey`** is set to the OrderId once verified. A unique index on it means an order can only be verified once, so double clicks or concurrent verifies can't create two renewals or two invoices.

### 3.5 New table: `SubscriptionInvoices` (separate from student `Invoices`)

| Group | Columns |
|---|---|
| Identity | `InvoiceId`, `InvoiceNumber` (unique), `OrganizationId` FK, `OrderId` FK (unique: one invoice per order), `PaymentId` FK |
| Seller snapshot | name, address, GST |
| Buyer snapshot | name, code, address, GST |
| Purchase | `PlanName`, `BillingCycle`, `PeriodStart`, `PeriodEnd`, `BaseAmount`, `DiscountAmount`, `TaxLabel`, `TaxPercent`, `TaxAmount`, `TotalAmount`, `Currency` |
| State | `PaymentReference`, `Status`, `IssuedAt`, `EmailedAt` |

Numbers look like `{Prefix}-{yyyy}-{00001}`, taken from a counter in the same transaction, with the unique index as a backstop.

### 3.6 New table: `SubscriptionHistory`

Columns: `SubscriptionId`, `OrganizationId`, `Action`, `FromStatus`, `ToStatus`, `FromPlanId`, `ToPlanId`, `PeriodStart`, `PeriodEnd`, `OrderId`, `ActorType`, `ActorId`, `Notes`, `CreatedAt`.

### 3.7 New table: `SubscriptionNotifications` (reminder de-duplication)

Columns: `SubscriptionId`, `Kind` (D30 / D15 / D7 / D3 / D1 / Expired / GraceEnding), `PeriodEnd`, `Channel`, `SentAt`.

**Unique on (SubscriptionId, Kind, PeriodEnd, Channel)**, so a restarted or repeated job can't send a reminder twice.

### 3.8 New table: `PlatformPaymentSettings` (single row)

| Group | Columns |
|---|---|
| Business | `OwnerName`, `BusinessName`, `BusinessAddress`, `GstNumber` |
| UPI | `UpiId`, `QrCodePath` |
| Bank | `BankName`, `AccountHolderName`, **`AccountNumberProtected`** (encrypted with ASP.NET Data Protection), `AccountNumberLast4`, `Ifsc` |
| Checkout | `Instructions`, `Currency` |
| Invoicing | `InvoicePrefix`, `NextInvoiceSequence` |
| Tax | `TaxEnabled` (default **off**), `TaxLabel`, `TaxPercent` |
| Tracking | `UpdatedBy`, `UpdatedAt`, `ConcurrencyStamp` |

Checkout exposes only: business name, UPI ID, QR code, instructions, and, if enabled, the bank name, holder, last 4 digits and IFSC.

### 3.9 `Organizations`: one new column

`SubscriptionPolicy` varchar(20), default `'Enforced'`. **Backfill: existing rows (KINI) get `'Legacy'`.** See section 4.

## 4. Existing organization transition strategy

- KINI (ORG-0001) has no subscription. It is backfilled as **`Legacy`**: full access exactly as today, plus a "No plan assigned" note for the Super Admin. **No paid plan is assigned automatically.**
- When the Super Admin assigns a plan or trial to a Legacy organization, it switches to `Enforced` from that moment.
- Organizations registered after Phase 4 are `Enforced` from the start.
- Restrictions apply only to `Enforced` organizations whose subscription is Expired after the grace period. The exact restriction is decision **D3** below.

## 5. Decisions I need from you

| # | Decision | My recommendation |
|---|---|---|
| D1 | **Upgrade billing** | Takes effect immediately. The institute pays the new plan's price for a fresh period starting on verification, and the unused days of the old plan are added on, converted by value. No refunds. Downgrades take effect at the next renewal date |
| D2 | **Renewal after expiry** | The new period starts on the verification date, not backdated. Renewing *before* expiry extends from the current expiry, so no paid days are lost |
| D3 | **Access after expiry + grace** | Read-only for staff: everyone can sign in and read; only Subscription and Billing can be changed; students keep learning. Nothing is deleted |
| D4 | **Tax** | Off until you enable it in Platform Payment Settings with your own label and rate. Invoices say "Tax not applied" |
| D5 | **Git checkpoint** | Commit Phases 1–3 (94 files, no secrets; backups and uploads are git-ignored) before Phase 4 changes |

### Decisions recorded (2026-11-25)

- **D1 Upgrades:** immediate, at the full new-plan price. Unused old-plan days are converted by value into extra days, with no refunds. Downgrades take effect at the next renewal.
- **D2 Late renewal:** the new period starts on the verification date. Early renewals extend from the current expiry.
- **D3 After expiry + grace:** read-only for staff. Everyone can sign in and view data, and only Subscription and Billing can be changed. Students keep learning, and nothing is deleted.
- **D4 Tax:** still open. The default stays off until it's configured in Platform Payment Settings.
- **D5 Checkpoint:** no commit. Phases 1–3 stay uncommitted.

## 6. Implementation sequence

1. ~~Checkpoint commit~~: declined (D5).
2. **Guest checkout security fix + regression tests.** No migration, safe to start now.
3. Models and EF migration. I'll show the exact SQL, backup and rollback scripts, then **wait for approval**.
4. Apply the migration locally: backup, guarded apply, verify. KINI → Legacy.
5. Plans: API, page, suggested defaults.
6. Platform Payment Settings: owner UPI/QR, protected bank details, tax and invoice prefix. Real saving replaces the mock Settings page.
7. Checkout: server price snapshot, owner QR, UTR plus private screenshot, duplicate-UTR protection. Covers both public registration and organization renewal.
8. Payment verification: transactional and idempotent. It activates or renews the subscription, writes the invoice and PDF, sends notifications and audits. Also covers rejection and resubmission.
9. Subscriptions admin: assign, renew, upgrade, downgrade, cancel, suspend, reactivate, extend trial, history.
10. Expiry background service, reminders and a request-time eligibility check.
11. Revenue from verified payments only. The dashboard revenue is switched over and the mock revenue page replaced.
12. `/organization/subscription` page: plan, usage, renew, payments, invoices.
13. Public flow: `/subscription-plans` → `/register-institute` → `/subscription-checkout` → `/subscription-status`.
14. Tests (two organizations, concurrency, idempotency), lint, build, browser checks with test accounts, and `docs/SUPER_ADMIN_PHASE4_REPORT.md`.

Testing won't touch real KINI records or send real payment emails. Browser checks will use a separate test organization, and email will go only to addresses you approve.
