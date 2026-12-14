using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.DTOs.Notification;
using TalentSphereAPI.DTOs.StaffAttendance;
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
    /// HRMS Phase 2, step 4: staff read their own notifications (never another person's), correction notifications
    /// carry a link to the right screen, and reviewers and change-log actors are shown by name.
    /// </summary>
    public partial class HrmsPhase2CorrectionTests
    {
        private static NotificationController StaffNotifications(H h, int userId, int org = Org, string role = "HR") =>
            new(new Mock<INotificationService>().Object, h.Db)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                        {
                            new Claim(ClaimTypes.Role, role), new Claim("OrganizationId", org.ToString()), new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                        }, "test")),
                    },
                },
            };

        private static void Note(H h, int id, int? employeeId = null, int? organizationId = null, bool read = false)
        {
            h.Db.Notifications.Add(new Notification
            {
                NotificationId = id, EmployeeId = employeeId, OrganizationId = organizationId, Title = $"N{id}", Message = "m", IsRead = read,
                NotificationType = NotificationType.AttendanceCorrectionRequested, ReferenceType = ReferenceType.AttendanceCorrection,
                CreatedAt = new DateTime(2027, 6, 1).AddMinutes(id), Link = "/employee/hr-attendance?view=corrections",
            });
            h.Db.SaveChanges();
        }

        [Fact]
        public async Task StaffNotifications_ListOnlyTheCallersOwn_NewestFirst()
        {
            var h = New();
            Note(h, 1, employeeId: 106);
            Note(h, 2, employeeId: 106, read: true);
            Note(h, 3, employeeId: 107);
            Note(h, 4, organizationId: Org);
            Note(h, 5, employeeId: 201);

            var ok = Assert.IsType<OkObjectResult>(await StaffNotifications(h, 50).GetMyStaffNotifications(new NotificationQueryParameters { PageSize = 50 }));
            var rows = Assert.IsAssignableFrom<IEnumerable<NotificationResponseDto>>(ok.Value).ToList();
            Assert.Equal(new[] { 2, 1 }, rows.Select(r => r.NotificationId));
            Assert.Equal("/employee/hr-attendance?view=corrections", rows[0].Link);
            Assert.Equal("AttendanceCorrectionRequested", rows[0].NotificationType);

            var unread = Assert.IsType<OkObjectResult>(await StaffNotifications(h, 50).GetMyStaffNotifications(new NotificationQueryParameters { IsRead = false }));
            Assert.Single(Assert.IsAssignableFrom<IEnumerable<NotificationResponseDto>>(unread.Value));
            var count = Assert.IsType<OkObjectResult>(await StaffNotifications(h, 50).GetMyStaffUnreadCount());
            Assert.Contains("\"count\":1", System.Text.Json.JsonSerializer.Serialize(count.Value));
        }

        [Fact]
        public async Task StaffNotifications_ReadAll_TouchesOnlyTheCallersOwn()
        {
            var h = New();
            Note(h, 1, employeeId: 106);
            Note(h, 3, employeeId: 107);
            Note(h, 4, organizationId: Org);

            Assert.IsType<OkObjectResult>(await StaffNotifications(h, 50).MarkAllMyStaffRead());

            var all = h.Db.Notifications.AsNoTracking().ToDictionary(n => n.NotificationId);
            Assert.True(all[1].IsRead);
            Assert.NotNull(all[1].ReadAt);
            Assert.False(all[3].IsRead);
            Assert.False(all[4].IsRead);
        }

        [Fact]
        public async Task StaffNotifications_RefuseCallersWithoutAStaffRecordInTheirInstitute()
        {
            var h = New();
            Note(h, 1, employeeId: 106);
            // User 50 is staff of institute 1; a token claiming institute 2 finds no staff record there.
            Assert.IsType<ForbidResult>(await StaffNotifications(h, 50, org: OtherOrg).GetMyStaffNotifications(new NotificationQueryParameters()));
            Assert.IsType<ForbidResult>(await StaffNotifications(h, 999).GetMyStaffUnreadCount());
            Assert.IsType<ForbidResult>(await StaffNotifications(h, 1, role: "OrganizationAdmin").MarkAllMyStaffRead());
            Assert.False(h.Db.Notifications.AsNoTracking().Single().IsRead);
        }

        [Fact]
        public async Task StaffNotification_CanBeMarkedReadOrDeleted_OnlyByItsOwner()
        {
            var h = New();
            Note(h, 1, employeeId: 106);
            var service = new Mock<INotificationService>();
            service.Setup(s => s.MarkAsReadAsync(1)).ReturnsAsync(true);
            NotificationController As(int user) => new(service.Object, h.Db)
            {
                ControllerContext = StaffNotifications(h, user).ControllerContext,
            };

            Assert.IsType<ForbidResult>(await As(51).MarkAsRead(1));      // Hema (107) is not the owner
            Assert.IsType<ForbidResult>(await As(51).DeleteNotification(1));
            Assert.IsNotType<ForbidResult>(await As(50).MarkAsRead(1));   // Hari (106) is
        }

        [Fact]
        public async Task CorrectionNotifications_LinkToTheReviewAndAttendanceScreens()
        {
            var h = New();
            SeedAttendancePermission(h.Db);
            h.Db.Mentors.Add(new Mentor { MentorId = 31, OrganizationId = Org, EmployeeId = 101, FirstName = "Asha", LastName = "T", Email = "a@t", Phone = "9", PasswordHash = "x", Status = true });
            h.Db.SaveChanges();
            Punch(h, 101, Tue, (9, 25));
            Punch(h, 103, Tue, (9, 25));
            var mentorReq = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            var staffReq = await h.Svc.SubmitAsync(Staff, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            await h.Svc.ApproveAsync(Hr, mentorReq.Id, Note());
            await h.Svc.RejectAsync(Hr, staffReq.Id, Note("No entry in the register"));

            var notes = h.Db.Notifications.AsNoTracking().ToList();
            Assert.All(notes.Where(n => n.NotificationType == NotificationType.AttendanceCorrectionRequested && n.OrganizationId != null),
                n => Assert.Equal("/organization/attendance?scope=corrections", n.Link));
            Assert.All(notes.Where(n => n.NotificationType == NotificationType.AttendanceCorrectionRequested && n.EmployeeId != null),
                n => Assert.Equal("/employee/hr-attendance?view=corrections", n.Link));
            Assert.Equal("/mentor/attendance", notes.Single(n => n.MentorId == 31).Link);
            Assert.Equal("/employee/attendance", notes.Single(n => n.NotificationType == NotificationType.AttendanceCorrectionRejected).Link);
        }

        [Fact]
        public async Task ReviewerAndChangeActors_AreShownByName()
        {
            var h = New();
            Punch(h, 101, Tue, (9, 25));
            var req = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            await h.Svc.ApproveAsync(Hr, req.Id, Note());
            Punch(h, 103, Tue, (10, 30), (18, 30));
            await Decide(h, 103, Tue);
            await h.Summaries.OverrideAsync(Admin, Day(h, 103, Tue).AttendanceDaySummaryId, new OverrideDayDto { Status = "Present", Reason = "Client visit" });

            var mine = Assert.Single(await h.Svc.GetMineAsync(Mentor));
            Assert.Equal("User:50", mine.ReviewedBy);
            Assert.Equal("U 50", mine.ReviewedByName);
            var change = Assert.Single(await h.Svc.GetChangesAsync(Hr, 101, "2027-06-01", "2027-06-10"));
            Assert.Equal("U 50", change.ActorName);
            Assert.Equal(DateTimeKind.Utc, change.AtUtc.Kind);
            var adminChange = Assert.Single(await h.Svc.GetChangesAsync(Hr, 103, "2027-06-01", "2027-06-10"));
            Assert.Equal("Institute admin", adminChange.ActorName);
        }
    }
}
