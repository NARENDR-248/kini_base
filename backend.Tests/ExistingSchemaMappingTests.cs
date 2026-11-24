using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using TalentSphereAPI.DTOs.PublicEnrollment;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// The workflow runs on the existing CourseEnrollments / CoursePayments /
    /// EnrollmentApprovalHistory / BatchAssignmentHistory /
    /// OrganizationPaymentSettings tables (talentspheredb9 dump, 2026-11-11).
    /// </summary>
    public class ExistingSchemaMappingTests
    {
        // Columns present in the dump; the model must map onto exactly these names.
        public static IEnumerable<object[]> DumpColumns() => new[]
        {
            new object[] { typeof(CourseEnrollment), "CourseEnrollments", new[]
            {
                "Id", "EnrollmentNumber", "StudentId", "CourseId", "OrganizationId", "CourseFee", "FullName", "Email",
                "MobileNumber", "Qualification", "CollegeName", "Address", "EnrollmentStatus", "CurrentBatchId",
                "CreatedAt", "UpdatedAt", "PaymentReference", "EnrollmentAccessKeyExpiresAt", "EnrollmentAccessKeyHash"
            } },
            new object[] { typeof(CoursePayment), "CoursePayments", new[]
            {
                "Id", "EnrollmentId", "UTRNumber", "Amount", "PaymentDate", "ScreenshotPath", "PaymentStatus",
                "RejectionReason", "VerifiedBy", "VerifiedAt", "CreatedAt", "PaymentMethod"
            } },
            new object[] { typeof(EnrollmentApprovalHistory), "EnrollmentApprovalHistory", new[]
            {
                "Id", "EnrollmentId", "Action", "ActionBy", "Remarks", "CreatedAt"
            } },
            new object[] { typeof(BatchAssignmentHistory), "BatchAssignmentHistory", new[]
            {
                "Id", "CourseEnrollmentId", "PreviousBatchId", "NewBatchId", "ActionBy", "Remarks", "CreatedAt"
            } },
            new object[] { typeof(OrganizationPaymentSetting), "OrganizationPaymentSettings", new[]
            {
                "Id", "OrganizationId", "UpiId", "PayeeName", "QrCodePath", "IsActive", "CreatedAt", "UpdatedAt"
            } },
        };

        [Theory]
        [MemberData(nameof(DumpColumns))]
        public void Entities_map_to_existing_tables_and_columns(Type clrType, string table, string[] dumpColumns)
        {
            using var h = new TestHarness();
            var entity = h.Db.Model.FindEntityType(clrType)!;
            Assert.Equal(table, entity.GetTableName());

            var store = StoreObjectIdentifier.Table(table, null);
            var mapped = entity.GetProperties().Select(p => p.GetColumnName(store)).ToHashSet(StringComparer.Ordinal);

            // Every existing column is mapped (so nothing is silently ignored)...
            foreach (var column in dumpColumns)
                Assert.Contains(column, mapped);
        }

        [Fact]
        public void Only_the_documented_columns_are_added_to_existing_tables()
        {
            using var h = new TestHarness();
            var added = new Dictionary<Type, string[]>
            {
                [typeof(CourseEnrollment)] = new[] { "PaymentStatus", "AccountStatus", "UserId", "ReviewedBy", "ReviewedAt", "RejectionReason", "ConcurrencyStamp", "IdempotencyKeyHash", "TermsAcceptedAt" },
                [typeof(CoursePayment)] = new[] { "ScreenshotContentType", "ScreenshotSizeBytes", "ScreenshotSha256", "Remarks", "ReviewedBy", "IdempotencyKeyHash" },
                [typeof(EnrollmentApprovalHistory)] = new[] { "Actor", "FromStatus", "ToStatus" },
                [typeof(BatchAssignmentHistory)] = new[] { "Actor" },
                [typeof(OrganizationPaymentSetting)] = Array.Empty<string>(),
            };

            foreach (var row in DumpColumns())
            {
                var (type, table, existing) = ((Type)row[0], (string)row[1], (string[])row[2]);
                var entity = h.Db.Model.FindEntityType(type)!;
                var store = StoreObjectIdentifier.Table(table, null);
                var extra = entity.GetProperties()
                    .Select(p => p.GetColumnName(store)!)
                    .Except(existing)
                    .OrderBy(x => x)
                    .ToArray();
                Assert.Equal(added[type].OrderBy(x => x).ToArray(), extra);
            }
        }

        [Fact]
        public void Organization_has_no_upi_columns()
        {
            using var h = new TestHarness();
            var org = h.Db.Model.FindEntityType(typeof(Organization))!;
            Assert.DoesNotContain(org.GetProperties(), p => p.Name.StartsWith("Upi", StringComparison.Ordinal));
        }

        [Fact]
        public async Task Reviewer_user_id_is_recorded_when_the_reviewer_is_a_user()
        {
            using var h = new TestHarness();
            var created = await h.Service(h.FreshContext()).CreateAsync(TestHarness.ValidEnrollment());
            var submitted = await h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, new SubmitPaymentProofDto
            {
                UtrNumber = "412345678901",
                PaymentDate = DateTime.UtcNow.Date,
                Screenshot = TestHarness.Png()
            });

            var staff = new OrganizationActor(1, "User:7", false, 7);
            await h.OrgService().VerifyPaymentAsync(staff, submitted.PaymentId,
                new VerifyEnrollmentPaymentDto { ConfirmBankTransactionChecked = true });

            await using var db = h.FreshContext();
            var payment = await db.CoursePayments.SingleAsync();
            Assert.Equal(7, payment.VerifiedByUserId);
            Assert.Equal("User:7", payment.ReviewedBy);
            Assert.Equal("UPI", payment.PaymentMethod);

            var history = await db.EnrollmentApprovalHistories.OrderBy(x => x.EnrollmentApprovalHistoryId).ToListAsync();
            Assert.Null(history.First().ActionByUserId);           // public "Created"
            Assert.Equal("Public", history.First().Actor);
            Assert.Equal(7, history.Last().ActionByUserId);         // staff verification
            Assert.Equal("PendingPayment|PendingVerification|NotCreated", history.Last().FromStatus);
            Assert.Equal("PendingApproval|Verified|NotCreated", history.Last().ToStatus);

            var enrollment = await db.CourseEnrollments.SingleAsync();
            Assert.Equal(created.EnrollmentNumber, enrollment.PaymentReference);
            Assert.Equal("Asha Rao", enrollment.FullName);
        }

        [Fact]
        public async Task Changing_the_batch_at_approval_is_recorded()
        {
            using var h = new TestHarness();
            await using (var db = h.FreshContext())
            {
                db.Batches.Add(new Batch
                {
                    BatchId = 101, OrganizationId = 1, CourseId = 10, BatchName = "B2", MentorId = 1,
                    Capacity = 30, Status = BatchStatus.Active,
                    StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddMonths(3)
                });
                await db.SaveChangesAsync();
            }

            var created = await h.Service(h.FreshContext()).CreateAsync(TestHarness.ValidEnrollment());
            var submitted = await h.Service(h.FreshContext()).SubmitPaymentAsync(created.EnrollmentId, created.AccessToken, new SubmitPaymentProofDto
            {
                UtrNumber = "412345678901",
                PaymentDate = DateTime.UtcNow.Date,
                Screenshot = TestHarness.Png()
            });
            await h.OrgService().VerifyPaymentAsync(TestHarness.OrgAdmin(), submitted.PaymentId,
                new VerifyEnrollmentPaymentDto { ConfirmBankTransactionChecked = true });

            await h.OrgService().ApproveAsync(TestHarness.OrgAdmin(), created.EnrollmentId, new ApproveEnrollmentDto { BatchId = 101 });

            await using var check = h.FreshContext();
            var move = await check.BatchAssignmentHistories.SingleAsync();
            Assert.Equal(100, move.PreviousBatchId);
            Assert.Equal(101, move.NewBatchId);
            Assert.Null(move.ActionByUserId);                      // organization owner login
            Assert.Equal("OrganizationAdmin:1", move.Actor);
            Assert.Equal(101, (await check.CourseEnrollments.SingleAsync()).BatchId);
        }
    }
}
