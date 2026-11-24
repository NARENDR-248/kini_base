using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.DTOs.PublicEnrollment;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Helpers;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using Xunit;

namespace TalentSphereAPI.Tests
{
    public class OrganizationEnrollmentServiceTests
    {
        private static readonly VerifyEnrollmentPaymentDto Confirmed = new() { ConfirmBankTransactionChecked = true };

        /// <summary>Enroll + submit proof; returns (created, paymentId).</summary>
        private static async Task<(PublicEnrollmentCreatedDto Created, int PaymentId)> Submitted(
            TestHarness h, string email = "student@example.com", string utr = "412345678901", byte seed = 1)
        {
            var created = await h.Service(h.FreshContext()).CreateAsync(TestHarness.ValidEnrollment(email));
            await h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, new SubmitPaymentProofDto
            {
                UtrNumber = utr,
                PaymentDate = DateTime.UtcNow.Date,
                Screenshot = TestHarness.Png(seed: seed)
            });
            await using var db = h.FreshContext();
            var paymentId = await db.CoursePayments
                .Where(p => p.CourseEnrollmentId == created.EnrollmentId)
                .Select(p => p.CoursePaymentId).SingleAsync();
            return (created, paymentId);
        }

        private static async Task<PublicEnrollmentCreatedDto> Verified(TestHarness h, string email = "student@example.com", string utr = "412345678901", byte seed = 1)
        {
            var (created, paymentId) = await Submitted(h, email, utr, seed);
            await h.OrgService().VerifyPaymentAsync(TestHarness.OrgAdmin(), paymentId, Confirmed);
            return created;
        }

        private static string? CapturedSetupToken(TestHarness h)
        {
            foreach (var call in h.Email.Invocations.Reverse())
            {
                var body = call.Arguments.Count > 2 ? call.Arguments[2] as string : null;
                var match = body == null ? null : Regex.Match(body, @"activate-account\?token=([A-Za-z0-9_-]+)");
                if (match is { Success: true }) return match.Groups[1].Value;
            }
            return null;
        }

        private static async Task<EnrollmentWorkflowException> Fails(Func<Task> action)
            => await Assert.ThrowsAsync<EnrollmentWorkflowException>(action);

        // ---------------- Payment verification ----------------

        [Fact]
        public async Task Pending_payments_are_scoped_to_the_callers_organization()
        {
            using var h = new TestHarness();
            await Submitted(h);

            var mine = await h.OrgService().GetPaymentsAsync(TestHarness.OrgAdmin(1), null, null, 1, 20);
            var theirs = await h.OrgService().GetPaymentsAsync(TestHarness.OrgAdmin(2), null, null, 1, 20);

            Assert.Single(mine.Data);
            Assert.Equal("412345678901", mine.Data.First().UtrNumber);
            Assert.Equal("React", mine.Data.First().CourseName);
            Assert.Equal(4999.50m, mine.Data.First().Amount);
            Assert.StartsWith("/api/v1/organization/enrollment-payments/", mine.Data.First().ScreenshotUrl);
            Assert.Empty(theirs.Data);
        }

        [Fact]
        public async Task Other_organization_cannot_verify_or_view_screenshot()
        {
            using var h = new TestHarness();
            var (_, paymentId) = await Submitted(h);

            Assert.Equal(404, (await Fails(() => h.OrgService().VerifyPaymentAsync(TestHarness.OrgAdmin(2), paymentId, Confirmed))).StatusCode);
            Assert.Equal(404, (await Fails(() => h.OrgService().OpenScreenshotAsync(TestHarness.OrgAdmin(2), paymentId))).StatusCode);

            var (stream, type) = await h.OrgService().OpenScreenshotAsync(TestHarness.OrgAdmin(1), paymentId);
            await stream.DisposeAsync();
            Assert.Equal("image/png", type);
        }

