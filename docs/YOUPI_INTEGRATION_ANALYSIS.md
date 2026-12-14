# YOUPI Integration Analysis (Stage 1)

Date: 2026-11-26. Read-only analysis. No code, settings, database rows, YOUPI data or migrations were changed.

Sources inspected:
- YOUPI repository `C:\Users\Latitude\Desktop\youpi-pg` at commit `405327c`. It has two pre-existing uncommitted edits (`package-lock.json`, `packages/youpi-mcp/src/index.js`), which were left untouched.
- YOUPI local database `data/youpi_pg.sqlite`, opened read-only.
- Kini backend and frontend source.
- Kini local database `talentspheredb9`, with SELECT queries only.

## 1. What exists today

### 1.1 YOUPI gateway

- **What it is:** a self-hosted UPI gateway written for Node 24. It runs several services: payment API on :6100, checkout portal, merchant admin, Gmail observer and an Android SMS observer app.
- **Storage:** local SQLite (`USE_SQLITE_FALLBACK=true`). A Postgres schema also exists.
- **It is multi-merchant by design:**

| YOUPI table | Purpose | Isolation |
|---|---|---|
| `merchants` | One row per merchant. | Each merchant has its own API key hash and its own webhook secret and URL. |
| `payment_receiving_accounts` | The UPI ID that receives the money. | Each account belongs to one merchant. A unique index allows only **one active UPI ID per merchant**. |
| `payment_sessions` | One payment attempt. | Keyed by merchant and order. A unique index allows only **one ACTIVE/PROCESSING session per receiving account at a time**; other payers wait in a queue. |
| `payment_observations` | A bank alert read by an observer. | Tied to a receiving account. |
| `android_devices` | Paired SMS observer phones. | Each phone belongs to one merchant. |
| `bank_statement_lines` | Bank statement lines imported by an operator. | Tied to a receiving account. |

- **How payment detection works:** YOUPI shows the payer a QR for the merchant's UPI ID. An observer then reads the bank credit alert. Two sources exist:
  - an Android phone reading the bank's SMS or app notification;
  - a Gmail inbox receiving bank alert emails.

  YOUPI matches the alert to the active session **by amount on that receiving account**. That is why only one payer at a time can be active per account.
- **Webhooks:** signed with HMAC-SHA256 (`X-Gateway-Signature`, plus the timestamped `-V2`). The payload carries:
  - `event`, `paymentId`, `orderId`, `amountPaise`, `utr`, `method`, `metadata`;
  - **but no `merchantId`.**
- **Creating payments:** needs the `X-Merchant-Id` and `X-Merchant-Key` headers. A wrong key returns 401; a missing key is accepted only with the global admin token.
- **Admin:** one global admin token (`ADMIN_API_TOKEN`) manages every merchant. Institutes never log in to YOUPI.

### 1.2 Configured merchants and receiving accounts (local YOUPI database)

| Merchant | Merchant ID | Receiving UPI | Webhook | Observers paired |
|---|---|---|---|---|
| YOUPI Demo Store | `0000…0001` | `merchant@upi` (demo) | localhost:5000 | none |
| **Kini EduHub** | `57d2adb7-…efa` | **`6300044926@ptsbi`** | `http://localhost:5148/api/v1/webhooks/youpi` | **none** (0 Android devices) |

- The YOUPI database has no payment sessions, observations or webhook deliveries.
- `6300044926@ptsbi` is also the student-payment UPI saved for **KINI (organization 1)** in `organizationpaymentsettings`. In other words, YOUPI's single "Kini EduHub" merchant is really the KINI institute's own receiving account.

### 1.3 Kini integration (student course fees only)

| Piece | File | What it does |
|---|---|---|
| Config | `backend/Models/YoupiOptions.cs`, user-secrets `Youpi:*` | **One global** `ApiUrl`, `MerchantId`, `MerchantKey` and `WebhookSecret`. **Correction (stage 2 test):** the student keys exist only in the analysis tool's sandboxed copy of user-secrets. Your real `secrets.json` (last written 18 Nov) doesn't have them, so the student YOUPI checkout is off when the backend runs from your terminal. |
| Client | `backend/Services/YoupiGatewayClient.cs` | `IsAcceptingPaymentsAsync` calls `/checkout/server-health` and hides online UPI unless an SMS observer is healthy. `CreatePaymentAsync` calls `POST /api/v1/payments` with the idempotency key `kini-{orderId}`. |
| Checkout | `PublicEnrollmentService.StartYoupiCheckoutAsync` | Guest enrollment → YOUPI session. `orderId` is the enrollment number; `organizationId` is sent only as metadata. |
| Webhook | `YoupiWebhookController` (`POST /api/v1/webhooks/youpi`), `YoupiWebhookService` | See the list below. |
| Frontend | `useUpiCheckout.js`, `UpiPaymentStep.jsx` | Turned on by `VITE_PAYMENT_MODE=youpi`, which is set in `frontend/.env`. Shows "Pay online with UPI" only when YOUPI reports it is available. The QR and UTR form stays as the fallback. |
| Tests | `backend.Tests/YoupiWebhookTests.cs` | Covers the webhook signature, amount checks and duplicate handling. |

