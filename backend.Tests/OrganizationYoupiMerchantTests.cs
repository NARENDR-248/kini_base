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
using TalentSphereAPI.DTOs.PublicEnrollment;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Billing;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// YOUPI stage 4: each institute's student fees go to its OWN YOUPI merchant and UPI account.
    /// A link is accepted only when YOUPI reports the institute's own UPI ID; checkout refuses a
    /// merchant that collects elsewhere; an institute's webhook can only record its own enrollments.
    /// Seeded: org 1 "KINI" (UPI kini@upi, course 10 / batch 100), org 2 "Other" (course 20 / batch 200).
    /// </summary>
    public class OrganizationYoupiMerchantTests
    {
        private const int SuperAdmin = 7;
        private const string KeyA = "yp_live_key_for_institute_A_0001";
        private const string SecretA = "webhook-secret-institute-A-0000000001";
        private const string KeyB = "yp_live_key_for_institute_B_0002";
        private const string SecretB = "webhook-secret-institute-B-0000000002";

        private static readonly PlatformSecretProtector Protector = new(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Jwt:Key"] = "unit-test-signing-key-that-is-long-enough-for-hs256-0123456789" }).Build());

        private sealed class Ctx
        {
            public required TestHarness H { get; init; }
            public Mock<IYoupiGatewayClient> Youpi { get; } = new();
            public YoupiOptions Options { get; } = new() { ApiUrl = "http://localhost:6100", Platform = new YoupiMerchantOptions { MerchantId = "owner" } };

            public OrganizationYoupiMerchantService Links(ApplicationDbContext? db = null)
            {
                db ??= H.FreshContext();
                return new(db, Protector, Youpi.Object, new PlatformAuditLogger(db, new HttpContextAccessor()), Microsoft.Extensions.Options.Options.Create(Options));
            }

            public PublicEnrollmentService Enrollments()
            {
                var db = H.FreshContext();
                return new(db, H.Storage, H.Email.Object, H.Notifications.Object, Microsoft.Extensions.Options.Options.Create(H.Options),
                    NullLogger<PublicEnrollmentService>.Instance, youpi: Youpi.Object, youpiMerchants: Links(db));
            }

            public YoupiWebhookService Webhooks()
            {
                var db = H.FreshContext();
                return new(db, Mock.Of<INotificationService>(), Microsoft.Extensions.Options.Options.Create(Options),
                    NullLogger<YoupiWebhookService>.Instance, Links(db));
            }

            /// <summary>What YOUPI reports for a merchant id + key.</summary>
            public void Reports(string merchantId, string key, string upi, bool enabled = true) =>
                Youpi.Setup(y => y.GetReceivingAccountAsync(It.Is<YoupiMerchantCredentials>(c => c.MerchantId == merchantId && c.MerchantKey == key), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new YoupiReceivingAccount(upi, "Payee", enabled));
        }

        private static async Task<Ctx> SetupAsync()
        {
            var c = new Ctx { H = new TestHarness() };
            c.Youpi.SetupGet(y => y.HasApiUrl).Returns(true);
            c.Youpi.Setup(y => y.GetReceivingAccountAsync(It.IsAny<YoupiMerchantCredentials>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new EnrollmentWorkflowException(400, "YOUPI_INVALID_CREDENTIALS", "bad"));
            c.Reports("merchant-a", KeyA, "kini@upi");
            c.Reports("merchant-b", KeyB, "other@upi");
            var db = c.H.FreshContext();
            db.OrganizationPaymentSettings.Add(new OrganizationPaymentSetting { OrganizationId = 2, UpiId = "other@upi", PayeeName = "Other", IsActive = true });
            await db.SaveChangesAsync();
            return c;
        }

        private static LinkOrganizationYoupiMerchantDto Link(string merchantId, string key, string secret) =>
            new() { MerchantId = merchantId, MerchantKey = key, WebhookSecret = secret };

        private static GuestCreateEnrollmentDto Guest(int courseId, int batchId, string email) => new()
        {
            CourseId = courseId, BatchId = batchId, AcceptedTerms = true,
            StudentDetails = new PublicStudentDetailsDto
            {
                FirstName = "Ravi", LastName = "Kumar", FullName = "Ravi Kumar", Email = email, Phone = "9876543210",
                Pincode = "500001", State = "Telangana", Qualification = "B.Tech", Experience = "Fresher"
            }
        };

        private static string Sign(string payload, string secret) =>
            "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();

        private static string Detection(string orderId, long paise, string utr) =>
            JsonSerializer.Serialize(new { @event = "OBSERVED_SUCCESS", method = "UPI", paymentId = "yp-1", orderId, utr, amountPaise = paise });

        [Fact]
        public async Task Link_is_accepted_only_for_the_institutes_own_upi_and_secrets_stay_encrypted()
        {
            var c = await SetupAsync();

            var linked = await c.Links().LinkAsync(1, Link("merchant-a", KeyA, SecretA), SuperAdmin);
            Assert.True(linked.Linked && linked.IsEnabled && linked.UpiMatches);
            Assert.Equal("kini@upi", linked.VerifiedUpiId);
            Assert.StartsWith(OrganizationYoupiMerchantService.WebhookRoutePrefix, linked.WebhookPath);

            var row = await c.H.FreshContext().OrganizationYoupiMerchants.SingleAsync();
            Assert.DoesNotContain(KeyA, row.MerchantKeyProtected);
            Assert.DoesNotContain(SecretA, row.WebhookSecretProtected);
            Assert.Equal(KeyA, Protector.Unprotect(row.MerchantKeyProtected));
            Assert.DoesNotContain(KeyA, JsonSerializer.Serialize(linked));
            Assert.DoesNotContain(SecretA, JsonSerializer.Serialize(linked));

            // Merchant B collects into other@upi: it can't be linked to KINI (kini@upi).
            Assert.Equal("YOUPI_UPI_MISMATCH", (await Assert.ThrowsAsync<BillingException>(() => c.Links().LinkAsync(1, Link("merchant-b", KeyB, SecretB), SuperAdmin))).Code);
            // A wrong key is refused by YOUPI.
            Assert.Equal("YOUPI_INVALID_CREDENTIALS", (await Assert.ThrowsAsync<BillingException>(() => c.Links().LinkAsync(2, Link("merchant-b", KeyA, SecretB), SuperAdmin))).Code);
            // One merchant can't serve two institutes, and Kini's own merchant can't be an institute's.
            Assert.Equal("MERCHANT_ALREADY_LINKED", (await Assert.ThrowsAsync<BillingException>(() => c.Links().LinkAsync(2, Link("merchant-a", KeyA, SecretA), SuperAdmin))).Code);
            Assert.Equal("MERCHANT_IS_PLATFORM", (await Assert.ThrowsAsync<BillingException>(() => c.Links().LinkAsync(2, Link("owner", KeyB, SecretB), SuperAdmin))).Code);

            Assert.True((await c.Links().LinkAsync(2, Link("merchant-b", KeyB, SecretB), SuperAdmin)).UpiMatches);
            Assert.Equal(2, await c.H.FreshContext().OrganizationYoupiMerchants.CountAsync());
            Assert.Contains(c.H.FreshContext().PlatformAuditLogs, a => a.Action == "Organization.YoupiMerchantLinked");
        }

        [Fact]
        public async Task Institute_without_its_own_upi_cannot_be_linked()
        {
            var c = await SetupAsync();
            var db = c.H.FreshContext();
            db.OrganizationPaymentSettings.RemoveRange(db.OrganizationPaymentSettings.Where(s => s.OrganizationId == 2));
            await db.SaveChangesAsync();
            Assert.Equal("INSTITUTE_UPI_MISSING", (await Assert.ThrowsAsync<BillingException>(() => c.Links().LinkAsync(2, Link("merchant-b", KeyB, SecretB), SuperAdmin))).Code);
        }

        [Fact]
        public async Task Checkout_uses_only_the_institutes_own_merchant_and_refuses_a_foreign_payee()
        {
            var c = await SetupAsync();
            var created = await c.Enrollments().CreateGuestAsync(Guest(10, 100, "a1@example.com"), "k-1");

            // No link: no online UPI for this institute (the legacy merchant isn't set up for it either).
            Assert.Equal("YOUPI_NOT_CONFIGURED", (await Assert.ThrowsAsync<EnrollmentWorkflowException>(() => c.Enrollments().StartYoupiCheckoutAsync(created.EnrollmentId, created.AccessToken))).Code);
            Assert.False(await c.Enrollments().IsYoupiAvailableAsync(created.EnrollmentId, created.AccessToken));

            await c.Links().LinkAsync(1, Link("merchant-a", KeyA, SecretA), SuperAdmin);
            c.Youpi.Setup(y => y.IsMerchantAcceptingPaymentsAsync("merchant-a", It.IsAny<CancellationToken>())).ReturnsAsync(true);
            c.Youpi.Setup(y => y.CreatePaymentAsync(It.Is<YoupiMerchantCredentials>(m => m.MerchantId == "merchant-a" && m.MerchantKey == KeyA),
                    It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<object>(),
                    It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new YoupiPaymentSession("yp-1", "http://localhost:7000/checkout/yp-1", "INITIATED"));

            Assert.True(await c.Enrollments().IsYoupiAvailableAsync(created.EnrollmentId, created.AccessToken));
            var started = await c.Enrollments().StartYoupiCheckoutAsync(created.EnrollmentId, created.AccessToken);
            Assert.Equal("http://localhost:7000/checkout/yp-1", started.CheckoutUrl);

            // If the merchant's YOUPI account is later switched to someone else's UPI, checkout stops
            // before any session is created.
            c.Reports("merchant-a", KeyA, "someone-else@upi");
            Assert.Equal("YOUPI_PAYEE_MISMATCH", (await Assert.ThrowsAsync<EnrollmentWorkflowException>(() => c.Enrollments().StartYoupiCheckoutAsync(created.EnrollmentId, created.AccessToken))).Code);
            c.Youpi.Verify(y => y.CreatePaymentAsync(It.IsAny<YoupiMerchantCredentials>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(),
                It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<object>(), It.IsAny<IDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Once);

            // Turned off by Super Admin: no online UPI.
            await c.Links().SetEnabledAsync(1, false, SuperAdmin);
            Assert.False(await c.Enrollments().IsYoupiAvailableAsync(created.EnrollmentId, created.AccessToken));
        }

        [Fact]
        public async Task An_institutes_webhook_records_only_its_own_enrollments()
        {
            var c = await SetupAsync();
            var linkA = await c.Links().LinkAsync(1, Link("merchant-a", KeyA, SecretA), SuperAdmin);
            var linkB = await c.Links().LinkAsync(2, Link("merchant-b", KeyB, SecretB), SuperAdmin);
            var routeA = linkA.WebhookPath![OrganizationYoupiMerchantService.WebhookRoutePrefix.Length..];
            var routeB = linkB.WebhookPath![OrganizationYoupiMerchantService.WebhookRoutePrefix.Length..];

            var enrA = await c.Enrollments().CreateGuestAsync(Guest(10, 100, "a2@example.com"), "k-a");
            var enrB = await c.Enrollments().CreateGuestAsync(Guest(20, 200, "b2@example.com"), "k-b");
            var numberA = (await c.H.FreshContext().CourseEnrollments.SingleAsync(e => e.CourseEnrollmentId == enrA.EnrollmentId)).EnrollmentNumber;
            var numberB = (await c.H.FreshContext().CourseEnrollments.SingleAsync(e => e.CourseEnrollmentId == enrB.EnrollmentId)).EnrollmentNumber;
            long Paise(decimal amount) => decimal.ToInt64(amount * 100m);

            // B's enrollment reported on A's route (signed by A): A's money can't become B's payment.
            var bOnA = Detection(numberB, Paise(enrB.Amount), "812345678901");
            Assert.Equal(YoupiWebhookResult.Accepted, await c.Webhooks().HandleOrganizationAsync(routeA, bOnA, Sign(bOnA, SecretA), null, null));
            Assert.Empty(c.H.FreshContext().CoursePayments);

            // Wrong secret, unknown route: refused.
            var aOnA = Detection(numberA, Paise(enrA.Amount), "912345678901");
            Assert.Equal(YoupiWebhookResult.Rejected, await c.Webhooks().HandleOrganizationAsync(routeA, aOnA, Sign(aOnA, SecretB), null, null));
            Assert.Equal(YoupiWebhookResult.Rejected, await c.Webhooks().HandleOrganizationAsync("nope", aOnA, Sign(aOnA, SecretA), null, null));

            // A's enrollment on A's route: recorded as a payment waiting for A to verify.
            Assert.Equal(YoupiWebhookResult.Accepted, await c.Webhooks().HandleOrganizationAsync(routeA, aOnA, Sign(aOnA, SecretA), null, null));
            var payment = await c.H.FreshContext().CoursePayments.SingleAsync();
            Assert.Equal(EnrollmentPaymentStatus.PendingVerification, payment.Status);
            Assert.Equal(YoupiWebhookService.PaymentMethod, payment.PaymentMethod);

            // B's route works for B; once disabled it is refused.
            var bOnB = Detection(numberB, Paise(enrB.Amount), "712345678902");
            Assert.Equal(YoupiWebhookResult.Accepted, await c.Webhooks().HandleOrganizationAsync(routeB, bOnB, Sign(bOnB, SecretB), null, null));
            Assert.Equal(2, await c.H.FreshContext().CoursePayments.CountAsync());
            await c.Links().SetEnabledAsync(2, false, SuperAdmin);
            Assert.Equal(YoupiWebhookResult.Rejected, await c.Webhooks().HandleOrganizationAsync(routeB, bOnB, Sign(bOnB, SecretB), null, null));
        }

        [Fact]
        public async Task Legacy_single_merchant_records_nothing_unless_its_institute_is_configured()
        {
            var c = await SetupAsync();
            c.Options.WebhookSecret = "legacy-secret";
            var enr = await c.Enrollments().CreateGuestAsync(Guest(20, 200, "b3@example.com"), "k-l");
            var number = (await c.H.FreshContext().CourseEnrollments.SingleAsync(e => e.CourseEnrollmentId == enr.EnrollmentId)).EnrollmentNumber;
            var body = Detection(number, decimal.ToInt64(enr.Amount * 100m), "612345678903");

            Assert.Equal(YoupiWebhookResult.Accepted, await c.Webhooks().HandleAsync(body, Sign(body, "legacy-secret"), null, null));
            Assert.Empty(c.H.FreshContext().CoursePayments);

            c.Options.OrganizationId = 1;     // legacy merchant set up for KINI only: org 2's enrollment is still ignored
            Assert.Equal(YoupiWebhookResult.Accepted, await c.Webhooks().HandleAsync(body, Sign(body, "legacy-secret"), null, null));
            Assert.Empty(c.H.FreshContext().CoursePayments);
        }
    }
}
