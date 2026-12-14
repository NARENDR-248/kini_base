using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// A YOUPI-detected UPI payment becomes a payment proof waiting for the
    /// organization: never verified or approved automatically, only for the
    /// right enrollment and exact fee, once per UTR, and only when signed.
    /// </summary>
    public class YoupiWebhookTests
    {
        private const string Secret = "test-webhook-secret";
        private static int _next = 900;

        private static YoupiWebhookService Service(TestHarness h, string? secret = Secret) => new(
            h.FreshContext(),
            Mock.Of<INotificationService>(),
            Options.Create(new YoupiOptions { WebhookSecret = secret, OrganizationId = 1 }),
            NullLogger<YoupiWebhookService>.Instance);

        private static CourseEnrollment AddEnrollment(TestHarness h, decimal fee = 499m,
            EnrollmentApplicationStatus enrollment = EnrollmentApplicationStatus.PendingPayment,
            EnrollmentPaymentStatus payment = EnrollmentPaymentStatus.NotSubmitted)
        {
            var id = ++_next;
            var e = new CourseEnrollment
            {
                CourseEnrollmentId = id, EnrollmentNumber = $"KEN-YP-{id}", OrganizationId = 1, CourseId = 10,
                FullName = "Youpi Student", Email = $"y{id}@test", Phone = "9876543210", FeeAmount = fee,
                EnrollmentStatus = enrollment, PaymentStatus = payment,
                AccountStatus = EnrollmentAccountStatus.NotCreated, CreatedAt = DateTime.UtcNow,
                ConcurrencyStamp = Guid.NewGuid().ToString()
            };
            h.Db.CourseEnrollments.Add(e);
            h.Db.SaveChanges();
            return e;
        }

        private static string Body(string orderId, string evt = "OBSERVED_SUCCESS", long paise = 49900, string utr = "412345678901", string method = "UPI") =>
            JsonSerializer.Serialize(new { @event = evt, method, orderId, utr, amountPaise = paise, amount = (paise / 100m).ToString("0.00"), settlementState = "NOT_RECONCILED" });

        private static string Sign(string payload, string secret = Secret) =>
            "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();

        private static Task<YoupiWebhookResult> Send(TestHarness h, string body, string? signature = null) =>
            Service(h).HandleAsync(body, signature ?? Sign(body), null, null);

        private static async Task<(CourseEnrollment App, List<CoursePayment> Payments)> Reload(TestHarness h, int id)
        {
            var db = h.FreshContext();
            var app = await db.CourseEnrollments.AsNoTracking().SingleAsync(a => a.CourseEnrollmentId == id);
            var payments = await db.CoursePayments.AsNoTracking().Where(p => p.CourseEnrollmentId == id).ToListAsync();
            return (app, payments);
        }

        [Fact]
        public async Task A_detected_payment_waits_for_the_organization_and_is_never_auto_verified()
        {
            using var h = new TestHarness();
            var e = AddEnrollment(h);

            Assert.Equal(YoupiWebhookResult.Accepted, await Send(h, Body(e.EnrollmentNumber)));

            var (app, payments) = await Reload(h, e.CourseEnrollmentId);
            var payment = Assert.Single(payments);
            Assert.Equal("YOUPI", payment.PaymentMethod);
            Assert.Equal("412345678901", payment.UtrNumber);
            Assert.Equal(499m, payment.Amount);
            Assert.Equal(EnrollmentPaymentStatus.PendingVerification, payment.Status);
            Assert.Equal(EnrollmentPaymentStatus.PendingVerification, app.PaymentStatus);
            Assert.Equal(EnrollmentApplicationStatus.PendingPayment, app.EnrollmentStatus);
        }

        [Fact]
        public async Task Unsigned_or_wrongly_signed_webhooks_are_rejected_and_change_nothing()
        {
            using var h = new TestHarness();
            var e = AddEnrollment(h);
            var body = Body(e.EnrollmentNumber);

            Assert.Equal(YoupiWebhookResult.Rejected, await Service(h).HandleAsync(body, "", null, null));
            Assert.Equal(YoupiWebhookResult.Rejected, await Send(h, body, Sign(body, "some-other-secret")));
            Assert.Equal(YoupiWebhookResult.Rejected, await Send(h, body, Sign(body.Replace("49900", "100"))));
            Assert.Equal(YoupiWebhookResult.Rejected, await Service(h, secret: null).HandleAsync(body, Sign(body), null, null));

            Assert.Empty((await Reload(h, e.CourseEnrollmentId)).Payments);
        }

        [Fact]
        public async Task A_stale_timestamp_is_rejected()
        {
            using var h = new TestHarness();
            var e = AddEnrollment(h);
            var body = Body(e.EnrollmentNumber);
            var old = DateTimeOffset.UtcNow.AddHours(-5).ToUnixTimeMilliseconds().ToString();

            Assert.Equal(YoupiWebhookResult.Rejected, await Service(h).HandleAsync(body, Sign(body), Sign(old + "." + body), old));
            Assert.Empty((await Reload(h, e.CourseEnrollmentId)).Payments);
        }

        [Fact]
        public async Task A_fresh_timestamped_delivery_is_accepted()
        {
            using var h = new TestHarness();
            var e = AddEnrollment(h);
            var body = Body(e.EnrollmentNumber);
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();

            Assert.Equal(YoupiWebhookResult.Accepted, await Service(h).HandleAsync(body, Sign(body), Sign(now + "." + body), now));
            Assert.Single((await Reload(h, e.CourseEnrollmentId)).Payments);
        }

        [Theory]
        [InlineData(10000L, "UPI", "OBSERVED_SUCCESS")]  // wrong amount
        [InlineData(49900L, "COD", "SUCCESS")]           // not a UPI detection
        [InlineData(49900L, "UPI", "MANUAL_REVIEW")]     // ambiguous: YOUPI says do not fulfil
        [InlineData(49900L, "UPI", "FAILED")]
        public async Task Anything_but_an_exact_UPI_detection_is_ignored(long paise, string method, string evt)
        {
            using var h = new TestHarness();
            var e = AddEnrollment(h);

            Assert.Equal(YoupiWebhookResult.Accepted, await Send(h, Body(e.EnrollmentNumber, evt, paise, method: method)));
            var (app, payments) = await Reload(h, e.CourseEnrollmentId);
            Assert.Empty(payments);
            Assert.Equal(EnrollmentPaymentStatus.NotSubmitted, app.PaymentStatus);
        }

        [Fact]
        public async Task Redelivery_and_the_later_reconciled_event_do_not_create_a_second_payment()
        {
            using var h = new TestHarness();
            var e = AddEnrollment(h);

            await Send(h, Body(e.EnrollmentNumber));
            await Send(h, Body(e.EnrollmentNumber));
            await Send(h, Body(e.EnrollmentNumber, evt: "RECONCILED"));

            var payment = Assert.Single((await Reload(h, e.CourseEnrollmentId)).Payments);
            Assert.Equal(EnrollmentPaymentStatus.PendingVerification, payment.Status);
            var history = await h.FreshContext().EnrollmentApprovalHistories.AsNoTracking()
                .Where(x => x.CourseEnrollmentId == e.CourseEnrollmentId).Select(x => x.Action).ToListAsync();
            Assert.Contains("PaymentDetectedByYoupi", history);
            Assert.Contains("YoupiReconciled", history);
        }

        [Fact]
        public async Task Enrollments_that_are_already_paid_or_unknown_orders_are_left_alone()
        {
            using var h = new TestHarness();
            var verified = AddEnrollment(h, enrollment: EnrollmentApplicationStatus.PendingApproval, payment: EnrollmentPaymentStatus.Verified);

            Assert.Equal(YoupiWebhookResult.Accepted, await Send(h, Body(verified.EnrollmentNumber)));
            Assert.Equal(YoupiWebhookResult.Accepted, await Send(h, Body("KEN-DOES-NOT-EXIST", utr: "499999999999")));

            Assert.Empty((await Reload(h, verified.CourseEnrollmentId)).Payments);
            Assert.False(await h.FreshContext().CoursePayments.AnyAsync(p => p.UtrNumber == "499999999999"));
        }

        [Fact]
        public async Task A_UTR_already_used_by_another_enrollment_is_not_reused()
        {
            using var h = new TestHarness();
            var first = AddEnrollment(h);
            var second = AddEnrollment(h);

            await Send(h, Body(first.EnrollmentNumber, utr: "455555555555"));
            await Send(h, Body(second.EnrollmentNumber, utr: "455555555555"));

            Assert.Single((await Reload(h, first.CourseEnrollmentId)).Payments);
            Assert.Empty((await Reload(h, second.CourseEnrollmentId)).Payments);
        }
    }
}
