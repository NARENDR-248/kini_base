using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Medical / supporting documents on leave requests.</summary>
    public class LeaveAttachmentTests
    {
        private const int MentorUserId = 501;
        private const int OtherUserId = 502;
        private const int HrUserId = 503;

        private static ClaimsPrincipal As(int userId) =>
            new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) }, "Test"));

        private static int SeedLeave(TestHarness h, LeaveRequestStatus status = LeaveRequestStatus.Pending)
        {
            h.Db.Employees.Add(new Employee { EmployeeId = 70, OrganizationId = 1, UserId = MentorUserId, FirstName = "Mahesh", LastName = "Mahi", Email = "m@example.com", Role = "Mentor" });
            h.Db.Employees.Add(new Employee { EmployeeId = 71, OrganizationId = 1, UserId = OtherUserId, FirstName = "Other", LastName = "Mentor", Email = "o@example.com", Role = "Mentor" });
            var leave = new LeaveRequest
            {
                OrganizationId = 1, EmployeeId = 70, LeaveType = "Sick",
                StartDate = new DateOnly(2026, 11, 20), EndDate = new DateOnly(2026, 11, 21),
                Status = status, AppliedOn = DateTime.UtcNow
            };
            h.Db.LeaveRequests.Add(leave);
            h.Db.SaveChanges();
            return leave.LeaveRequestId;
        }

        // HR user (503) has the "Leave Management" permission; mentors do not.
        private static LeaveAttachmentService Service(TestHarness h, int organizationId = 1)
        {
            var tenant = new Mock<ITenantContext>();
            tenant.SetupGet(t => t.OrganizationId).Returns(organizationId);

            var authz = new Mock<IAuthorizationService>();
            authz.Setup(a => a.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object?>(), It.IsAny<string>()))
                .ReturnsAsync((ClaimsPrincipal user, object? _, string policy) =>
                    user.FindFirstValue(ClaimTypes.NameIdentifier) == HrUserId.ToString() &&
                    policy.StartsWith("Permission:Leave Management:")
                        ? AuthorizationResult.Success()
                        : AuthorizationResult.Failed());

            return new LeaveAttachmentService(h.FreshContext(), tenant.Object, h.Storage, authz.Object);
        }

        private static IFormFile Pdf(string name = "medical.pdf") =>
            TestHarness.File(Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n<<>>\nendobj\n%%EOF"), name, "application/pdf");

        private static async Task<LeaveAttachmentException> Fails(Func<Task> action) =>
            await Assert.ThrowsAsync<LeaveAttachmentException>(action);

        [Fact]
        public async Task Mentor_uploads_own_document_and_HR_sees_and_opens_it()
        {
            using var h = new TestHarness();
            var leaveId = SeedLeave(h);

            var uploaded = await Service(h).UploadAsync(As(MentorUserId), leaveId, Pdf());
            Assert.True(uploaded.AttachmentId > 0);
            Assert.Equal(leaveId, uploaded.LeaveId);
            Assert.Equal("medical.pdf", uploaded.FileName);
            Assert.Equal("application/pdf", uploaded.ContentType);
            Assert.Equal($"/api/hr/leave/attachments/{uploaded.AttachmentId}/view", uploaded.ViewUrl);

            var listed = Assert.Single(await Service(h).ListAsync(As(HrUserId), leaveId));
            Assert.Equal(uploaded.AttachmentId, listed.AttachmentId);

            var (content, contentType, fileName) = await Service(h).OpenAsync(As(HrUserId), uploaded.AttachmentId);
            await using (content)
            {
                Assert.Equal("application/pdf", contentType);
                Assert.Equal("medical.pdf", fileName);
                Assert.StartsWith("%PDF-", new StreamReader(content).ReadToEnd());
            }

            var (own, _, _) = await Service(h).OpenAsync(As(MentorUserId), uploaded.AttachmentId);   // owner can open too
            own.Dispose();
        }

        [Fact]
        public async Task Another_mentor_cannot_upload_list_or_open()
        {
            using var h = new TestHarness();
            var leaveId = SeedLeave(h);
            var uploaded = await Service(h).UploadAsync(As(MentorUserId), leaveId, Pdf());

            Assert.Equal(404, (await Fails(() => Service(h).UploadAsync(As(OtherUserId), leaveId, Pdf()))).StatusCode);
            Assert.Equal(404, (await Fails(() => Service(h).ListAsync(As(OtherUserId), leaveId))).StatusCode);
            Assert.Equal(404, (await Fails(() => Service(h).OpenAsync(As(OtherUserId), uploaded.AttachmentId))).StatusCode);
        }

        [Fact]
        public async Task Other_organization_cannot_reach_the_leave_or_document()
        {
            using var h = new TestHarness();
            var leaveId = SeedLeave(h);
            var uploaded = await Service(h).UploadAsync(As(MentorUserId), leaveId, Pdf());

            Assert.Equal(404, (await Fails(() => Service(h, organizationId: 2).ListAsync(As(HrUserId), leaveId))).StatusCode);
            Assert.Equal(404, (await Fails(() => Service(h, organizationId: 2).OpenAsync(As(HrUserId), uploaded.AttachmentId))).StatusCode);
        }

        [Fact]
        public async Task Rejects_disallowed_files_by_content_not_name()
        {
            using var h = new TestHarness();
            var leaveId = SeedLeave(h);

            var fakePdf = TestHarness.File(Encoding.ASCII.GetBytes("MZ not a pdf"), "medical.pdf", "application/pdf");
            var ex = await Fails(() => Service(h).UploadAsync(As(MentorUserId), leaveId, fakePdf));
            Assert.Equal(400, ex.StatusCode);

            var big = TestHarness.File(Encoding.ASCII.GetBytes("%PDF-").Concat(new byte[5 * 1024 * 1024]).ToArray(), "big.pdf", "application/pdf");
            Assert.Equal(400, (await Fails(() => Service(h).UploadAsync(As(MentorUserId), leaveId, big))).StatusCode);

            var png = await Service(h).UploadAsync(As(MentorUserId), leaveId, TestHarness.Png());
            Assert.Equal("image/png", png.ContentType);

            await using var db = h.FreshContext();
            Assert.Equal(1, await db.LeaveRequestAttachments.CountAsync());
        }

        [Fact]
        public async Task Upload_is_refused_once_the_leave_is_decided()
        {
            using var h = new TestHarness();
            var leaveId = SeedLeave(h, LeaveRequestStatus.Approved);
            var ex = await Fails(() => Service(h).UploadAsync(As(MentorUserId), leaveId, Pdf()));
            Assert.Equal("LEAVE_NOT_PENDING", ex.Code);
        }
    }
}
