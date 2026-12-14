using System.Reflection;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.StaffAttendance;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// HRMS Phase 1, Step 5: daily processing (finalizer and recompute), the daily board, the incomplete queue, HR
    /// overrides and staff day statuses. Dates are fixed in March 2027 (1 March is a Monday); the clock is faked.
    /// Shift 09:30–18:30, 60 min break, grace 10, half day 240, full day 420; missed-check-out grace 120 → cut-off 20:30.
    /// </summary>
    public class HrmsPhase1DailyProcessingTests
    {
        private const int Org = 1;
        private const int OtherOrg = 2;
        private static readonly DateOnly Mon = new(2027, 3, 1);
        private static readonly OrganizationActor Admin = new(Org, "OrganizationAdmin:1", true);
        private static readonly OrganizationActor Hr = new(Org, "User:50", false, 50);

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
        /// 101 Asha (joined), 102 Bala (joined), 103 Chitra (no joining date), 104 Dev (resigned, no exit date),
        /// 105 Esha (exit date Mon), 106 HR user herself (user 50), 201 in another institute.
        /// </summary>
        private static ApplicationDbContext NewDb(DateOnly? processingFrom = null, bool policy = true)
        {
            var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase("hrms-p1-daily-" + Guid.NewGuid()).Options);
            db.Users.Add(new User { UserId = 50, OrganizationId = Org, FirstName = "Hari", LastName = "R", Email = "hr@t", Phone = "9", Role = UserRole.HR, PasswordHash = "x" });
            Emp(db, 101, Org, "Asha", joined: true, dept: 7);
            Emp(db, 102, Org, "Bala", joined: true);
            Emp(db, 103, Org, "Chitra", joined: false);
            Emp(db, 104, Org, "Dev", joined: true, status: "RESIGNED");
            Emp(db, 105, Org, "Esha", joined: true, exit: Mon);
            Emp(db, 106, Org, "Hari", joined: true, userId: 50);
            Emp(db, 201, OtherOrg, "Other", joined: true);
            db.Departments.Add(new Department { DepartmentId = 7, OrganizationId = Org, Name = "Training" });
            db.Shifts.Add(new Shift { ShiftId = 1, OrganizationId = Org, Name = "General", StartTime = new TimeOnly(9, 30), EndTime = new TimeOnly(18, 30), BreakMinutes = 60, IsDefault = true, IsActive = true });
            db.Shifts.Add(new Shift { ShiftId = 2, OrganizationId = Org, Name = "Morning", StartTime = new TimeOnly(7, 0), EndTime = new TimeOnly(15, 0), BreakMinutes = 60, IsActive = true });
            db.Shifts.Add(new Shift { ShiftId = 9, OrganizationId = OtherOrg, Name = "Other", StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0), IsDefault = true, IsActive = true });
            db.WeeklyOffPolicies.Add(new WeeklyOffPolicy { OrganizationId = Org, Name = "weekoff", PatternJson = "[{\"day\":\"Saturday\"},{\"day\":\"Sunday\"}]", IsDefault = true, IsActive = true });
            if (policy) db.AttendancePolicies.Add(new AttendancePolicy { OrganizationId = Org, DailyProcessingFrom = processingFrom });
            db.SaveChanges();
            return db;
        }

        private static void Emp(ApplicationDbContext db, int id, int org, string name, bool joined, int? dept = null, string status = "Active", DateOnly? exit = null, int? userId = null)
        {
            db.Employees.Add(new Employee { EmployeeId = id, OrganizationId = org, UserId = userId, FirstName = name, LastName = "T", Email = $"{id}@t", Phone = "9", Role = "Mentor", Status = status, ExitDate = exit });
            db.EmployeeProfiles.Add(new Models.EmployeeProfile.EmployeeProfile
            {
                OrganizationId = org, EmployeeId = id, EmployeeCode = $"E{id}", DepartmentId = dept,
                JoiningDate = joined ? new DateTime(2026, 1, 1) : null,
            });
        }

        private static void Punch(ApplicationDbContext db, int emp, DateOnly d, (int, int)? @in, (int, int)? @out = null, string status = "PRESENT", int? shiftId = null, int org = Org)
        {
            db.EmployeeAttendances.Add(new EmployeeAttendance
            {
                OrganizationId = org, EmployeeId = emp, AttendanceDate = d, Status = status, ShiftId = shiftId,
                CheckIn = @in is var (ih, im) ? On(d, ih, im) : null,
                CheckOut = @out is var (oh, om) ? On(d, oh, om) : null,
            });
            db.SaveChanges();
        }

        private static void Leave(ApplicationDbContext db, int emp, DateOnly from, DateOnly to, string type = "Casual", LeaveRequestStatus status = LeaveRequestStatus.Approved)
        {
            db.LeaveRequests.Add(new LeaveRequest { OrganizationId = Org, EmployeeId = emp, LeaveType = type, StartDate = from, EndDate = to, Status = status, AppliedOn = DateTime.UtcNow });
            db.SaveChanges();
        }

        private static (AttendanceSummaryService Svc, FakeClock Clock) Svc(ApplicationDbContext db, DateTime now)
        {
            var clock = new FakeClock(now);
            return (new AttendanceSummaryService(db, new WorkCalendarService(db), clock), clock);
        }

        private static AttendanceDaySummary Stored(ApplicationDbContext db, int emp, DateOnly d) =>
            db.AttendanceDaySummaries.AsNoTracking().Single(s => s.EmployeeId == emp && s.Date == d);

        private static RecomputeDaysDto Range(DateOnly from, DateOnly to, params int[] ids) =>
            new() { From = from.ToString("yyyy-MM-dd"), To = to.ToString("yyyy-MM-dd"), EmployeeIds = ids.Length == 0 ? null : ids.ToList() };

        private static async Task<StaffAttendanceException> Refused(Func<Task> act) => await Assert.ThrowsAsync<StaffAttendanceException>(act);

        // ------------------------------------------------------------------ switch and cut-off

        [Fact]
        public async Task Finalizer_Off_WithoutPolicyOrStartDate_StoresNothing()
        {
            foreach (var db in new[] { NewDb(policy: false), NewDb(processingFrom: null) })
            {
                var (svc, _) = Svc(db, On(Mon.AddDays(3), 23, 0));
                var r = await svc.FinalizeDueAsync();
                Assert.Equal(0, r.Written);
                Assert.Empty(db.AttendanceDaySummaries);
            }
        }

        [Fact]
        public async Task Finalizer_FutureStartDate_StoresNothing()
        {
            var db = NewDb(processingFrom: Mon.AddDays(1));
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            Assert.Equal(0, (await svc.FinalizeDueAsync()).Written);
        }

        [Theory]
        [InlineData(20, 29, false)]
        [InlineData(20, 30, true)]
        [InlineData(23, 59, true)]
        public async Task CutOff_IsShiftEndPlusGrace(int h, int m, bool stored)
        {
            var db = NewDb(processingFrom: Mon);
            Punch(db, 101, Mon, (9, 25), null);
            var (svc, _) = Svc(db, On(Mon, h, m));
            await svc.FinalizeDueAsync();
            Assert.Equal(stored, db.AttendanceDaySummaries.Any(s => s.EmployeeId == 101 && s.Date == Mon));
            if (stored) Assert.Equal(DailyStatus.Incomplete, Stored(db, 101, Mon).Status);
        }

        [Fact]
        public void CutOff_UsesPolicyGrace_AndEndOfDayWithoutShift()
        {
            var rule = new ShiftRule(1, new TimeOnly(9, 30), new TimeOnly(18, 30), 60, 10, 10, 240, 420, false);
            Assert.Equal(On(Mon, 19, 0), AttendanceSummaryService.CutOff(Mon, rule, 30));
            Assert.Equal(Mon.AddDays(1).ToDateTime(new TimeOnly(2, 0)), AttendanceSummaryService.CutOff(Mon, null, 120));
        }

        // ------------------------------------------------------------------ statuses

        [Fact]
        public async Task Finalizer_StoresEveryStatus()
        {
            var db = NewDb(processingFrom: Mon);
            var tue = Mon.AddDays(1);
            Punch(db, 101, Mon, (9, 30), (18, 30));       // Present
            Punch(db, 102, Mon, (9, 41), (18, 45));       // Late by 11 (grace 10)
            Punch(db, 106, Mon, (9, 20), null);           // Incomplete
            Leave(db, 101, tue, tue);                     // Leave
            Punch(db, 102, tue, (9, 30), (12, 0));        // 90 min worked → below half day → Absent
            db.Holidays.Add(new Holiday { OrganizationId = Org, Date = Mon.AddDays(2), Name = "Festival", IsActive = true });
            db.SaveChanges();

            var (svc, _) = Svc(db, On(Mon.AddDays(6), 23, 0)); // Sunday night: Mon–Sun closed
            await svc.FinalizeDueAsync();

            Assert.Equal(DailyStatus.Present, Stored(db, 101, Mon).Status);
            var late = Stored(db, 102, Mon);
            Assert.Equal((DailyStatus.Late, true, 11, 1m), (late.Status, late.IsLate, late.LateMinutes, late.PayableFraction));
            var inc = Stored(db, 106, Mon);
            Assert.Equal((DailyStatus.Incomplete, 0m), (inc.Status, inc.PayableFraction));
            Assert.Equal((DailyStatus.Leave, 1m), (Stored(db, 101, tue).Status, Stored(db, 101, tue).PayableFraction));
            Assert.Equal(DailyStatus.Absent, Stored(db, 102, tue).Status);
            Assert.Equal(DailyStatus.Absent, Stored(db, 106, tue).Status);       // joined, no punch
            Assert.Equal(DailyStatus.Holiday, Stored(db, 101, Mon.AddDays(2)).Status);
            Assert.Equal(DailyStatus.WeeklyOff, Stored(db, 101, Mon.AddDays(5)).Status);
            Assert.Equal(DailyStatus.WeeklyOff, Stored(db, 101, Mon.AddDays(6)).Status);
            Assert.Equal(DailyStatus.NotEmployed, Stored(db, 105, tue).Status);  // exit date Monday
            Assert.All(db.AttendanceDaySummaries, s => Assert.True(s.IsFinal && s.Source == AttendanceSummarySources.Rule && s.RuleVersion == AttendanceRuleEngine.RuleVersion));
            // The raw records are never written.
            Assert.Equal(4, db.EmployeeAttendances.Count());
            Assert.Null(db.EmployeeAttendances.Single(a => a.EmployeeId == 106).CheckOut);
        }

        [Fact]
        public async Task ResignedWithoutExitDate_AndOtherInstitute_AreNotProcessed()
        {
            var db = NewDb(processingFrom: Mon);
            db.AttendancePolicies.Add(new AttendancePolicy { OrganizationId = OtherOrg });
            db.SaveChanges();
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            await svc.FinalizeDueAsync();
            Assert.DoesNotContain(db.AttendanceDaySummaries, s => s.EmployeeId == 104 || s.EmployeeId == 201);
        }

        [Fact]
        public async Task WeeklyOffWithPunch_IsWeeklyOff_FlaggedWorked()
        {
            var db = NewDb(processingFrom: Mon);
            var sat = Mon.AddDays(5);
            Punch(db, 101, sat, (10, 0), (14, 0));
            var (svc, _) = Svc(db, On(sat, 23, 0));
            await svc.FinalizeDueAsync();
            var s = Stored(db, 101, sat);
            Assert.Equal((DailyStatus.WeeklyOff, true), (s.Status, s.WorkedOnOffDay));
        }

        [Theory]
        [InlineData("Casual", true)]
        [InlineData("Sick", true)]
        [InlineData("Unpaid", false)]
        [InlineData("LOP", false)]
        [InlineData(" loss of pay ", false)]
        public void LeaveType_PaidIsProvisional(string type, bool paid) => Assert.Equal(paid, AttendanceSummaryService.LeaveTypeIsPaid(type));

        [Fact]
        public async Task UnpaidLeave_NotPayable_PendingLeaveIgnored()
        {
            var db = NewDb(processingFrom: Mon);
            Leave(db, 101, Mon, Mon, "LOP");
            Leave(db, 102, Mon, Mon, "Casual", LeaveRequestStatus.Pending);
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            await svc.FinalizeDueAsync();
            Assert.Equal((DailyStatus.Leave, 0m), (Stored(db, 101, Mon).Status, Stored(db, 101, Mon).PayableFraction));
            Assert.Equal(DailyStatus.Absent, Stored(db, 102, Mon).Status);
        }

        [Fact]
        public async Task HrMarkedWithoutPunches_IsRespected()
        {
            var db = NewDb(processingFrom: Mon);
            Punch(db, 101, Mon, null, null, "PRESENT");
            Punch(db, 102, Mon, null, null, "HALF_DAY");
            Punch(db, 106, Mon, null, null, "ON_LEAVE");
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            await svc.FinalizeDueAsync();
            Assert.Equal((DailyStatus.Present, 1m), (Stored(db, 101, Mon).Status, Stored(db, 101, Mon).PayableFraction));
            Assert.Equal((DailyStatus.HalfDay, 0.5m), (Stored(db, 102, Mon).Status, Stored(db, 102, Mon).PayableFraction));
            Assert.Equal(DailyStatus.Leave, Stored(db, 106, Mon).Status);
        }

        [Fact]
        public async Task ShiftRecordedAtCheckIn_WinsOverLaterAssignment()
        {
            var db = NewDb(processingFrom: Mon);
            // Checked in at 07:05 on the Morning shift; later reassigned to General for that day.
            Punch(db, 101, Mon, (7, 5), (15, 30), shiftId: 2);
            db.ShiftAssignments.Add(new ShiftAssignment { OrganizationId = Org, EmployeeId = 101, ShiftId = 1, EffectiveFrom = Mon });
            db.SaveChanges();
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            await svc.FinalizeDueAsync();
            var s = Stored(db, 101, Mon);
            Assert.Equal((2, DailyStatus.Present, false), (s.ShiftId, s.Status, s.IsLate));
        }

        [Fact]
        public async Task TeachingOnlyStaff_AreNotStored()
        {
            var db = NewDb(processingFrom: Mon);
            db.Employees.Single(e => e.EmployeeId == 101).AttendanceMode = AttendanceModes.TeachingOnly;
            db.SaveChanges();
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            var r = await svc.FinalizeDueAsync();
            Assert.DoesNotContain(db.AttendanceDaySummaries, s => s.EmployeeId == 101);
            Assert.True(r.SkippedTeachingOnly >= 1);
        }

        // ------------------------------------------------------------------ no joining date

        [Fact]
        public async Task NoJoiningDate_NoHistoricalAbsence_BeforeStartDate()
        {
            var db = NewDb(processingFrom: null);
            var (svc, _) = Svc(db, On(Mon.AddDays(1), 10, 0));
            var r = await svc.RecomputeAsync(Admin, Range(Mon, Mon));
            Assert.DoesNotContain(db.AttendanceDaySummaries, s => s.EmployeeId == 103);
            Assert.Equal(1, r.SkippedNoJoiningDate);
            // Staff with a joining date are marked absent.
            Assert.Equal(DailyStatus.Absent, Stored(db, 101, Mon).Status);
        }

        [Fact]
        public async Task NoJoiningDate_AbsentFromStartDate()
        {
            var db = NewDb(processingFrom: Mon);
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            await svc.FinalizeDueAsync();
            Assert.Equal(DailyStatus.Absent, Stored(db, 103, Mon).Status);
        }

        [Fact]
        public async Task NoJoiningDate_PunchedDay_IsStored()
        {
            var db = NewDb(processingFrom: null);
            Punch(db, 103, Mon, (9, 30), (18, 30));
            var (svc, _) = Svc(db, On(Mon.AddDays(1), 10, 0));
            await svc.RecomputeAsync(Admin, Range(Mon, Mon, 103));
            Assert.Equal(DailyStatus.Present, Stored(db, 103, Mon).Status);
        }

        // ------------------------------------------------------------------ idempotence and catch-up

        [Fact]
        public async Task Finalizer_IsIdempotent()
        {
            var db = NewDb(processingFrom: Mon);
            Punch(db, 101, Mon, (9, 30), (18, 30));
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            var first = await svc.FinalizeDueAsync();
            var count = db.AttendanceDaySummaries.Count();
            var second = await svc.FinalizeDueAsync();
            Assert.True(first.Written > 0);
            Assert.Equal(0, second.Written);
            Assert.Equal(count, db.AttendanceDaySummaries.Count());
        }

        [Fact]
        public async Task Finalizer_CatchesUpAtMostSevenDays_NeverBeforeStart()
        {
            var db = NewDb(processingFrom: Mon);
            var now = On(Mon.AddDays(12), 23, 0);
            var (svc, _) = Svc(db, now);
            await svc.FinalizeDueAsync();
            var dates = db.AttendanceDaySummaries.Select(s => s.Date).Distinct().OrderBy(d => d).ToList();
            Assert.Equal(Mon.AddDays(12 - AttendanceSummaryService.CatchUpDays), dates.First());
            Assert.Equal(Mon.AddDays(12), dates.Last());

            var db2 = NewDb(processingFrom: Mon.AddDays(2));
            var (svc2, _) = Svc(db2, On(Mon.AddDays(4), 23, 0));
            await svc2.FinalizeDueAsync();
            Assert.Equal(Mon.AddDays(2), db2.AttendanceDaySummaries.Min(s => s.Date));
        }

        [Fact]
        public async Task Finalizer_DoesNotReplaceStoredDays_RecomputeDoes()
        {
            var db = NewDb(processingFrom: Mon);
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            await svc.FinalizeDueAsync();
            Assert.Equal(DailyStatus.Absent, Stored(db, 101, Mon).Status);
            // A late-arriving HR mark: the finalizer leaves the stored day; an admin recompute picks it up.
            Punch(db, 101, Mon, null, null, "PRESENT");
            await svc.FinalizeDueAsync();
            Assert.Equal(DailyStatus.Absent, Stored(db, 101, Mon).Status);
            var r = await svc.RecomputeAsync(Admin, Range(Mon, Mon, 101));
            Assert.Equal((1, DailyStatus.Present), (r.Written, Stored(db, 101, Mon).Status));
        }

        // ------------------------------------------------------------------ overrides and locks are preserved

        [Fact]
        public async Task OverridesAndLockedMonths_AreNeverOverwritten()
        {
            var db = NewDb(processingFrom: Mon);
            Punch(db, 101, Mon, (9, 20), null);
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            await svc.FinalizeDueAsync();
            var id = Stored(db, 101, Mon).AttendanceDaySummaryId;
            await svc.OverrideAsync(Hr, id, new OverrideDayDto { Status = "Present", Reason = "Forgot to check out" });

            var r = await svc.RecomputeAsync(Admin, Range(Mon, Mon));
            Assert.Equal(1, r.SkippedOverride);
            Assert.Equal((DailyStatus.Present, AttendanceSummarySources.HrOverride), (Stored(db, 101, Mon).Status, Stored(db, 101, Mon).Source));

            db.AttendanceMonthLocks.Add(new AttendanceMonthLock { OrganizationId = Org, Year = 2027, Month = 3, LockedBy = "OrganizationAdmin:1" });
            db.SaveChanges();
            Punch(db, 102, Mon, (9, 30), (18, 30));
            var locked = await svc.RecomputeAsync(Admin, Range(Mon, Mon, 102));
            Assert.Equal((0, 1), (locked.Written, locked.SkippedLockedMonth));
            Assert.Equal(DailyStatus.Absent, Stored(db, 102, Mon).Status);
            var refusal = await Refused(() => svc.OverrideAsync(Hr, Stored(db, 102, Mon).AttendanceDaySummaryId, new OverrideDayDto { Status = "Present", Reason = "Was here" }));
            Assert.Equal("MONTH_LOCKED", refusal.Code);
        }

        [Fact]
        public async Task Override_RecordsWhoWhenWhy_AndSetsPayable()
        {
            var db = NewDb(processingFrom: Mon);
            Punch(db, 101, Mon, (9, 20), null);
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            await svc.FinalizeDueAsync();
            var row = await svc.OverrideAsync(Hr, Stored(db, 101, Mon).AttendanceDaySummaryId, new OverrideDayDto { Status = "halfday", Reason = "  Left at 1 PM, confirmed  " });
            var s = Stored(db, 101, Mon);
            Assert.Equal((DailyStatus.HalfDay, 0.5m, "User:50", "Left at 1 PM, confirmed", true), (s.Status, s.PayableFraction, s.OverrideBy, s.OverrideReason, s.IsFinal));
            Assert.NotNull(s.OverrideAtUtc);
            Assert.Equal(DayOrigins.Override, row.Origin);
        }

        [Fact]
        public async Task Override_Refusals()
        {
            var db = NewDb(processingFrom: Mon);
            Punch(db, 106, Mon, (9, 20), null);
            var (svc, _) = Svc(db, On(Mon.AddDays(5), 23, 0));
            await svc.FinalizeDueAsync();
            var own = Stored(db, 106, Mon).AttendanceDaySummaryId;
            var sat = Stored(db, 101, Mon.AddDays(5)).AttendanceDaySummaryId;
            var other = Stored(db, 101, Mon).AttendanceDaySummaryId;

            Assert.Equal(403, (await Refused(() => svc.OverrideAsync(Hr, own, new OverrideDayDto { Status = "Present", Reason = "Mine" }))).StatusCode);
            Assert.Equal("NOT_A_WORKING_DAY", (await Refused(() => svc.OverrideAsync(Hr, sat, new OverrideDayDto { Status = "Present", Reason = "Worked" }))).Code);
            Assert.Equal("VALIDATION_FAILED", (await Refused(() => svc.OverrideAsync(Hr, other, new OverrideDayDto { Status = "Incomplete", Reason = "x" }))).Code);
            Assert.Equal("VALIDATION_FAILED", (await Refused(() => svc.OverrideAsync(Hr, other, new OverrideDayDto { Status = "Present", Reason = " " }))).Code);
            var otherOrg = new OrganizationActor(OtherOrg, "OrganizationAdmin:2", true);
            Assert.Equal(404, (await Refused(() => svc.OverrideAsync(otherOrg, other, new OverrideDayDto { Status = "Present", Reason = "Other institute" }))).StatusCode);
            Assert.Equal(DailyStatus.Absent, Stored(db, 101, Mon).Status);
        }

        // ------------------------------------------------------------------ recompute

        [Fact]
        public async Task Recompute_AdminOnly_ValidatesRange()
        {
            var db = NewDb();
            var (svc, _) = Svc(db, On(Mon.AddDays(1), 10, 0));
            Assert.Equal(403, (await Refused(() => svc.RecomputeAsync(Hr, Range(Mon, Mon)))).StatusCode);
            Assert.Equal("INVALID_RANGE", (await Refused(() => svc.RecomputeAsync(Admin, Range(Mon, Mon.AddDays(5))))).Code); // ends after today
            Assert.Equal("INVALID_RANGE", (await Refused(() => svc.RecomputeAsync(Admin, Range(Mon.AddDays(-70), Mon)))).Code);
            Assert.Equal("INVALID_RANGE", (await Refused(() => svc.RecomputeAsync(Admin, new RecomputeDaysDto { From = "01-03-2027", To = "2027-03-01" }))).Code);
            Assert.Equal("INVALID_EMPLOYEES", (await Refused(() => svc.RecomputeAsync(Admin, Range(Mon, Mon, 201)))).Code);
            Assert.Equal("INVALID_EMPLOYEES", (await Refused(() => svc.RecomputeAsync(Admin, Range(Mon, Mon, 104)))).Code);
            Assert.Empty(db.AttendanceDaySummaries);
        }

        [Fact]
        public async Task Recompute_OnlyChosenStaff_SkipsOpenDays()
        {
            var db = NewDb();
            var (svc, _) = Svc(db, On(Mon.AddDays(1), 10, 0));
            var r = await svc.RecomputeAsync(Admin, Range(Mon, Mon.AddDays(1), 101, 102));
            Assert.Equal(new[] { 101, 102 }, db.AttendanceDaySummaries.Select(s => s.EmployeeId).Distinct().OrderBy(x => x).ToArray());
            Assert.Equal(2, r.SkippedNotClosed); // today, before the cut-off
            Assert.DoesNotContain(db.AttendanceDaySummaries, s => s.Date == Mon.AddDays(1));
        }

        // ------------------------------------------------------------------ board

        [Fact]
        public async Task Board_Today_IsLiveAndNotStored()
        {
            var db = NewDb(processingFrom: Mon);
            Punch(db, 101, Mon, (9, 45), null);
            var (svc, _) = Svc(db, On(Mon, 11, 0));
            var board = await svc.GetBoardAsync(Hr, Mon, null, null, null);
            Assert.True(board.IsToday);
            var asha = board.Rows.Single(r => r.EmployeeId == 101);
            Assert.Equal((DailyStatus.Pending, DayOrigins.Live, true, 15), (asha.Status, asha.Origin, asha.IsLate, asha.LateMinutes));
            Assert.Equal("2027-03-01T09:45:00", asha.CheckIn);
            Assert.Equal("09:30–18:30", asha.ShiftTime);
            Assert.Equal("Training", asha.DepartmentName);
            Assert.DoesNotContain(board.Rows, r => r.EmployeeId is 104 or 201);
            Assert.Empty(db.AttendanceDaySummaries);
        }

        [Fact]
        public async Task Board_PastDay_PreviewThenFinal_CountsAndFilters()
        {
            var db = NewDb(processingFrom: null);
            Punch(db, 101, Mon, (9, 30), (18, 30));
            var (svc, _) = Svc(db, On(Mon.AddDays(1), 10, 0));

            var preview = await svc.GetBoardAsync(Hr, Mon, null, null, null);
            Assert.All(preview.Rows, r => Assert.Equal(DayOrigins.Preview, r.Origin));
            Assert.Equal(BoardStatuses.NoRecord, preview.Rows.Single(r => r.EmployeeId == 103).Status); // no joining date
            Assert.Equal(1, preview.Counts[DailyStatus.Present]);
            Assert.Null(preview.ProcessingFrom);

            await svc.RecomputeAsync(Admin, Range(Mon, Mon));
            var board = await svc.GetBoardAsync(Hr, Mon, null, null, null);
            Assert.Equal(DayOrigins.Final, board.Rows.Single(r => r.EmployeeId == 101).Origin);
            Assert.NotNull(board.Rows.Single(r => r.EmployeeId == 101).SummaryId);

            Assert.Single((await svc.GetBoardAsync(Hr, Mon, "present", null, null)).Rows);
            Assert.Single((await svc.GetBoardAsync(Hr, Mon, null, 7, null)).Rows);
            Assert.Single((await svc.GetBoardAsync(Hr, Mon, null, null, "chit")).Rows);
            Assert.Equal(board.Total, (await svc.GetBoardAsync(Hr, Mon, "present", null, null)).Total);
            Assert.Equal("INVALID_DATE", (await Refused(() => svc.GetBoardAsync(Hr, Mon.AddDays(2), null, null, null))).Code);
        }

        // ------------------------------------------------------------------ incomplete queue

        [Fact]
        public async Task IncompleteQueue_ListsUnresolved_OwnRecordNotResolvable()
        {
            var db = NewDb(processingFrom: Mon);
            Punch(db, 101, Mon, (9, 50), null);
            Punch(db, 106, Mon, (9, 20), null);
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            await svc.FinalizeDueAsync();
            var queue = await svc.GetIncompleteAsync(Hr, Mon, Mon);
            Assert.Equal(2, queue.Count);
            var asha = queue.Single(q => q.EmployeeId == 101);
            Assert.Equal((true, true, 20, "2027-03-01T09:50:00"), (asha.CanResolve, asha.IsLate, asha.LateMinutes, asha.CheckIn));
            Assert.False(queue.Single(q => q.EmployeeId == 106).CanResolve);

            await svc.OverrideAsync(Hr, asha.SummaryId, new OverrideDayDto { Status = "Present", Reason = "Left at 6:40 PM" });
            Assert.Single(await svc.GetIncompleteAsync(Hr, Mon, Mon));
            Assert.Empty(await svc.GetIncompleteAsync(new OrganizationActor(OtherOrg, "OrganizationAdmin:2", true), Mon, Mon));
        }

        // ------------------------------------------------------------------ staff self-service

        [Fact]
        public async Task MyDays_StoredDaysPlusTodayLive()
        {
            var db = NewDb(processingFrom: Mon);
            Punch(db, 101, Mon, (9, 30), (18, 30));
            var (svc, clock) = Svc(db, On(Mon, 23, 0));
            await svc.FinalizeDueAsync();
            clock.At = On(Mon.AddDays(1), 9, 50);
            Punch(db, 101, Mon.AddDays(1), (9, 45), null);
            var days = await svc.GetMyDaysAsync(Org, 101, Mon, Mon.AddDays(1));
            Assert.Equal(2, days.Count);
            Assert.Equal((DailyStatus.Present, DayOrigins.Final), (days[0].Status, days[0].Origin));
            Assert.Equal((DailyStatus.Pending, DayOrigins.Live, true), (days[1].Status, days[1].Origin, days[1].IsLate));
            Assert.Empty(await svc.GetMyDaysAsync(Org, 102, Mon.AddDays(-5), Mon.AddDays(-1)));
        }

        // ------------------------------------------------------------------ policy start date

        [Fact]
        public async Task Policy_StartDate_OnlyTodayOrLater_NullKeeps_EmptyTurnsOff()
        {
            var db = NewDb(policy: false);
            var setup = new AttendanceSetupService(db, new WorkCalendarService(db), new DateTimeService());
            var today = new DateTimeService().Today();
            var dto = new SaveAttendancePolicyDto { DailyProcessingFrom = today.AddDays(-1).ToString("yyyy-MM-dd") };
            var e = await Refused(() => setup.SavePolicyAsync(Admin, dto));
            Assert.Equal("VALIDATION_FAILED", e.Code);

            var saved = await setup.SavePolicyAsync(Admin, new SaveAttendancePolicyDto { DailyProcessingFrom = today.ToString("yyyy-MM-dd") });
            Assert.Equal(today.ToString("yyyy-MM-dd"), saved.DailyProcessingFrom);
            // A client that does not send the field keeps it.
            Assert.Equal(today.ToString("yyyy-MM-dd"), (await setup.SavePolicyAsync(Admin, new SaveAttendancePolicyDto())).DailyProcessingFrom);
            Assert.Null((await setup.SavePolicyAsync(Admin, new SaveAttendancePolicyDto { DailyProcessingFrom = "" })).DailyProcessingFrom);
            Assert.Equal(403, (await Refused(() => setup.SavePolicyAsync(Hr, new SaveAttendancePolicyDto { DailyProcessingFrom = today.ToString("yyyy-MM-dd") }))).StatusCode);
            // Security switches are untouched by these saves.
            var p = db.AttendancePolicies.AsNoTracking().Single();
            Assert.False(p.RequireApprovedDevice || p.SingleStaffSession);
            Assert.Null(p.CheckInIpAllowListJson);
        }

        // ------------------------------------------------------------------ HR roles only

        [Theory]
        [InlineData(UserRole.Mentor)]
        [InlineData(UserRole.Employee)]
        [InlineData(UserRole.OperationAssociate)]
        public async Task NonHrStaff_WithAttendancePermission_AreRefused(UserRole role)
        {
            // Role defaults give these roles the Attendance permission (student attendance); that must not open staff attendance.
            var db = NewDb(processingFrom: Mon);
            db.Users.Add(new User { UserId = 70, OrganizationId = Org, FirstName = "M", LastName = "X", Email = "m@x", Phone = "9", Role = role, PasswordHash = "x" });
            db.SaveChanges();
            Punch(db, 101, Mon, (9, 20), null);
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            await svc.FinalizeDueAsync();
            var other = new OrganizationActor(Org, "User:70", false, 70);
            var id = Stored(db, 101, Mon).AttendanceDaySummaryId;
            Assert.Equal(403, (await Refused(() => svc.GetBoardAsync(other, Mon, null, null, null))).StatusCode);
            Assert.Equal(403, (await Refused(() => svc.GetIncompleteAsync(other, Mon, Mon))).StatusCode);
            Assert.Equal(403, (await Refused(() => svc.OverrideAsync(other, id, new OverrideDayDto { Status = "Present", Reason = "Not allowed" }))).StatusCode);
            Assert.Equal(DailyStatus.Incomplete, Stored(db, 101, Mon).Status);
            // HR roles and the institute admin are allowed.
            Assert.NotEmpty((await svc.GetBoardAsync(Hr, Mon, null, null, null)).Rows);
            Assert.NotEmpty((await svc.GetBoardAsync(Admin, Mon, null, null, null)).Rows);
        }

        [Fact]
        public async Task HrUserOfAnotherInstitute_IsRefused()
        {
            var db = NewDb(processingFrom: Mon);
            db.Users.Add(new User { UserId = 71, OrganizationId = OtherOrg, FirstName = "H", LastName = "O", Email = "h@o", Phone = "9", Role = UserRole.HR, PasswordHash = "x" });
            db.SaveChanges();
            var (svc, _) = Svc(db, On(Mon, 23, 0));
            // A forged actor that claims institute 1 for a user of institute 2.
            Assert.Equal(403, (await Refused(() => svc.GetBoardAsync(new OrganizationActor(Org, "User:71", false, 71), Mon, null, null, null))).StatusCode);
        }

        // ------------------------------------------------------------------ endpoint permissions

        [Theory]
        [InlineData(nameof(DailyAttendanceController.Daily), "View")]
        [InlineData(nameof(DailyAttendanceController.Incomplete), "View")]
        [InlineData(nameof(DailyAttendanceController.Override), "Edit")]
        [InlineData(nameof(DailyAttendanceController.Recompute), "Edit")]
        public void Endpoints_NeedAttendancePermission(string method, string action)
        {
            var attr = typeof(DailyAttendanceController).GetMethod(method)!.GetCustomAttribute<HasPermissionAttribute>();
            Assert.NotNull(attr);
            Assert.Contains("Attendance", attr!.Policy, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(action, attr.Policy, StringComparison.OrdinalIgnoreCase);
            Assert.NotNull(typeof(DailyAttendanceController).GetCustomAttribute<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>());
        }
    }
}
