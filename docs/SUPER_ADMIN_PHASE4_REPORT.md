# Super Admin Phase 4: Subscription Plans, Platform Payments, Renewals and Invoices

**Status:** implemented and tested on the local database (`talentspheredb9`). Nothing is committed, pushed or deployed, and the production database was not touched.

Approved policies (2026-11-25):

- **D1 Upgrades:** take effect immediately. Unused days of the old plan are credited by value. No refunds.
- **D1 Downgrades:** take effect at the next renewal.
- **D2 Late renewal:** after expiry, the new period starts on the verification date.
- **D3 After expiry plus grace:** staff become read-only. Students are not restricted, and nothing is deleted.
- **D4 Tax:** off until configured.
- **D5 Git:** no checkpoint commit.

## 1. Features completed

**Subscription plans**
- Create, edit, view, activate, deactivate, archive (never deleted), and duplicate.
- Suggested Basic, Professional and Enterprise plans can be added with one click. Nothing is created automatically.
- Summary cards and active-subscriber counts.

**Organization subscriptions**
- Assign: a paid plan creates a checkout; a trial starts immediately.
- Renew, upgrade, scheduled downgrade with usage warnings, cancel, suspend, reactivate, extend trial.
- Full history of every change.
- Status is computed when you look at it, so it never waits for the background job.

**Platform payment settings**
- Owner and business details, UPI ID, and a QR code kept in private storage.
- Bank details with the account number encrypted (AES-GCM). Only the last 4 digits are ever shown.
- Payment instructions, invoice prefix and numbering, and an optional tax label and rate.

**Checkout**
- The server computes the price and stores it on the order, so later price changes don't affect it.
- Proof of payment: UTR, payment date, and a screenshot. The screenshot is checked by its actual content, limited to 5 MB, and stored privately.
- Rejected: duplicate UTRs (including UTRs already used for student fees), wrong amounts, and expired checkouts.

**Payment verification**
- Requires an explicit "bank transaction matches" confirmation.
- Transactional and idempotent, and safe against two simultaneous verifications.
- Rejection requires a reason, emails the owner, and allows resubmission while keeping the history.

**Activation and renewal**
- Runs only when the payment is verified and the organization is approved. Approval also triggers it.
- Early renewal keeps the remaining days. Late renewal follows D2.

**Expiry**
- A background job runs hourly: Active → Grace period → Expired.
- Reminders at 30, 15, 7, 3 and 1 days before expiry, on expiry, and before the grace period ends, by email and in-app. Each reminder is sent once.
- Access is also checked on every request (D3).

**Platform invoices**
- Unique numbers like `KINI-2026-00001`, one per order.
- The PDF is drawn from a copy of the details taken at issue time.
- List, search, organization and date filters, view, download, print, email, and CSV export.

**Platform revenue**
- Built from verified platform payments only.
- Shows estimated recurring revenue separately, clearly labelled as an estimate.
- The dashboard revenue was switched to verified payments.

**Organization portal:** `/organization/subscription` shows the plan, status, dates, days left, usage against limits, renew, upgrade or change plan, the payment checkout, payment history and invoice downloads.

**Public flow:** `/subscription-plans` → `/register-institute` (plan and billing step) → `/subscription-checkout` → `/subscription-status`.

**Guest checkout security fix:** see section 12.

**Audit:** every action listed in the spec is recorded, with no secrets in the details.

## 2. Files created

**Backend**
- `Models/PlatformBilling.cs`
- `Services/Billing/BillingCommon.cs`
- `Services/Billing/SubscriptionPlanService.cs`
- `Services/Billing/PlatformPaymentSettingsService.cs`
- `Services/Billing/SubscriptionBillingService.cs`
- `Services/Billing/SubscriptionBillingQueries.cs`
- `Services/Billing/SubscriptionInvoicePdf.cs`
- `Services/Billing/SubscriptionLifecycleJobs.cs`
- `Services/Billing/PlatformRevenueService.cs`
- `Controllers/SubscriptionBillingControllers.cs`
- `Migrations/20261125015207_AddPlatformSubscriptionBilling.cs` (+ Designer)