        [Fact]
        public async Task Verify_requires_bank_check_confirmation_and_sets_pending_approval()
        {
            using var h = new TestHarness();
            var (created, paymentId) = await Submitted(h);

            // Explicitly unconfirmed is refused (omitted = confirmed through the verify dialog).
            await Assert.ThrowsAsync<EnrollmentValidationException>(() =>
                h.OrgService().VerifyPaymentAsync(TestHarness.OrgAdmin(), paymentId, new VerifyEnrollmentPaymentDto { ConfirmBankTransactionChecked = false }));

            var item = await h.OrgService().VerifyPaymentAsync(TestHarness.OrgAdmin(), paymentId, Confirmed);
            Assert.Equal("Verified", item.Status);
            Assert.Equal("OrganizationAdmin:1", item.ReviewedBy);

            var status = await h.Service(h.FreshContext()).GetStatusAsync(created.EnrollmentId, created.AccessToken);
            Assert.Equal("Verified", status.PaymentStatus);
            Assert.Equal("PendingApproval", status.EnrollmentStatus);
            Assert.Equal("PaymentVerified", status.Stage);

            // Second review of the same payment is refused.
            Assert.Equal("PAYMENT_ALREADY_REVIEWED",
                (await Fails(() => h.OrgService().RejectPaymentAsync(TestHarness.OrgAdmin(), paymentId, "Wrong amount paid"))).Code);
        }

