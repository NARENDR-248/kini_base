using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.Data;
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
    /// HRMS Phase 2, step 3: correction notifications go to the reviewers and the requester only, and HR's direct
    /// changes (override, recompute, edit and mark through the recorder) are kept in the change log.
    /// </summary>
    public partial class HrmsPhase2CorrectionTests
    {
        /// <summary>Attendance permission: the HR role default allows view and edit; Hema (107) has a saved row with edit off.</summary>
        private static void SeedAttendancePermission(ApplicationDbContext db, bool hemaCanEdit = false)
        {
            db.Permissions.Add(new Permission { PermissionId = 7, Module = "Attendance", IsActive = true });
            db.RolePermissions.Add(new RolePermission { Role = UserRole.HR, PermissionId = 7, CanView = true, CanEdit = true, CanAccess = true });
            db.EmployeePermissions.Add(new EmployeePermission { EmployeeId = 107, PermissionId = 7, CanView = true, CanEdit = hemaCanEdit, CanAccess = true });
            db.SaveChanges();
        }

        private static H WithPush(H h, ISignalRService push)
        {
            var calendar = new WorkCalendarService(h.Db);
            h.Svc = new AttendanceCorrectionService(h.Db, h.Summaries, calendar, h.Clock, new AttendanceMonthGate(h.Db), null, push);
            return h;
        }

        private static List<Notification> Notes(H h) => h.Db.Notifications.AsNoTracking().OrderBy(n => n.NotificationId).ToList();

        [Fact]
        public async Task MentorRequest_NotifiesTheAdmin_AndOnlyHrWhoMayEditAttendance()
        {
            var h = New();
            SeedAttendancePermission(h.Db);
            var push = new Mock<ISignalRService>();
            WithPush(h, push.Object);
            Punch(h, 101, Tue, (9, 25));

            var req = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35", reason: "Secret family reason"));

            var notes = Notes(h);
            Assert.Equal(2, notes.Count);
            var admin = Assert.Single(notes, n => n.OrganizationId == Org);
            Assert.Null(admin.EmployeeId);
            var hr = Assert.Single(notes, n => n.EmployeeId != null);
            Assert.Equal(106, hr.EmployeeId);          // Hema (107) has edit off; nobody else is HR
            Assert.Null(hr.OrganizationId);
            Assert.All(notes, n =>
            {
                Assert.Equal(NotificationType.AttendanceCorrectionRequested, n.NotificationType);
                Assert.Equal(ReferenceType.AttendanceCorrection, n.ReferenceType);
                Assert.Equal(req.Id, n.ReferenceId);
                Assert.Contains("Asha T", n.Message);
                Assert.Contains("08 Jun 2027", n.Message);
                Assert.DoesNotContain("Secret", n.Message);   // the reason stays in the request
                Assert.DoesNotContain("18:35", n.Message);
            });
            push.Verify(p => p.NotifyOrganizationAsync(Org, It.IsAny<object>()), Times.Once);
            push.Verify(p => p.NotifyEmployeeAsync(106, It.IsAny<object>()), Times.Once);
            push.Verify(p => p.NotifyEmployeeAsync(107, It.IsAny<object>()), Times.Never);
        }

        [Fact]
        public async Task HrRequest_NotifiesOnlyTheInstituteAdmin()
        {
            var h = New();
            SeedAttendancePermission(h.Db, hemaCanEdit: true);
            Punch(h, 106, Tue, (9, 25));

            await h.Svc.SubmitAsync(Hr, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));

            var note = Assert.Single(Notes(h));
            Assert.Equal(Org, note.OrganizationId);
            Assert.Null(note.EmployeeId);
        }

        [Fact]
        public async Task HrRequester_IsNeverNotifiedOfTheirOwnRequest_AndOtherInstitutesHearNothing()
        {
            var h = New();
            SeedAttendancePermission(h.Db, hemaCanEdit: true);
            Punch(h, 103, Tue, (9, 25));

            await h.Svc.SubmitAsync(Staff, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));

            var notes = Notes(h);
            Assert.Equal(new int?[] { 106, 107 }, notes.Where(n => n.EmployeeId != null).Select(n => n.EmployeeId).OrderBy(x => x).ToArray());
            Assert.DoesNotContain(notes, n => n.EmployeeId == 201 || n.OrganizationId == OtherOrg);
        }

        [Fact]
        public async Task Decisions_NotifyTheRequesterOnly_MentorsInTheirMentorList()
        {
            var h = New();
            SeedAttendancePermission(h.Db);
            h.Db.Mentors.Add(new Mentor { MentorId = 31, OrganizationId = Org, EmployeeId = 101, FirstName = "Asha", LastName = "T", Email = "a@t", Phone = "9", PasswordHash = "x", Status = true });
            h.Db.SaveChanges();
            Punch(h, 101, Tue, (9, 25));
            Punch(h, 103, Tue, (9, 25));
            var mentorReq = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            var staffReq = await h.Svc.SubmitAsync(Staff, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            var before = Notes(h).Count;

            await h.Svc.ApproveAsync(Hr, mentorReq.Id, Note());
            await h.Svc.RejectAsync(Hr, staffReq.Id, Note("Biometric shows no punch"));

            var decisions = Notes(h).Skip(before).ToList();
            Assert.Equal(2, decisions.Count);
            var approved = decisions[0];
            Assert.Equal(NotificationType.AttendanceCorrectionApproved, approved.NotificationType);
            Assert.Equal(31, approved.MentorId);
            Assert.Null(approved.EmployeeId);
            Assert.Null(approved.OrganizationId);
            var rejected = decisions[1];
            Assert.Equal(NotificationType.AttendanceCorrectionRejected, rejected.NotificationType);
            Assert.Equal(103, rejected.EmployeeId);
            Assert.Null(rejected.OrganizationId);
            Assert.DoesNotContain("Biometric", rejected.Message);   // the note is read in the request
        }

        [Fact]
        public async Task Withdrawing_SendsNothing()
        {
            var h = New();
            SeedAttendancePermission(h.Db);
            Punch(h, 101, Tue, (9, 25));
            var req = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            var before = Notes(h).Count;

            await h.Svc.WithdrawAsync(Mentor, req.Id);

            Assert.Equal(before, Notes(h).Count);
        }

        [Fact]
        public async Task PushFailure_KeepsTheRequestAndTheSavedNotifications()
        {
            var h = New();
            SeedAttendancePermission(h.Db);
            var push = new Mock<ISignalRService>();
            push.Setup(p => p.NotifyOrganizationAsync(It.IsAny<int>(), It.IsAny<object>())).ThrowsAsync(new InvalidOperationException("hub down"));
            WithPush(h, push.Object);
            Punch(h, 101, Tue, (9, 25));

            var req = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));

            Assert.Equal(CorrectionStatus.Pending, req.Status);
            Assert.Equal(2, Notes(h).Count);
            push.Verify(p => p.NotifyEmployeeAsync(106, It.IsAny<object>()), Times.Once);
        }

        // ------------------------------------------------------------------ change log of HR's direct changes

        [Fact]
        public async Task DayOverride_IsLogged_WithItsReason_AndEveryOverrideIsKept()
        {
            var h = New();
            Punch(h, 101, Tue, (10, 30), (18, 30));
            await Decide(h, 101, Tue);
            var id = Day(h, 101, Tue).AttendanceDaySummaryId;

            await h.Summaries.OverrideAsync(Hr, id, new OverrideDayDto { Status = DailyStatus.Present, Reason = "Client visit in the morning" });
            await h.Summaries.OverrideAsync(Hr2, id, new OverrideDayDto { Status = DailyStatus.HalfDay, Reason = "Left early, agreed" });

            var logs = h.Db.AttendanceChangeLogs.AsNoTracking().OrderBy(l => l.AttendanceChangeLogId).ToList();
            Assert.Equal(2, logs.Count);
            Assert.All(logs, l => Assert.Equal(AttendanceChangeSources.DayOverride, l.Source));
            Assert.Equal("Client visit in the morning", logs[0].Reason);
            Assert.Equal(50, logs[0].ActorUserId);
            Assert.Contains("\"daySource\":\"Rule\"", logs[0].BeforeJson);
            Assert.Contains("\"daySource\":\"HROverride\"", logs[0].AfterJson);
            Assert.Contains("10:30", logs[0].AfterJson);
            Assert.Equal("User:51", logs[1].Actor);
            Assert.Contains($"\"dayStatus\":\"{DailyStatus.HalfDay}\"", logs[1].AfterJson);
        }

        [Fact]
        public async Task Recompute_LogsOnlyDecidedDaysThatChange()
        {
            var h = New();
            var raw = Punch(h, 101, Tue, (9, 25), (18, 35));
            await Decide(h, 101, Tue);          // first decision: not a change
            await Decide(h, 101, Tue);          // same result: nothing
            Assert.Empty(h.Db.AttendanceChangeLogs);

            raw.CheckIn = On(Tue, 11, 0);
            h.Db.SaveChanges();
            await Decide(h, 101, Tue);

            var log = Assert.Single(h.Db.AttendanceChangeLogs.AsNoTracking());
            Assert.Equal(AttendanceChangeSources.Recompute, log.Source);
            Assert.Equal("OrganizationAdmin:1", log.Actor);
            Assert.Contains($"\"dayStatus\":\"{DailyStatus.Present}\"", log.BeforeJson);
            Assert.DoesNotContain($"\"dayStatus\":\"{DailyStatus.Present}\"", log.AfterJson);
        }

        [Fact]
        public async Task Recorder_SavesTheChange_RedecidesTheDay_AndLogsIt()
        {
            var h = New();
            Punch(h, 101, Tue, (9, 25));
            await Decide(h, 101, Tue);
            Assert.Equal(DailyStatus.Incomplete, Day(h, 101, Tue).Status);
            var recorder = new AttendanceChangeRecorder(h.Db, h.Summaries);

            var result = await recorder.RunAsync(Hr, 101, Tue, AttendanceChangeSources.HrEdit, "Checked with the security register", async () =>
            {
                var row = h.Db.EmployeeAttendances.Single(a => a.EmployeeId == 101 && a.AttendanceDate == Tue);
                row.CheckOut = On(Tue, 18, 40);
                await h.Db.SaveChangesAsync();
                return 42;
            });

            Assert.Equal(42, result);
            Assert.Equal(DailyStatus.Present, Day(h, 101, Tue).Status);
            var log = Assert.Single(h.Db.AttendanceChangeLogs.AsNoTracking());
            Assert.Equal(AttendanceChangeSources.HrEdit, log.Source);
            Assert.Equal("Checked with the security register", log.Reason);
            Assert.Contains("\"checkOut\":null", log.BeforeJson);
            Assert.Contains("18:40", log.AfterJson);
            Assert.Contains($"\"dayStatus\":\"{DailyStatus.Present}\"", log.AfterJson);
        }

        [Fact]
        public async Task Recorder_KeepsAnHrOverride_AndLogsNothingWhenNothingChanged()
        {
            var h = New();
            Punch(h, 101, Tue, (10, 30), (18, 30));
            await Decide(h, 101, Tue);
            await h.Summaries.OverrideAsync(Hr, Day(h, 101, Tue).AttendanceDaySummaryId, new OverrideDayDto { Status = DailyStatus.Present, Reason = "Client visit" });
            var recorder = new AttendanceChangeRecorder(h.Db, h.Summaries);

            await recorder.RunAsync(Hr2, 101, Tue, AttendanceChangeSources.HrEdit, "No real change", () => Task.FromResult(0));

            Assert.Equal(AttendanceSummarySources.HrOverride, Day(h, 101, Tue).Source);
            Assert.Single(h.Db.AttendanceChangeLogs);   // the override's own entry only
        }

        [Theory]
        [InlineData(null)]
        [InlineData("  ")]
        [InlineData(" ab ")]
        public void Recorder_RequiresAReason(string? reason)
        {
            var ex = Assert.Throws<StaffAttendanceException>(() => AttendanceChangeRecorder.RequireReason(reason));
            Assert.Equal("REASON_REQUIRED", ex.Code);
            Assert.Equal(400, ex.StatusCode);
            Assert.Throws<StaffAttendanceException>(() => AttendanceChangeRecorder.RequireReason(new string('x', 501)));
            Assert.Equal("Fine", AttendanceChangeRecorder.RequireReason("  Fine "));
        }
    }
}
