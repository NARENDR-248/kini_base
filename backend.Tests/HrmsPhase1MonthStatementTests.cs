using System.Reflection;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.DTOs.HR;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.CoursePlanning;
using TalentSphereAPI.Models.ModuleProgress;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.CoursePlanning;
using TalentSphereAPI.Services.StaffAttendance;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// HRMS Phase 1, Step 6: monthly statements, finalization, locking with snapshots, admin-only unlocking with a
    /// reason, the audit trail, lock guards, teaching (D7, S4) and the month gate. March 2027 (1 March is a Monday:
    /// 23 weekdays, 8 weekend days). Shift 09:30–18:30, 60 min break, grace 10, half day 240, full day 420.
    /// </summary>
    public class HrmsPhase1MonthStatementTests
    {
        private const int Org = 1;
        private const int OtherOrg = 2;
        private const int Y = 2027, M = 3;
        private static readonly DateOnly D1 = new(2027, 3, 1);
        private static DateOnly Day(int d) => new(2027, 3, d);
        private static readonly OrganizationActor Admin = new(Org, "OrganizationAdmin:1", true);
        private static readonly OrganizationActor Hr = new(Org, "User:50", false, 50);
        private static readonly OrganizationActor MentorActor = new(Org, "User:51", false, 51);
        private static readonly DateTime AfterMonth = new(2027, 4, 2, 10, 0, 0);

        private sealed class FakeClock : IDateTimeService
        {
            public DateTime At { get; set; }
            public FakeClock(DateTime at) => At = at;
            public DateTime Now() => At;
            public DateOnly Today() => DateOnly.FromDateTime(At);
            public DateTime UtcNow() => At.AddHours(-5.5);
            public DateTime ToUtc(DateTime dateTime) => dateTime.AddHours(-5.5);
        }

        private static DateTime On(DateOnly d, int h, int m) => d.ToDateTime(new TimeOnly(h, m));

        // ------------------------------------------------------------------ seed

        /// <summary>
        /// 101 Asha, 106 Hari (the HR user 50), 107 Mani (office mentor 7), 108 Tara (Teaching-only mentor 8): all with
        /// joining dates. Optional: 103 Chitra without a joining date; 104 Dev resigned without an exit date, with a punch.
        /// </summary>
        private static ApplicationDbContext NewDb(bool noJoiningDate = false, bool inactive = false)
        {
            var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase("hrms-p1-month-" + Guid.NewGuid()).Options);
            db.Organizations.Add(new Organization { OrganizationId = Org, OrganizationName = "Kini", Email = "k@t", Phone = "9" });
            db.Organizations.Add(new Organization { OrganizationId = OtherOrg, OrganizationName = "Other", Email = "o@t", Phone = "9" });
            db.Users.Add(new User { UserId = 50, OrganizationId = Org, FirstName = "Hari", LastName = "R", Email = "hr@t", Phone = "9", Role = UserRole.HR, PasswordHash = "x" });
            db.Users.Add(new User { UserId = 51, OrganizationId = Org, FirstName = "Mani", LastName = "T", Email = "m@t", Phone = "9", Role = UserRole.Mentor, PasswordHash = "x" });
            Emp(db, 101, Org, "Asha", joined: true);
            Emp(db, 106, Org, "Hari", joined: true, userId: 50, role: "HR");
            Emp(db, 107, Org, "Mani", joined: true, userId: 51);
            Emp(db, 108, Org, "Tara", joined: true, mode: AttendanceModes.TeachingOnly);
            Emp(db, 201, OtherOrg, "Other", joined: true);
            if (noJoiningDate) Emp(db, 103, Org, "Chitra", joined: false);
            if (inactive) Emp(db, 104, Org, "Dev", joined: true, status: "RESIGNED");
            db.Mentors.Add(new Mentor { MentorId = 7, OrganizationId = Org, EmployeeId = 107, FirstName = "Mani", LastName = "T", Email = "m7@t" });
            db.Mentors.Add(new Mentor { MentorId = 8, OrganizationId = Org, EmployeeId = 108, FirstName = "Tara", LastName = "T", Email = "m8@t" });
            db.Batches.Add(new Batch { BatchId = 1, OrganizationId = Org, BatchName = "B1", MentorId = 7, CourseId = 10 });
            db.Shifts.Add(new Shift { ShiftId = 1, OrganizationId = Org, Name = "General", StartTime = new TimeOnly(9, 30), EndTime = new TimeOnly(18, 30), BreakMinutes = 60, IsDefault = true, IsActive = true });
            db.Shifts.Add(new Shift { ShiftId = 9, OrganizationId = OtherOrg, Name = "Other", StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0), IsDefault = true, IsActive = true });
            db.WeeklyOffPolicies.Add(new WeeklyOffPolicy { OrganizationId = Org, Name = "weekoff", PatternJson = "[{\"day\":\"Saturday\"},{\"day\":\"Sunday\"}]", IsDefault = true, IsActive = true });
            db.AttendancePolicies.Add(new AttendancePolicy { OrganizationId = Org });
            db.SaveChanges();
            if (inactive) Punch(db, 104, Day(2), (9, 30), (18, 30));
            return db;
        }

        private static void Emp(ApplicationDbContext db, int id, int org, string name, bool joined, string status = "Active", int? userId = null,
            string role = "Mentor", string mode = AttendanceModes.Office)
        {
            db.Employees.Add(new Employee
            {
                EmployeeId = id, OrganizationId = org, UserId = userId, FirstName = name, LastName = "T", Email = $"{id}@t", Phone = "9",
                Role = role, Status = status, AttendanceMode = mode,
            });
            db.EmployeeProfiles.Add(new Models.EmployeeProfile.EmployeeProfile
            {
                OrganizationId = org, EmployeeId = id, EmployeeCode = $"E{id}", JoiningDate = joined ? new DateTime(2026, 1, 1) : null,
            });
        }

        private static void Punch(ApplicationDbContext db, int emp, DateOnly d, (int, int)? @in, (int, int)? @out = null, string status = "PRESENT")
        {
            db.EmployeeAttendances.Add(new EmployeeAttendance
            {
                OrganizationId = Org, EmployeeId = emp, AttendanceDate = d, Status = status,
                CheckIn = @in is var (ih, im) ? On(d, ih, im) : null,
                CheckOut = @out is var (oh, om) ? On(d, oh, om) : null,
            });
            db.SaveChanges();
        }

        private static int _class = 500;

        private static int Class(ApplicationDbContext db, int mentor, DateOnly d, string status = "Scheduled", string? report = null,
            string? verification = null, int credited = 0, string sessionStatus = ClassSessionStatus.Ended)
        {
            var id = Interlocked.Increment(ref _class);
            db.LiveClasses.Add(new LiveClass
            {
                LiveClassId = id, ClassTitle = "C" + id, CourseId = 10, BatchId = 1, MentorId = mentor, Status = status, MeetingPlatform = "Zoom",
                ScheduledDate = d.ToDateTime(TimeOnly.MinValue), StartTime = TimeSpan.FromHours(10), EndTime = TimeSpan.FromHours(11.5),
            });
            if (report != null)
                db.ClassCompletionReports.Add(new ClassCompletionReport { LiveClassId = id, OrganizationId = Org, BatchId = 1, MentorId = mentor, Status = report });
            if (verification != null)
                db.ClassSessions.Add(new ClassSession
                {
                    OrganizationId = Org, LiveClassId = id, MentorId = mentor, Status = sessionStatus, Verification = verification,
                    ScheduledMinutes = 90, ActualMinutes = 85, CreditedMinutes = credited, StartedAtUtc = On(d, 4, 30),
                });
            db.SaveChanges();
            return id;
        }

        /// <summary>Asha: present 1st, late 2nd (by 20 min), half day 3rd; every other weekday absent.</summary>
        private static void AshaMonth(ApplicationDbContext db)
        {
            Punch(db, 101, Day(1), (9, 25), (18, 40));
            Punch(db, 101, Day(2), (9, 50), (18, 35));
            Punch(db, 101, Day(3), (9, 30), (15, 0));
        }

        /// <summary>Mani (office): one verified class (80 credited min), one missed, one cancelled. Tara (Teaching-only): verified 8th, missed 9th.</summary>
        private static void Teaching(ApplicationDbContext db)
        {
            Class(db, 7, Day(2), status: "Completed", report: ClassReportStatus.FullyCompleted, verification: SessionVerification.Verified, credited: 80);
            Class(db, 7, Day(3));
            Class(db, 7, Day(5), status: "Cancelled");
            Class(db, 8, Day(8), status: "Completed", report: ClassReportStatus.FullyCompleted, verification: SessionVerification.Verified, credited: 60);
            Class(db, 8, Day(9));
        }

        private static (AttendanceSummaryService Svc, FakeClock Clock) Svc(ApplicationDbContext db, DateTime? now = null)
        {
            var clock = new FakeClock(now ?? AfterMonth);
            return (new AttendanceSummaryService(db, new WorkCalendarService(db), clock), clock);
        }

        private static async Task<StaffAttendanceException> Refused(Func<Task> act) => await Assert.ThrowsAsync<StaffAttendanceException>(act);

        /// <summary>Finalized and lockable: everyone's days saved, nothing incomplete or pending.</summary>
        private static async Task<(ApplicationDbContext Db, AttendanceSummaryService Svc, FakeClock Clock)> ReadyToLockAsync()
        {
            var db = NewDb();
            AshaMonth(db);
            Teaching(db);
            var (svc, clock) = Svc(db);
            await svc.FinalizeMonthAsync(Admin, Y, M, new FinalizeMonthDto());
            return (db, svc, clock);
        }

        // ------------------------------------------------------------------ calculation and day sources

        [Fact]
        public async Task Statement_BeforeAnythingIsSaved_IsAPreview_WithTheCalculatorFigures()
        {
            using var db = NewDb();
            AshaMonth(db);
            var (svc, _) = Svc(db);
            var s = await svc.GetStatementAsync(Admin, 101, Y, M);
            var f = s.Figures;
            Assert.False(s.IsLocked);
            Assert.True(s.IsProvisional);
            Assert.Equal(31, s.Days.Count);
            Assert.All(s.Days, d => Assert.Equal(MonthDayOrigins.Preview, d.Origin));
            Assert.Equal(23, f.ScheduledDays);
            Assert.Equal((1, 1, 1, 20, 8), (f.PresentDays, f.LateDays, f.HalfDays, f.AbsentDays, f.WeeklyOffDays));
            Assert.Equal(10.5m, f.BasePayableDays); // 1 + 1 + 0.5 + 8 paid weekly offs
            Assert.Equal(10.5m, f.PayableDays);
            Assert.Equal(31, f.PreviewDays);
            Assert.Contains(s.Explanation, l => l.StartsWith("Base payable days 10.5 ="));
            Assert.Contains(s.Explanation, l => l.Contains("Late rule: off"));
            Assert.Contains("Late by 20 min", s.Days[1].Explanation);
            Assert.EndsWith("(preview, not saved yet)", s.Days[0].Explanation);
        }

        [Fact]
        public async Task FutureDays_AreUpcoming_NeverAbsent()
        {
            using var db = NewDb();
            var (svc, _) = Svc(db, On(Day(10), 12, 0));
            var s = await svc.GetStatementAsync(Admin, 101, Y, M);
            Assert.All(s.Days.Where(d => DateOnly.Parse(d.Date) > Day(10)), d => Assert.NotEqual(DailyStatus.Absent, d.Status));
            Assert.All(s.Days.Where(d => DateOnly.Parse(d.Date) > Day(10)), d => Assert.Equal(MonthDayOrigins.Upcoming, d.Origin));
            Assert.Equal(MonthDayOrigins.Live, s.Days[9].Origin);
            Assert.Equal(7, s.Figures.AbsentDays); // 1–9 March weekdays
        }

        [Fact]
        public async Task LatesRule_AndSandwichRule_AreAppliedAndExplained()
        {
            using var db = NewDb();
            Punch(db, 101, Day(1), (9, 50), (18, 35));
            Punch(db, 101, Day(2), (9, 50), (18, 35));
            Punch(db, 101, Day(3), (9, 50), (18, 35));
            var policy = db.AttendancePolicies.Single();
            policy.LatesPerHalfDay = 3;
            policy.SandwichRule = true;
            db.SaveChanges();
            var (svc, _) = Svc(db);
            var s = await svc.GetStatementAsync(Admin, 101, Y, M);
            Assert.Equal(3, s.Figures.LateDays);
            Assert.Equal(0.5m, s.Figures.LateDeductionDays);
            Assert.True(s.Figures.SandwichDeductionDays > 0); // weekends between absences after the 3rd
            Assert.Equal(s.Figures.BasePayableDays - 0.5m - s.Figures.SandwichDeductionDays, s.Figures.PayableDays);
            Assert.Contains(s.Explanation, l => l.StartsWith("Late rule: 3 late days ÷ 3 → 1 half day deducted = −0.5"));
            Assert.Contains(s.Explanation, l => l.StartsWith("Sandwich rule: −"));
        }

        [Fact]
        public async Task Leave_IsSplitPaidAndUnpaid_AndMarkedProvisional()
        {
            using var db = NewDb();
            db.LeaveRequests.Add(new LeaveRequest { OrganizationId = Org, EmployeeId = 101, LeaveType = "Casual", StartDate = Day(1), EndDate = Day(2), Status = LeaveRequestStatus.Approved, AppliedOn = DateTime.UtcNow });
            db.LeaveRequests.Add(new LeaveRequest { OrganizationId = Org, EmployeeId = 101, LeaveType = "LOP", StartDate = Day(3), EndDate = Day(3), Status = LeaveRequestStatus.Approved, AppliedOn = DateTime.UtcNow });
            db.SaveChanges();
            var (svc, _) = Svc(db);
            var s = await svc.GetStatementAsync(Admin, 101, Y, M);
            Assert.Equal((2, 1), (s.Figures.PaidLeaveDays, s.Figures.UnpaidLeaveDays));
            Assert.True(s.LeaveIsProvisional);
            Assert.True(s.Days[0].LeaveIsPaid);
            Assert.False(s.Days[2].LeaveIsPaid);
            Assert.Contains(s.Explanation, l => l.Contains("not final payroll entitlements"));
        }

        // ------------------------------------------------------------------ teaching (D7, S4)

        [Fact]
        public async Task OfficeMentor_TeachingIsSeparate_AndNeverChangesWorkedMinutesOrPayableDays()
        {
            using var db = NewDb();
            var (svc, _) = Svc(db);
            var before = await svc.GetStatementAsync(Admin, 107, Y, M);
            Teaching(db);
            var s = await svc.GetStatementAsync(Admin, 107, Y, M);
            var t = s.Teaching!;
            Assert.Equal((2, 1, 1, 1, 1, 80, 180), (t.ScheduledClasses, t.HeldClasses, t.MissedClasses, t.CancelledClasses, t.VerifiedClasses, t.CreditedMinutes, t.ScheduledMinutes));
            Assert.Equal(50m, t.CompletionPercent);
            Assert.Equal(80, s.Figures.CreditedTeachingMinutes);
            Assert.Equal(before.Figures.WorkedMinutes, s.Figures.WorkedMinutes);
            Assert.Equal(before.Figures.PayableDays, s.Figures.PayableDays);
            Assert.Equal(before.Figures.AbsentDays, s.Figures.AbsentDays); // classes don't make an office day present
            Assert.Equal(80, s.Days[1].Teaching!.CreditedMinutes);
        }

        [Fact]
        public async Task TeachingOnly_OptionA_VerifiedPresent_MissedAbsent_NoClassNotCounted()
        {
            using var db = NewDb();
            Teaching(db);
            var (svc, _) = Svc(db);
            var s = await svc.GetStatementAsync(Admin, 108, Y, M);
            Assert.Equal(DailyStatus.Present, s.Days[7].Status);
            Assert.Equal(1m, s.Days[7].PayableFraction);
            Assert.Equal(DailyStatus.Absent, s.Days[8].Status);
            Assert.Equal(DailyStatus.NoClass, s.Days[9].Status);
            Assert.Equal(2, s.Figures.ScheduledDays); // only the two class days
            Assert.Equal(21, s.Figures.NoClassDays);
            Assert.Equal(9m, s.Figures.PayableDays); // 1 present + 8 weekly offs
            Assert.Equal(60, s.Figures.CreditedTeachingMinutes);
        }

        [Fact]
        public async Task TeachingOnly_ClassAwaitingReview_KeepsTheDayPending_AndBlocksTheLock()
        {
            using var db = NewDb();
            Teaching(db);
            Class(db, 8, Day(10), status: "Completed", report: ClassReportStatus.FullyCompleted, verification: SessionVerification.Pending);
            var (svc, _) = Svc(db);
            await svc.FinalizeMonthAsync(Admin, Y, M, new FinalizeMonthDto());
            Assert.DoesNotContain(db.AttendanceDaySummaries, x => x.EmployeeId == 108 && x.Date == Day(10)); // not saved while pending
            var s = await svc.GetStatementAsync(Admin, 108, Y, M);
            Assert.Equal(DailyStatus.Pending, s.Days[9].Status);
            Assert.Equal(1, s.Teaching!.PendingReviews);
            var o = await svc.GetMonthAsync(Admin, Y, M, new MonthFilter());
            Assert.False(o.Checks.Single(c => c.Code == LockCheckCodes.NoPendingTeaching).Ok);
            Assert.False(o.CanLock);
            var ex = await Refused(() => svc.LockMonthAsync(Admin, Y, M));
            Assert.Equal("LOCK_PRECONDITIONS", ex.Code);
        }

        // ------------------------------------------------------------------ finalize

        [Fact]
        public async Task Finalize_BeforeTheMonthEnds_IsRefused()
        {
            using var db = NewDb();
            var (svc, _) = Svc(db, On(Day(31), 19, 0));
            Assert.Equal("MONTH_NOT_ENDED", (await Refused(() => svc.FinalizeMonthAsync(Admin, Y, M, new FinalizeMonthDto()))).Code);
            var (svc2, _) = Svc(db, On(Day(31), 23, 0)); // cut-off passed but the month hasn't ended
            Assert.Equal("MONTH_NOT_ENDED", (await Refused(() => svc2.FinalizeMonthAsync(Admin, Y, M, new FinalizeMonthDto()))).Code);
            Assert.Empty(db.AttendanceDaySummaries);
        }

        [Fact]
        public async Task Finalize_SavesEveryDay_KeepsOverrides_IsIdempotent_AndIsAudited()
        {
            using var db = NewDb();
            AshaMonth(db);
            var (svc, _) = Svc(db);
            await svc.RecomputeAsync(Admin, new RecomputeDaysDto { From = "2027-03-04", To = "2027-03-04", EmployeeIds = new List<int> { 101 } });
            var row = db.AttendanceDaySummaries.Single();
            await svc.OverrideAsync(Hr, row.AttendanceDaySummaryId, new OverrideDayDto { Status = DailyStatus.Present, Reason = "Worked from the branch" });

            var r = await svc.FinalizeMonthAsync(Hr, Y, M, new FinalizeMonthDto());
            Assert.Equal(1, r.SkippedOverride);
            Assert.Equal(4 * 31 - 1, r.Written);
            Assert.Equal(DailyStatus.Present, db.AttendanceDaySummaries.AsNoTracking().Single(s => s.EmployeeId == 101 && s.Date == Day(4)).Status);
            var again = await svc.FinalizeMonthAsync(Hr, Y, M, new FinalizeMonthDto());
            Assert.Equal(0, again.Written);

            var events = await svc.GetHistoryAsync(Admin, Y, M);
            Assert.Equal(2, events.Count(e => e.Event == AttendanceMonthEventTypes.Finalize));
            Assert.All(events, e => Assert.Equal("HR", e.Role));
            var s = await svc.GetStatementAsync(Admin, 101, Y, M);
            Assert.Equal(MonthDayOrigins.Override, s.Days[3].Origin);
            Assert.StartsWith("Set by HR (User:50): Worked from the branch.", s.Days[3].Explanation);
            Assert.Equal(0, s.Figures.PreviewDays);
        }

        [Fact]
        public async Task Finalize_RecomputeIsAdminOnly_AndKeepsOverrides()
        {
            var (db, svc, _) = await ReadyToLockAsync();
            Assert.Equal(403, (await Refused(() => svc.FinalizeMonthAsync(Hr, Y, M, new FinalizeMonthDto { Recompute = true }))).StatusCode);
            var row = db.AttendanceDaySummaries.Single(s => s.EmployeeId == 101 && s.Date == Day(4));
            await svc.OverrideAsync(Hr, row.AttendanceDaySummaryId, new OverrideDayDto { Status = DailyStatus.Leave, Reason = "Approved late" });
            Punch(db, 101, Day(5), (9, 30), (18, 30)); // data changed after the first finalization
            var r = await svc.FinalizeMonthAsync(Admin, Y, M, new FinalizeMonthDto { Recompute = true });
            Assert.Equal(1, r.SkippedOverride);
            Assert.Equal(DailyStatus.Present, db.AttendanceDaySummaries.AsNoTracking().Single(s => s.EmployeeId == 101 && s.Date == Day(5)).Status);
            Assert.Equal(DailyStatus.Leave, db.AttendanceDaySummaries.AsNoTracking().Single(s => s.EmployeeId == 101 && s.Date == Day(4)).Status);
        }

        [Fact]
        public async Task Finalize_OnlyChosenStaff_LeavesEveryoneElseUntouched()
        {
            using var db = NewDb();
            var (svc, _) = Svc(db);
            var r = await svc.FinalizeMonthAsync(Admin, Y, M, new FinalizeMonthDto { EmployeeIds = new List<int> { 101 } });
            Assert.Equal(31, r.Written);
            Assert.All(db.AttendanceDaySummaries, s => Assert.Equal(101, s.EmployeeId));
            Assert.Equal("INVALID_EMPLOYEES", (await Refused(() => svc.FinalizeMonthAsync(Admin, Y, M, new FinalizeMonthDto { EmployeeIds = new List<int> { 201 } }))).Code);
        }

        // ------------------------------------------------------------------ employment data

        [Fact]
        public async Task MissingJoiningDate_IsShownUnresolved_NeverSavedAsAbsent_AndBlocksTheLock()
        {
            using var db = NewDb(noJoiningDate: true);
            var (svc, _) = Svc(db);
            await svc.FinalizeMonthAsync(Admin, Y, M, new FinalizeMonthDto());
            Assert.DoesNotContain(db.AttendanceDaySummaries, s => s.EmployeeId == 103); // not even weekly offs: employment window unknown
            Assert.Null(db.EmployeeProfiles.Single(p => p.EmployeeId == 103).JoiningDate); // never filled in
            var o = await svc.GetMonthAsync(Admin, Y, M, new MonthFilter());
            var row = o.Rows.Single(r => r.EmployeeId == 103);
            Assert.Equal(MonthIssueCodes.NoJoiningDate, row.Issue);
            Assert.Equal(23, row.Figures.NoRecordDays); // working days: undecided
            Assert.Equal(8, row.Figures.WeeklyOffDays); // weekly offs keep their status but are unpaid and undecided
            Assert.Equal(23, row.Figures.ScheduledDays);
            Assert.Equal(0m, row.Figures.PayableDays);
            Assert.False(o.Checks.Single(c => c.Code == LockCheckCodes.EmploymentResolved).Ok);
            Assert.Equal("LOCK_PRECONDITIONS", (await Refused(() => svc.LockMonthAsync(Admin, Y, M))).Code);
            Assert.Single((await svc.GetMonthAsync(Admin, Y, M, new MonthFilter(Status: "Unresolved"))).Rows);
        }

        [Fact]
        public async Task InactiveWithoutExitDate_WithAttendance_IsListed_AndBlocksTheLock()
        {
            using var db = NewDb(inactive: true);
            var (svc, _) = Svc(db);
            var o = await svc.GetMonthAsync(Admin, Y, M, new MonthFilter());
            Assert.Equal(MonthIssueCodes.InactiveWithoutExitDate, o.Rows.Single(r => r.EmployeeId == 104).Issue);
            Assert.False(o.Checks.Single(c => c.Code == LockCheckCodes.EmploymentResolved).Ok);
        }

        // ------------------------------------------------------------------ lock

        [Fact]
        public async Task Lock_IsForTheInstituteAdminOnly()
        {
            var (_, svc, _) = await ReadyToLockAsync();
            Assert.Equal(403, (await Refused(() => svc.LockMonthAsync(Hr, Y, M))).StatusCode);
            Assert.False((await svc.GetMonthAsync(Hr, Y, M, new MonthFilter())).CanLock);
            Assert.True((await svc.GetMonthAsync(Admin, Y, M, new MonthFilter())).CanLock);
        }

        [Fact]
        public async Task Lock_ListsEveryUnmetPrecondition()
        {
            using var db = NewDb();
            Punch(db, 101, Day(4), (9, 30));
            var (svc, _) = Svc(db, On(Day(20), 12, 0));
            var o = await svc.GetMonthAsync(Admin, Y, M, new MonthFilter());
            Assert.Equal(MonthStates.Open, o.State);
            Assert.False(o.CanFinalize);
            var failing = o.Checks.Where(c => !c.Ok).Select(c => c.Code).ToList();
            Assert.Contains(LockCheckCodes.MonthEnded, failing);
            Assert.Contains(LockCheckCodes.AllDaysSaved, failing);

            var (after, _) = Svc(db);
            await after.FinalizeMonthAsync(Admin, Y, M, new FinalizeMonthDto());
            var o2 = await after.GetMonthAsync(Admin, Y, M, new MonthFilter());
            Assert.Equal(MonthStates.Closed, o2.State);
            Assert.Equal(new[] { LockCheckCodes.NoIncomplete }, o2.Checks.Where(c => !c.Ok).Select(c => c.Code));
            var ex = await Refused(() => after.LockMonthAsync(Admin, Y, M));
            Assert.Equal(409, ex.StatusCode);
            Assert.Contains("incomplete", ex.Message);
            Assert.Empty(db.AttendanceMonthLocks);
            Assert.Empty(db.AttendanceMonthStatements);
        }

        [Fact]
        public async Task Lock_SavesOneSnapshotPerStaffMember_TheLockAndAnEvent_Atomically()
        {
            var (db, svc, _) = await ReadyToLockAsync();
            var live = await svc.GetStatementAsync(Admin, 101, Y, M);
            var o = await svc.LockMonthAsync(Admin, Y, M);
            Assert.Equal(MonthStates.Locked, o.State);
            Assert.Equal(1, o.Version);
            Assert.True(o.CanUnlock);
            Assert.Single(db.AttendanceMonthLocks);
            var snaps = db.AttendanceMonthStatements.ToList();
            Assert.Equal(new[] { 101, 106, 107, 108 }, snaps.Select(s => s.EmployeeId).OrderBy(x => x));
            Assert.All(snaps, s => Assert.True(s.ActiveKey == true && s.Version == 1 && s.DayHash.Length == 64));
            var asha = snaps.Single(s => s.EmployeeId == 101);
            Assert.Equal(live.Figures.PayableDays, asha.PayableDays);
            Assert.Contains("\"days\":[", asha.StatementJson);   // day-by-day breakdown saved
            Assert.Contains("\"latesPerHalfDay\"", asha.PolicyJson);
            Assert.Equal(80, snaps.Single(s => s.EmployeeId == 107).CreditedTeachingMinutes);
            var ev = Assert.Single(db.AttendanceMonthEvents.Where(e => e.Event == AttendanceMonthEventTypes.Lock));
            Assert.Equal((1, "OrganizationAdmin"), (ev.SnapshotVersion!.Value, ev.ActorRole));

            var locked = await svc.GetStatementAsync(Hr, 101, Y, M);
            Assert.True(locked.IsLocked);
            Assert.False(locked.IsProvisional);
            Assert.Equal(1, locked.Version);
            Assert.Equal(live.Figures.PayableDays, locked.Figures.PayableDays);
            Assert.Equal(AttendanceSummaryService.HashDays(locked.Days), asha.DayHash);
            Assert.Empty(locked.ChangedAfterLock);
            var again = await Refused(() => svc.LockMonthAsync(Admin, Y, M));
            Assert.Equal("LOCK_PRECONDITIONS", again.Code);
            Assert.Contains("already locked", again.Message);
            Assert.Single(db.AttendanceMonthLocks);
            Assert.Equal(4, db.AttendanceMonthStatements.Count());
        }

        [Fact]
        public async Task LockedStatement_ShowsTheSnapshot_NotTodaysPolicy()
        {
            var (db, svc, _) = await ReadyToLockAsync();
            await svc.LockMonthAsync(Admin, Y, M);
            var before = (await svc.GetStatementAsync(Admin, 101, Y, M)).Figures.PayableDays;
            var policy = db.AttendancePolicies.Single();
            policy.LatesPerHalfDay = 1;
            policy.WeeklyOffPaid = false;
            db.SaveChanges();
            var after = await svc.GetStatementAsync(Admin, 101, Y, M);
            Assert.Equal(before, after.Figures.PayableDays);
            Assert.Null(after.Policy.LatesPerHalfDay);
        }

        [Fact]
        public async Task ChangesAfterTheLock_AreShown_ButNeverAlterTheSavedStatement()
        {
            var (db, svc, _) = await ReadyToLockAsync();
            await svc.LockMonthAsync(Admin, Y, M);
            var saved = (await svc.GetStatementAsync(Admin, 101, Y, M)).Figures.PayableDays;
            db.LeaveRequests.Add(new LeaveRequest { OrganizationId = Org, EmployeeId = 101, LeaveType = "Casual", StartDate = Day(10), EndDate = Day(10), Status = LeaveRequestStatus.Approved, AppliedOn = DateTime.UtcNow });
            db.SaveChanges();
            var s = await svc.GetStatementAsync(Admin, 101, Y, M);
            var drift = Assert.Single(s.ChangedAfterLock);
            Assert.Equal("2027-03-10", drift.Date);
            Assert.Equal("Absent (0)", drift.Locked);
            Assert.Equal("Leave (1)", drift.Now);
            Assert.Equal(saved, s.Figures.PayableDays);
            Assert.True((await svc.GetMonthAsync(Admin, Y, M, new MonthFilter())).Rows.Single(r => r.EmployeeId == 101).ChangedAfterLock);
            Assert.Empty((await svc.GetMyStatementAsync(Org, 101, Y, M)).ChangedAfterLock); // staff see only the lock
        }

        [Fact]
        public async Task LockedMonth_RefusesOverrides_Recompute_AndFinalize()
        {
            var (db, svc, _) = await ReadyToLockAsync();
            await svc.LockMonthAsync(Admin, Y, M);
            var row = db.AttendanceDaySummaries.First(s => s.EmployeeId == 101 && s.Date == Day(10));
            Assert.Equal("MONTH_LOCKED", (await Refused(() => svc.OverrideAsync(Hr, row.AttendanceDaySummaryId, new OverrideDayDto { Status = "Present", Reason = "xyz" }))).Code);
            Assert.Equal("MONTH_LOCKED", (await Refused(() => svc.FinalizeMonthAsync(Admin, Y, M, new FinalizeMonthDto()))).Code);
            var r = await svc.RecomputeAsync(Admin, new RecomputeDaysDto { From = "2027-03-01", To = "2027-03-31" });
            Assert.Equal(0, r.Written);
            Assert.True(r.SkippedLockedMonth > 0);
        }

        // ------------------------------------------------------------------ unlock

        [Fact]
        public async Task Unlock_AdminOnly_WithAReason_SupersedesSnapshots_AndRelockWritesVersion2()
        {
            var (db, svc, _) = await ReadyToLockAsync();
            await svc.LockMonthAsync(Admin, Y, M);
            Assert.Equal(403, (await Refused(() => svc.UnlockMonthAsync(Hr, Y, M, new UnlockMonthDto { Reason = "Fix a day" }))).StatusCode);
            Assert.Equal("VALIDATION_FAILED", (await Refused(() => svc.UnlockMonthAsync(Admin, Y, M, new UnlockMonthDto { Reason = "  " }))).Code);
            Assert.Single(db.AttendanceMonthLocks);

            var o = await svc.UnlockMonthAsync(Admin, Y, M, new UnlockMonthDto { Reason = "Late leave approval for Asha" });
            Assert.Equal(MonthStates.Closed, o.State);
            Assert.Empty(db.AttendanceMonthLocks);
            Assert.All(db.AttendanceMonthStatements.AsNoTracking(), s => Assert.True(s.ActiveKey == null && s.SupersededAtUtc != null && s.SupersededBy == "OrganizationAdmin:1"));

            var row = db.AttendanceDaySummaries.First(s => s.EmployeeId == 101 && s.Date == Day(10));
            await svc.OverrideAsync(Hr, row.AttendanceDaySummaryId, new OverrideDayDto { Status = DailyStatus.Leave, Reason = "Late leave approval" });
            await svc.LockMonthAsync(Admin, Y, M);
            var all = db.AttendanceMonthStatements.AsNoTracking().Where(s => s.EmployeeId == 101).OrderBy(s => s.Version).ToList();
            Assert.Equal(new[] { 1, 2 }, all.Select(s => s.Version));
            Assert.Equal(new bool?[] { null, true }, all.Select(s => s.ActiveKey));
            Assert.Equal(all[0].PayableDays + 1, all[1].PayableDays);

            var history = await svc.GetHistoryAsync(Hr, Y, M);
            Assert.Equal(new[] { "Lock", "Unlock", "Lock", "Finalize" }, history.Select(h => h.Event));
            var unlock = history.Single(h => h.Event == "Unlock");
            Assert.Equal(("Late leave approval for Asha", 1), (unlock.Reason, unlock.SnapshotVersion!.Value));
        }

        [Fact]
        public async Task Unlock_WhenNotLocked_IsAConflict()
        {
            var (_, svc, _) = await ReadyToLockAsync();
            Assert.Equal("NOT_LOCKED", (await Refused(() => svc.UnlockMonthAsync(Admin, Y, M, new UnlockMonthDto { Reason = "No reason" }))).Code);
        }

        // ------------------------------------------------------------------ access and isolation

        [Fact]
        public async Task MentorsCannotReadOrChangeInstituteStatements()
        {
            using var db = NewDb();
            var (svc, _) = Svc(db);
            Assert.Equal(403, (await Refused(() => svc.GetMonthAsync(MentorActor, Y, M, new MonthFilter()))).StatusCode);
            Assert.Equal(403, (await Refused(() => svc.GetStatementAsync(MentorActor, 101, Y, M))).StatusCode);
            Assert.Equal(403, (await Refused(() => svc.FinalizeMonthAsync(MentorActor, Y, M, new FinalizeMonthDto()))).StatusCode);
            Assert.Equal(403, (await Refused(() => svc.GetHistoryAsync(MentorActor, Y, M))).StatusCode);
            Assert.Equal(403, (await Refused(() => svc.ExportAsync(MentorActor, Y, M, new MonthFilter()))).StatusCode);
            Assert.Empty(db.AttendanceDaySummaries);
        }

        [Fact]
        public async Task AnotherInstitutesStaff_IsNotFound_AndNeverListed()
        {
            using var db = NewDb();
            var (svc, _) = Svc(db);
            Assert.Equal(404, (await Refused(() => svc.GetStatementAsync(Admin, 201, Y, M))).StatusCode);
            Assert.DoesNotContain((await svc.GetMonthAsync(Admin, Y, M, new MonthFilter())).Rows, r => r.EmployeeId == 201);
        }

        [Fact]
        public async Task OwnStatement_IsAvailableToTheStaffMember()
        {
            using var db = NewDb();
            Teaching(db);
            var (svc, _) = Svc(db);
            var s = await svc.GetMyStatementAsync(Org, 107, Y, M);
            Assert.Equal(107, s.EmployeeId);
            Assert.Equal(80, s.Teaching!.CreditedMinutes);
        }

        [Fact]
        public void Endpoints_UseTheStaffRule_AndTheAttendancePermission()
        {
            var type = typeof(MonthlyAttendanceController);
            Assert.Equal("api/hr/attendance/month", type.GetCustomAttribute<RouteAttribute>()!.Template);
            Assert.NotNull(type.GetCustomAttribute<AuthorizeAttribute>());
            Assert.NotNull(type.GetCustomAttribute<StaffAttendanceAccessAttribute>());
            var expected = new Dictionary<string, string>
            {
                [nameof(MonthlyAttendanceController.GetMonth)] = "View", [nameof(MonthlyAttendanceController.GetStatement)] = "View",
                [nameof(MonthlyAttendanceController.Export)] = "View", [nameof(MonthlyAttendanceController.History)] = "View",
                [nameof(MonthlyAttendanceController.Finalize)] = "Edit", [nameof(MonthlyAttendanceController.Lock)] = "Edit",
                [nameof(MonthlyAttendanceController.Unlock)] = "Edit",
            };
            var actions = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>().Any()).ToList();
            Assert.Equal(expected.Count, actions.Count);
            foreach (var a in actions)
                Assert.Equal($"Permission:Attendance:{expected[a.Name]}", Assert.Single(a.GetCustomAttributes<HasPermissionAttribute>()).Policy);
            var my = typeof(EmployeeAttendanceController).GetMethod(nameof(EmployeeAttendanceController.MyMonth))!;
            Assert.Equal("Employee,Mentor,HR", my.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        }

        // ------------------------------------------------------------------ CSV and filters

        [Fact]
        public async Task Csv_NeutralizesFormulas_FollowsFilters_AndIsAudited()
        {
            using var db = NewDb();
            db.Employees.Single(e => e.EmployeeId == 101).FirstName = "=HYPERLINK(\"x\")";
            db.SaveChanges();
            var (svc, _) = Svc(db);
            var csv = Encoding.UTF8.GetString(await svc.ExportAsync(Hr, Y, M, new MonthFilter(Role: "Mentor")));
            Assert.Contains("\"'=HYPERLINK(\"\"x\"\") T\"", csv);
            Assert.DoesNotContain("Hari", csv); // HR filtered out
            Assert.Equal(AttendanceMonthEventTypes.Export, Assert.Single(db.AttendanceMonthEvents).Event);
            Assert.Equal("'-1", AttendanceSummaryService.CsvCell("-1"));
            Assert.Equal("'@x", AttendanceSummaryService.CsvCell("@x"));
            Assert.Equal("plain", AttendanceSummaryService.CsvCell("plain"));
        }

        [Fact]
        public async Task Filters_SearchRoleAndStatus()
        {
            using var db = NewDb();
            AshaMonth(db);
            var (svc, _) = Svc(db);
            Assert.Equal(new[] { 106 }, (await svc.GetMonthAsync(Admin, Y, M, new MonthFilter(Role: "HR"))).Rows.Select(r => r.EmployeeId));
            Assert.Equal(new[] { 101 }, (await svc.GetMonthAsync(Admin, Y, M, new MonthFilter(Search: "ash"))).Rows.Select(r => r.EmployeeId));
            var o = await svc.GetMonthAsync(Admin, Y, M, new MonthFilter(Shift: "General"));
            Assert.Contains(o.Rows, r => r.EmployeeId == 101);
            Assert.Equal(o.Rows.Sum(r => r.Figures.PayableDays), o.Totals.PayableDays);
            Assert.Equal("INVALID_STATUS", (await Refused(() => svc.GetMonthAsync(Admin, Y, M, new MonthFilter(Status: "nope")))).Code);
            Assert.Equal("INVALID_MONTH", (await Refused(() => svc.GetMonthAsync(Admin, Y, 13, new MonthFilter()))).Code);
        }

        // ------------------------------------------------------------------ lock guards on raw attendance and teaching reviews

        private static HttpContext Http(ApplicationDbContext db, ClaimsPrincipal user)
        {
            var services = new ServiceCollection();
            services.AddSingleton(db);
            services.AddScoped<IStaffAttendanceAccess>(sp => new StaffAttendanceAccess(sp.GetRequiredService<ApplicationDbContext>()));
            return new DefaultHttpContext { User = user, RequestServices = services.BuildServiceProvider() };
        }

        private static async Task<HttpContext> AuthorizedAsync(ApplicationDbContext db, ClaimsPrincipal user)
        {
            var http = Http(db, user);
            var ctx = new AuthorizationFilterContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>());
            await new StaffAttendanceAccessAttribute().OnAuthorizationAsync(ctx);
            Assert.Null(ctx.Result);
            return http;
        }

        private static ClaimsPrincipal Token(int subject, string role) => new(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, subject.ToString()), new Claim(ClaimTypes.Role, role), new Claim("OrganizationId", Org.ToString()),
        }, "test"));

        private sealed class Tenant : ITenantContext
        {
            public int OrganizationId { get; init; }
        }

        [Fact]
        public async Task HrRawMarkAndUpdate_InsideALockedMonth_Are409_AndChangeNothing()
        {
            var (db, svc, _) = await ReadyToLockAsync();
            await svc.LockMonthAsync(Admin, Y, M);
            var http = await AuthorizedAsync(db, Token(Org, "OrganizationAdmin"));
            var controller = new HrAttendanceController(new HrAttendanceService(db, new Tenant { OrganizationId = Org }, new DateTimeService()))
            {
                ControllerContext = new ControllerContext { HttpContext = http },
            };
            var before = db.EmployeeAttendances.AsNoTracking().Select(a => new { a.EmployeeAttendanceId, a.Status, a.CheckIn, a.CheckOut }).ToList();

            var mark = Assert.IsType<ObjectResult>(await controller.MarkAttendance(new HrMarkAttendanceDto { Reason = "Test change", EmployeeId = "EMP-101", Date = Day(10), Status = "PRESENT", CheckIn = "09:30", CheckOut = "18:30" }));
            Assert.Equal(409, mark.StatusCode);
            var existing = db.EmployeeAttendances.First(a => a.EmployeeId == 101);
            var update = Assert.IsType<ObjectResult>(await controller.UpdateAttendance(existing.EmployeeAttendanceId, new HrUpdateAttendanceDto { Reason = "Test change", Status = "ABSENT" }));
            Assert.Equal(409, update.StatusCode);
            Assert.Contains("MONTH_LOCKED", System.Text.Json.JsonSerializer.Serialize(update.Value));
            Assert.Equal(System.Text.Json.JsonSerializer.Serialize(before),
                System.Text.Json.JsonSerializer.Serialize(db.EmployeeAttendances.AsNoTracking().Select(a => new { a.EmployeeAttendanceId, a.Status, a.CheckIn, a.CheckOut }).ToList()));
        }

        [Fact]
        public async Task HrRawMark_InAnOpenMonth_StillWorks()
        {
            var (db, svc, _) = await ReadyToLockAsync();
            await svc.LockMonthAsync(Admin, Y, M);
            var http = await AuthorizedAsync(db, Token(Org, "OrganizationAdmin"));
            var controller = new HrAttendanceController(new HrAttendanceService(db, new Tenant { OrganizationId = Org }, new DateTimeService()))
            {
                ControllerContext = new ControllerContext { HttpContext = http },
            };
            var result = await controller.MarkAttendance(new HrMarkAttendanceDto { Reason = "Test change", EmployeeId = "EMP-101", Date = new DateOnly(2027, 4, 1), Status = "PRESENT", CheckIn = "09:30", CheckOut = "18:30" });
            Assert.IsType<CreatedAtActionResult>(result);
        }

        [Fact]
        public async Task HrRawMarkAndUpdate_NeedAReason_AndAreKeptInTheChangeLog()
        {
            var (db, svc, _) = await ReadyToLockAsync();
            await svc.LockMonthAsync(Admin, Y, M);
            var http = await AuthorizedAsync(db, Token(Org, "OrganizationAdmin"));
            var controller = new HrAttendanceController(new HrAttendanceService(db, new Tenant { OrganizationId = Org }, new DateTimeService()))
            {
                ControllerContext = new ControllerContext { HttpContext = http },
            };
            var day = new DateOnly(2027, 4, 1);

            var noReason = await Assert.ThrowsAsync<StaffAttendanceException>(() => controller.MarkAttendance(
                new HrMarkAttendanceDto { Reason = " x ", EmployeeId = "EMP-101", Date = day, Status = "PRESENT", CheckIn = "09:30", CheckOut = "18:30" }));
            Assert.Equal("REASON_REQUIRED", noReason.Code);
            Assert.False(db.EmployeeAttendances.Any(a => a.EmployeeId == 101 && a.AttendanceDate == day));
            Assert.Empty(db.AttendanceChangeLogs);

            Assert.IsType<CreatedAtActionResult>(await controller.MarkAttendance(
                new HrMarkAttendanceDto { Reason = "Biometric was down", EmployeeId = "EMP-101", Date = day, Status = "PRESENT", CheckIn = "09:30", CheckOut = "18:30" }));
            var row = db.EmployeeAttendances.AsNoTracking().Single(a => a.EmployeeId == 101 && a.AttendanceDate == day);
            var mark = Assert.Single(db.AttendanceChangeLogs.AsNoTracking());
            Assert.Equal(AttendanceChangeSources.HrMark, mark.Source);
            Assert.Equal("Biometric was down", mark.Reason);
            Assert.Equal(101, mark.EmployeeId);
            Assert.Contains("\"checkIn\":null", mark.BeforeJson);
            Assert.Contains("09:30", mark.AfterJson);

            await Assert.ThrowsAsync<StaffAttendanceException>(() => controller.UpdateAttendance(row.EmployeeAttendanceId,
                new HrUpdateAttendanceDto { Status = "LATE", CheckIn = "10:15", CheckOut = "18:30" }));
            Assert.Equal(row.CheckIn, db.EmployeeAttendances.AsNoTracking().Single(a => a.EmployeeAttendanceId == row.EmployeeAttendanceId).CheckIn);

            Assert.IsType<OkObjectResult>(await controller.UpdateAttendance(row.EmployeeAttendanceId,
                new HrUpdateAttendanceDto { Reason = "Came late, confirmed", Status = "LATE", CheckIn = "10:15", CheckOut = "18:30" }));
            var edit = db.AttendanceChangeLogs.AsNoTracking().OrderBy(l => l.AttendanceChangeLogId).Last();
            Assert.Equal(AttendanceChangeSources.HrEdit, edit.Source);
            Assert.Equal("Came late, confirmed", edit.Reason);
            Assert.Contains("09:30", edit.BeforeJson);
            Assert.Contains("10:15", edit.AfterJson);
            Assert.StartsWith("OrganizationAdmin:", edit.Actor);
        }

        public class RecordingService : DispatchProxy
        {
            public List<string> Calls { get; } = new();
            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                Calls.Add(targetMethod!.Name);
                return Task.CompletedTask;
            }
        }

        private sealed class NoActors : TalentSphereAPI.Services.ModuleProgress.IProgressActorResolver
        {
            public Task<TalentSphereAPI.Services.ModuleProgress.ProgressActor> ResolveAsync(ClaimsPrincipal user, CancellationToken ct = default) =>
                Task.FromResult<TalentSphereAPI.Services.ModuleProgress.ProgressActor>(null!);
        }

        [Fact]
        public async Task TeachingReview_InsideALockedMonth_Is409_AndTheDecisionIsNeverMade()
        {
            var (db, svc, _) = await ReadyToLockAsync();
            await svc.LockMonthAsync(Admin, Y, M);
            var session = db.ClassSessions.First();
            var http = await AuthorizedAsync(db, Token(Org, "OrganizationAdmin"));
            var service = DispatchProxy.Create<ITeachingReviewService, RecordingService>();
            var controller = new TeachingReviewController(new NoActors(), service, new TeachingReviewSubjects(db))
            {
                ControllerContext = new ControllerContext { HttpContext = http },
            };
            var result = Assert.IsType<ObjectResult>(await controller.ReviewSession(session.ClassSessionId, new ReviewDecisionDto { Approve = false, Note = "n" }));
            Assert.Equal(409, result.StatusCode);
            Assert.Empty(((RecordingService)(object)service).Calls);
        }

        // ------------------------------------------------------------------ the month gate

        [Fact]
        public async Task Gate_SerializesWritersAndTheLock_ForTheSameMonth_Only()
        {
            using var db = NewDb();
            var gate = new AttendanceMonthGate(db);
            var org = 900 + Random.Shared.Next(1000); // its own lock names
            var first = await gate.EnterAsync(org, new[] { D1 });
            var second = gate.EnterAsync(org, new[] { Day(15) });
            var otherMonth = await gate.EnterAsync(org, new[] { new DateOnly(2027, 4, 1) }); // not blocked
            await Task.Delay(100);
            Assert.False(second.IsCompleted);
            await first.DisposeAsync();
            await (await second.WaitAsync(TimeSpan.FromSeconds(5))).DisposeAsync();
            await otherMonth.DisposeAsync();
        }

        [Fact]
        public void Models_KeepOneActiveSnapshot_AndAnAppendOnlyAuditTable()
        {
            using var db = NewDb();
            var e = db.Model.FindEntityType(typeof(AttendanceMonthStatement))!;
            Assert.Contains(e.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "OrganizationId", "EmployeeId", "Year", "Month", "ActiveKey" }));
            Assert.Contains(e.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "OrganizationId", "EmployeeId", "Year", "Month", "Version" }));
            var source = File.ReadAllText(Path.Combine(FindRepo(), "backend", "Services", "StaffAttendance", "AttendanceSummaryService.Month.cs"));
            Assert.DoesNotContain("AttendanceMonthEvents.Remove", source);
            Assert.DoesNotContain("AttendanceMonthEvents.Update", source);
        }

        private static string FindRepo()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "backend", "Services"))) dir = dir.Parent;
            return dir?.FullName ?? throw new DirectoryNotFoundException("repo root");
        }
    }
}
