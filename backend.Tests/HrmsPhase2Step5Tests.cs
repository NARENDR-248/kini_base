using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.Notification;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services.StaffAttendance;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// HRMS Phase 2, step 5: correction notifications end to end. Who hears about each event (exactly once), the
    /// institute admin's decisions on HR requests, refused decisions sending nothing, unread counts through the staff
    /// reader, and an approval that fails part-way sending nothing.
    /// </summary>
    public partial class HrmsPhase2CorrectionTests
    {
        private static void AddMentorRecord(H h)
        {
            h.Db.Mentors.Add(new Mentor { MentorId = 31, OrganizationId = Org, EmployeeId = 101, FirstName = "Asha", LastName = "T", Email = "a@t", Phone = "9", PasswordHash = "x", Status = true });
            h.Db.SaveChanges();
        }

        private static int Unread(H h, int userId, string role = "HR", int org = Org)
        {
            var ok = Assert.IsType<OkObjectResult>(StaffNotifications(h, userId, org, role).GetMyStaffUnreadCount().GetAwaiter().GetResult());
            var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
            return System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("count").GetInt32();
        }

        /// <summary>One notification per recipient per event: (recipient, type, request) is never repeated.</summary>
        private static void AssertNoDuplicates(H h)
        {
            var groups = h.Db.Notifications.AsNoTracking().ToList()
                .GroupBy(n => (n.OrganizationId, n.EmployeeId, n.MentorId, n.NotificationType, n.ReferenceId));
            Assert.All(groups, g => Assert.Single(g));
        }

        [Fact]
        public async Task SubmitApproveReject_EachRecipientHearsOnce_AndDecisionsGoOnlyToTheRequester()
        {
            var h = New();
            SeedAttendancePermission(h.Db, hemaCanEdit: true);
            AddMentorRecord(h);
            var push = new Mock<ISignalRService>();
            WithPush(h, push.Object);
            Punch(h, 101, Tue, (9, 25));
            Punch(h, 103, Tue, (9, 25));

            var mentorReq = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            var staffReq = await h.Svc.SubmitAsync(Staff, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            var requested = Notes(h);
            // Each request: the institute admin, Hari (106) and Hema (107), once each.
            Assert.Equal(6, requested.Count);
            foreach (var id in new[] { mentorReq.Id, staffReq.Id })
            {
                var forThis = requested.Where(n => n.ReferenceId == id).ToList();
                Assert.Single(forThis, n => n.OrganizationId == Org);
                Assert.Equal(new int?[] { 106, 107 }, forThis.Where(n => n.EmployeeId != null).Select(n => n.EmployeeId).OrderBy(x => x).ToArray());
            }

            await h.Svc.ApproveAsync(Hr, mentorReq.Id, Note());
            await h.Svc.RejectAsync(Hr2, staffReq.Id, Note("No entry in the register"));
            var decisions = Notes(h).Skip(6).ToList();
            Assert.Equal(2, decisions.Count);
            Assert.Equal((31, NotificationType.AttendanceCorrectionApproved), (decisions[0].MentorId!.Value, decisions[0].NotificationType));
            Assert.Equal((103, NotificationType.AttendanceCorrectionRejected), (decisions[1].EmployeeId!.Value, decisions[1].NotificationType));
            Assert.DoesNotContain(decisions, n => n.OrganizationId != null || n.EmployeeId is 106 or 107);
            AssertNoDuplicates(h);
            push.Verify(p => p.NotifyMentorAsync(31, It.IsAny<object>()), Times.Once);
            push.Verify(p => p.NotifyEmployeeAsync(103, It.IsAny<object>()), Times.Once);
            push.Verify(p => p.NotifyOrganizationAsync(Org, It.IsAny<object>()), Times.Exactly(2));
        }

        [Fact]
        public async Task InstituteAdminDecisions_OnHrRequests_NotifyTheHrRequesterOnly()
        {
            var h = New();
            SeedAttendancePermission(h.Db, hemaCanEdit: true);
            Punch(h, 106, Tue, (9, 25));
            var first = await h.Svc.SubmitAsync(Hr, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            var second = await h.Svc.SubmitAsync(Hr, Req(Wed, CorrectionTypes.MissedCheckIn, "09:00"));
            Assert.Equal(2, Notes(h).Count(n => n.OrganizationId == Org));
            Assert.Equal(0, Unread(h, 50));   // never told about their own request
            Assert.Equal(0, Unread(h, 51));   // another HR is not a reviewer of HR requests

            await h.Svc.ApproveAsync(Admin, first.Id, Note());
            await h.Svc.RejectAsync(Admin, second.Id, Note("Not in the register"));

            var decisions = Notes(h).Skip(2).ToList();
            Assert.Equal(2, decisions.Count);
            Assert.All(decisions, n => Assert.Equal((int?)106, n.EmployeeId));
            Assert.All(decisions, n => Assert.Equal("/employee/attendance", n.Link));
            Assert.Equal(new[] { NotificationType.AttendanceCorrectionApproved, NotificationType.AttendanceCorrectionRejected }, decisions.Select(n => n.NotificationType));
            Assert.Equal(2, Unread(h, 50));
            Assert.Equal(0, Unread(h, 51));
            Assert.Equal(2, Notes(h).Count(n => n.OrganizationId == Org));   // the admin gets nothing more for deciding
            AssertNoDuplicates(h);
        }

        [Fact]
        public async Task RefusedDecisions_SendNothing()
        {
            var h = New();
            SeedAttendancePermission(h.Db);
            Punch(h, 106, Wed, (9, 25));
            Punch(h, 101, Tue, (9, 25));
            var hrReq = await h.Svc.SubmitAsync(Hr, Req(Wed, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            var mentorReq = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            var before = Notes(h).Count;

            // Self-approval, a second HR on an HR request, another institute, a mentor, and a rejection without a reason.
            Assert.Equal("OWN_REQUEST", (await Refused(() => h.Svc.ApproveAsync(Hr, hrReq.Id, Note()))).Code);
            Assert.Equal("OWN_REQUEST", (await Refused(() => h.Svc.RejectAsync(Hr, hrReq.Id, Note("Mine")))).Code);
            Assert.Equal("ADMIN_REVIEW_REQUIRED", (await Refused(() => h.Svc.ApproveAsync(Hr2, hrReq.Id, Note()))).Code);
            await Refused(() => h.Svc.ApproveAsync(OtherHr, mentorReq.Id, Note()));
            await Refused(() => h.Svc.ApproveAsync(Mentor2, mentorReq.Id, Note()));
            Assert.Equal("REASON_REQUIRED", (await Refused(() => h.Svc.RejectAsync(Hr, mentorReq.Id, Note(" ")))).Code);

            // Refusals inside the approval: a locked month.
            h.Db.AttendanceMonthLocks.Add(new AttendanceMonthLock { OrganizationId = Org, Year = 2027, Month = 6, LockedBy = "OrganizationAdmin:1" });
            h.Db.SaveChanges();
            Assert.Equal("MONTH_LOCKED", (await Refused(() => h.Svc.ApproveAsync(Hr, mentorReq.Id, Note()))).Code);

            Assert.Equal(before, Notes(h).Count);
            Assert.Equal(CorrectionStatus.Pending, (await h.Svc.GetAsync(Admin, hrReq.Id)).Status);
            Assert.Equal(CorrectionStatus.Pending, (await h.Svc.GetAsync(Admin, mentorReq.Id)).Status);
        }

        [Fact]
        public async Task DecidingTwice_SendsOneDecision()
        {
            var h = New();
            SeedAttendancePermission(h.Db);
            Punch(h, 103, Tue, (9, 25));
            var req = await h.Svc.SubmitAsync(Staff, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));

            await h.Svc.ApproveAsync(Hr, req.Id, Note());
            Assert.Equal("ALREADY_DECIDED", (await Refused(() => h.Svc.ApproveAsync(Hr, req.Id, Note()))).Code);
            Assert.Equal("ALREADY_DECIDED", (await Refused(() => h.Svc.RejectAsync(Admin, req.Id, Note("Changed my mind")))).Code);

            Assert.Single(Notes(h), n => n.EmployeeId == 103);
            Assert.Equal(1, Unread(h, 70, "Employee"));
            AssertNoDuplicates(h);
        }

        [Fact]
        public async Task UnreadCounts_FollowTheWorkflow_PerPerson()
        {
            var h = New();
            SeedAttendancePermission(h.Db);    // Hema (107) has Attendance edit off, so she isn't a reviewer
            Punch(h, 103, Tue, (9, 25));
            var req = await h.Svc.SubmitAsync(Staff, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            Assert.Equal(1, Unread(h, 50));
            Assert.Equal(0, Unread(h, 51));
            Assert.Equal(0, Unread(h, 70, "Employee"));

            await h.Svc.RejectAsync(Hr, req.Id, Note("No entry in the register"));
            Assert.Equal(1, Unread(h, 70, "Employee"));
            Assert.Equal(1, Unread(h, 50));     // the reviewer's request notification stays until read

            Assert.IsType<OkObjectResult>(await StaffNotifications(h, 50).MarkAllMyStaffRead());
            Assert.Equal(0, Unread(h, 50));
            Assert.Equal(1, Unread(h, 70, "Employee"));
            var mine = Assert.IsType<OkObjectResult>(await StaffNotifications(h, 70, role: "Employee").GetMyStaffNotifications(new NotificationQueryParameters()));
            var row = Assert.Single(Assert.IsAssignableFrom<IEnumerable<NotificationResponseDto>>(mine.Value));
            Assert.Equal("/employee/attendance", row.Link);
            Assert.Equal("AttendanceCorrectionRejected", row.NotificationType);
        }

        [Fact]
        public async Task CrossInstitute_NoNotificationLeaves_TheRequestersInstitute()
        {
            var h = New();
            SeedAttendancePermission(h.Db, hemaCanEdit: true);
            Punch(h, 101, Tue, (9, 25));
            var req = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            await h.Svc.ApproveAsync(Hr, req.Id, Note());

            Assert.DoesNotContain(Notes(h), n => n.OrganizationId == OtherOrg || n.EmployeeId == 201);
            Assert.Equal(0, Unread(h, 90, "HR", OtherOrg));
        }

        /// <summary>Fails the approval's second save (the change log), after the attendance change was written.</summary>
        private sealed class FailOnChangeLog : SaveChangesInterceptor
        {
            public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
            {
                if (eventData.Context!.ChangeTracker.Entries<AttendanceChangeLog>().Any(e => e.State == EntityState.Added))
                    throw new InvalidOperationException("Simulated database failure");
                return base.SavingChangesAsync(eventData, result, ct);
            }
        }

        [Fact]
        public async Task ApprovalThatFailsPartWay_SendsNoNotification()
        {
            var name = "hrms-p2-step5-fail-" + Guid.NewGuid();
            var a = New(name);
            SeedAttendancePermission(a.Db);
            Punch(a, 103, Tue, (9, 25));
            var req = await a.Svc.SubmitAsync(Staff, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            var before = Notes(a).Count;

            var failing = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(name).AddInterceptors(new FailOnChangeLog()).Options);
            var b = Wire(failing);
            var push = new Mock<ISignalRService>();
            WithPush(b, push.Object);

            await Assert.ThrowsAsync<InvalidOperationException>(() => b.Svc.ApproveAsync(Hr, req.Id, Note()));

            Assert.Equal(before, Db(name).Notifications.Count());
            Assert.DoesNotContain(Db(name).Notifications, n => n.EmployeeId == 103);
            push.VerifyNoOtherCalls();
        }
    }
}