What the webhook service does:
- Checks the signature in constant time and enforces a 90-minute timestamp window.
- Accepts only `OBSERVED_SUCCESS` and `RECONCILED` events for `UPI`.
- Requires a usable UTR and an exact paise amount match.
- Blocks a UTR that was already used.
- Records a `CoursePayment` with status **PendingVerification** and notifies the organization.
- **Never auto-verifies.** The institute still verifies the payment against its bank statement.

Kini database state: one YOUPI-detected course payment exists (organization 1, PendingVerification, 2026-11-24). It was left alone.

### 1.4 Kini subscription payments (Phases 4–6) do not use YOUPI

- **Flow:** `SubscriptionBillingService` → `SubscriptionOrder` → the organization pays the platform UPI → it uploads a UTR and a screenshot (`SubscriptionPayment`) → Platform Finance verifies → `SubscriptionInvoice`.
- **Platform UPI:** read from `platformpaymentsettings.UpiId`. Locally this is still the **fake test value** `kini-local-test@testupi`, set during Phase 6 testing.
- **Data model:** `SubscriptionPayment` requires `ProofPath`, `ProofContentType`, `ProofSizeBytes` and `ProofSha256`. It has no field for the payment source, so a gateway-detected payment with no screenshot does not fit the current schema.
- **Webhook:** the YOUPI webhook only looks up `CourseEnrollments` by enrollment number. It has no route for subscription orders.

## 2. Findings that matter before any implementation

**F1. (High) Every institute's YOUPI student payments go to KINI's UPI account.**
- `StartYoupiCheckoutAsync` uses the one global merchant for every organization. If an observer is ever paired, a student of Test Institute B (or any institute) who taps "Pay online with UPI" would pay `6300044926@ptsbi`, which is KINI's account, not the institute's.
- **Why no money has gone astray:** the button is hidden today because no observer is paired.
- **Suggested fix (needs your OK):** offer YOUPI only for organizations explicitly mapped to a YOUPI merchant, and refuse it everywhere else. This is a small code change with no migration.

**F2. (High) The same UPI cannot safely serve both the Application Owner and KINI.**
- YOUPI matches payments by amount on each receiving account. If subscription fees and KINI student fees share `6300044926@ptsbi`, the two flows compete for the single active slot. A student fee and a subscription fee of the same amount could also be confused.
- The Application Owner needs its own UPI ID, its own YOUPI merchant and its own observer.

**F3. (Medium, YOUPI code, from code reading only and not yet tested) The paired-phone observer route doesn't check that the target account belongs to the phone's merchant.**
- In `apps/payment-api/src/routes/pollers.routes.js` around line 466, the signed Android route takes `body.receivingAccountId` as given. If it is missing, the route falls back to the demo account `0000…0002`.
- The generic observation route (around lines 157–185) does check `CROSS_ACCOUNT_FORBIDDEN`; this route does not.
- **Risk:** a paired phone of one merchant could post alerts against another merchant's account.
- **Impact on Kini:** limited, because Kini never auto-verifies, but the alerts would still create false "payment detected" proofs.
- **Status:** must be fixed and tested in YOUPI before more than one merchant goes live.

**F4. (Medium) Webhooks don't identify the merchant.**
- With several merchants, Kini can't use one global `WebhookSecret`. Each merchant needs its own webhook URL (for example `/api/v1/webhooks/youpi/{routeKey}`), and Kini must verify that merchant's secret.
- Kini must also check that the order belongs to the organization mapped to that merchant.
- **Never trust `metadata.organizationId`:** it is merchant-supplied data echoed back.

**F5. (Medium) One observer is required per receiving account.**
- Every receiving UPI (the Owner and each institute) needs its own observer: either an Android phone that receives that bank's SMS, or a Gmail observer process for that account. The Gmail observer is one process per `RECEIVING_ACCOUNT_ID`.
- Without an observer, YOUPI's `server-health` reports not available, and the institute effectively stays on the existing QR and UTR flow.
- This is an operational requirement for every institute, not a code problem.

**F6. (Low) Throughput is one active payer per receiving account.**
- The active window is 5 minutes (`PAYMENT_ACTIVE_WINDOW_MS=300000`), and other payers queue.
- This is fine for subscription renewals. It may be slow for an institute taking many enrollments at once.

**F7. (Info) A detection is not proof of settlement.**
- YOUPI's own guide says this, and the Kini design already follows it. Every YOUPI-detected payment, for subscriptions too, must stay "pending verification" until Finance (or the institute) checks it against the bank.
- "Reconciled" means only that a bank statement line matched. It is still recorded for human confirmation.

## 3. Proposed architecture

```
Kini backend
 └─ YoupiGatewayClient (shared)  ← credentials resolved per receiving party, never from the browser
     ├─ Application Owner merchant   → Owner UPI   → Owner observer   → /webhooks/youpi/{ownerRouteKey}   → SubscriptionPayment (PendingVerification) → Finance verifies → invoice
     ├─ Institute A merchant         → A's UPI     → A's observer     → /webhooks/youpi/{aRouteKey}       → CoursePayment (PendingVerification) → A verifies
     └─ Institute B merchant         → B's UPI     → B's observer     → /webhooks/youpi/{bRouteKey}       → CoursePayment (PendingVerification) → B verifies
```

