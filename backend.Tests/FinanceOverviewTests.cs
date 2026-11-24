using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Fees &amp; Payments summary from real records: counted once, never rejected, own organization only.</summary>
    public class FinanceOverviewTests
    {
        private static int _next = 500;

        private static CourseEnrollment AddEnrollment(TestHarness h, int organizationId, int courseId, string name, decimal fee)
        {
            var id = ++_next;
            var enrollment = new CourseEnrollment
            {
                CourseEnrollmentId = id, EnrollmentNumber = $"KEN-TEST-{id}", OrganizationId = organizationId, CourseId = courseId,
                FullName = name, Email = $"s{id}@test", Phone = $"9{id:000000000}", FeeAmount = fee,
                EnrollmentStatus = EnrollmentApplicationStatus.PendingApproval, PaymentStatus = EnrollmentPaymentStatus.Verified,
                AccountStatus = EnrollmentAccountStatus.NotCreated, CreatedAt = DateTime.UtcNow
            };
            h.Db.CourseEnrollments.Add(enrollment);
            return enrollment;
        }

        private static void AddPayment(TestHarness h, CourseEnrollment e, decimal amount, EnrollmentPaymentStatus status, DateTime? reviewedAt, string utr)
        {
            h.Db.CoursePayments.Add(new CoursePayment
            {
                CoursePaymentId = ++_next, CourseEnrollmentId = e.CourseEnrollmentId, Amount = amount, UtrNumber = utr,
                Status = status, SubmittedAt = DateTime.UtcNow.AddDays(-3), PaymentDate = DateTime.UtcNow.AddDays(-3),
                ReviewedAt = reviewedAt, ScreenshotStoragePath = "x/y.png", ScreenshotContentType = "image/png", ScreenshotSha256 = new string('a', 64)
            });
        }

        private static Student AddStudent(TestHarness h)
        {
            var student = new Student { OrganizationId = 1, FirstName = "Invoice", LastName = "Student", Email = $"inv{++_next}@test", Phone = "1", CourseId = 10, Status = "Active", PasswordHash = string.Empty };
            h.Db.Students.Add(student);
            h.Db.SaveChanges();
            return student;
        }

        [Fact]
        public async Task Totals_count_verified_once_exclude_rejected_and_ignore_the_auto_invoice()
        {
            using var h = new TestHarness();
            var a = AddEnrollment(h, 1, 10, "Asha Rao", 30000);
            var b = AddEnrollment(h, 1, 10, "Vikram Das", 40000);
            var c = AddEnrollment(h, 1, 10, "Meena Iyer", 25000);
            var d = AddEnrollment(h, 1, 10, "Ravi Teja", 20000);
            AddPayment(h, a, 30000, EnrollmentPaymentStatus.Verified, DateTime.UtcNow.AddHours(-5), "UTR000000000001");
            AddPayment(h, b, 40000, EnrollmentPaymentStatus.Verified, DateTime.UtcNow.AddHours(-1), "UTR000000000002");
            AddPayment(h, c, 25000, EnrollmentPaymentStatus.PendingVerification, null, "UTR000000000003");
            AddPayment(h, d, 20000, EnrollmentPaymentStatus.Rejected, DateTime.UtcNow, "UTR000000000004");
            // The invoice created at approval for enrollment b: same money, must not be counted again.
            var student = AddStudent(h);
            h.Db.Invoices.Add(new Invoice
            {
                OrganizationId = 1, InvoiceNumber = $"INV-{b.EnrollmentNumber}", StudentId = student.StudentId, CourseId = 10,
                SubTotal = 40000, TaxableAmount = 40000, TotalAmount = 40000, PaidAmount = 40000, BalanceAmount = 0,
                IssueDate = DateTime.UtcNow, DueDate = DateTime.UtcNow, PaidDate = DateTime.UtcNow, Status = InvoiceStatus.Paid
            });
            await h.Db.SaveChangesAsync();

            var summary = await new FinanceOverviewService(h.FreshContext()).GetSummaryAsync(1);

            Assert.Equal(70000, summary.TotalCollected);           // 30,000 + 40,000 (not 110,000)
            Assert.Equal(25000, summary.PendingAmount);            // awaiting verification
            Assert.Equal(0, summary.OverdueAmount);                // no overdue invoices exist
            Assert.Equal(4, summary.TotalTransactions);            // 4 UPI payment records, invoice not double counted
            Assert.Equal(1, summary.RejectedPayments);
            Assert.Equal(new[] { "Vikram Das", "Asha Rao" }, summary.RecentPayments.Select(p => p.StudentName)); // newest verified first
            Assert.All(summary.RecentPayments, p => Assert.Equal("Verified", p.Status));
            Assert.DoesNotContain(summary.RecentPayments, p => p.StudentName is "Meena Iyer" or "Ravi Teja");
        }

        [Fact]
        public async Task Manual_invoices_split_into_pending_and_overdue_by_due_date()
        {
            using var h = new TestHarness();
            var student = AddStudent(h);
            Invoice Inv(string no, decimal total, decimal paid, DateTime due, InvoiceStatus status) => new()
            {
                OrganizationId = 1, InvoiceNumber = no, StudentId = student.StudentId, CourseId = 10,
                SubTotal = total, TaxableAmount = total, TotalAmount = total, PaidAmount = paid, BalanceAmount = total - paid,
                IssueDate = DateTime.UtcNow.AddDays(-20), DueDate = due, PaidDate = paid > 0 ? DateTime.UtcNow.AddDays(-2) : null, Status = status
            };
            h.Db.Invoices.AddRange(
                Inv("INV-M-1", 10000, 4000, DateTime.UtcNow.AddDays(-7), InvoiceStatus.PartiallyPaid),   // overdue 6,000; paid 4,000
                Inv("INV-M-2", 8000, 0, DateTime.UtcNow.AddDays(10), InvoiceStatus.Pending),             // pending 8,000
                Inv("INV-M-3", 5000, 0, DateTime.UtcNow.AddDays(-3), InvoiceStatus.Cancelled));          // ignored
            await h.Db.SaveChangesAsync();

            var summary = await new FinanceOverviewService(h.FreshContext()).GetSummaryAsync(1);

            Assert.Equal(4000, summary.TotalCollected);
            Assert.Equal(8000, summary.PendingAmount);
            Assert.Equal(6000, summary.OverdueAmount);
            Assert.Equal("INV-M-1", Assert.Single(summary.OverdueInvoices).InvoiceNumber);
            Assert.True(summary.OverdueInvoices[0].DaysOverdue >= 6);
        }

        [Fact]
        public async Task Another_organization_sees_none_of_these_payments()
        {
            using var h = new TestHarness();
            var a = AddEnrollment(h, 1, 10, "Asha Rao", 30000);
            AddPayment(h, a, 30000, EnrollmentPaymentStatus.Verified, DateTime.UtcNow, "UTR000000000009");
            await h.Db.SaveChangesAsync();

            var other = await new FinanceOverviewService(h.FreshContext()).GetSummaryAsync(2);
            Assert.Equal(0, other.TotalCollected);
            Assert.Equal(0, other.TotalTransactions);
            Assert.Empty(other.RecentPayments);
        }
    }
}