        [Fact]
        public async Task Reject_requires_reason_keeps_attempt_and_allows_resubmission_with_new_utr()
        {
            using var h = new TestHarness();
            var (created, paymentId) = await Submitted(h);

            await Assert.ThrowsAsync<EnrollmentValidationException>(() =>
                h.OrgService().RejectPaymentAsync(TestHarness.OrgAdmin(), paymentId, "  "));

            await h.OrgService().RejectPaymentAsync(TestHarness.OrgAdmin(), paymentId, "Screenshot is not readable");

            var status = await h.Service(h.FreshContext()).GetStatusAsync(created.EnrollmentId, created.AccessToken);
            Assert.Equal("PendingPayment", status.EnrollmentStatus);
            Assert.Equal("Rejected", status.PaymentStatus);
            Assert.Equal("PaymentRejected", status.Stage);
            Assert.Equal("Screenshot is not readable", status.PaymentRejectionReason);
            Assert.True(status.CanSubmitPayment);

            // CoursePayments.UTRNumber is unique: a rejected UTR cannot be reused.
            var reused = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, new SubmitPaymentProofDto
                {
                    UtrNumber = "412345678901",
                    PaymentDate = DateTime.UtcNow.Date,
                    Screenshot = TestHarness.Png(seed: 3)
                }));
            Assert.Equal("DUPLICATE_UTR", reused.Code);

            // A new UTR is accepted; the rejected attempt is preserved.
            await h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, new SubmitPaymentProofDto
            {
                UtrNumber = "512345678901",
                PaymentDate = DateTime.UtcNow.Date,
                Screenshot = TestHarness.Png(seed: 3)
            });

            await using var db = h.FreshContext();
            var attempts = await db.CoursePayments.OrderBy(p => p.SubmittedAt).ToListAsync();
            Assert.Equal(2, attempts.Count);
            Assert.Equal(EnrollmentPaymentStatus.Rejected, attempts[0].Status);
            Assert.Equal(EnrollmentPaymentStatus.PendingVerification, attempts[1].Status);
        }

        // ---------------- Enrollment approval ----------------

        [Fact]
        public async Task Approval_is_refused_before_payment_verification()
        {
            using var h = new TestHarness();
            var (created, _) = await Submitted(h);

            var ex = await Fails(() => h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new() { BatchId = 100 }));
            Assert.Equal("PAYMENT_NOT_VERIFIED", ex.Code);

            var queue = await h.OrgService().GetApprovalsAsync(TestHarness.OrgAdmin(), null, null, 1, 20);
            Assert.Empty(queue.Data); // unverified enrollments never appear in approval
        }

        [Fact]
        public async Task Approve_provisions_student_user_enrollment_and_setup_link_once()
        {
            using var h = new TestHarness();
            var created = await Verified(h);

            var queue = await h.OrgService().GetApprovalsAsync(TestHarness.OrgAdmin(), null, null, 1, 20);
            Assert.Single(queue.Data);
            Assert.Equal("412345678901", queue.Data.First().VerifiedUtrNumber);
            Assert.Empty((await h.OrgService().GetApprovalsAsync(TestHarness.OrgAdmin(2), null, null, 1, 20)).Data);

            var result = await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new() { BatchId = 100 });
            Assert.Equal("Approved", result.EnrollmentStatus);
            Assert.Equal("PendingSetup", result.AccountStatus);
            Assert.True(result.SetupEmailSent);
            Assert.False(result.LinkedExistingAccount);

            // Idempotent: a second approval changes nothing.
            var again = await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new() { BatchId = 100 });
            Assert.True(again.AlreadyApproved);

            await using var db = h.FreshContext();
            var user = await db.Users.SingleAsync();
            Assert.Equal(UserRole.Student, user.Role);
            Assert.Equal(1, user.OrganizationId);
            Assert.Equal("student@example.com", user.Email);
            Assert.False(user.IsEmailVerified);

            var student = await db.Students.SingleAsync();
            Assert.Equal(10, student.CourseId);
            Assert.Equal(100, student.BatchId);

            var enrollment = await db.StudentEnrollments.SingleAsync();
            Assert.True(enrollment.IsActive);
            Assert.Equal(student.StudentId, enrollment.StudentId);

            Assert.Equal(6, (await db.Batches.FindAsync(100))!.EnrolledStudents);
            Assert.Equal(1, await db.PasswordSetupTokens.CountAsync());

            var app = await db.CourseEnrollments.SingleAsync();
            Assert.Equal(EnrollmentPaymentStatus.Verified, app.PaymentStatus);
            Assert.Equal(user.UserId, app.UserId);
            Assert.Equal(student.StudentId, app.StudentId);
            Assert.Equal(EnrollmentAccountStatus.PendingSetup, app.AccountStatus);

            // The email never carries a password.
            var setupToken = CapturedSetupToken(h);
            Assert.NotNull(setupToken);
            Assert.DoesNotContain(h.Email.Invocations, i => (i.Arguments[2] as string ?? "").Contains("password:", StringComparison.OrdinalIgnoreCase));
            Assert.NotEqual(setupToken, (await db.PasswordSetupTokens.SingleAsync()).TokenHash);
        }

        [Fact]
        public async Task Placeholder_password_cannot_be_used_before_setup()
        {
            using var h = new TestHarness();
            var created = await Verified(h);
            await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new() { BatchId = 100 });

            await using var db = h.FreshContext();
            var user = await db.Users.SingleAsync();
            Assert.False(PasswordHelper.VerifyPassword("", user.PasswordHash));
            Assert.False(PasswordHelper.VerifyPassword("Password@123", user.PasswordHash));
        }

        [Fact]
        public async Task Password_setup_activates_account_and_is_single_use()
        {
            using var h = new TestHarness();
            var created = await Verified(h);
            await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new() { BatchId = 100 });
            var token = CapturedSetupToken(h)!;

            var info = await h.SetupService().InspectAsync(token);
            Assert.Equal("Asha", info.FirstName);
            Assert.Equal("st*****@example.com", info.MaskedEmail);

            await h.SetupService().CompleteAsync(new() { Token = token, Password = "Strong@123", ConfirmPassword = "Strong@123" });

            await using (var db = h.FreshContext())
            {
                var user = await db.Users.SingleAsync();
                Assert.True(PasswordHelper.VerifyPassword("Strong@123", user.PasswordHash)); // existing login verifies this
                Assert.True(user.IsEmailVerified);
                Assert.NotNull((await db.PasswordSetupTokens.SingleAsync()).UsedAt);
            }

            var status = await h.Service(h.FreshContext()).GetStatusAsync(created.EnrollmentId, created.AccessToken);
            Assert.Equal("AccountActive", status.Stage);

            var reuse = await Fails(() => h.SetupService().CompleteAsync(new() { Token = token, Password = "Other@1234", ConfirmPassword = "Other@1234" }));
            Assert.Equal("SETUP_LINK_USED", reuse.Code);
            Assert.Equal(404, (await Fails(() => h.SetupService().InspectAsync("not-a-real-token"))).StatusCode);
        }

        [Fact]
        public async Task Expired_and_resent_setup_links()
        {
            using var h = new TestHarness();
            var created = await Verified(h);
            await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new() { BatchId = 100 });
            var first = CapturedSetupToken(h)!;

            await h.OrgService().ResendSetupLinkAsync(TestHarness.OrgAdmin(), created.EnrollmentId);
            var second = CapturedSetupToken(h)!;
            Assert.NotEqual(first, second);
            Assert.Equal(404, (await Fails(() => h.SetupService().InspectAsync(first))).StatusCode); // revoked

            await using (var db = h.FreshContext())
            {
                var live = await db.PasswordSetupTokens.SingleAsync(t => t.RevokedAt == null);
                live.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
                await db.SaveChangesAsync();
            }
            Assert.Equal(410, (await Fails(() => h.SetupService().InspectAsync(second))).StatusCode);
        }

        [Fact]
        public async Task Approve_links_existing_student_account_without_duplicates()
        {
            using var h = new TestHarness();
            await using (var db = h.FreshContext())
            {
                db.Users.Add(new User
                {
                    UserId = 50, OrganizationId = 1, Email = "student@example.com", Role = UserRole.Student,
                    FirstName = "Asha", LastName = "Rao", PasswordHash = PasswordHelper.HashPassword("Existing@1")
                });
                db.Students.Add(new Student
                {
                    StudentId = 70, OrganizationId = 1, Email = "student@example.com", FirstName = "Asha",
                    LastName = "Rao", Phone = "9876543210", CourseId = 11, BatchId = 100, Status = "Active"
                });
                await db.SaveChangesAsync();
            }

            var created = await Verified(h);
            var queue = await h.OrgService().GetApprovalsAsync(TestHarness.OrgAdmin(), null, null, 1, 20);
            Assert.True(queue.Data.Single().ExistingAccount);

            var result = await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new() { BatchId = 100 });
            Assert.True(result.LinkedExistingAccount);
            Assert.Equal("Active", result.AccountStatus);

            await using var check = h.FreshContext();
            Assert.Equal(1, await check.Users.CountAsync());
            Assert.Equal(1, await check.Students.CountAsync());
            Assert.Equal(0, await check.PasswordSetupTokens.CountAsync());
            Assert.True(PasswordHelper.VerifyPassword("Existing@1", (await check.Users.SingleAsync()).PasswordHash)); // untouched
            Assert.Equal(70, (await check.StudentEnrollments.SingleAsync()).StudentId);
        }

        [Fact]
        public async Task Approve_refuses_email_owned_by_non_student_or_other_organization()
        {
            using var h = new TestHarness();
            await using (var db = h.FreshContext())
            {
                db.Users.Add(new User
                {
                    UserId = 60, OrganizationId = 1, Email = "student@example.com", Role = UserRole.Mentor,
                    FirstName = "M", LastName = "X", PasswordHash = "x"
                });
                await db.SaveChangesAsync();
            }

            var created = await Verified(h);
            var ex = await Fails(() => h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new() { BatchId = 100 }));
            Assert.Equal("ACCOUNT_CONFLICT", ex.Code);

            await using var check = h.FreshContext();
            Assert.Equal(EnrollmentApplicationStatus.PendingApproval, (await check.CourseEnrollments.SingleAsync()).EnrollmentStatus);
            Assert.Equal(0, await check.Students.CountAsync());
        }

        [Fact]
        public async Task Reject_enrollment_requires_reason_and_only_from_pending_approval()
        {
            using var h = new TestHarness();
            var created = await Verified(h);

            await Assert.ThrowsAsync<EnrollmentValidationException>(() =>
                h.OrgService().RejectEnrollmentAsync(TestHarness.OrgAdmin(), created.EnrollmentId, ""));

            var item = await h.OrgService().RejectEnrollmentAsync(TestHarness.OrgAdmin(), created.EnrollmentId, "Batch prerequisites not met");
            Assert.Equal("Rejected", item.EnrollmentStatus);
            Assert.Equal("Verified", item.PaymentStatus);

            var status = await h.Service(h.FreshContext()).GetStatusAsync(created.EnrollmentId, created.AccessToken);
            Assert.Equal("EnrollmentRejected", status.Stage);

            Assert.Equal("PAYMENT_NOT_VERIFIED",
                (await Fails(() => h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new() { BatchId = 100 }))).Code);
        }

        [Fact]
        public async Task History_records_every_transition()
        {
            using var h = new TestHarness();
            var created = await Verified(h);
            await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new() { BatchId = 100 });

            var history = await h.OrgService().GetHistoryAsync(TestHarness.OrgAdmin(), created.EnrollmentId);
            Assert.Equal(new[] { "Created", "PaymentSubmitted", "PaymentVerified", "Approved" }, history.Select(x => x.Action));
            await Fails(() => h.OrgService().GetHistoryAsync(TestHarness.OrgAdmin(2), created.EnrollmentId));
        }

        // ---------------- UPI settings ----------------

        [Fact]
        public async Task Upi_settings_update_and_qr_upload_are_private()
        {
            using var h = new TestHarness();
            var settings = await h.OrgService().UpdatePaymentSettingsAsync(TestHarness.OrgAdmin(), new() { UpiId = "new@okaxis", UpiPayeeName = "Kini" });
            Assert.Equal("new@okaxis", settings.UpiId);

            var uploaded = await h.OrgService().UploadQrAsync(TestHarness.OrgAdmin(), TestHarness.Png());
            Assert.True(uploaded.HasQrImage);

            await using var db = h.FreshContext();
            var setting = await db.OrganizationPaymentSettings.SingleAsync(x => x.OrganizationId == 1);
            Assert.StartsWith("UpiQrCodes/1/", setting.QrCodePath);
            Assert.Equal("Kini", setting.PayeeName);

            await Assert.ThrowsAsync<EnrollmentValidationException>(() =>
                h.OrgService().UploadQrAsync(TestHarness.OrgAdmin(), TestHarness.TextAsPng()));
        }

        // ---------------- Actor resolution ----------------

        private static ClaimsPrincipal Principal(string role, int id, int? orgClaim) =>
            new(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Role, role),
                new Claim(ClaimTypes.NameIdentifier, id.ToString())
            }.Concat(orgClaim is int o ? new[] { new Claim("OrganizationId", o.ToString()) } : Array.Empty<Claim>()), "test"));

        [Fact]
        public async Task Actor_resolver_uses_database_membership_not_claims()
        {
            using var h = new TestHarness();
            await using (var db = h.FreshContext())
            {
                db.Users.AddRange(
                    new User { UserId = 1, OrganizationId = 1, Role = UserRole.OperationAssociate, Email = "ops@x", FirstName = "o", LastName = "p" },
                    new User { UserId = 2, OrganizationId = 1, Role = UserRole.Student, Email = "s@x", FirstName = "s", LastName = "t" });
                await db.SaveChangesAsync();
            }

            var resolver = new OrganizationActorResolver(h.FreshContext());

            var admin = await resolver.ResolveAsync(Principal("OrganizationAdmin", 1, 1));
            Assert.Equal(1, admin.OrganizationId);

            var ops = await resolver.ResolveAsync(Principal("OperationAssociate", 1, 1));
            Assert.Equal("User:1", ops.Actor);

            // Forged OrganizationId claim pointing at another organization.
            Assert.Equal(403, (await Fails(() => resolver.ResolveAsync(Principal("OperationAssociate", 1, 2)))).StatusCode);
            Assert.Equal(403, (await Fails(() => resolver.ResolveAsync(Principal("OrganizationAdmin", 1, 2)))).StatusCode);
            // Students cannot act for the organization.
            Assert.Equal(403, (await Fails(() => resolver.ResolveAsync(Principal("Student", 2, 1)))).StatusCode);
            // Unknown organization.
            Assert.Equal(403, (await Fails(() => resolver.ResolveAsync(Principal("OrganizationAdmin", 99, 99)))).StatusCode);
        }
    }
}