**Tests:** `backend.Tests/SubscriptionBillingTests.cs`

**Database and docs**
- `database/superadmin_phase4_migration.sql`
- `database/superadmin_phase4_rollback.sql`
- `docs/SUPER_ADMIN_PHASE4_PROPOSAL.md`
- This report.

**Frontend**
- `shared/services/subscriptionBillingApi.js`
- `shared/utils/billingFormat.js`
- `shared/components/billing/BillingUi.jsx`
- `features/super-admin/components/PlatformPaymentDialogs.jsx`
- `features/super-admin/pages/SuperAdminPlatformPayments.jsx`
- `features/super-admin/pages/SuperAdminInvoices.jsx`
- `features/organization/pages/OrganizationSubscription.jsx`
- `features/subscription/components/PublicBillingShell.jsx`
- `features/subscription/pages/SubscriptionPlans.jsx`
- `features/subscription/pages/SubscriptionCheckout.jsx`
- `features/subscription/pages/SubscriptionStatus.jsx`

## 3. Files modified

**Backend**
- `Program.cs`: registrations, hosted service, access middleware.
- `Data/ApplicationDbContext.cs`
- `Models/Subscription.cs`, `Models/Organization.cs`
- `Services/OrganizationLifecycleService.cs`: approval triggers subscription activation; public applicants can't pick an organization code; the subscription policy is shown in lists.
- `Services/SuperAdminPlatformService.cs`: revenue now comes from verified payments.
- `Controllers/PaymentController.cs`: guest checkout fix.
- `DTOs/Organization/OrganizationProfileDto.cs`
- `ApplicationDbContextModelSnapshot.cs`

**Tests**
- `SuperAdminAccountTests.cs` and `SuperAdminPhase1Tests.cs`: their revenue assertions now expect verified-payment totals, as the spec requires.
- `TenantIsolationTests.cs`: added checkout regression tests.

**Frontend**
- These pages were rebuilt. They previously used mock data, legacy CRUD, or fake "saved" messages:
  - `SuperAdminPricePlans`
  - `SuperAdminSubscriptions`
  - `SubscriptionDetails`
  - `PaymentDetails`
  - `SuperAdminRevenue`
  - `SuperAdminSettings`
- `RegisterInstitute.jsx`
- `routeConstants.js`, `AppRoutes.jsx`, `Sidebar.jsx`
- `.gitignore`: whitelisted the new SQL files.

## 4. APIs implemented

All Super Admin endpoints are under `/api/v1/super-admin` and require the Super Admin role.

| Area | Endpoints |
|---|---|
| Plans | `GET/POST /plans`, `GET /plans/suggested`, `GET/PUT /plans/{id}`, `POST /plans/{id}/activate`, `…/deactivate`, `…/archive`, `…/duplicate` |
| Subscriptions | `GET/POST /subscriptions`, `GET /subscriptions/{id}`, `…/history`, `GET /subscriptions/by-organization/{orgId}`, `POST …/renew`, `…/upgrade`, `…/downgrade`, `…/cancel`, `…/suspend`, `…/reactivate`, `…/extend-trial` |
| Payments | `GET /payments`, `GET /payments/{id}`, `GET /payments/{id}/proof`, `POST /payments/{id}/verify`, `POST /payments/{id}/reject` |
| Invoices | `GET /invoices`, `GET /invoices/export`, `GET /invoices/{id}`, `GET /invoices/{id}/download`, `POST /invoices/{id}/email` |
| Revenue | `GET /revenue`, `GET /revenue/monthly` |
| Settings | `GET/PUT /payment-settings`, `GET/POST /payment-settings/qr` |

