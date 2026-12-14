using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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
    /// YOUPI stage 2: subscription fees through the Application Owner's own YOUPI merchant.
    /// A detection is recorded as a payment waiting for Finance (no screenshot, Source=YOUPI),
    /// only for the right order and exact total, once per UTR, and only when signed with the
    /// owner merchant's secret. Finance verification and invoicing are unchanged.
    /// Seeded by TestHarness: organization 1 "KINI" and 2 "Other" (both Active).
    /// </summary>
    public class SubscriptionYoupiTests
    {
        private const int SuperAdmin = 7;
        private const string PlatformSecret = "platform-webhook-secret";
        private const string StudentSecret = "student-webhook-secret";

        private sealed class Ctx
        {
            public required TestHarness H { get; init; }
            public Mock<IYoupiGatewayClient> Youpi { get; } = new();
            public YoupiOptions YoupiOptions { get; } = new()
            {
                ApiUrl = "http://localhost:6100", MerchantId = "student", MerchantKey = "sk", WebhookSecret = StudentSecret,
                Platform = new YoupiMerchantOptions { MerchantId = "owner", MerchantKey = "ok", WebhookSecret = PlatformSecret },
            };

            public ApplicationDbContext Db() => H.FreshContext();
            private static PlatformAuditLogger Audit(ApplicationDbContext db) => new(db, new HttpContextAccessor());

            public SubscriptionBillingService Billing(ApplicationDbContext? db = null)
            {
                db ??= Db();
                return new SubscriptionBillingService(db, Audit(db), H.Storage, H.Email.Object, new SubscriptionInvoicePdf(),
                    Settings(db), Options.Create(new SubscriptionBillingOptions()), Options.Create(H.Options),
                    NullLogger<SubscriptionBillingService>.Instance, H.Notifications.Object, youpi: Youpi.Object);
            }

            public PlatformPaymentSettingsService Settings(ApplicationDbContext? db = null)
            {
                db ??= Db();
                return new PlatformPaymentSettingsService(db, Audit(db), Protector, H.Storage);
            }

            public YoupiPlatformWebhookService PlatformWebhook() =>
                new(Billing(), Options.Create(YoupiOptions), NullLogger<YoupiPlatformWebhookService>.Instance);

            public YoupiWebhookService StudentWebhook() =>
                new(Db(), Mock.Of<INotificationService>(), Options.Create(YoupiOptions), NullLogger<YoupiWebhookService>.Instance);

            private static readonly PlatformSecretProtector Protector = new(new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?> { ["Jwt:Key"] = "unit-test-signing-key-that-is-long-enough-for-hs256-0123456789" }).Build());
        }

        private static async Task<(Ctx C, SubscriptionOrder Order)> SetupAsync(int org = 1)
        {
            var c = new Ctx { H = new TestHarness() };
            c.Youpi.SetupGet(y => y.IsPlatformConfigured).Returns(true);
            await c.Settings().UpdateAsync(new PlatformPaymentSettingsInputDto
            {
                OwnerName = "Test Owner", BusinessName = "Kini EduHub", UpiId = "kini-owner-test@testupi", InvoicePrefix = "KINI",
            }, SuperAdmin);
            var db = c.Db();
            await new SubscriptionPlanService(db, new PlatformAuditLogger(db, new HttpContextAccessor())).CreateAsync(
                new SubscriptionPlanInputDto { Name = "Basic", Code = "BASIC", MonthlyPrice = 1999, AnnualPrice = 19990, GraceDays = 7 }, SuperAdmin);
            var planId = (await c.Db().SubscriptionPlans.SingleAsync()).PlanId;
            var order = await c.Billing().CreateOrderAsync(org, planId, BillingCycle.Monthly, BillingActor.OrganizationAdmin(org));
            return (c, order);
        }

        private static long Paise(decimal amount) => decimal.ToInt64(amount * 100m);

        private static string Body(string orderId, long paise, string utr = "412345678901", string evt = "OBSERVED_SUCCESS") =>
            JsonSerializer.Serialize(new { @event = evt, method = "UPI", paymentId = "yp-session-1", orderId, utr, amountPaise = paise });

        private static string Sign(string payload, string secret) =>
            "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();

        [Fact]
        public async Task Detection_waits_for_Finance_and_verifying_it_issues_the_invoice()
        {
            var (c, order) = await SetupAsync();
            var outcome = await c.Billing().RecordYoupiDetectionAsync(order.OrderNumber, "4123 4567 8901", Paise(order.TotalAmount), null, "yp-1", false);
            Assert.Equal(YoupiDetectionOutcome.Recorded, outcome);

            var payment = await c.Db().SubscriptionPayments.SingleAsync();
            Assert.Equal(PlatformPaymentStatus.PendingVerification, payment.Status);
            Assert.Equal(SubscriptionPaymentSource.Youpi, payment.Source);
            Assert.Equal("yp-1", payment.GatewayPaymentId);
            Assert.Equal("412345678901", payment.Utr);
            Assert.Equal(string.Empty, payment.ProofPath);
            Assert.Equal(SubscriptionOrderStatus.PendingVerification, (await c.Db().SubscriptionOrders.SingleAsync()).Status);
            Assert.Empty(c.Db().SubscriptionInvoices);                                     // nothing approved by the gateway
            Assert.Null(await c.Billing().OpenProofAsync(payment.PaymentId));              // no screenshot to open
            Assert.Equal("YOUPI", (await c.Billing().GetPaymentAsync(payment.PaymentId, 1)).Source);

            await c.Billing().VerifyPaymentAsync(payment.PaymentId, true, SuperAdmin);
            Assert.Equal(PlatformPaymentStatus.Verified, (await c.Db().SubscriptionPayments.SingleAsync()).Status);
            var invoice = await c.Db().SubscriptionInvoices.SingleAsync();
            Assert.Equal("412345678901", invoice.PaymentReference);
        }

        [Fact]
        public async Task Wrong_amount_unknown_order_or_bad_UTR_records_nothing()
        {
            var (c, order) = await SetupAsync();
            Assert.Equal(YoupiDetectionOutcome.AmountMismatch, await c.Billing().RecordYoupiDetectionAsync(order.OrderNumber, "412345678901", Paise(order.TotalAmount) - 100, null, null, false));
            Assert.Equal(YoupiDetectionOutcome.UnknownOrder, await c.Billing().RecordYoupiDetectionAsync("SO-NOPE", "412345678901", Paise(order.TotalAmount), null, null, false));
            Assert.Equal(YoupiDetectionOutcome.InvalidUtr, await c.Billing().RecordYoupiDetectionAsync(order.OrderNumber, "123", Paise(order.TotalAmount), null, null, false));
            Assert.Empty(c.Db().SubscriptionPayments);
            Assert.Equal(SubscriptionOrderStatus.AwaitingPayment, (await c.Db().SubscriptionOrders.SingleAsync()).Status);
        }

        [Fact]
        public async Task Repeat_deliveries_and_reused_UTRs_are_recorded_once()
        {
            var (c, order) = await SetupAsync();
            var paise = Paise(order.TotalAmount);
            Assert.Equal(YoupiDetectionOutcome.Recorded, await c.Billing().RecordYoupiDetectionAsync(order.OrderNumber, "412345678901", paise, null, null, false));
            Assert.Equal(YoupiDetectionOutcome.AlreadyRecorded, await c.Billing().RecordYoupiDetectionAsync(order.OrderNumber, "412345678901", paise, null, null, false));
            Assert.Equal(YoupiDetectionOutcome.ReconciledExisting, await c.Billing().RecordYoupiDetectionAsync(order.OrderNumber, "412345678901", paise, null, null, true));
            Assert.Single(c.Db().SubscriptionPayments);

            // The same UTR can't pay a second organization's order.
            var other = await c.Billing().CreateOrderAsync(2, order.PlanId, BillingCycle.Monthly, BillingActor.OrganizationAdmin(2));
            Assert.Equal(YoupiDetectionOutcome.DuplicateUtr, await c.Billing().RecordYoupiDetectionAsync(other.OrderNumber, "412345678901", paise, null, null, false));
            Assert.Single(c.Db().SubscriptionPayments);
        }

        [Fact]
        public async Task Money_for_a_closed_checkout_is_flagged_not_recorded()
        {
            var (c, order) = await SetupAsync();
            await c.Billing().CancelOrderAsync(order.OrderId, 1, BillingActor.OrganizationAdmin(1));
            Assert.Equal(YoupiDetectionOutcome.OrderNotPayable,
                await c.Billing().RecordYoupiDetectionAsync(order.OrderNumber, "412345678901", Paise(order.TotalAmount), null, null, false));
            Assert.Empty(c.Db().SubscriptionPayments);
            Assert.Contains(c.Db().PlatformAuditLogs, a => a.Action == "Payment.YoupiDetectedUnpayable");
        }

        [Fact]
        public async Task Platform_webhook_accepts_only_the_owner_merchant_secret()
        {
            var (c, order) = await SetupAsync();
            var body = Body(order.OrderNumber, Paise(order.TotalAmount));

            // Signed by the student merchant: refused on the platform route.
            Assert.Equal(YoupiWebhookResult.Rejected, await c.PlatformWebhook().HandleAsync(body, Sign(body, StudentSecret), null, null));
            Assert.Equal(YoupiWebhookResult.Rejected, await c.PlatformWebhook().HandleAsync(body, null, null, null));
            Assert.Empty(c.Db().SubscriptionPayments);

            // The owner's secret on the student route is refused too.
            Assert.Equal(YoupiWebhookResult.Rejected, await c.StudentWebhook().HandleAsync(body, Sign(body, PlatformSecret), null, null));

            Assert.Equal(YoupiWebhookResult.Accepted, await c.PlatformWebhook().HandleAsync(body, Sign(body, PlatformSecret), null, null));
            var payment = await c.Db().SubscriptionPayments.SingleAsync();
            Assert.Equal(SubscriptionPaymentSource.Youpi, payment.Source);
            Assert.Equal("yp-session-1", payment.GatewayPaymentId);

            // Non-detection events are acknowledged and ignored.
            var failed = Body(order.OrderNumber, Paise(order.TotalAmount), "512345678901", "FAILED");
            Assert.Equal(YoupiWebhookResult.Accepted, await c.PlatformWebhook().HandleAsync(failed, Sign(failed, PlatformSecret), null, null));
            Assert.Single(c.Db().SubscriptionPayments);
        }

        [Fact]
        public async Task Checkout_uses_the_owner_merchant_and_the_stored_order_amount()
        {
            var (c, order) = await SetupAsync();
            c.Youpi.Setup(y => y.CreatePaymentAsync(YoupiMerchant.Platform, order.OrderNumber, order.TotalAmount, It.IsAny<string?>(),
                    It.IsAny<string>(), It.IsAny<object>(), It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new YoupiPaymentSession("yp-9", "http://localhost:6101/checkout/yp-9", "ACTIVE"));

            var started = await c.Billing().StartYoupiCheckoutAsync(order.OrderId, 1, "/organization/subscription");
            Assert.Equal("http://localhost:6101/checkout/yp-9", started.CheckoutUrl);
            Assert.Equal(order.TotalAmount, started.Amount);
            c.Youpi.Verify(y => y.CreatePaymentAsync(YoupiMerchant.Student, It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string?>(),
                It.IsAny<string>(), It.IsAny<object>(), It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);

            // Another organization's order is not found; nothing is created.
            Assert.Equal(404, (await Assert.ThrowsAsync<BillingException>(() => c.Billing().StartYoupiCheckoutAsync(order.OrderId, 2, "/x"))).StatusCode);

            // Without the owner merchant configured, online UPI is unavailable.
            c.Youpi.SetupGet(y => y.IsPlatformConfigured).Returns(false);
            Assert.Equal("YOUPI_NOT_CONFIGURED", (await Assert.ThrowsAsync<BillingException>(() => c.Billing().StartYoupiCheckoutAsync(order.OrderId, 1, "/x"))).Code);
            Assert.False(await c.Billing().IsYoupiAvailableAsync());
        }
    }
}
