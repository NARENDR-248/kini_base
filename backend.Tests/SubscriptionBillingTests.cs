using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Billing;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Super Admin Phase 4: plans, checkout with a server price snapshot, proof of payment,
    /// verification (idempotent, concurrent-safe), activation on approval, renewals (D1/D2),
    /// expiry with grace and reminders, read-only access after expiry (D3), invoices,
    /// revenue from verified payments only, and organization isolation.
    /// Seeded by TestHarness: organization 1 "KINI" and 2 "Other" (both Active).
    /// </summary>
    public class SubscriptionBillingTests
    {
        private const int SuperAdmin = 7;

        private sealed class Clock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Now;
            public DateTime Utc => Now.UtcDateTime;
        }

        private sealed class Ctx
        {
            public required TestHarness H { get; init; }
            public Clock Clock { get; } = new();
            public MemoryCache Cache { get; } = new(new MemoryCacheOptions());

            public ApplicationDbContext Db() => H.FreshContext();
            public PlatformAuditLogger Audit(ApplicationDbContext db) => new(db, new HttpContextAccessor());

            public SubscriptionBillingService Billing(ApplicationDbContext? db = null)
            {
                db ??= Db();
                return new SubscriptionBillingService(db, Audit(db), H.Storage, H.Email.Object, new SubscriptionInvoicePdf(),
                    Settings(db), Options.Create(new SubscriptionBillingOptions()), Options.Create(H.Options),
                    NullLogger<SubscriptionBillingService>.Instance, H.Notifications.Object, null, Clock);
            }

            public PlatformPaymentSettingsService Settings(ApplicationDbContext? db = null)
            {
                db ??= Db();
                return new PlatformPaymentSettingsService(db, Audit(db), Protector, H.Storage, Clock);
            }

            public SubscriptionPlanService Plans(ApplicationDbContext? db = null)
            {
                db ??= Db();
                return new SubscriptionPlanService(db, Audit(db), Clock);
            }

            public static readonly PlatformSecretProtector Protector = new(new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["Jwt:Key"] = "unit-test-signing-key-that-is-long-enough-for-hs256-0123456789" }).Build());
        }

        private static async Task<Ctx> SetupAsync(bool withPaymentSettings = true)
        {
            var c = new Ctx { H = new TestHarness() };
            if (withPaymentSettings)
                await c.Settings().UpdateAsync(new PlatformPaymentSettingsInputDto
                {
                    OwnerName = "Kini Owner", BusinessName = "Kini EduHub", UpiId = "kini@okhdfcbank", InvoicePrefix = "KINI",
                    AccountNumber = "123456789012", BankName = "HDFC", Ifsc = "HDFC0001234",
                }, SuperAdmin);
            var plans = c.Plans();
            await plans.CreateAsync(new SubscriptionPlanInputDto { Name = "Basic", Code = "BASIC", MonthlyPrice = 1999, AnnualPrice = 19990, TrialDays = 14, GraceDays = 7, MaxStudents = 2 }, SuperAdmin);
            await plans.CreateAsync(new SubscriptionPlanInputDto { Name = "Professional", Code = "PRO", MonthlyPrice = 4999, AnnualPrice = 49990, GraceDays = 7, MaxStudents = 500 }, SuperAdmin);
            return c;
        }

        private static async Task<int> PlanId(Ctx c, string code) => (await c.Db().SubscriptionPlans.SingleAsync(p => p.Code == code)).PlanId;

        private static PaymentProofInput Proof(decimal amount, string utr = "UTR123456789012", IFormFile? file = null) =>
            new() { Utr = utr, Amount = amount, PaidOn = null, Screenshot = file ?? TestHarness.Png() };   // null = today

        private static async Task<BillingException> Fails(Func<Task> action) => await Assert.ThrowsAsync<BillingException>(action);

        /// <summary>Order, pay, verify for an active organization; returns the order.</summary>
        private static async Task<SubscriptionOrder> BuyAsync(Ctx c, int org, string plan, BillingCycle cycle, string utr)
        {
            var order = await c.Billing().CreateOrderAsync(org, await PlanId(c, plan), cycle, BillingActor.OrganizationAdmin(org));
            var payment = await c.Billing().SubmitPaymentAsync(order.OrderId, org, Proof(order.TotalAmount, utr), BillingActor.OrganizationAdmin(org));
            await c.Billing().VerifyPaymentAsync(payment.PaymentId, true, SuperAdmin);
            return order;
        }

        private static Task<Subscription> SubAsync(Ctx c, int org) =>
            c.Db().Subscriptions.AsNoTracking().Where(s => s.OrganizationId == org).OrderByDescending(s => s.SubscriptionId).FirstAsync();

        // ---------------- Plans ----------------

        [Fact]
        public async Task Plans_are_validated_and_a_price_change_never_alters_existing_orders()
        {
            var c = await SetupAsync();
            var e = await Fails(() => c.Plans().CreateAsync(new SubscriptionPlanInputDto { Name = "X", Code = "bad code", MonthlyPrice = -1, DiscountPercent = 120 }, SuperAdmin));
            Assert.Contains("code", e.Errors!.Keys);
            Assert.Contains("monthlyPrice", e.Errors.Keys);
            Assert.Contains("discountPercent", e.Errors.Keys);
            Assert.Equal("CODE_IN_USE", (await Fails(() => c.Plans().CreateAsync(new SubscriptionPlanInputDto { Name = "Again", Code = "basic", MonthlyPrice = 1 }, SuperAdmin))).Code);

            var basic = await PlanId(c, "BASIC");
            var order = await c.Billing().CreateOrderAsync(1, basic, BillingCycle.Monthly, BillingActor.OrganizationAdmin(1));
            var dto = await c.Plans().GetAsync(basic);
            await c.Plans().UpdateAsync(basic, new SubscriptionPlanInputDto { Name = dto.Name, Code = dto.Code, MonthlyPrice = 2999, AnnualPrice = 29990, TrialDays = 14 }, SuperAdmin);

            var saved = await c.Db().SubscriptionOrders.SingleAsync(o => o.OrderId == order.OrderId);
            Assert.Equal(1999m, saved.TotalAmount);    // snapshot kept

            await c.Plans().SetStatusAsync(basic, SubscriptionPlanStatus.Inactive, SuperAdmin);
            Assert.Equal("VALIDATION_ERROR", (await Fails(() => c.Billing().CreateOrderAsync(2, basic, BillingCycle.Monthly, BillingActor.OrganizationAdmin(2)))).Code);
            await c.Plans().SetStatusAsync(basic, SubscriptionPlanStatus.Archived, SuperAdmin);
            Assert.Equal("PLAN_ARCHIVED", (await Fails(() => c.Plans().SetStatusAsync(basic, SubscriptionPlanStatus.Active, SuperAdmin))).Code);
            var copy = await c.Plans().DuplicateAsync(basic, SuperAdmin);
            Assert.Equal("Inactive", copy.Status);
            Assert.NotEqual("BASIC", copy.Code);
        }

        [Fact]
        public void Prices_are_computed_on_the_server_with_discount_and_optional_tax()
        {
            var plan = new SubscriptionPlan { MonthlyPrice = 1999, AnnualPrice = 19990, DiscountPercent = 10, Currency = "INR" };
            var monthly = BillingMath.Quote(plan, BillingCycle.Monthly, null);
            Assert.Equal((1999m, 199.90m, 0m, 1799.10m, 1), (monthly.BaseAmount, monthly.DiscountAmount, monthly.TaxAmount, monthly.TotalAmount, monthly.PeriodMonths));

            var taxed = BillingMath.Quote(plan, BillingCycle.Annual, new PlatformPaymentSetting { TaxEnabled = true, TaxPercent = 18, TaxLabel = "GST" });
            Assert.Equal(12, taxed.PeriodMonths);
            Assert.Equal(17991m, taxed.BaseAmount - taxed.DiscountAmount);
            Assert.Equal(3238.38m, taxed.TaxAmount);
            Assert.Equal(21229.38m, taxed.TotalAmount);
            Assert.Equal(0m, BillingMath.Quote(plan, BillingCycle.Trial, null).TotalAmount);
        }

        [Fact]
        public async Task Bank_account_is_encrypted_and_only_the_last_four_digits_are_shown()
        {
            var c = await SetupAsync();
            var row = await c.Db().PlatformPaymentSettings.SingleAsync();
            Assert.DoesNotContain("123456789012", row.AccountNumberProtected);
            Assert.Equal("123456789012", Ctx.Protector.Unprotect(row.AccountNumberProtected));
            Assert.Equal("•••• 9012", (await c.Settings().GetAsync()).AccountNumberMasked);
            var checkout = await c.Settings().GetCheckoutDetailsAsync();
            Assert.Null(checkout!.AccountNumberLast4);   // bank details hidden unless switched on
            var log = await c.Db().PlatformAuditLogs.FirstAsync(l => l.Action == "PaymentSettings.Updated");
            Assert.DoesNotContain("123456789012", log.Details);
        }

        // ---------------- Public registration checkout ----------------

        [Fact]
        public async Task Paid_registration_activates_only_after_payment_verification_and_approval()
        {
            var c = await SetupAsync();
            var org = new Organization { OrganizationName = "Java Masters", Email = "owner@java.test", Phone = "9876543210", Industry = "Edu", Country = "India", Website = "", Status = OrganizationStatus.PendingApproval };
            var db = c.Db();
            db.Organizations.Add(org);
            await db.SaveChangesAsync();

            var created = await c.Billing().CreatePublicCheckoutAsync(org.OrganizationId, await PlanId(c, "BASIC"), BillingCycle.Annual, org.Email);
            Assert.False(string.IsNullOrEmpty(created.AccessKey));
            Assert.NotEqual(created.AccessKey, created.Order.AccessKeyHash);   // only the hash is stored
            Assert.Equal(19990m, created.Order.TotalAmount);

            var found = await c.Billing().FindOrderByAccessKeyAsync(created.AccessKey);
            Assert.Equal(created.Order.OrderId, found!.OrderId);
            Assert.Null(await c.Billing().FindOrderByAccessKeyAsync("forged-key"));

            var payment = await c.Billing().SubmitPaymentAsync(found.OrderId, org.OrganizationId, Proof(19990), BillingActor.Applicant(org.Email));
            await c.Billing().VerifyPaymentAsync(payment.PaymentId, true, SuperAdmin);

            // Verified but the institute isn't approved yet: nothing activated, no invoice.
            Assert.Equal(SubscriptionStatus.PendingVerification, (await SubAsync(c, org.OrganizationId)).Status);
            Assert.Empty(c.Db().SubscriptionInvoices);

            var approve = await c.Db().Organizations.SingleAsync(o => o.OrganizationId == org.OrganizationId);
            approve.Status = OrganizationStatus.Active;
            var db2 = c.Db();
            db2.Organizations.Update(approve);
            await db2.SaveChangesAsync();
            await c.Billing().OnOrganizationApprovedAsync(org.OrganizationId, SuperAdmin);

            var sub = await SubAsync(c, org.OrganizationId);
            Assert.Equal(SubscriptionStatus.Active, sub.Status);
            Assert.Equal(c.Clock.Utc.AddMonths(12), sub.ExpiryDate);
            var invoice = await c.Db().SubscriptionInvoices.SingleAsync();
            Assert.Equal("KINI-2026-00001", invoice.InvoiceNumber);
            Assert.Equal(19990m, invoice.TotalAmount);
            Assert.Equal(payment.Utr, invoice.PaymentReference);

            // Approving again (or any repeat) changes nothing.
            await c.Billing().OnOrganizationApprovedAsync(org.OrganizationId, SuperAdmin);
            Assert.Single(c.Db().SubscriptionInvoices);
        }

        [Fact]
        public async Task Trial_is_free_once_per_organization_and_starts_on_approval()
        {
            var c = await SetupAsync(withPaymentSettings: false);   // trials need no payment details
            var basic = await PlanId(c, "BASIC");
            var order = await c.Billing().AssignAsync(2, basic, BillingCycle.Trial, SuperAdmin);
            Assert.Equal(SubscriptionOrderStatus.Completed, order.Status);
            var sub = await SubAsync(c, 2);
            Assert.Equal(SubscriptionStatus.Trial, sub.Status);
            Assert.Equal(c.Clock.Utc.AddDays(14), sub.ExpiryDate);
            Assert.Empty(c.Db().SubscriptionInvoices);   // nothing paid, nothing invoiced

            Assert.Equal("TRIAL_USED", (await Fails(() => c.Billing().AssignAsync(2, basic, BillingCycle.Trial, SuperAdmin))).Code);
            Assert.Equal("PAYMENTS_NOT_CONFIGURED", (await Fails(() => c.Billing().CreateOrderAsync(1, basic, BillingCycle.Monthly, BillingActor.OrganizationAdmin(1)))).Code);
        }

        // ---------------- Proof of payment ----------------

        [Fact]
        public async Task Payment_proof_is_validated_and_a_utr_can_be_used_only_once()
        {
            var c = await SetupAsync();
            var basic = await PlanId(c, "BASIC");
            var o1 = await c.Billing().CreateOrderAsync(1, basic, BillingCycle.Monthly, BillingActor.OrganizationAdmin(1));

            var bad = await Fails(() => c.Billing().SubmitPaymentAsync(o1.OrderId, 1, Proof(1000, "12AB"), BillingActor.OrganizationAdmin(1)));
            Assert.Contains("utr", bad.Errors!.Keys);
            Assert.Contains("amount", bad.Errors.Keys);
            Assert.Equal("VALIDATION_ERROR", (await Fails(() => c.Billing().SubmitPaymentAsync(o1.OrderId, 1, Proof(1999, file: TestHarness.TextAsPng()), BillingActor.OrganizationAdmin(1)))).Code);

            await c.Billing().SubmitPaymentAsync(o1.OrderId, 1, Proof(1999, "UTR111111111111"), BillingActor.OrganizationAdmin(1));
            Assert.Equal("ALREADY_SUBMITTED", (await Fails(() => c.Billing().SubmitPaymentAsync(o1.OrderId, 1, Proof(1999, "UTR222222222222"), BillingActor.OrganizationAdmin(1)))).Code);

            var o2 = await c.Billing().CreateOrderAsync(2, basic, BillingCycle.Monthly, BillingActor.OrganizationAdmin(2));
            Assert.Equal("DUPLICATE_UTR", (await Fails(() => c.Billing().SubmitPaymentAsync(o2.OrderId, 2, Proof(1999, "UTR111111111111"), BillingActor.OrganizationAdmin(2)))).Code);

            // A UTR already used for a student course fee can't be reused for the platform.
            var db = c.Db();
            db.CoursePayments.Add(new CoursePayment { UtrNumber = "STUDENTFEE00001", Amount = 100, ScreenshotStoragePath = "x" });
            await db.SaveChangesAsync();
            Assert.Equal("DUPLICATE_UTR", (await Fails(() => c.Billing().SubmitPaymentAsync(o2.OrderId, 2, Proof(1999, "STUDENTFEE00001"), BillingActor.OrganizationAdmin(2)))).Code);

            // Expired checkout
            c.Clock.Now = c.Clock.Now.AddDays(8);
            Assert.Equal("CHECKOUT_EXPIRED", (await Fails(() => c.Billing().SubmitPaymentAsync(o2.OrderId, 2, Proof(1999, "UTR333333333333"), BillingActor.OrganizationAdmin(2)))).Code);
        }

        [Fact]
        public async Task An_organization_cannot_pay_for_or_read_another_organizations_billing()
        {
            var c = await SetupAsync();
            var order = await BuyAsync(c, 1, "BASIC", BillingCycle.Monthly, "UTR444444444444");

            Assert.Equal(404, (await Fails(() => c.Billing().SubmitPaymentAsync(order.OrderId, 2, Proof(1999, "UTR555555555555"), BillingActor.OrganizationAdmin(2)))).StatusCode);
            var invoice = await c.Db().SubscriptionInvoices.SingleAsync();
            var payment = await c.Db().SubscriptionPayments.SingleAsync();
            Assert.Equal(404, (await Fails(() => c.Billing().GetInvoiceAsync(invoice.InvoiceId, organizationId: 2))).StatusCode);
            Assert.Equal(404, (await Fails(() => c.Billing().InvoicePdfAsync(invoice.InvoiceId, organizationId: 2))).StatusCode);
            Assert.Null(await c.Billing().OpenProofAsync(payment.PaymentId, organizationId: 2));
            Assert.Empty((await c.Billing().ListPaymentsAsync(new PaymentListQuery { OrganizationId = 2 })).Data);
            Assert.Empty((await c.Billing().ListInvoicesAsync(new InvoiceListQuery { OrganizationId = 2 })).Data);
            Assert.NotNull(await c.Billing().OpenProofAsync(payment.PaymentId, organizationId: 1));
        }

        // ---------------- Verification ----------------

        [Fact]
        public async Task Verification_needs_confirmation_and_repeats_never_renew_or_invoice_twice()
        {
            var c = await SetupAsync();
            var order = await c.Billing().CreateOrderAsync(1, await PlanId(c, "BASIC"), BillingCycle.Monthly, BillingActor.OrganizationAdmin(1));
            var payment = await c.Billing().SubmitPaymentAsync(order.OrderId, 1, Proof(1999), BillingActor.OrganizationAdmin(1));

            Assert.Equal("CONFIRMATION_REQUIRED", (await Fails(() => c.Billing().VerifyPaymentAsync(payment.PaymentId, false, SuperAdmin))).Code);
            await c.Billing().VerifyPaymentAsync(payment.PaymentId, true, SuperAdmin);
            var expiry = (await SubAsync(c, 1)).ExpiryDate;
            await c.Billing().VerifyPaymentAsync(payment.PaymentId, true, SuperAdmin);   // repeated click
            await c.Billing().ApplyPaidOrdersAsync(1, BillingActor.System);

            Assert.Equal(expiry, (await SubAsync(c, 1)).ExpiryDate);
            Assert.Single(c.Db().SubscriptionInvoices);
            Assert.Equal(SubscriptionOrderStatus.Completed, (await c.Db().SubscriptionOrders.SingleAsync()).Status);
            Assert.Equal(OrganizationSubscriptionPolicy.Enforced, (await c.Db().Organizations.SingleAsync(o => o.OrganizationId == 1)).SubscriptionPolicy);
            Assert.Equal(1, await c.Db().PlatformAuditLogs.CountAsync(l => l.Action == "Payment.Verified"));
        }

        [Fact]
        public async Task Concurrent_verification_of_one_payment_applies_it_once()
        {
            var c = await SetupAsync();
            var order = await c.Billing().CreateOrderAsync(1, await PlanId(c, "BASIC"), BillingCycle.Monthly, BillingActor.OrganizationAdmin(1));
            var payment = await c.Billing().SubmitPaymentAsync(order.OrderId, 1, Proof(1999), BillingActor.OrganizationAdmin(1));

            // Two requests load the payment before either saves.
            var first = c.Billing();
            var second = c.Billing();
            var results = await Task.WhenAll(
                Try(() => first.VerifyPaymentAsync(payment.PaymentId, true, SuperAdmin)),
                Try(() => second.VerifyPaymentAsync(payment.PaymentId, true, SuperAdmin)));

            Assert.Contains(results, r => r == null);   // at least one succeeded
            Assert.All(results.Where(r => r != null), r => Assert.Equal("ALREADY_PROCESSED", r));
            Assert.Single(c.Db().SubscriptionInvoices);
            Assert.Equal(c.Clock.Utc.AddMonths(1), (await SubAsync(c, 1)).ExpiryDate);

            static async Task<string?> Try(Func<Task> action)
            {
                try { await action(); return null; }
                catch (BillingException e) { return e.Code; }
            }
        }

        [Fact]
        public async Task Rejected_payment_keeps_its_history_and_can_be_resubmitted()
        {
            var c = await SetupAsync();
            var order = await c.Billing().CreateOrderAsync(1, await PlanId(c, "BASIC"), BillingCycle.Monthly, BillingActor.OrganizationAdmin(1));
            var p1 = await c.Billing().SubmitPaymentAsync(order.OrderId, 1, Proof(1999, "UTR777777777777"), BillingActor.OrganizationAdmin(1));

            Assert.Equal("VALIDATION_ERROR", (await Fails(() => c.Billing().RejectPaymentAsync(p1.PaymentId, "no", SuperAdmin))).Code);
            await c.Billing().RejectPaymentAsync(p1.PaymentId, "Screenshot does not show the UTR", SuperAdmin);
            Assert.Equal("PAYMENT_NOT_PENDING", (await Fails(() => c.Billing().VerifyPaymentAsync(p1.PaymentId, true, SuperAdmin))).Code);

            // Same UTR may be resubmitted after a rejection (e.g. a clearer screenshot).
            var p2 = await c.Billing().SubmitPaymentAsync(order.OrderId, 1, Proof(1999, "UTR777777777777", TestHarness.Png(seed: 9)), BillingActor.OrganizationAdmin(1));
            await c.Billing().VerifyPaymentAsync(p2.PaymentId, true, SuperAdmin);

            var payments = await c.Db().SubscriptionPayments.OrderBy(p => p.PaymentId).ToListAsync();
            Assert.Equal(new[] { PlatformPaymentStatus.Rejected, PlatformPaymentStatus.Verified }, payments.Select(p => p.Status));
            Assert.Equal("Screenshot does not show the UTR", payments[0].RejectionReason);
            c.H.Email.Verify(e => e.SendEmailAsync("org@test", It.Is<string>(s => s.Contains("needs attention")), It.Is<string>(b => b.Contains("Screenshot does not show the UTR"))), Times.Once);
        }

        // ---------------- Renewal, upgrade, downgrade ----------------

        [Fact]
        public async Task Early_renewal_keeps_remaining_days_and_late_renewal_starts_on_verification()
        {
            var c = await SetupAsync();
            await BuyAsync(c, 1, "BASIC", BillingCycle.Monthly, "UTR100000000001");
            var firstEnd = (await SubAsync(c, 1)).ExpiryDate;

            c.Clock.Now = c.Clock.Now.AddDays(20);   // 10 days left
            var renewal = await c.Billing().RenewAsync(1, BillingCycle.Monthly, BillingActor.OrganizationAdmin(1));
            Assert.Equal(SubscriptionOrderKind.Renewal, renewal.Kind);
            var p = await c.Billing().SubmitPaymentAsync(renewal.OrderId, 1, Proof(1999, "UTR100000000002"), BillingActor.OrganizationAdmin(1));
            await c.Billing().VerifyPaymentAsync(p.PaymentId, true, SuperAdmin);
            Assert.Equal(firstEnd.AddMonths(1), (await SubAsync(c, 1)).ExpiryDate);   // no paid day lost

            // Let it expire well past grace, then renew: decision D2.
            c.Clock.Now = c.Clock.Now.AddDays(90);
            var late = await c.Billing().RenewAsync(1, BillingCycle.Annual, BillingActor.OrganizationAdmin(1));
            var p3 = await c.Billing().SubmitPaymentAsync(late.OrderId, 1, Proof(19990, "UTR100000000003"), BillingActor.OrganizationAdmin(1));
            await c.Billing().VerifyPaymentAsync(p3.PaymentId, true, SuperAdmin);
            var sub = await SubAsync(c, 1);
            Assert.Equal(c.Clock.Utc, sub.StartDate);
            Assert.Equal(c.Clock.Utc.AddMonths(12), sub.ExpiryDate);
            Assert.Equal(3, await c.Db().SubscriptionInvoices.CountAsync());
            Assert.Equal(new[] { "KINI-2026-00001", "KINI-2026-00002", "KINI-2027-00003" },
                await c.Db().SubscriptionInvoices.OrderBy(i => i.InvoiceId).Select(i => i.InvoiceNumber).ToListAsync());
        }

        [Fact]
        public async Task Upgrade_credits_unused_days_and_downgrade_waits_for_renewal_with_usage_warnings()
        {
            var c = await SetupAsync();
            await BuyAsync(c, 1, "BASIC", BillingCycle.Monthly, "UTR200000000001");
            c.Clock.Now = c.Clock.Now.AddDays(15);   // about half of the Basic month unused

            var upgrade = await c.Billing().CreateOrderAsync(1, await PlanId(c, "PRO"), BillingCycle.Monthly, BillingActor.OrganizationAdmin(1));
            Assert.Equal(SubscriptionOrderKind.Upgrade, upgrade.Kind);
            Assert.Equal(4999m, upgrade.TotalAmount);
            var p = await c.Billing().SubmitPaymentAsync(upgrade.OrderId, 1, Proof(4999, "UTR200000000002"), BillingActor.OrganizationAdmin(1));
            await c.Billing().VerifyPaymentAsync(p.PaymentId, true, SuperAdmin);

            var sub = await SubAsync(c, 1);
            var applied = await c.Db().SubscriptionOrders.SingleAsync(o => o.OrderId == upgrade.OrderId);
            Assert.Equal("Professional", sub.PlanName);
            Assert.InRange(applied.CreditDays, 5, 6);   // ≈ ₹999 unused ÷ ₹166.6/day
            Assert.Equal(c.Clock.Utc.AddMonths(1).AddDays(applied.CreditDays), sub.ExpiryDate);

            // Downgrade: scheduled for the renewal date, never immediate; warns about usage.
            var basicId = await PlanId(c, "BASIC");
            Assert.Equal("USE_DOWNGRADE", (await Fails(() => c.Billing().CreateOrderAsync(1, basicId, BillingCycle.Monthly, BillingActor.OrganizationAdmin(1)))).Code);
            var db = c.Db();
            db.Mentors.Add(new Mentor { MentorId = 1, OrganizationId = 1, EmployeeId = 1, FirstName = "M", LastName = "M", Email = "m@t", Phone = "1", PasswordHash = "x" });
            for (var i = 1; i <= 3; i++)
                db.Students.Add(new Student { StudentId = i, OrganizationId = 1, FirstName = "S", LastName = $"{i}", Email = $"s{i}@t", Phone = "1", CourseId = 10, BatchId = 100, Status = "Active", PasswordHash = "x" });
            await db.SaveChangesAsync();
            var downgrade = await c.Billing().ScheduleDowngradeAsync(1, await PlanId(c, "BASIC"), BillingActor.OrganizationAdmin(1));
            Assert.Equal(sub.ExpiryDate, downgrade.EffectiveAt);
            Assert.Contains(downgrade.Warnings, w => w.Contains("3 students"));
            Assert.Equal("Professional", (await SubAsync(c, 1)).PlanName);   // unchanged until renewal
            Assert.Equal(3, await c.Db().Students.CountAsync(s => s.OrganizationId == 1));   // nothing deleted

            var renewal = await c.Billing().RenewAsync(1, BillingCycle.Monthly, BillingActor.OrganizationAdmin(1));
            Assert.Equal("Basic", renewal.PlanName);   // the renewal uses the scheduled plan
        }

        // ---------------- Expiry, grace, reminders, access ----------------

        [Fact]
        public async Task Expiry_moves_through_grace_and_reminders_are_sent_once()
        {
            var c = await SetupAsync();
            await BuyAsync(c, 1, "BASIC", BillingCycle.Monthly, "UTR300000000001");
            SubscriptionExpiryProcessor Processor()
            {
                var db = c.Db();
                return new SubscriptionExpiryProcessor(db, c.H.Email.Object, c.Audit(db), Options.Create(new SubscriptionBillingOptions()),
                    NullLogger<SubscriptionExpiryProcessor>.Instance, c.H.Notifications.Object, null, c.Clock);
            }

            c.Clock.Now = c.Clock.Now.AddMonths(1).AddDays(-3);   // 3 days left
            var r1 = await Processor().RunAsync();
            var r2 = await Processor().RunAsync();                 // restart / second run
            Assert.Equal(2, r1.RemindersSent);                     // email + in-app, D3 only (no burst of D30/D15/D7)
            Assert.Equal(0, r2.RemindersSent);
            Assert.Equal(new[] { "D3" }, await c.Db().SubscriptionNotifications.Select(n => n.Kind).Distinct().ToListAsync());

            c.Clock.Now = c.Clock.Now.AddDays(4);                  // just expired: 7-day grace
            Assert.Equal(1, (await Processor().RunAsync()).MovedToGrace);
            Assert.Equal(SubscriptionStatus.GracePeriod, (await SubAsync(c, 1)).Status);

            c.Clock.Now = c.Clock.Now.AddDays(8);                  // grace over
            Assert.Equal(1, (await Processor().RunAsync()).Expired);
            var sub = await SubAsync(c, 1);
            Assert.Equal(SubscriptionStatus.Expired, sub.Status);
            Assert.False(sub.IsActive);
            Assert.True(await c.Db().SubscriptionHistories.AnyAsync(h => h.Action == "Expired"));
            Assert.Equal(3, await c.Db().Courses.CountAsync(x => x.OrganizationId == 1) + 1);   // data untouched (2 courses + 1)
        }

        [Fact]
        public void Effective_status_does_not_wait_for_the_background_job()
        {
            var now = new DateTime(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc);
            var s = new Subscription { Status = SubscriptionStatus.Active, StartDate = now.AddMonths(-1), ExpiryDate = now.AddDays(-2) };
            Assert.Equal(SubscriptionStatus.GracePeriod, SubscriptionRules.EffectiveStatus(s, 7, now));
            Assert.Equal(SubscriptionStatus.Expired, SubscriptionRules.EffectiveStatus(s, 0, now));
            Assert.Equal(EffectiveAccess.Grace, SubscriptionRules.Access(SubscriptionStatus.GracePeriod));
            Assert.Equal(EffectiveAccess.Restricted, SubscriptionRules.Access(SubscriptionStatus.Expired));
            Assert.Equal(EffectiveAccess.Restricted, SubscriptionRules.Access(SubscriptionStatus.Suspended));
            Assert.Equal(EffectiveAccess.Full, SubscriptionRules.Access(SubscriptionStatus.Trial));
        }

        [Theory]
        [InlineData("POST", "/api/v1/courses", "OrganizationAdmin", true)]
        [InlineData("GET", "/api/v1/courses", "OrganizationAdmin", false)]                         // read-only still works
        [InlineData("POST", "/api/v1/organization/subscription/renew", "OrganizationAdmin", false)] // billing stays open
        [InlineData("POST", "/api/v1/student/assessments", "Student", false)]                       // students keep learning
        [InlineData("PUT", "/api/v1/batches/1", "Mentor", true)]
        public async Task Staff_are_read_only_when_an_enforced_subscription_has_expired(string method, string path, string role, bool blocked)
        {
            var c = await SetupAsync();
            await BuyAsync(c, 1, "BASIC", BillingCycle.Monthly, "UTR400000000001");
            c.Clock.Now = c.Clock.Now.AddMonths(3);   // far past expiry + grace

            var cache = new SubscriptionAccessCache(Scopes(c), c.Cache);
            var http = new DefaultHttpContext();
            http.Request.Method = method;
            http.Request.Path = path;
            http.Response.Body = new MemoryStream();
            http.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Role, role), new Claim(ClaimTypes.NameIdentifier, "1"), new Claim("OrganizationId", "1"),
            }, "test"));
            var called = false;
            // The cache reads the real clock: expiry 3 months ago relative to the test clock is also in the past.
            var sub = await c.Db().Subscriptions.FirstAsync(s => s.OrganizationId == 1);
            var db = c.Db();
            sub.ExpiryDate = DateTime.UtcNow.AddMonths(-2);
            db.Subscriptions.Update(sub);
            await db.SaveChangesAsync();

            await new SubscriptionAccessMiddleware(_ => { called = true; return Task.CompletedTask; }).InvokeAsync(http, cache);
            Assert.Equal(!blocked, called);
            if (blocked) Assert.Equal(402, http.Response.StatusCode);
        }

        [Fact]
        public async Task Legacy_organizations_and_organizations_without_a_plan_keep_full_access()
        {
            var c = await SetupAsync();
            var db = c.Db();
            var kini = await db.Organizations.SingleAsync(o => o.OrganizationId == 1);
            kini.SubscriptionPolicy = OrganizationSubscriptionPolicy.Legacy;
            db.Subscriptions.Add(new Subscription { OrganizationId = 1, PlanName = "Old", Status = SubscriptionStatus.Expired, StartDate = DateTime.UtcNow.AddYears(-2), ExpiryDate = DateTime.UtcNow.AddYears(-1) });
            await db.SaveChangesAsync();
            var cache = new SubscriptionAccessCache(Scopes(c), c.Cache);
            Assert.Equal(EffectiveAccess.Full, await cache.GetAsync(1));   // legacy: never restricted
            Assert.Equal(EffectiveAccess.Full, await cache.GetAsync(2));   // enforced but no subscription at all
        }

        private static IServiceScopeFactory Scopes(Ctx c)
        {
            var services = new ServiceCollection();
            services.AddScoped(_ => c.H.FreshContext());
            return services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        }

        // ---------------- Invoices, revenue ----------------

        [Fact]
        public async Task Invoice_pdf_renders_from_its_snapshot_and_revenue_counts_verified_payments_only()
        {
            var c = await SetupAsync();
            await BuyAsync(c, 1, "BASIC", BillingCycle.Monthly, "UTR500000000001");
            var pending = await c.Billing().CreateOrderAsync(2, await PlanId(c, "PRO"), BillingCycle.Monthly, BillingActor.OrganizationAdmin(2));
            await c.Billing().SubmitPaymentAsync(pending.OrderId, 2, Proof(4999, "UTR500000000002"), BillingActor.OrganizationAdmin(2));

            var invoice = await c.Db().SubscriptionInvoices.SingleAsync();
            var (pdf, name) = await c.Billing().InvoicePdfAsync(invoice.InvoiceId);
            Assert.Equal("KINI-2026-00001.pdf", name);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

            var revenue = await new PlatformRevenueService(c.Db(), c.Billing(), c.Clock).GetAsync();
            Assert.Equal(1999m, revenue.TotalVerified);
            Assert.Equal(1999m, revenue.VerifiedThisMonth);
            Assert.Equal(1999m, revenue.NewSubscriptionCollections);
            Assert.Equal(1, revenue.PendingPayments);
            Assert.Equal(4999m, revenue.PendingAmount);
            Assert.Equal(1999m, revenue.Monthly.Last().Total);
            Assert.Equal("KINI", Assert.Single(revenue.TopOrganizations).Name);
            Assert.False(revenue.RefundsSupported);

            var (_, csv) = await c.Billing().ExportInvoicesCsvAsync(new InvoiceListQuery(), SuperAdmin);
            Assert.Contains("KINI-2026-00001", System.Text.Encoding.UTF8.GetString(csv));
        }
    }
}
