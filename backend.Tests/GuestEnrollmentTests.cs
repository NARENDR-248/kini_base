using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.DTOs.PublicEnrollment;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Validators;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Guest checkout contract used by Frontend 17 (/api/v1/guest/...).</summary>
    public class GuestEnrollmentTests
    {
        private static GuestCreateEnrollmentDto Frontend17Request(string email = "guest@example.com", int courseId = 10) => new()
        {
            CourseId = courseId,
            BatchId = 100,
            AcceptedTerms = true,
            StudentDetails = new PublicStudentDetailsDto
            {
                FirstName = "Ravi",
                LastName = "Kumar",
                FullName = "Ravi Kumar",
                Email = email,
                Phone = "9876543210",
                Pincode = "500001",
                State = "Telangana",
                Qualification = "B.Tech",
                Experience = "Fresher"
            }
        };

        private static SubmitPaymentProofDto Proof(string utr = "432198765432", byte seed = 1) => new()
        {
            UtrNumber = utr,
            PaymentScreenshot = TestHarness.Png(seed: seed) // Frontend 17 field name, no PaymentDate
        };

        [Fact]
        public async Task Validator_accepts_the_frontend17_shape_and_requires_terms()
        {
            var validator = new GuestCreateEnrollmentDtoValidator();
            var ok = await validator.ValidateAsync(Frontend17Request());
            Assert.True(ok.IsValid, string.Join("; ", ok.Errors));

            var noTerms = Frontend17Request();
            noTerms.AcceptedTerms = false;
            var bad = await validator.ValidateAsync(noTerms);
            Assert.Contains(bad.Errors, e => e.PropertyName == "AcceptedTerms");
        }

        [Fact]
        public async Task Create_returns_token_and_server_amount_and_maps_student_details()
        {
            using var h = new TestHarness();
            var created = await h.Service(h.FreshContext()).CreateGuestAsync(Frontend17Request(), "key-1");

            Assert.True(created.EnrollmentId > 0);
            Assert.True(created.AccessToken.Length >= 32);
            Assert.Equal(4999.50m, created.Amount);
            Assert.Equal("PendingPayment", created.EnrollmentStatus);
            Assert.Equal("NotSubmitted", created.PaymentStatus);

            await using var db = h.FreshContext();
            var row = await db.CourseEnrollments.SingleAsync();
            Assert.Equal("Ravi Kumar", row.FullName);
            Assert.Equal("9876543210", row.Phone);
            Assert.Equal("Telangana - 500001", row.Address);
            Assert.NotNull(row.TermsAcceptedAt);
            Assert.NotNull(row.IdempotencyKeyHash);
            Assert.NotEqual("key-1", row.IdempotencyKeyHash); // only the hash is stored
        }

        [Fact]
        public async Task Create_is_idempotent_and_rejects_a_reused_key_for_other_data()
        {
            using var h = new TestHarness();
            var first = await h.Service(h.FreshContext()).CreateGuestAsync(Frontend17Request(), "same-key");
            var replay = await h.Service(h.FreshContext()).CreateGuestAsync(Frontend17Request(), "same-key");

            Assert.Equal(first.EnrollmentId, replay.EnrollmentId);
            Assert.NotEqual(first.AccessToken, replay.AccessToken); // fresh token; the lost one is revoked
            Assert.Equal(1, await h.FreshContext().CourseEnrollments.CountAsync());

            var revoked = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.Service(h.FreshContext()).GetGuestStatusAsync(first.EnrollmentId, first.AccessToken));
            Assert.Equal(404, revoked.StatusCode);

            var other = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.Service(h.FreshContext()).CreateGuestAsync(Frontend17Request("other@example.com"), "same-key"));
            Assert.Equal("IDEMPOTENCY_KEY_REUSED", other.Code);
        }

        [Fact]
        public async Task Payment_info_needs_the_token_and_inlines_the_qr()
        {
            using var h = new TestHarness();
            var created = await h.Service(h.FreshContext()).CreateGuestAsync(Frontend17Request(), null);

            var info = await h.Service(h.FreshContext()).GetGuestPaymentInfoAsync(created.EnrollmentId, created.AccessToken);
            Assert.Equal("kini@upi", info.UpiId);
            Assert.Equal("KINI EDU", info.PayeeName);
            Assert.Equal(4999.50m, info.Amount);
            Assert.Null(info.QrCodeUrl); // no QR uploaded yet
            Assert.True(info.CanSubmitPayment);

            await h.OrgService().UploadQrAsync(TestHarness.OrgAdmin(), TestHarness.Png(seed: 9));
            var withQr = await h.Service(h.FreshContext()).GetGuestPaymentInfoAsync(created.EnrollmentId, created.AccessToken);
            Assert.StartsWith("data:image/png;base64,", withQr.QrCodeUrl);

            var wrong = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.Service(h.FreshContext()).GetGuestPaymentInfoAsync(created.EnrollmentId, "not-the-token"));
            Assert.Equal(404, wrong.StatusCode);
            var missing = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.Service(h.FreshContext()).GetGuestPaymentInfoAsync(created.EnrollmentId, null));
            Assert.Equal(401, missing.StatusCode);
        }

        [Fact]
        public async Task Proof_submission_is_idempotent_and_never_verifies()
        {
            using var h = new TestHarness();
            var created = await h.Service(h.FreshContext()).CreateGuestAsync(Frontend17Request(), null);

            var payment = await h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof(), "proof-1");
            Assert.Equal("PendingVerification", payment.PaymentStatus);
            Assert.Equal("PendingPayment", payment.EnrollmentStatus);

            var replay = await h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof(), "proof-1");
            Assert.Equal(payment.PaymentId, replay.PaymentId);
            Assert.Equal(1, await h.FreshContext().CoursePayments.CountAsync());

            var second = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof("532198765432", 2), "proof-2"));
            Assert.Equal("PAYMENT_ALREADY_SUBMITTED", second.Code);
        }

        [Fact]
        public async Task Status_follows_verification_approval_and_activation()
        {
            using var h = new TestHarness();
            var created = await h.Service(h.FreshContext()).CreateGuestAsync(Frontend17Request(), null);
            var status = await h.Service(h.FreshContext()).GetGuestStatusAsync(created.EnrollmentId, created.AccessToken);
            Assert.Null(status.Payment);
            Assert.Equal("SubmitPayment", status.NextAction);

            var payment = await h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof(), null);
            status = await h.Service(h.FreshContext()).GetGuestStatusAsync(created.EnrollmentId, created.AccessToken);
            Assert.Equal("PendingVerification", status.Payment!.Status);
            Assert.False(status.AccountReady);

            // Frontend 17 verify sends only { remarks }.
            await h.OrgService().VerifyPaymentAsync(TestHarness.OrgAdmin(), payment.PaymentId, new VerifyEnrollmentPaymentDto { Remarks = "Matched" });
            status = await h.Service(h.FreshContext()).GetGuestStatusAsync(created.EnrollmentId, created.AccessToken);
            Assert.Equal("PendingApproval", status.Enrollment.EnrollmentStatus);
            Assert.Equal("Verified", status.Payment!.Status);
            Assert.False(status.AccountReady);
            Assert.False(status.RequiresPasswordSetup);

            await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new ApproveEnrollmentDto { BatchId = 100 });
            status = await h.Service(h.FreshContext()).GetGuestStatusAsync(created.EnrollmentId, created.AccessToken);
            Assert.Equal("Approved", status.Enrollment.EnrollmentStatus);
            Assert.NotNull(status.Enrollment.ApprovedAt);
            Assert.False(status.AccountReady);            // password not set yet
            Assert.True(status.RequiresPasswordSetup);

            // The setup email links to /activate-account?token=... (Frontend 17 reads the query).
            var setupEmail = h.Email.Invocations.Last(i => ((string)i.Arguments[1]).StartsWith("Set your password"));
            var body = (string)setupEmail.Arguments[2];
            Assert.Contains("/activate-account?token=", body);
            Assert.DoesNotContain("password:", body, StringComparison.OrdinalIgnoreCase);
            var token = System.Text.RegularExpressions.Regex.Match(body, @"token=([A-Za-z0-9_-]+)").Groups[1].Value;

            await h.SetupService().CompleteAsync(new CompletePasswordSetupDto { Token = token, Password = "Strong@123", ConfirmPassword = "Strong@123" });
            status = await h.Service(h.FreshContext()).GetGuestStatusAsync(created.EnrollmentId, created.AccessToken);
            Assert.True(status.AccountReady);
            Assert.False(status.RequiresPasswordSetup);
        }

        [Fact]
        public async Task Enrollment_link_email_uses_the_frontend17_status_link()
        {
            using var h = new TestHarness();
            var created = await h.Service(h.FreshContext()).CreateGuestAsync(Frontend17Request(), null);

            var mail = (string)h.Email.Invocations.First().Arguments[2];
            Assert.Contains("/enrollment#enrollmentStatus=", mail);
            Assert.Contains(Uri.EscapeDataString(created.AccessToken), mail);
            Assert.DoesNotContain("/status#token=", mail);
        }

        [Fact]
        public void Reject_dto_accepts_rejection_reason_and_verify_flag_is_optional()
        {
            Assert.Equal("Wrong course", new RejectWithReasonDto { RejectionReason = "Wrong course" }.EffectiveReason);
            var verify = new VerifyEnrollmentPaymentDtoValidator();
            Assert.True(verify.Validate(new VerifyEnrollmentPaymentDto { Remarks = "ok" }).IsValid);
            Assert.False(verify.Validate(new VerifyEnrollmentPaymentDto { ConfirmBankTransactionChecked = false }).IsValid);
        }
    
        private static async Task<int> VerifiedAsync(TestHarness h)
        {
            var created = await h.Service(h.FreshContext()).CreateGuestAsync(Frontend17Request(), null);
            var payment = await h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof(), null);
            await h.OrgService().VerifyPaymentAsync(TestHarness.OrgAdmin(), payment.PaymentId, new VerifyEnrollmentPaymentDto());
            return created.EnrollmentId;
        }

        private static void AddBatch(TestHarness h, int batchId, int courseId, int organizationId, BatchStatus status = BatchStatus.Active, int capacity = 30, int enrolled = 0)
        {
            using var db = h.FreshContext();
            db.Batches.Add(new Batch
            {
                BatchId = batchId, OrganizationId = organizationId, CourseId = courseId, BatchName = $"Batch {batchId}",
                MentorId = 1, Capacity = capacity, EnrolledStudents = enrolled, Status = status,
                StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddMonths(3)
            });
            db.SaveChanges();
        }

        [Fact]
        public async Task Batch_options_list_only_open_batches_of_the_enrolled_course()
        {
            using var h = new TestHarness();
            var id = await VerifiedAsync(h);
            AddBatch(h, 101, courseId: 10, organizationId: 1);                               // same course: listed
            AddBatch(h, 102, courseId: 11, organizationId: 1);                               // other course: hidden
            AddBatch(h, 103, courseId: 10, organizationId: 1, status: BatchStatus.Completed); // closed: hidden
            AddBatch(h, 104, courseId: 10, organizationId: 1, capacity: 5, enrolled: 5);     // full: hidden

            var options = await h.OrgService().GetApprovalBatchesAsync(TestHarness.OrgAdmin(), id);
            Assert.Equal(10, options.CourseId);
            Assert.Equal("React", options.CourseName);
            Assert.Equal(new[] { 100, 101 }, options.Batches.Select(b => b.BatchId).OrderBy(x => x));
            Assert.Equal(100, options.StudentChosenBatchId);
            Assert.Equal(25, options.Batches.Single(b => b.BatchId == 100).SeatsAvailable);

            var otherOrg = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.OrgService().GetApprovalBatchesAsync(TestHarness.OrgAdmin(2), id));
            Assert.Equal(404, otherOrg.StatusCode);
        }

        [Fact]
        public async Task Approval_requires_a_batch()
        {
            using var h = new TestHarness();
            var id = await VerifiedAsync(h);

            var ex = await Assert.ThrowsAsync<EnrollmentValidationException>(() =>
                h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), id, new ApproveEnrollmentDto()));
            Assert.Contains("batchId", ex.Errors.Keys);
            Assert.Equal(EnrollmentApplicationStatus.PendingApproval, (await h.FreshContext().CourseEnrollments.SingleAsync()).EnrollmentStatus);
        }

        [Theory]
        [InlineData(102, 11, 1)] // batch of another course
        [InlineData(200, 20, 2)] // batch of another organization (seeded)
        [InlineData(999, 10, 1)] // unknown batch
        public async Task Approval_rejects_a_batch_outside_the_enrolled_course_or_organization(int batchId, int courseId, int organizationId)
        {
            using var h = new TestHarness();
            var id = await VerifiedAsync(h);
            if (batchId == 102) AddBatch(h, batchId, courseId, organizationId);

            var ex = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), id, new ApproveEnrollmentDto { BatchId = batchId }));
            Assert.Equal("INVALID_BATCH", ex.Code);
            await using var db = h.FreshContext();
            Assert.Equal(EnrollmentApplicationStatus.PendingApproval, (await db.CourseEnrollments.SingleAsync()).EnrollmentStatus);
            Assert.Empty(db.Students);
        }

        [Fact]
        public async Task Approval_rejects_a_closed_batch()
        {
            using var h = new TestHarness();
            var id = await VerifiedAsync(h);
            AddBatch(h, 105, courseId: 10, organizationId: 1, status: BatchStatus.Completed);

            var ex = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() =>
                h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), id, new ApproveEnrollmentDto { BatchId = 105 }));
            Assert.Equal("BATCH_CLOSED", ex.Code);
        }

        [Fact]
        public async Task Approval_assigns_the_selected_batch_once()
        {
            using var h = new TestHarness();
            var id = await VerifiedAsync(h);
            AddBatch(h, 101, courseId: 10, organizationId: 1);

            var result = await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), id, new ApproveEnrollmentDto { BatchId = 101 });
            Assert.Equal("Approved", result.EnrollmentStatus);
            Assert.Equal("PendingSetup", result.AccountStatus);

            var again = await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), id, new ApproveEnrollmentDto { BatchId = 101 });
            Assert.True(again.AlreadyApproved);

            await using var db = h.FreshContext();
            Assert.Equal(101, (await db.CourseEnrollments.SingleAsync()).BatchId);
            Assert.Equal(101, (await db.Students.SingleAsync()).BatchId);
            var mapping = await db.StudentEnrollments.SingleAsync();          // one mapping, no duplicate
            Assert.Equal(101, mapping.BatchId);
            Assert.Equal(1, (await db.Batches.FindAsync(101))!.EnrolledStudents);
            var move = await db.BatchAssignmentHistories.SingleAsync();       // student had chosen 100
            Assert.Equal(100, move.PreviousBatchId);
            Assert.Equal(101, move.NewBatchId);
        }

        [Fact]
        public async Task Approval_adds_one_paid_invoice_to_the_invoice_list()
        {
            using var h = new TestHarness();
            var id = await VerifiedAsync(h);
            AddBatch(h, 101, courseId: 10, organizationId: 1);

            await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), id, new ApproveEnrollmentDto { BatchId = 101 });
            await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), id, new ApproveEnrollmentDto { BatchId = 101 });
            Assert.Equal(0, await h.OrgService().SyncApprovedInvoicesAsync(TestHarness.OrgAdmin()));

            await using var db = h.FreshContext();
            var enrollment = await db.CourseEnrollments.SingleAsync();
            var payment = await db.CoursePayments.SingleAsync();
            var invoice = await db.Invoices.SingleAsync();                   // exactly one
            Assert.Equal($"INV-{enrollment.EnrollmentNumber}", invoice.InvoiceNumber);
            Assert.Equal(1, invoice.OrganizationId);
            Assert.Equal(enrollment.StudentId, invoice.StudentId);
            Assert.Equal(enrollment.CourseId, invoice.CourseId);
            Assert.Equal(InvoiceStatus.Paid, invoice.Status);
            Assert.Equal(payment.Amount, invoice.TotalAmount);
            Assert.Equal(payment.Amount, invoice.PaidAmount);
            Assert.Equal(0, invoice.BalanceAmount);
            Assert.Contains(payment.UtrNumber, invoice.Notes);
        }

        [Fact]
        public async Task Invoice_sync_backfills_enrollments_approved_before_invoices_existed()
        {
            using var h = new TestHarness();
            var id = await VerifiedAsync(h);
            AddBatch(h, 101, courseId: 10, organizationId: 1);
            await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), id, new ApproveEnrollmentDto { BatchId = 101 });

            await using (var db = h.FreshContext())
            {
                db.Invoices.RemoveRange(db.Invoices);                         // simulate an older approval
                await db.SaveChangesAsync();
            }

            Assert.Equal(1, await h.OrgService().SyncApprovedInvoicesAsync(TestHarness.OrgAdmin()));
            Assert.Equal(0, await h.OrgService().SyncApprovedInvoicesAsync(TestHarness.OrgAdmin()));
            await using var check = h.FreshContext();
            Assert.Equal(1, await check.Invoices.CountAsync());
        }

        [Fact]
        public async Task Approval_rows_carry_the_organization_id()
        {
            using var h = new TestHarness();
            await VerifiedAsync(h);
            var rows = await h.OrgService().GetApprovalsAsync(TestHarness.OrgAdmin(), "PendingApproval", null, 1, 20);
            Assert.Equal(1, rows.Data.Single().OrganizationId);
        }
    
        [Fact]
        public async Task Invoice_is_refused_until_the_payment_is_verified()
        {
            using var h = new TestHarness();
            var created = await h.Service(h.FreshContext()).CreateGuestAsync(Frontend17Request(), null);
            var payment = await h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, Proof(), null);
            await h.OrgService().VerifyPaymentAsync(TestHarness.OrgAdmin(), payment.PaymentId, new VerifyEnrollmentPaymentDto());
            await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new ApproveEnrollmentDto { BatchId = 100 });

            int userId;
            await using (var db = h.FreshContext())
            {
                userId = (await db.Users.SingleAsync()).UserId;
                (await db.CoursePayments.SingleAsync()).Status = EnrollmentPaymentStatus.Rejected; // simulate an unverified attempt
                await db.SaveChangesAsync();
            }

            var svc = new StudentEnrollmentQueryService(h.FreshContext(), new InvoicePdfService(new FakeEnvironment(h.Root)));
            var ex = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() => svc.GetPaymentInvoicePdfAsync(userId, payment.PaymentId));
            Assert.Equal("INVOICE_NOT_AVAILABLE", ex.Code);
        }
    }
}
