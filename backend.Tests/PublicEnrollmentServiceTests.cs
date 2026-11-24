using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.DTOs.PublicEnrollment;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Helpers;
using TalentSphereAPI.Services;
using TalentSphereAPI.Validators;
using Moq;
using Xunit;

namespace TalentSphereAPI.Tests
{
    public class PublicEnrollmentServiceTests
    {
        private static async Task<PublicEnrollmentCreatedDto> Enroll(TestHarness h, string email = "student@example.com") =>
            await h.Service(h.FreshContext()).CreateAsync(TestHarness.ValidEnrollment(email));

        private static SubmitPaymentProofDto Proof(string utr = "412345678901", Microsoft.AspNetCore.Http.IFormFile? file = null, decimal? amount = null) => new()
        {
            UtrNumber = utr,
            PaymentDate = DateTime.UtcNow.Date,
            AmountPaid = amount,
            Screenshot = file ?? TestHarness.Png()
        };

        private static async Task<EnrollmentWorkflowException> Fails(Func<Task> action)
            => await Assert.ThrowsAsync<EnrollmentWorkflowException>(action);

        // ---------------- Create ----------------

        [Fact]
        public async Task Create_uses_server_side_fee_and_organization_and_hashes_token()
        {
            using var h = new TestHarness();
            var created = await Enroll(h, "Student@Example.com");

            await using var db = h.FreshContext();
            var app = await db.CourseEnrollments.SingleAsync();

            Assert.Equal(1, app.OrganizationId);          // from Course, not client
            Assert.Equal(4999.50m, app.FeeAmount);         // from Course.Price
            Assert.Equal("student@example.com", app.Email);
            Assert.Equal("9876543210", app.Phone);
            Assert.Equal(EnrollmentApplicationStatus.PendingPayment, app.EnrollmentStatus);
            Assert.Equal(EnrollmentPaymentStatus.NotSubmitted, app.PaymentStatus);
            Assert.Equal(EnrollmentAccountStatus.NotCreated, app.AccountStatus);
            Assert.StartsWith("KEN-", app.EnrollmentNumber);

            Assert.True(created.AccessToken.Length >= 40);
            Assert.NotEqual(created.AccessToken, app.AccessTokenHash);
            Assert.Equal(SecureTokenHelper.Hash(created.AccessToken), app.AccessTokenHash);
            Assert.True(app.AccessTokenExpiresAt > DateTime.UtcNow.AddDays(29));

            Assert.Equal(1, await db.EnrollmentApprovalHistories.CountAsync());
            h.Email.Verify(e => e.SendEmailAsync("student@example.com", It.IsAny<string>(),
                It.Is<string>(body => body.Contains("/enrollment#enrollmentStatus=") && body.Contains(app.EnrollmentNumber))), Times.Once);
        }

        [Fact]
        public async Task Create_rejects_private_course()
        {
            using var h = new TestHarness();
            var dto = TestHarness.ValidEnrollment();
            dto.CourseId = 11; dto.BatchId = null;
            var ex = await Fails(() => h.Service().CreateAsync(dto));
            Assert.Equal(404, ex.StatusCode);
        }

        [Fact]
        public async Task Create_rejects_batch_of_another_course_or_organization()
        {
            using var h = new TestHarness();
            var dto = TestHarness.ValidEnrollment();
            dto.BatchId = 200;
            var ex = await Fails(() => h.Service().CreateAsync(dto));
            Assert.Equal("INVALID_BATCH", ex.Code);
        }

        [Fact]
        public async Task Create_without_batch_is_accepted_even_when_course_has_open_batches()
        {
            // Guests cannot list batches; the reviewer assigns one at approval.
            using var h = new TestHarness();
            var dto = TestHarness.ValidEnrollment();
            dto.BatchId = null;
            var created = await h.Service().CreateAsync(dto);
            await using var db = h.FreshContext();
            Assert.Null((await db.CourseEnrollments.FindAsync(created.EnrollmentId))!.BatchId);
        }

        [Fact]
        public async Task Create_blocks_second_in_progress_enrollment_for_same_course_and_email()
        {
            using var h = new TestHarness();
            await Enroll(h, "a@example.com");
            var ex = await Fails(() => Enroll(h, "A@EXAMPLE.com"));
            Assert.Equal(409, ex.StatusCode);
            Assert.Equal("ENROLLMENT_IN_PROGRESS", ex.Code);
        }

        // ---------------- Token access ----------------