**Organization admin** (`/api/v1/organization/subscription`; the organization always comes from the token):

- `GET /`
- `POST /renew`, `POST /checkout`, `POST /downgrade`
- `POST /orders/{id}/payment`, `POST /orders/{id}/cancel`
- `GET /payments`, `GET /payments/{id}/proof`
- `GET /invoices`, `GET /invoices/{id}/download`
- `GET /qr`

**Public** (rate-limited; the checkout key travels in the `X-Checkout-Key` header, never the URL):

- `GET /api/v1/public/subscription-plans`
- `POST /api/v1/public/subscription-checkout`
- `GET /api/v1/public/subscription-checkout/status`
- `POST /api/v1/public/subscription-checkout/payment`
- `GET /api/v1/public/subscription-checkout/qr`

The legacy `/api/v1/subscriptions` CRUD is kept for compatibility but is no longer used by the UI.

## 5. Frontend routes

**Super Admin**
- `/super-admin/plans` (`/super-admin/price-plans` redirects here)
- `/super-admin/subscriptions` and `/super-admin/subscriptions/:id`
- `/super-admin/payments` and `/super-admin/payments/:id`
- `/super-admin/invoices`
- `/super-admin/revenue`
- `/super-admin/settings`

**Organization:** `/organization/subscription`

**Public:** `/subscription-plans`, `/register-institute`, `/subscription-checkout`, `/subscription-status`

The sidebar gained Platform Payments, Platform Invoices, and My Subscription for organization admins.

## 6. Database changes

- **New tables:**
  - `SubscriptionPlans`
  - `SubscriptionOrders`
  - `SubscriptionPayments`
  - `SubscriptionInvoices`
  - `SubscriptionHistory`
  - `SubscriptionNotifications`
  - `PlatformPaymentSettings`
- **`Subscriptions`:** 12 new columns (plan link, billing cycle, status, currency, grace end, cancellation, scheduled plan change, timestamps, concurrency stamp).
- **`Organizations`:** new `SubscriptionPolicy` column.
- **Unique indexes:**
  - Plan code, order number and invoice number.
  - Invoice per order.
  - `ActiveUtrKey`: a UTR counts once, but resubmission after rejection is allowed.
  - `VerifiedOrderKey`: an order is verified once.
  - Reminder (subscription, kind, period end, channel).
- **Money:** `decimal(18,2)`. **Times:** UTC.
- **Order statuses:** a new `Completed` value is stored as text, so no migration was needed for it.

## 7. Migration status

**Applied locally** on 2026-11-25:

- **Backup:** `Organizations` and `Subscriptions` were saved to `database/backups/*_before_phase4_20261125_073959.json`, with password and token hashes left out. The folder is git-ignored.
- **Statements:** 50, all succeeded and recorded in `__EFMigrationsHistory`. None were destructive.
- **Backfill:** KINI (ORG-0001) → `SubscriptionPolicy = Legacy`. No plan was assigned to it.
- **Production:** not touched.

## 8. Subscription lifecycle implementation

**States:** PendingPayment, PendingVerification, Trial, Active, GracePeriod, Expired, Suspended, Cancelled. "Expiring soon" is calculated (15 days by default), never stored.

**Single source of truth:** `SubscriptionRules.EffectiveStatus` is used by the lists, the access check and the background job.

**Organization status and subscription status are separate.** An organization can be Active while its subscription is Expired.

**Access policy (D3):** the `SubscriptionAccessMiddleware` applies, using a 60-second cache.
- **Restricted states:** an Enforced organization whose subscription is Expired, Cancelled, Suspended, or still unpaid.
- **What's blocked:** staff writes (POST, PUT, DELETE) get HTTP 402 `SUBSCRIPTION_INACTIVE`.
- **Always allowed:** GET requests, billing endpoints, sign-in and notifications.
- **Never affected:** students, Super Admin, Legacy organizations, and organizations with no subscription at all.

