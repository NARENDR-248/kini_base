using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.DTOs.PublicEnrollment;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Behaviour added to match the updated backend requirements document.</summary>
    public class RequirementAlignmentTests
    {
        private static readonly VerifyEnrollmentPaymentDto Confirmed = new() { ConfirmBankTransactionChecked = true, Remarks = "Seen in bank statement" };

        private static async Task<(PublicEnrollmentCreatedDto Created, PaymentSubmittedDto Payment)> Submit(
            TestHarness h, string email = "student@example.com", string utr = "412345678901")
        {
            var created = await h.Service(h.FreshContext()).CreateAsync(TestHarness.ValidEnrollment(email));
            var payment = await h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, new SubmitPaymentProofDto
            {
                UtrNumber = utr,
                PaymentDate = DateTime.UtcNow.Date,
                PaymentMethod = "UPI",
                Amount = 4999.50m,
                Screenshot = TestHarness.Png()
            });
            return (created, payment);
        }

        [Fact]
        public async Task Create_accepts_nested_student_details_with_college_and_address()
        {
            using var h = new TestHarness();
            var dto = new CreatePublicEnrollmentDto
            {
                CourseId = 10,
                BatchId = 100,
                StudentDetails = new PublicStudentDetailsDto
                {
                    FullName = "Narendra",
                    Email = "Narendra@Example.com",
                    Mobile = "9876543210",
                    Qualification = "B.Sc Computer Science",
                    CollegeName = "Oxford Degree College",
                    Address = "Hyderabad"
                }
            };

            var validation = await new Validators.CreatePublicEnrollmentDtoValidator().ValidateAsync(dto);
            Assert.True(validation.IsValid, string.Join("; ", validation.Errors));

            var created = await h.Service(h.FreshContext()).CreateAsync(dto);
            Assert.Equal("PendingPayment", created.EnrollmentStatus);
            Assert.Equal("NotSubmitted", created.PaymentStatus);
            Assert.Null(created.StudentId);
            Assert.Equal(4999.50m, created.CourseFee);
            Assert.Equal(1, created.OrganizationId);
            Assert.Equal(created.AccessToken, created.EnrollmentAccessToken);

            var details = await h.Service(h.FreshContext()).GetDetailsAsync(created.EnrollmentId, created.AccessToken);
            Assert.Equal("Narendra", details.Student.FullName);
            Assert.Equal("narendra@example.com", details.Student.Email);
            Assert.Equal("Oxford Degree College", details.Student.CollegeName);
            Assert.Equal("Hyderabad", details.Student.Address);
            Assert.Equal(10, details.Course.CourseId);

            // Details need the token.
            var ex = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.Service(h.FreshContext()).GetDetailsAsync(created.EnrollmentId, "wrong"));
            Assert.Equal(404, ex.StatusCode);
        }

        [Fact]
        public async Task Payment_details_carry_unique_reference_and_server_amount_in_qr_payload()
        {
            using var h = new TestHarness();
            var created = await h.Service(h.FreshContext()).CreateAsync(TestHarness.ValidEnrollment());

            var details = await h.Service(h.FreshContext()).GetPaymentDetailsAsync(created.EnrollmentId, created.AccessToken);
            Assert.Equal(created.EnrollmentNumber, details.PaymentReference);
            Assert.Equal(4999.50m, details.Amount);
            Assert.Equal("UPI", details.PaymentMethod);
            Assert.Equal("kini@upi", details.UpiDetails!.UpiId);
            Assert.Contains("am=4999.50", details.QrPayload);
            Assert.Contains($"tr={created.EnrollmentNumber}", details.QrPayload);
            Assert.Equal("NotSubmitted", details.PaymentStatus);
        }

        [Fact]
        public async Task Submit_rejects_wrong_amount_alias_and_non_upi_method()
        {
            using var h = new TestHarness();
            var created = await h.Service(h.FreshContext()).CreateAsync(TestHarness.ValidEnrollment());

            var ex = await Assert.ThrowsAsync<EnrollmentValidationException>(() =>
                h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, new SubmitPaymentProofDto
                {
                    UtrNumber = "412345678901",
                    PaymentDate = DateTime.UtcNow.Date,
                    Amount = 5000m,
                    PaymentMethod = "Card",
                    Screenshot = TestHarness.Png()
                }));

            Assert.Contains("amount", ex.Errors.Keys);
            Assert.Contains("paymentMethod", ex.Errors.Keys);
        }

        [Fact]
        public async Task Submitted_payment_is_pending_verification_and_enrollment_stays_pending_payment()
        {
            using var h = new TestHarness();
            var (created, payment) = await Submit(h);

            Assert.Equal("PendingVerification", payment.PaymentStatus);
            Assert.Equal("PendingPayment", payment.EnrollmentStatus);
            Assert.Equal("WaitForVerification", payment.NextAction);

            var again = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, new SubmitPaymentProofDto
                {
                    UtrNumber = "512345678901",
                    PaymentDate = DateTime.UtcNow.Date,
                    Screenshot = TestHarness.Png(seed: 4)
                }));
            Assert.Equal("PAYMENT_ALREADY_SUBMITTED", again.Code);

            var history = await h.Service(h.FreshContext()).GetPaymentHistoryAsync(created.EnrollmentId, created.AccessToken);
            Assert.Single(history);
            Assert.Equal("PendingVerification", history[0].PaymentStatus);
        }

        [Fact]
        public async Task Disabled_upi_hides_payment_details_and_blocks_submission()
        {
            using var h = new TestHarness();
            var created = await h.Service(h.FreshContext()).CreateAsync(TestHarness.ValidEnrollment());

            await h.OrgService().UpdatePaymentSettingsAsync(TestHarness.OrgAdmin(),
                new UpdateOrganizationPaymentSettingsDto { UpiId = "kini@upi", PayeeName = "Kini", IsActive = false });

            var details = await h.Service(h.FreshContext()).GetPaymentDetailsAsync(created.EnrollmentId, created.AccessToken);
            Assert.False(details.UpiConfigured);
            Assert.Null(details.QrPayload);
            Assert.False(details.CanSubmitPayment);

            var ex = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, new SubmitPaymentProofDto
                {
                    UtrNumber = "412345678901",
                    PaymentDate = DateTime.UtcNow.Date,
                    Screenshot = TestHarness.Png()
                }));
            Assert.Equal("PAYMENT_NOT_CONFIGURED", ex.Code);
        }

        [Fact]
        public async Task Payment_settings_create_is_one_time_and_org_scoped()
        {
            using var h = new TestHarness();

            var exists = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.OrgService().CreatePaymentSettingsAsync(TestHarness.OrgAdmin(1), new UpdateOrganizationPaymentSettingsDto { UpiId = "x@upi" }));
            Assert.Equal(409, exists.StatusCode);

            var created = await h.OrgService().CreatePaymentSettingsAsync(TestHarness.OrgAdmin(2),
                new UpdateOrganizationPaymentSettingsDto { UpiId = "other@upi", PayeeName = "Other Org" });
            Assert.Equal(2, created.OrganizationId);
            Assert.Equal("Other Org", created.PayeeName);
            Assert.True(created.IsActive);

            // Organization 1 is untouched.
            var first = await h.OrgService().GetPaymentSettingsAsync(TestHarness.OrgAdmin(1));
            Assert.Equal("kini@upi", first.UpiId);
        }

        [Fact]
        public async Task Verify_saves_remarks_and_payment_detail_is_org_scoped()
        {
            using var h = new TestHarness();
            var (_, payment) = await Submit(h);

            var verified = await h.OrgService().VerifyPaymentAsync(TestHarness.OrgAdmin(), payment.PaymentId, Confirmed);
            Assert.Equal("Verified", verified.PaymentStatus);
            Assert.Equal("PendingApproval", verified.EnrollmentStatus);
            Assert.Equal("Seen in bank statement", verified.Remarks);
            Assert.NotNull(verified.VerifiedAt);
            Assert.Equal(4999.50m, verified.CourseFee);

            var detail = await h.OrgService().GetPaymentAsync(TestHarness.OrgAdmin(), payment.PaymentId);
            Assert.Equal(payment.PaymentId, detail.PaymentId);

            var other = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.OrgService().GetPaymentAsync(TestHarness.OrgAdmin(2), payment.PaymentId));
            Assert.Equal(404, other.StatusCode);
        }

        [Fact]
        public async Task Approve_records_remarks_and_grants_course_access_only_when_verified_and_approved()
        {
            using var h = new TestHarness();
            var (created, payment) = await Submit(h);
            await h.OrgService().VerifyPaymentAsync(TestHarness.OrgAdmin(), payment.PaymentId, Confirmed);

            var result = await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId,
                new ApproveEnrollmentDto { BatchId = 100, Remarks = "Approved after review" });
            Assert.True(result.CourseAccess);
            Assert.NotNull(result.StudentId);
            Assert.Equal(10, result.CourseId);
            Assert.Equal("Verified", result.PaymentStatus);
            Assert.Equal("Approved after review", result.Remarks);
            Assert.NotNull(result.ApprovedAt);

            await using var db = h.FreshContext();
            var approved = await db.EnrollmentApprovalHistories.SingleAsync(x => x.Action == "Approved");
            Assert.Equal("Approved after review", approved.Reason);

            var list = await h.OrgService().GetApprovalsAsync(TestHarness.OrgAdmin(), "Approved", null, 1, 20);
            Assert.True(list.Data.Single().CourseAccess);
        }

        [Fact]
        public async Task Student_sees_only_own_enrollments_and_payments()
        {
            using var h = new TestHarness();
            var (created, payment) = await Submit(h);
            await h.OrgService().VerifyPaymentAsync(TestHarness.OrgAdmin(), payment.PaymentId, Confirmed);
            await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new ApproveEnrollmentDto { BatchId = 100 });

            int ownerId;
            int otherId;
            await using (var db = h.FreshContext())
            {
                ownerId = (await db.Users.SingleAsync()).UserId;
                var other = new User
                {
                    OrganizationId = 1,
                    FirstName = "Other",
                    LastName = "Student",
                    Email = "other@example.com",
                    PasswordHash = "x",
                    Role = UserRole.Student,
                    IsEmailVerified = true
                };
                db.Users.Add(other);
                await db.SaveChangesAsync();
                otherId = other.UserId;
            }

            var svc = new StudentEnrollmentQueryService(h.FreshContext());
            var mine = await svc.GetEnrollmentsAsync(ownerId, null, approvedOnly: false, 1, 10);
            Assert.Single(mine.Data);
            Assert.True(mine.Data.Single().CourseAccess);
            Assert.Single((await svc.GetEnrollmentsAsync(ownerId, null, approvedOnly: true, 1, 10)).Data);
            Assert.Single(await svc.GetPaymentHistoryAsync(ownerId, created.EnrollmentId));
            Assert.Equal("Verified", (await svc.GetPaymentAsync(ownerId, payment.PaymentId)).PaymentStatus);
            var list = await svc.GetPaymentsAsync(ownerId);
            Assert.Single(list);
            Assert.Equal("Verified", list[0].Status);
            Assert.Equal("React", list[0].CourseName);
            Assert.Equal(list[0].UtrNumber, list[0].TransactionId);
            Assert.True(list[0].InvoiceAvailable);

            // Invoice PDF for the student's own verified payment (existing invoice layout).
            var withPdf = new StudentEnrollmentQueryService(h.FreshContext(), new InvoicePdfService(new FakeEnvironment(h.Root)));
            var (pdf, fileName) = await withPdf.GetPaymentInvoicePdfAsync(ownerId, payment.PaymentId);
            Assert.True(pdf.Length > 1000);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
            Assert.Equal($"INV-{created.EnrollmentNumber}.pdf", fileName);

            var theirs = new StudentEnrollmentQueryService(h.FreshContext());
            Assert.Empty(await theirs.GetPaymentsAsync(otherId));
            var theirPdf = new StudentEnrollmentQueryService(h.FreshContext(), new InvoicePdfService(new FakeEnvironment(h.Root)));
            Assert.Equal(404, (await Assert.ThrowsAsync<EnrollmentWorkflowException>(() => theirPdf.GetPaymentInvoicePdfAsync(otherId, payment.PaymentId))).StatusCode);
            Assert.Empty((await theirs.GetEnrollmentsAsync(otherId, null, approvedOnly: false, 1, 10)).Data);
            Assert.Equal(404, (await Assert.ThrowsAsync<EnrollmentWorkflowException>(() => theirs.GetPaymentAsync(otherId, payment.PaymentId))).StatusCode);
            Assert.Equal(404, (await Assert.ThrowsAsync<EnrollmentWorkflowException>(() => theirs.GetPaymentHistoryAsync(otherId, created.EnrollmentId))).StatusCode);
        }

        [Fact]
        public void Error_envelope_uses_field_message_list_and_error_code()
        {
            var body = JsonSerializer.Serialize(
                EnrollmentApi.Validation(new Dictionary<string, string[]> { ["StudentDetails.FullName"] = new[] { "Name required" } }),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));

            Assert.Contains("\"success\":false", body);
            Assert.Contains("\"errorCode\":\"VALIDATION_ERROR\"", body);
            Assert.Contains("{\"field\":\"studentDetails.fullName\",\"message\":\"Name required\"}", body);

            var conflict = JsonSerializer.Serialize(EnrollmentApi.Error("This UTR number has already been submitted", "DUPLICATE_UTR"),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.Contains("\"errorCode\":\"DUPLICATE_UTR\"", conflict);
        }
    }
}