        [Fact]
        public async Task Status_requires_matching_unexpired_token()
        {
            using var h = new TestHarness();
            var mine = await Enroll(h, "one@example.com");
            var other = await Enroll(h, "two@example.com");
            var svc = h.Service(h.FreshContext());

            Assert.Equal(401, (await Fails(() => svc.GetStatusAsync(mine.EnrollmentId, null))).StatusCode);
            Assert.Equal(404, (await Fails(() => svc.GetStatusAsync(mine.EnrollmentId, "wrong-token"))).StatusCode);
            // Another student's valid token cannot open my enrollment.
            Assert.Equal(404, (await Fails(() => svc.GetStatusAsync(mine.EnrollmentId, other.AccessToken))).StatusCode);

            var status = await svc.GetStatusAsync(mine.EnrollmentId, mine.AccessToken);
            Assert.Equal("AwaitingPayment", status.Stage);

            await using (var db = h.FreshContext())
            {
                var app = await db.CourseEnrollments.FindAsync(mine.EnrollmentId);
                app!.AccessTokenExpiresAt = DateTime.UtcNow.AddMinutes(-1);
                await db.SaveChangesAsync();
            }

            var expired = await Fails(() => h.Service(h.FreshContext()).GetStatusAsync(mine.EnrollmentId, mine.AccessToken));
            Assert.Equal(401, expired.StatusCode);
            Assert.Equal("ENROLLMENT_TOKEN_EXPIRED", expired.Code);
        }

        [Fact]
        public async Task Payment_details_come_from_organization_and_course()
        {
            using var h = new TestHarness();
            var created = await Enroll(h);
            var details = await h.Service(h.FreshContext()).GetPaymentDetailsAsync(created.EnrollmentId, created.AccessToken);

            Assert.Equal("KINI", details.OrganizationName);
            Assert.Equal("kini@upi", details.UpiId);
            Assert.Equal(4999.50m, details.FeeAmount);
            Assert.True(details.UpiConfigured);
            Assert.True(details.CanSubmitPayment);
            Assert.Contains("pa=kini%40upi", details.UpiPaymentUri);
            Assert.Contains("am=4999.50", details.UpiPaymentUri);
            Assert.Contains(created.EnrollmentNumber, details.UpiPaymentUri);
        }

        // ---------------- Payment proof ----------------

        [Fact]
        public async Task Submit_payment_stores_private_proof_and_does_not_verify()
        {
            using var h = new TestHarness();
            var created = await Enroll(h);

            var status = await h.Service(h.FreshContext())
                .SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof(" 4123 4567 8901 "));

            Assert.Equal("PaymentSubmitted", status.Stage);
            Assert.Equal("PendingVerification", status.PaymentStatus);
            Assert.Equal("PendingPayment", status.EnrollmentStatus); // stays PendingPayment until verified
            Assert.Equal("WaitForVerification", status.NextAction);
            Assert.Equal("UPI", status.PaymentMethod);
            Assert.True(status.PaymentId > 0);
            Assert.False((await h.Service(h.FreshContext()).GetStatusAsync(created.EnrollmentId, created.AccessToken)).CanSubmitPayment);

            await using var db = h.FreshContext();
            var payment = await db.CoursePayments.SingleAsync();
            Assert.Equal("412345678901", payment.UtrNumber);
            Assert.Equal(4999.50m, payment.Amount);                       // server fee
            Assert.Equal(EnrollmentPaymentStatus.PendingVerification, payment.Status); // never auto-verified
            Assert.StartsWith("PaymentProofs/1/", payment.ScreenshotStoragePath);
            Assert.DoesNotContain("wwwroot", payment.ScreenshotStoragePath);
            Assert.True(File.Exists(Path.Combine(h.Root, "App_Data", payment.ScreenshotStoragePath)));
            Assert.Equal("image/png", payment.ScreenshotContentType);
            Assert.Equal(64, payment.ScreenshotSha256.Length);

            Assert.Equal(2, await db.EnrollmentApprovalHistories.CountAsync());
        }

        [Fact]
        public async Task Submit_payment_rejects_duplicate_submission()
        {
            using var h = new TestHarness();
            var created = await Enroll(h);
            await h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof());