## 9. Platform payment implementation

**Checkout**
- The order stores its plan, prices, discount, tax and total at creation, plus a 7-day expiry.
- Only one open checkout is allowed per organization. An unpaid checkout is replaced by a new one, but a payment under review blocks new ones.

**Proof of payment**
- UTR must be 12–30 letters or digits.
- The amount must equal the order total.
- The payment date must be plausible.
- The screenshot must be JPG, PNG or WebP (checked by content), at most 5 MB, stored under `App_Data`.

**Verify** (in this order):
1. Check the confirmation, ownership, amount, duplicate UTR and order status.
2. Mark the payment Verified and the order Paid, as one transaction.
3. Apply the order: extend or activate the subscription, write the history, and issue the invoice, as a second transaction.
4. Send the email with the invoice PDF attached, plus an in-app notification.

Repeated or concurrent calls are no-ops or return `ALREADY_PROCESSED`. Tests cover both.

**Reject:** requires a reason. The UTR is released for resubmission, the checkout gets 7 more days, and the owner is emailed.

**Guest applicants:** a 256-bit checkout key, stored only as a SHA-256 hash and valid for 30 days for viewing status.

## 10. Invoice implementation

- **Separate table:** `SubscriptionInvoices`. Student `Invoices` are untouched.
- **Numbering:** `{Prefix}-{yyyy}-{00001}`. The counter is in settings, updated in the same transaction, with a unique index as a backstop.
- **Snapshot:** each invoice keeps the seller, buyer, plan, period, amounts and UTR from the moment it was issued.
- **Tax wording:** printed only when tax was configured. Otherwise the invoice says "Tax not applied". No tax rate or compliance is assumed.
- **Delivery:** QuestPDF PDF for download, print (opens the PDF) and email. CSV export uses the same formula-safe cells as the Phase 3 organization export.

## 11. Revenue calculation changes

**Before:** the dashboard summed `Subscriptions.Price`, an estimate rather than money received.

**After:** both the dashboard and `/super-admin/revenue` use only `SubscriptionPayments` with status Verified, dated by verification.

- **Cards:** total, this month, this year, new, renewal, upgrade, pending, rejected. Refunds are shown as not supported.
- **Charts:** monthly collections, new vs renewal, by plan, subscription growth.
- **Lists:** top organizations, recent payments, upcoming renewals, outstanding checkouts.
- **Estimated MRR:** shown separately and labelled as an estimate.
- **Student course fees** are never included.
- **Colours:** checked with the data-viz palette validator for both light and dark mode.

## 12. Guest checkout security fix

**Found:**
- `POST /api/v1/orders/create` was anonymous and stored the browser's `userId` and amount.
- `POST /api/v1/payments/verify` was anonymous and recorded **"Success" for any order id without any proof**.

**Fixed:**
- **Create:** requires a signed-in student. The order belongs to the token's user, and a different `userId` in the body is refused with 403.
- **Verify:** requires sign-in and ownership, and **never marks anything paid**. It returns 503 until a real gateway signature check exists; no gateway is integrated on the server.
- `coupons/validate` stays public (read-only).
- **Not affected:** the live UPI/YOUPI student enrollment flow, which already uses expiring hashed enrollment keys. Orders and Payments had 0 rows.

**Regression tests:** anonymous, own user, forged user id, organization admin, another organization's student, endpoint attributes, and the existing UPI enrollment suite.

## 13. Backend testing results

`dotnet test`: **207 passed, 0 failed.**

That's the 183 earlier tests, plus 3 guest-checkout tests and 21 billing tests. The billing tests use two independent organizations and cover:

- **Plans:** validation and immutable price snapshots.
- **Pricing:** server pricing, discount and optional tax.
- **Settings:** bank encryption and masking.
- **Paid registration:** activates only after verification *and* approval.
- **Trial:** free and once per organization.
- **Proof of payment:** validation, duplicate UTR including student-fee UTRs, and expired checkouts.
- **Cross-organization isolation:** orders, payments, invoices, proofs and lists.
- **Verification:** confirmation, idempotency and concurrent verification.
- **Rejection:** resubmission with history kept.
- **Renewals:** early renewal keeps days, late renewal starts on verification.
- **Plan changes:** upgrade day credit; downgrade scheduled with usage warnings and nothing deleted.
- **Expiry:** grace → expired, reminders sent once across restarts, and the computed status not depending on the job.
- **Access:** read-only staff (5 cases), Legacy and no-plan organizations keep full access.
- **Invoices and revenue:** invoice PDF, verified-only revenue, CSV.

The test database is the EF in-memory provider, so the MySQL unique indexes are also mirrored in code and covered by these tests.

## 14. Frontend build results

- **Production build:** `vite build` succeeded (5,516 modules).
- **ESLint:** clean on every Phase 4 file. Older errors in untouched files remain, including SuperAdminDemoDashboard, SuperAdminStudentDetails, SuperAdminUsers and several shared components.

## 15. Browser testing results

**Checked**
- `/subscription-plans` shows "Plans are coming soon" (no plans exist yet).
- `/register-institute` falls back to the plain registration when no plans exist.
- `/subscription-status` without a key shows the right guidance.
- `/super-admin/plans` without a session redirects to login.

**API smoke tests**
- Every Super Admin and organization billing endpoint returns 401 without a session.
- Missing or forged checkout keys return 404.
- Anonymous `orders/create` and `payments/verify` return 401.

**Not yet checked in the browser:** the signed-in Super Admin and organization pages. The browser session was signed out, and I don't enter passwords. They also need test data: plans, payment settings and a test organization.

## 16. Existing issues (unchanged)

- Older lint errors in untouched files.
- The organization list is limited to 100 per page in the assign and invoice filters.
- The subscription list does its filtering in memory (one row per organization), which is fine at the current scale.
- The legacy `/api/v1/subscriptions` CRUD still exists.

## 17. Pending issues

**Browser testing with test accounts.** Needs:
1. Your Super Admin sign-in.
2. Payment settings (UPI ID and QR).
3. Plans (the suggested ones, or your own).
4. A test organization with a test email address you approve.

**Real email:** sending is through the configured Gmail SMTP and has not been exercised by tests, because tests use a mock.

**Card gateway:** the legacy flow stays disabled until a gateway with server-side signature verification is integrated.

**Later phases (out of scope):**
- Per-module enforcement of plan limits is Phase 5. Limits are shown and warned about, not enforced.
- No refunds, by policy.

## 18. Git status

- **Uncommitted:** 118 changed or new paths covering Phases 1–4 on top of baseline `614f3db`, at your request (D5).
- **No secrets:** backups (`database/backups/`), uploads and payment screenshots (`App_Data/`), and user secrets are not in the repository or are git-ignored.
- Nothing pushed.

## 19. Rollback instructions

1. Stop the backend.
2. Export any plans, payments or invoices you want to keep. The rollback deletes them.
3. Run `database/superadmin_phase4_rollback.sql`. It drops the 7 new tables, the 12 `Subscriptions` columns and indexes, and `Organizations.SubscriptionPolicy`, and removes the migration-history row.
4. If needed, restore rows from `database/backups/*_before_phase4_*.json`.
5. Revert the Phase 4 code. The files are listed in sections 2–3.

## 20. Phase 5 readiness

**Plan limits:** `SubscriptionPlans` already stores the limits and `UsageAsync` computes usage. Phase 5 can enforce module-level limits using `ISubscriptionAccessCache` and plan features (`FeaturesJson`).

**Before production:**
- Apply the Phase 1–4 SQL scripts in order, after backups.
- Configure Platform Payment Settings.
- Create plans.
- Decide when Legacy organizations move to a plan.