Isolation rules:
- The merchant is always picked on the server, from the order's own organization (student fee) or the platform (subscription).
- A webhook is accepted only if the route key, the signature (with that merchant's secret), the order owner and the amount all match.
- Merchant keys and webhook secrets are stored encrypted with ASP.NET Data Protection, the same way the bank account number already is. They are never returned by any API.

## 4. Staged plan

**Stage 2: Application Owner subscription checkout**

1. Create an "Application Owner" merchant in local YOUPI, with a **test** UPI ID. This changes YOUPI's local database only.
2. Configure it in Kini user-secrets (`Youpi:Platform:*`), separate from the student merchant. No database migration is needed for config.
3. Add a "Pay online with UPI" button for an organization's own `AwaitingPayment` subscription order. The amount comes from the order on the server, and the order number is the YOUPI `orderId`, with idempotency key `kini-sub-{orderNumber}`.
4. **Needs a migration (you approve first):**
   - add a `Source`/`Method` column to `subscriptionpayments`;
   - allow the proof fields to be empty when `Source = YOUPI`.

   I'll send the SQL, the affected tables, a backup and rollback steps before running anything.
5. Add a webhook route for subscription orders. A webhook records a PendingVerification `SubscriptionPayment`; the existing Finance verification issues the invoice. There is no auto-activation.
6. Test with YOUPI's admin-only simulator (`/api/v1/admin/dev/simulator/inject`, `/checkout/:id/simulate-observation`) against the local test UPI. No real money moves, no real emails are sent, and the real `platformpaymentsettings` stays unchanged.

**Stage 3: Multi-merchant verification**
- Fix and test F3 in YOUPI.
- Prove that a phone or Gmail observer for merchant A can't affect merchant B.
- Prove that a webhook signed with A's secret is refused on B's route.

**Stage 4: Per-institute receiving accounts**
- Apply the F1 guard.
- Add a mapping table from organization to YOUPI merchant, with encrypted key and secret (migration, needs approval).
- Add a Super Admin screen to link an institute to its merchant, and use the institute's own merchant at checkout.

**Stage 5: Verification and reconciliation**
- Duplicate-UTR checks across both payment types.
- Bank statement import reconciliation.
- A Finance view of detected versus verified payments.
- Invoices stay Finance-verified only.

**Stage 6: End-to-end test** with the Owner, Institute A and Institute B, using three test UPI IDs and simulated observations.

## 5. Decisions needed from you

1. **Application Owner UPI:** which UPI ID should receive subscription fees?
   - It must not be `6300044926@ptsbi` if that stays KINI's student account (see F2).
   - For local testing I'll use a fake test UPI only.
2. **F1 guard:** may I limit YOUPI student checkout to organization 1 (KINI) now, until per-institute merchants exist?
3. **Observers:** can each institute realistically run an observer (an Android phone with its bank SMS, or a Gmail bank-alert inbox)? If not, YOUPI adds little for them over the existing QR and UTR flow.
4. **Stage 2 migration:** the subscription payment table needs a source column and optional proof fields. Approve preparing the SQL for review? It will not be run without a second approval.

## 6. Stage 2: Application Owner subscription checkout (done, tested locally)

You chose a test UPI for the Application Owner. What was done:

**Local YOUPI.** A new merchant was created in local YOUPI:

| Field | Value |
|---|---|
| Name | "Kini EduHub Platform (TEST)" |
| Slug | `kini-platform-test` |
| Merchant ID | `f2338f16-08f0-4e4d-8375-ee4bf9f258f8` |
| Receiving UPI | `kini-owner-test@testupi` (fake) |
| Webhook | `http://localhost:5148/api/v1/webhooks/youpi/platform` |

Its key and secret went straight into Kini user-secrets as `Youpi:Platform:MerchantId`, `MerchantKey` and `WebhookSecret`, without being printed. The existing "Kini EduHub" student merchant and KINI's settings are unchanged.

**Backend:**
- `YoupiOptions.Platform` holds the owner merchant's config.
- `YoupiGatewayClient` now takes a merchant (`Student` or `Platform`). It caches availability per merchant and uses the idempotency key `kini-sub-{orderNumber}` for subscriptions. The student calls behave as before.
- `SubscriptionBillingService.Youpi.cs`:
  - `StartYoupiCheckoutAsync`: works only on the organization's own payable order. The amount and order number come from the stored order.
  - `RecordYoupiDetectionAsync`: requires an exact paise amount, refuses duplicate UTRs (subscription and course payments), and flags money that arrives for a closed checkout to Finance without recording it. It records a PendingVerification payment with `Source=YOUPI` and no screenshot. It never verifies, invoices or activates anything.
- `YoupiPlatformWebhookService` + `POST /api/v1/webhooks/youpi/platform`: checked only with the owner merchant's secret. The student route keeps its own secret. Each route refuses the other merchant's signature.
- New endpoints:
  - `GET  /api/v1/organization/subscription/youpi-availability`
  - `POST /api/v1/organization/subscription/orders/{id}/youpi-checkout`
  - `GET  /api/v1/public/subscription-checkout/youpi-availability`
  - `POST /api/v1/public/subscription-checkout/youpi`

  The two public endpoints require the private checkout key.
- The student webhook now also refuses a UTR already used by a subscription payment.

**Frontend:**
- `YoupiPayOnline` ("Pay online with UPI") on My Subscription and on the public checkout page. It appears only while the owner merchant reports it can take payments. The QR + UTR + screenshot form stays.
- Finance payment pages show a "YOUPI" label and a "check the bank statement" note instead of a screenshot.

**Tests:** 6 new tests in `backend.Tests/SubscriptionYoupiTests.cs`. All 262 backend tests pass, the Vite build passes, and lint is clean on the changed files.

**Migration APPLIED (approved 26 Nov 2026).**
- **Backup:** `database/backups/talentspheredb9_SubscriptionPayments_before_phase7a_20261126_203111.json` (1 row; git-ignored).
- **Result:** both columns were added to local `talentspheredb9`, and the existing row is `Manual`.
- **Reference:** the migration is `20261126142703_AddSubscriptionPaymentSource`; its SQL is in `database/phase7a_youpi_subscription_source.sql`.
- **Affected table:** only `SubscriptionPayments`.
- **Columns added:**
  - `Source varchar(20) NOT NULL DEFAULT 'Manual'`
  - `GatewayPaymentId varchar(64) NULL`
- **Backfill:** existing rows get `Manual` from the default, which is correct because every existing payment is an uploaded proof.
- **Data loss:** none. Nothing is dropped or changed.
- **Backup:** export `SubscriptionPayments` to `database/backups/` (git-ignored) before applying.
- **Rollback:**
  - `dotnet ef database update AddPlatformOperations --project backend`, or
  - `ALTER TABLE SubscriptionPayments DROP COLUMN GatewayPaymentId, DROP COLUMN Source; DELETE FROM __EFMigrationsHistory WHERE MigrationId='20261126142703_AddSubscriptionPaymentSource';`
### 6.1 End-to-end test (26 Nov 2026, local only, no real money)

**Setup:**
- The backend ran in test mode: SMTP pointed at a closed port, the SMS, Zoom and AI keys were replaced, and the email worker was off.
- Test Institute A was signed in on :5180, and the test Finance account on :5173.
- A simulated Android observer (`AndroidObserverDriver` from the YOUPI repo) was paired to the test owner merchant only.
- YOUPI's WhatsApp sender was disconnected, so no WhatsApp messages could go out.

**Steps:**

| # | Step | Result |
|---|---|---|
| 1 | Test Institute A → My Subscription → Renew monthly | Order `SO-20261126-4F859459`, ₹1,999, Awaiting payment |
| 2 | The "Pay online with UPI" box | Shown only once the owner merchant was configured and healthy |
| 3 | Pay online | The new tab was blocked in the test browser, so it fell back to the same tab: YOUPI checkout "Kini EduHub Platform (TEST)" |
| 4 | Test payer signed in (by local script; see F11) | Session ACTIVE: ₹1,999 payable to `kini-owner-test@testupi` |
| 5 | Simulated bank alert: ₹1,999.00, UTR 612345678901 | YOUPI attributed it (OBSERVED_SUCCESS) and sent a signed webhook to `/api/v1/webhooks/youpi/platform` |
| 6 | Kini records the payment | Payment #2: PendingVerification, Source `YOUPI`, gateway id set, no screenshot. Order → PendingVerification. Audit `Payment.DetectedByYoupi` ("bank alert observed, not yet matched to a statement") |
| 7 | Finance → Platform Payments | Row shows the "YOUPI" label. The verify dialog shows the bank-statement note instead of a screenshot |
| 8 | Finance ticks the bank confirmation → Verify | Payment Verified by the Finance account (id 4). Order Completed. Invoice `KINI-2026-00002` (reference = UTR). Subscription expiry 26 Jan 2027 |
| 9 | Institute view | Payment history shows "Verified"; invoice KINI-2026-00002 is listed |

The student checkout stayed unavailable throughout, because the student merchant isn't configured in your real environment.

### 6.2 New findings from the test

**F8 (High, YOUPI): the health check isn't per merchant.**
- `checkUpiServerHealth` reports `smsHealthy` if *any* active Android device has sent a heartbeat, whichever merchant it belongs to.
- During the test, a phone paired only to the test owner merchant also made the "Kini EduHub" student merchant (KINI's real UPI) report healthy.
- With several merchants, one institute's phone would show every institute as "online".
- Must be fixed in YOUPI before Stage 4.

**F9 (High, YOUPI): pairing lets a phone choose its own merchant.**
- Pairing uses one global `ANDROID_ENROLLMENT_SECRET`, and the phone names its own `merchantId`.
- Anyone holding the secret can pair a phone to any merchant.
- Together with F3, that phone could post bank alerts for another merchant's account.

**F10 (Medium, YOUPI): heartbeats aren't authenticated.**
- `POST /api/v1/pollers/android/heartbeat` accepts just the device id, with no signature.
- Anyone who knows the id can keep a merchant looking "online".

**F11 (Medium, YOUPI): OTP can be skipped.**
- `POST /api/v1/customer/register` creates a payer account and session with only a password. No WhatsApp OTP check is done, although the checkout UI asks for one.
- Also, the checkout UI only offers WhatsApp OTP sign-in, so payers need YOUPI's WhatsApp sender connected. Every institute's students would sign in to YOUPI with their mobile number.

**F12 (Medium, Kini Phase 4, existing bug): a renewal invoice covers the whole subscription period.**
- When an active subscription is renewed, the invoice period starts at the subscription's original start date (`SubscriptionBillingService.cs:609`).
- So invoice 2 shows 26 Nov 2026 – 26 Jan 2027 and overlaps invoice 1 (26 Nov – 26 Dec).
- It should be 26 Dec 2026 – 26 Jan 2027.
- Not changed.

**F13 (environment): my tools and your terminal see different user-secrets files.**
- `dotnet user-secrets set` run from the analysis tool wrote to a sandboxed copy of `%APPDATA%`.
- The test owner merchant keys (`Youpi:ApiUrl`, `Youpi:Platform:*`) were then copied into your real user-secrets through a terminal script, without printing them.
- The student merchant keys were deliberately **not** copied (see F1).

**Emails.**
- Outbox rows 17–21 (Phase 6 ticket resolved/reopened, 26 Nov 12:27 UTC) and 22 (a Support reply at 14:05 UTC, made in the Support session tab) were **sent** by a backend running with real SMTP. My Phase 6 cleanup only cancelled rows that were still pending.
- Row 18 ("SUP-2026-000001 reopened") went to `admin@talentsphere.com`. The others went to `@kini-test.test` addresses, which can't be delivered.
- Rows 23–31 from this test were cancelled (Failed, never sent).

### 6.3 Test data added (local only)

**Kini database:**
- Order 3 `SO-20261126-4F859459`.
- Payment 2 (YOUPI, Verified).
- Invoice `KINI-2026-00002`.
- Test Institute A's subscription extended to 26 Jan 2027.
- Audit and history rows.
- Outbox rows 23–31 (cancelled).

**Local YOUPI:**
- Merchant `kini-platform-test` with receiving account `kini-owner-test@testupi`.
- Simulated device `a5113412-…` (paired; no heartbeats since the test, so it shows offline after 5 minutes).
- Test payer `payer.test@kini-test.test` / 9000000001.
- Payment session `ca2a737a-…` (OBSERVED_SUCCESS), its observation and webhook delivery.

**Your user-secrets:**
- `Youpi:ApiUrl`
- `Youpi:Platform:MerchantId`, `Youpi:Platform:MerchantKey`, `Youpi:Platform:WebhookSecret`

None of these were deleted.

**Code added during the test:** a startup log line in `Program.cs` that reports only whether each YOUPI merchant is configured (yes/no, never the values).

## 8. Stage 3: multi-merchant isolation in YOUPI (done, tested locally, not committed)

All changes are in the YOUPI repository (`C:\Users\Latitude\Desktop\youpi-pg`). Kini code was not changed in this stage. Your two pre-existing uncommitted YOUPI edits (`package-lock.json`, `packages/youpi-mcp/src/index.js`) were left as they were.

| Finding | Fix | File |
|---|---|---|
| **F3** A phone could report credits on another merchant's account, falling back to the demo account | A named account must be an active account of the phone's own merchant, otherwise 403 `CROSS_ACCOUNT_FORBIDDEN`. A `paymentSessionId` must be on that same account. If the merchant has no active account, it's 409 `NO_RECEIVING_ACCOUNT`, with no fallback | `apps/payment-api/src/routes/pollers.routes.js` |
| **F8** Health wasn't per merchant | See the list below this table | `apps/payment-api/src/routes/checkout.routes.js` |
| **F9** One global pairing secret; the phone chose its own merchant | The pairing QR now carries `v1.<HMAC(secret, merchantId, expiresAt)>`, valid for one merchant and 10 minutes. The raw secret is never returned or put in a QR. Pairing with the raw secret only works with `YOUPI_ALLOW_LEGACY_PAIRING=true`. Unknown merchants are refused: `pair-qr?merchantId=` for an unknown id gives 404, never the default merchant. Admin device lists no longer include the demo merchant's phones under every merchant | `pollers.routes.js` |
| **F10** Unsigned heartbeats | Heartbeats need the device HMAC (`X-Timestamp`/`X-Signature`, 60-second window), as observations do. Unknown or inactive devices get 403. Unsigned heartbeats only work with `YOUPI_ALLOW_UNSIGNED_HEARTBEAT=true`. The Android app (`ApiClient.java`) and the test driver now sign heartbeats | `pollers.routes.js`, `ApiClient.java`, `driver.js` |
| **F14** (found in this stage) The Google Messages observer re-routed a bank SMS to whichever account had an active payment | It always reports on the account it is configured to watch. The path was dead today, because the lookup got a 401, but it would have misattributed payments if auth were added | `apps/sms-observer/src/sms-service.js` |

How F8 was fixed:
- **Phones:** an Android phone counts only for its own merchant.
- **Gmail and Google Messages:** these observers now tell the gateway which receiving account they watch. They only do so for callers holding the observer token. An observer counts only for the merchant that owns that account.
- **Refresh token:** a stored Gmail refresh token without a running poller no longer counts as healthy.
- **Unknown port 6099:** the fallback check on port 6099 was removed, because it couldn't say which account it watches.
- **Where the fix lives:** the health check is in `checkout.routes.js`; `gmail-observer/src/server.js` and `sms-observer/src/server.js` now report the watched account.

**Tests:**
- New: `apps/payment-api/src/__tests__/multi-merchant-isolation.test.js`, 5 tests, all pass:
  - a QR can't be moved to another merchant, extended or reused after expiry;
  - the raw secret is refused;
  - an unknown merchant gets 404;
  - a phone can't use another merchant's account or session;
  - there is no fallback account;
  - heartbeats must be signed;
  - merchant A's phone doesn't make merchant B look online.
- Updated, to pair from the admin QR the way the app does: `android-observer.test.js` (11/11), `mitto-pay-stage3-synthetic-integration.test.js` (test 10 now asserts 403), `sms-gmail-verification-levels.test.js` (5/5), and `upi-server-health-and-pc-ui.test.js` (the mock Gmail poller reports its account).
- New helper: `apps/android-observer-app/__tests__/pairing-helper.js`.
- **Full run:** each of the 58 suites was run on its own, because `scripts/test-all.js` stops at the first failing suite. 48 pass fully. The other 10 fail exactly as many tests on the committed code as with these changes, so those failures already existed:
  - `checkout-portal` (CSP / `CHECKOUT_FRAME_ANCESTORS`)
  - `merchant-sdk` (2)
  - `selling-modes-and-cod` (5)
  - `developer-payment-simulator` (7)
  - `device-binding-duplicate-session` (11)
  - `fraud-ban-pipeline` (2)
  - `whitelabel-branding` (2)
  - `cod-parallel-timer-decoupling` (1)
  - `upi-server-health` (1)
  - `mitto-pay-stage3` (2: tests 1 and 11)

**Live check:** local YOUPI was restarted on the new code, with the simulated phone paired to the test owner merchant.

| # | Check | Result |
|---|---|---|
| 1 | Owner pairing QR | Scoped `v1.` token; the server secret is not in the response |
| 2 | Owner QR used to pair to the student merchant | 401 |
| 3 | Pairing with the raw server secret | 401 |
| 4 | Unsigned heartbeat | 401 |
| 5 | Signed heartbeat | Accepted |
| 6 | Health | Owner online; student merchant (KINI's real UPI) **offline**. In Stage 2 it showed online. |
| 7 | Owner phone reporting on the student account | 403 `CROSS_ACCOUNT_FORBIDDEN` |
| 8, 9 | Kini availability | Owner subscription checkout available; student checkout unavailable |

**Effects on a real deployment:**
- **App update.** Real Android phones need the app rebuilt from the updated `ApiClient.java`, because heartbeats are now signed. The APK in the repo (`youpi-sms-gateway.apk`) was **not** rebuilt here, since that needs Android Studio / Gradle. Until it is rebuilt, either keep `YOUPI_ALLOW_UNSIGNED_HEARTBEAT=true` or don't pair real phones.
- **Manual entry.** Pairing by typing the token in the app sends neither the merchant nor the expiry, so it now fails unless legacy pairing is on. Pairing by scanning the QR works unchanged.
- **Merchant Admin page.** The page only requests the default merchant's QR (`admin.html`, `pair-qr` with no `merchantId`). Pairing a phone to an institute's merchant needs a merchant picker there. This is Stage 4 work.
- **Docs:** the opt-in settings are documented in YOUPI `docs/CONFIGURATION.md` and `docs/ANDROID_MOBILE_APP.md`.

**Still open (not part of this stage):**
- F11: payer registration skips the OTP check, and the checkout only offers WhatsApp sign-in.
- F12: the renewal invoice period (Kini).
- F1: limit the student YOUPI checkout to its mapped organization. This is part of Stage 4.

## 9. Stage 4: each institute's own UPI merchant for student fees (done; migration applied 26 Nov 2026)

**How it works**
1. In YOUPI, an operator creates a merchant for the institute with **the institute's own UPI ID**. The operator then pairs that institute's bank-alert phone (or Gmail) to it. The Merchant Admin page now has a "Merchant this phone watches" picker; the QR is scoped to that merchant.
2. In Kini, a Super Admin opens Organization → **Online UPI**, pastes the merchant id, API key and webhook secret, and copies the shown webhook URL into the merchant in YOUPI.
3. Kini accepts the link **only if YOUPI, asked with that merchant's own key, says it collects into the UPI ID saved in the institute's Payment Settings**. It refuses:
   - a merchant already linked to another institute;
   - Kini's own subscription merchant;
   - an institute with no UPI ID.
4. At every student checkout, Kini asks YOUPI again where that merchant collects. If it no longer matches the institute's UPI ID, checkout is refused and no session is created (`YOUPI_PAYEE_MISMATCH`). The QR + UTR flow stays available.
5. Each institute's webhooks arrive on its own URL, `/api/v1/webhooks/youpi/org/{random route key}`, and are checked with that merchant's own secret. A detection is recorded only for an enrollment of that same institute. It stays PendingVerification and the institute verifies it, as before.

**F1 closed.** The old single student merchant (`Youpi:MerchantId`) is now used only for the one institute named in the new `Youpi:OrganizationId` setting. Its webhook records nothing for any other institute. With `OrganizationId` unset, which is your current real configuration, it is off.

**Kini changes:**

| Area | Change |
|---|---|
| Model | `OrganizationYoupiMerchant` |
| Service | `OrganizationYoupiMerchantService`: links, verifies the UPI with YOUPI, resolves the merchant for checkout and webhooks. Key and secret are encrypted with the existing AES-GCM `PlatformSecretProtector` and never returned |
| Super Admin API | `GET/PUT /api/v1/super-admin/organizations/{id}/youpi-merchant` and `POST …/youpi-merchant/enabled`. Viewing needs `organizations.view`; changing needs `organizations.edit` |
| Student checkout | Resolves the institute's own merchant and checks the payee before creating a session |
| Availability | New per-enrollment `GET /api/v1/guest/enrollments/{id}/youpi-availability`. The old global endpoint now always says "not available" |
| Webhooks | `YoupiWebhookService.HandleOrganizationAsync`, plus the `org/{routeKey}` route |
| Settings | `Youpi:OrganizationId`, `Youpi:WebhookBaseUrl` |
| Frontend | Super Admin Organization → "Online UPI" tab (`OrganizationYoupiCard.jsx`). The enrollment checkout asks availability for its own enrollment |

**YOUPI changes:**
- New `GET /api/v1/merchant/receiving-account`: needs the merchant's own id + key, returns that merchant's active UPI ID, and returns 401 for any other key.
- Merchant Admin pairing gets the merchant picker.

**Tests:**
- Kini: 267/267 pass, including 5 new tests in `backend.Tests/OrganizationYoupiMerchantTests.cs`. They check that:
  - only the institute's own UPI can be linked;
  - secrets are encrypted and never returned;
  - one merchant can't serve two institutes;
  - checkout uses only the institute's merchant and refuses a changed payee before any session;
  - an institute's webhook records only its own enrollments;
  - wrong secrets, unknown routes and disabled links are refused;
  - the legacy merchant records nothing for other institutes.
- YOUPI: the isolation suite is now 6/6 (new: a merchant can read only its own receiving UPI). Android 11/11, SMS/Gmail levels 5/5, and merchant-admin 6/6 all pass. merchant-sdk still has its 2 failures that already existed.
- Vite build passes. Lint is clean on the changed files; the two errors in `useUpiCheckout.js` already existed in the committed version.
- Local YOUPI was restarted on this code, and the Merchant Admin picker and scoped QR were checked in the browser.

**Migration APPLIED (approved 26 Nov 2026):** `OrganizationYoupiMerchants` was created empty, with unique indexes on `MerchantId`, `OrganizationId` and `RouteKey`. The migration history from before it is saved in `database/backups/talentspheredb9_migrations_before_phase7b_20261126_212309.json`. The normal backend was restarted on the Stage 4 code; its startup log reads "student merchant configured: False; Application Owner merchant configured: True".

Smoke tests after the restart:
- Super Admin GET for Test Institute A: not linked, no UPI ID set.
- Support role trying to link a merchant: 403.
- The old global availability endpoint: "not available".
- Webhook on an unknown institute route: 401.
- No new outbox emails.

Migration reference: `20261126154534_AddOrganizationYoupiMerchants` (SQL in `database/phase7b_youpi_organization_merchants.sql`)
- **Affected tables:** creates one new table, `OrganizationYoupiMerchants`:
  - unique indexes on `OrganizationId`, `MerchantId` and `RouteKey`;
  - a foreign key to `Organizations` with `ON DELETE RESTRICT`.
- **Existing tables:** none changed.
- **Backfill and data loss:** no backfill, because no institute is linked until a Super Admin links it. No data loss.
- **Backup:** none is needed for a new empty table. I'll still record the migration history before applying.
- **Rollback:**
  - `dotnet ef database update AddSubscriptionPaymentSource --project backend`, or
  - `DROP TABLE OrganizationYoupiMerchants; DELETE FROM __EFMigrationsHistory WHERE MigrationId='20261126154534_AddOrganizationYoupiMerchants';`

**Next (Stage 6 end-to-end, local, test data only):**
- Give Test Institute A and Test Institute B fake test UPI IDs in their Payment Settings.
- Create one YOUPI test merchant for each with the same UPI ID, and pair a simulated phone to each.
- Link both in Kini.
- Then prove that:
  - a student of A pays into A's UPI and B's into B's;
  - neither institute's webhook or phone can record the other's payment;
  - each institute verifies only its own payments.

## 10. Stage 6: end-to-end test with two institutes (26 Nov 2026, local, test data only, no real money)

**Setup:**
- The Kini backend ran in test mode: SMTP pointed at a closed port, the SMS/Zoom/AI keys were replaced, and the email worker was off.
- WhatsApp in YOUPI was disconnected throughout.

**Test data added through each institute's own API:**
- Test Institute A: course "Stage6 Course A" (₹1,499) and Payment Settings UPI `inst-a-test@testupi`.
- Test Institute B: course "Stage6 Course B" (₹2,499) and UPI `inst-b-test@testupi`.

**In local YOUPI:**
- Merchants "Test Institute A (TEST)" `177400a1-…` and "Test Institute B (TEST)" `d2df9b23-…`, each collecting into its institute's test UPI.
- One simulated phone per merchant, paired from that merchant's scoped QR.
- Health: A online, B online. The owner merchant and KINI's real student merchant are offline, because no phone watches them.

**Results:**

| # | Check | Result |
|---|---|---|
| 1 | Super Admin UI (Organization → Online UPI) links A's merchant | **On**; YOUPI collects into `inst-a-test@testupi`; webhook URL shown |
| 2 | Link A's merchant to B | 409 `MERCHANT_ALREADY_LINKED` |
| 3 | Replace A's merchant with B's | 409 `YOUPI_UPI_MISMATCH` |
| 4 | B's merchant with A's key | 400 `YOUPI_INVALID_CREDENTIALS` |
| 5 | Link B's merchant to B (API) | OK; A and B get different webhook routes |
| 6 | Student of A, real browser checkout (enrollment 13) | "Pay online with UPI" offered; the QR fallback shows A's own UPI |
| 7 | Pay online | Opened the YOUPI checkout of **A's merchant**; session payee `inst-a-test@testupi`, ₹1,499 |
| 8 | **B's phone** reports this credit on A's account | 403 `CROSS_ACCOUNT_FORBIDDEN` |
| 9 | A's phone reports it | Signed webhook on A's route; payment 7 recorded for **A's** enrollment as YOUPI, PendingVerification |
| 10 | A's portal → Fees & Payments → UPI Payments → Review → Verify | Verified; enrollment → PendingApproval |
| 11 | Student of B (enrollment 14) | Availability true |
| 12 | B changes its own UPI ID to another value | Checkout refused, 409 `YOUPI_PAYEE_MISMATCH`, no session; UPI then restored |
| 13 | Checkout for B | B's merchant; payee `inst-b-test@testupi`, ₹2,499 |
| 14 | **A's phone** reports on B's account | 403 |
| 15 | B's enrollment sent to **A's** Kini webhook, signed with A's secret | 200 but **nothing recorded** (order not A's) |
| 16 | Same event on B's webhook signed with A's secret | 401 |
| 17 | B's phone reports | Payment 8 recorded for **B** |
| 18 | A's portal | Lists only A's payment (#7); opening or verifying B's payment → 404 |
| 19 | B verifies its own payment | Verified |

No outbox emails were created (31 rows before and after).

**Observations (not fixed):**
- The institute's payment review dialog shows "Screenshot couldn't be loaded" and Method "UPI" for a YOUPI-detected payment. The API already returns `detectedBy: "YOUPI"` and an empty screenshot URL, so this is a small frontend fix: show "Detected by YOUPI — check your bank statement".
- The public course catalog calls `/api/v1/courses`, which needs sign-in, so guests get 401 and see sample courses only. Real institute courses can't be picked there. This already existed; the test put the course in the cart directly.
- In YOUPI admin `POST /api/v1/admin/merchant-settings`, an unknown `merchantId` silently falls back to the default merchant. It's admin-only, but it should return 404, as `pair-qr` now does.

**Test data added (local only, nothing deleted):**
- **Kini:**
  - Courses 12 and 13.
  - Payment Settings for orgs 3 and 4.
  - Enrollments 13 and 14 with payments 7 and 8 (Verified).
  - `OrganizationYoupiMerchants` rows for orgs 3 and 4.
  - Audit rows.
- **YOUPI:**
  - Merchants `inst-a-test` and `inst-b-test`, with their receiving accounts.
  - Two simulated devices.
  - Test payers `student.a@kini-test.test` / 9000000011 and `student.b@kini-test.test` / 9000000012.
  - Two payment sessions and their observations.
- **Scratchpad, not in the repo:** test merchant keys are stored only in `stage6_merchants.local.json`.

## 7. Not done in these stages

- No YOUPI reinstall. Local YOUPI services were restarted on the Stage 3 code.
- No changes to the existing student YOUPI flow.
- No changes to the KINI payment settings or the `platformpaymentsettings` test row.
- One approved migration (6.1). No other schema changes, no deletes, no commits, no deploys.