            var ex = await Fails(() => h.Service(h.FreshContext())
                .SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof("999999999999", TestHarness.Png(seed: 9))));
            Assert.Equal("PAYMENT_ALREADY_SUBMITTED", ex.Code);
        }

        [Fact]
        public async Task Submit_payment_rejects_utr_used_by_another_enrollment()
        {
            using var h = new TestHarness();
            var first = await Enroll(h, "first@example.com");
            var second = await Enroll(h, "second@example.com");

            await h.Service(h.FreshContext()).SubmitPaymentAsync(first.EnrollmentId, first.AccessToken, Proof("412345678901"));
            var ex = await Fails(() => h.Service(h.FreshContext())
                .SubmitPaymentAsync(second.EnrollmentId, second.AccessToken, Proof("412345678901", TestHarness.Png(seed: 7))));

            Assert.Equal("DUPLICATE_UTR", ex.Code);
            Assert.Single(Directory.GetFiles(Path.Combine(h.Root, "App_Data", "PaymentProofs", "1")));
        }

        [Fact]
        public async Task Submit_payment_rejects_reused_screenshot()
        {
            using var h = new TestHarness();
            var first = await Enroll(h, "first@example.com");
            var second = await Enroll(h, "second@example.com");

            await h.Service(h.FreshContext()).SubmitPaymentAsync(first.EnrollmentId, first.AccessToken, Proof("412345678901"));
            var ex = await Fails(() => h.Service(h.FreshContext())
                .SubmitPaymentAsync(second.EnrollmentId, second.AccessToken, Proof("512345678901")));

            Assert.Equal("DUPLICATE_SCREENSHOT", ex.Code);
            // The rejected upload was cleaned up.
            Assert.Single(Directory.GetFiles(Path.Combine(h.Root, "App_Data", "PaymentProofs", "1")));
        }

        [Theory]
        [InlineData("12345", "utrNumber")]
        [InlineData("41234567890!", "utrNumber")]
        public async Task Submit_payment_validates_utr(string utr, string field)
        {
            using var h = new TestHarness();
            var created = await Enroll(h);
            var ex = await Assert.ThrowsAsync<EnrollmentValidationException>(() =>
                h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof(utr)));
            Assert.Contains(field, ex.Errors.Keys);
        }

        [Fact]
        public async Task Submit_payment_rejects_wrong_amount_future_date_and_non_image()
        {
            using var h = new TestHarness();
            var created = await Enroll(h);
            var svc = () => h.Service(h.FreshContext());

            var amount = await Assert.ThrowsAsync<EnrollmentValidationException>(() =>
                svc().SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof(amount: 1m)));
            Assert.Contains("amountPaid", amount.Errors.Keys);

            var future = Proof();
            future.PaymentDate = DateTime.UtcNow.AddDays(5);
            var date = await Assert.ThrowsAsync<EnrollmentValidationException>(() =>
                svc().SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, future));
            Assert.Contains("paymentDate", date.Errors.Keys);

            var image = await Assert.ThrowsAsync<EnrollmentValidationException>(() =>
                svc().SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof(file: TestHarness.TextAsPng())));
            Assert.Contains("screenshot", image.Errors.Keys);

            h.Options.MaxScreenshotBytes = 32;
            var size = await Assert.ThrowsAsync<EnrollmentValidationException>(() =>
                svc().SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof()));
            Assert.Contains("screenshot", size.Errors.Keys);

            await using var db = h.FreshContext();
            Assert.Equal(0, await db.CoursePayments.CountAsync());
        }

        [Fact]
        public async Task Submit_payment_blocked_when_organization_has_no_upi()
        {
            using var h = new TestHarness();
            var created = await Enroll(h);
            await using (var db = h.FreshContext())
            {
                db.OrganizationPaymentSettings.RemoveRange(db.OrganizationPaymentSettings);
                await db.SaveChangesAsync();
            }

            var ex = await Fails(() => h.Service(h.FreshContext())
                .SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof()));
            Assert.Equal("PAYMENT_NOT_CONFIGURED", ex.Code);
        }

        // ---------------- Access link ----------------

        [Fact]
        public async Task Access_link_rotates_token_only_when_details_match()
        {
            using var h = new TestHarness();
            var created = await Enroll(h);

            await h.Service(h.FreshContext()).RequestAccessLinkAsync(new() { Email = "nobody@example.com", EnrollmentNumber = created.EnrollmentNumber });
            await h.Service(h.FreshContext()).GetStatusAsync(created.EnrollmentId, created.AccessToken); // still valid

            await h.Service(h.FreshContext()).RequestAccessLinkAsync(new() { Email = "STUDENT@example.com", EnrollmentNumber = created.EnrollmentNumber.ToLowerInvariant() });
            var ex = await Fails(() => h.Service(h.FreshContext()).GetStatusAsync(created.EnrollmentId, created.AccessToken));
            Assert.Equal(404, ex.StatusCode); // old token revoked
        }

        // ---------------- Validator / helpers ----------------

        [Theory]
        [InlineData("9876543210", true)]
        [InlineData("+91 9876543210", true)]
        [InlineData("09876543210", true)]
        [InlineData("1234567890", false)]
        [InlineData("98765", false)]
        public void Validator_checks_indian_mobile(string phone, bool valid)
        {
            var dto = TestHarness.ValidEnrollment();
            dto.Phone = phone;
            Assert.Equal(valid, new CreatePublicEnrollmentDtoValidator().Validate(dto).IsValid);
        }

        [Fact]
        public void Validator_rejects_bad_names_and_email()
        {
            var dto = TestHarness.ValidEnrollment();
            dto.FirstName = "<b>x</b>";
            dto.Email = "not-an-email";
            var result = new CreatePublicEnrollmentDtoValidator().Validate(dto);
            Assert.Contains(result.Errors, e => e.PropertyName == "FirstName");
            Assert.Contains(result.Errors, e => e.PropertyName == "Email");
        }

        [Fact]
        public void Storage_refuses_paths_outside_app_data()
        {
            using var h = new TestHarness();
            Assert.Null(h.Storage.OpenRead("../appsettings.json"));
            Assert.Null(h.Storage.OpenRead("..\\..\\secret.txt"));
        }

        [Fact]
        public void Token_helper_round_trip()
        {
            var token = SecureTokenHelper.GenerateToken();
            Assert.True(SecureTokenHelper.Matches(token, SecureTokenHelper.Hash(token)));
            Assert.False(SecureTokenHelper.Matches(token + "x", SecureTokenHelper.Hash(token)));
            Assert.NotEqual(token, SecureTokenHelper.GenerateToken());
        }
    }
}
