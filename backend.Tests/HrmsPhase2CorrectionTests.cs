using Microsoft.EntityFrameworkCore;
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
    /// HRMS Phase 2, step 1: attendance correction requests (submit, withdraw, approve, reject), reviewer routing,
    /// self-approval, institute isolation, month locks, changed records, HR overrides, concurrency and the change log.
    /// The clock is Thursday 10 June 2027, 12:00. Shift 09:30–18:30, 60 min break; Saturday and Sunday are weekly offs.
    /// </summary>
    public partial class HrmsPhase2CorrectionTests
    {
        private const int Org = 1;
        private const int OtherOrg = 2;
        private static readonly DateOnly Today = new(2027, 6, 10);
        private static readonly DateOnly Mon = new(2027, 6, 7);
        private static readonly DateOnly Tue = new(2027, 6, 8);
        private static readonly DateOnly Wed = new(2027, 6, 9);
        private static readonly DateOnly Sat = new(2027, 6, 5);

        private static readonly OrganizationActor Admin = new(Org, "OrganizationAdmin:1", true);
        private static readonly OrganizationActor Hr = new(Org, "User:50", false, 50);
        private static readonly OrganizationActor Hr2 = new(Org, "User:51", false, 51);
        private static readonly OrganizationActor Mentor = new(Org, "User:60", false, 60);
        private static readonly OrganizationActor Mentor2 = new(Org, "User:61", false, 61);
        private static readonly OrganizationActor Staff = new(Org, "User:70", false, 70);
        private static readonly OrganizationActor OtherHr = new(OtherOrg, "User:90", false, 90);

        private sealed class FakeClock : IDateTimeService
        {
            public DateTime At { get; set; }
            public FakeClock(DateTime at) => At = at;
            public DateTime Now() => At;
            public DateOnly Today() => DateOnly.FromDateTime(At);
            public DateTime UtcNow() => At.AddHours(-5.5);
            public DateTime ToUtc(DateTime dateTime) => dateTime.AddHours(-5.5);
        }

        private sealed class H
        {
            public ApplicationDbContext Db = null!;
            public FakeClock Clock = null!;
            public AttendanceSummaryService Summaries = null!;
            public AttendanceCorrectionService Svc = null!;
        }

        private static H New(string? name = null, IPrivateFileStorage? storage = null)
        {
            name ??= "hrms-p2-corr-" + Guid.NewGuid();
            var db = Db(name);
            Seed(db);
            return Wire(db, storage);
        }

        private static ApplicationDbContext Db(string name) =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(name).Options);

        private static H Wire(ApplicationDbContext db, IPrivateFileStorage? storage = null)
        {
            var clock = new FakeClock(Today.ToDateTime(new TimeOnly(12, 0)));
            var calendar = new WorkCalendarService(db);
            var summaries = new AttendanceSummaryService(db, calendar, clock);
            return new H
            {
                Db = db, Clock = clock, Summaries = summaries,
                Svc = new AttendanceCorrectionService(db, summaries, calendar, clock, new AttendanceMonthGate(db), storage),
            };
        }

        /// <summary>
        /// 106 Hari (HR, user 50), 107 Hema (HR, user 51), 101 Asha (Mentor, user 60), 102 Bala (Mentor, user 61),
        /// 103 Chitra (Employee, user 70), 201 in another institute (HR, user 90).
        /// </summary>
        private static void Seed(ApplicationDbContext db)
        {
            User(db, 50, Org, UserRole.HR);
            User(db, 51, Org, UserRole.HR);
            User(db, 60, Org, UserRole.Mentor);
            User(db, 61, Org, UserRole.Mentor);
            User(db, 70, Org, UserRole.Employee);
            User(db, 90, OtherOrg, UserRole.HR);
            Emp(db, 106, Org, "Hari", 50, "HR");
            Emp(db, 107, Org, "Hema", 51, "HR");
            Emp(db, 101, Org, "Asha", 60);
            Emp(db, 102, Org, "Bala", 61);
            Emp(db, 103, Org, "Chitra", 70, "Employee");
            Emp(db, 201, OtherOrg, "Other", 90, "HR");
            db.Shifts.Add(new Shift { ShiftId = 1, OrganizationId = Org, Name = "General", StartTime = new TimeOnly(9, 30), EndTime = new TimeOnly(18, 30), BreakMinutes = 60, IsDefault = true, IsActive = true });
            db.Shifts.Add(new Shift { ShiftId = 9, OrganizationId = OtherOrg, Name = "Other", StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0), IsDefault = true, IsActive = true });
            db.WeeklyOffPolicies.Add(new WeeklyOffPolicy { OrganizationId = Org, Name = "weekoff", PatternJson = "[{\"day\":\"Saturday\"},{\"day\":\"Sunday\"}]", IsDefault = true, IsActive = true });
            db.AttendancePolicies.Add(new AttendancePolicy { OrganizationId = Org, DailyProcessingFrom = new DateOnly(2027, 5, 1) });
            db.SaveChanges();
        }

        private static void User(ApplicationDbContext db, int id, int org, UserRole role) =>
            db.Users.Add(new User { UserId = id, OrganizationId = org, FirstName = "U", LastName = $"{id}", Email = $"u{id}@t", Phone = "9", Role = role, PasswordHash = "x" });

        private static void Emp(ApplicationDbContext db, int id, int org, string name, int userId, string role = "Mentor")
        {
            db.Employees.Add(new Employee { EmployeeId = id, OrganizationId = org, UserId = userId, FirstName = name, LastName = "T", Email = $"{id}@t", Phone = "9", Role = role, Status = "Active" });
            db.EmployeeProfiles.Add(new Models.EmployeeProfile.EmployeeProfile
            {
                OrganizationId = org, EmployeeId = id, EmployeeCode = $"E{id}", JoiningDate = new DateTime(2026, 1, 1),
            });
        }

        private static DateTime On(DateOnly d, int h, int m) => d.ToDateTime(new TimeOnly(h, m));

        private static EmployeeAttendance Punch(H h, int emp, DateOnly d, (int, int)? @in, (int, int)? @out = null)
        {
            var row = new EmployeeAttendance
            {
                OrganizationId = Org, EmployeeId = emp, AttendanceDate = d, Status = "PRESENT",
                CheckIn = @in is var (ih, im) ? On(d, ih, im) : null,
                CheckOut = @out is var (oh, om) ? On(d, oh, om) : null,
            };
            h.Db.EmployeeAttendances.Add(row);
            h.Db.SaveChanges();
            return row;
        }

        /// <summary>Stores the decided day, as daily processing would.</summary>
        private static async Task Decide(H h, int emp, DateOnly d) =>
            await h.Summaries.RecomputeAsync(Admin, new RecomputeDaysDto { From = d.ToString("yyyy-MM-dd"), To = d.ToString("yyyy-MM-dd"), EmployeeIds = new List<int> { emp } });

        private static AttendanceDaySummary Day(H h, int emp, DateOnly d) =>
            h.Db.AttendanceDaySummaries.AsNoTracking().Single(s => s.EmployeeId == emp && s.Date == d);

        private static EmployeeAttendance Raw(H h, int emp, DateOnly d) =>
            h.Db.EmployeeAttendances.AsNoTracking().Single(a => a.EmployeeId == emp && a.AttendanceDate == d);

        private static CreateCorrectionDto Req(DateOnly d, string type, string? @in = null, string? @out = null, string? status = null, string reason = "Forgot to punch") =>
            new() { Date = d.ToString("yyyy-MM-dd"), Type = type, CheckIn = @in, CheckOut = @out, DayStatus = status, Reason = reason };

        private static DecideCorrectionDto Note(string? note = null, bool replace = false) => new() { Note = note, ReplaceOverride = replace };

        private static async Task<StaffAttendanceException> Refused(Func<Task> act) => await Assert.ThrowsAsync<StaffAttendanceException>(act);

        // ------------------------------------------------------------------ the four request types

        [Fact]
        public async Task MissedCheckOut_ApprovedByHr_KeepsOriginal_RedecidesDay_AndLogsChange()
        {
            var h = New();
            Punch(h, 101, Tue, (9, 25));
            await Decide(h, 101, Tue);
            Assert.Equal(DailyStatus.Incomplete, Day(h, 101, Tue).Status);

            var req = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            Assert.Equal(CorrectionStatus.Pending, req.Status);
            Assert.Equal(CorrectionReviewerLevels.Hr, req.ReviewerLevel);
            Assert.Equal("09:25", req.Original.CheckIn);
            Assert.Null(req.Original.CheckOut);
            Assert.Equal("18:35", req.Requested.CheckOut);
            Assert.True(req.CanWithdraw);

            var done = await h.Svc.ApproveAsync(Hr, req.Id, Note("Verified with CCTV"));
            Assert.Equal(CorrectionStatus.Approved, done.Status);
            Assert.Equal("User:50", done.ReviewedBy);
            Assert.NotNull(done.AppliedAtUtc);

            var raw = Raw(h, 101, Tue);
            Assert.Equal(On(Tue, 18, 35), raw.CheckOut);
            Assert.Equal(On(Tue, 9, 25), raw.OriginalCheckIn);
            Assert.Null(raw.OriginalCheckOut);
            Assert.Equal(AttendanceRecordSources.Correction, raw.Source);
            Assert.Equal(9.17m, raw.WorkingHours);
            Assert.Equal(DailyStatus.Present, Day(h, 101, Tue).Status);
            Assert.Null(h.Db.AttendanceCorrectionRequests.AsNoTracking().Single().PendingKey);

            var log = Assert.Single(h.Db.AttendanceChangeLogs.AsNoTracking());
            Assert.Equal(AttendanceChangeSources.Correction, log.Source);
            Assert.Equal(req.Id, log.CorrectionRequestId);
            Assert.Contains("\"dayStatus\":\"Incomplete\"", log.BeforeJson);
            Assert.Contains("\"checkOut\":null", log.BeforeJson);
            Assert.Contains("\"dayStatus\":\"Present\"", log.AfterJson);
            Assert.Contains("18:35", log.AfterJson);
            Assert.Contains("Verified with CCTV", log.Reason);
            Assert.Equal(50, log.ActorUserId);
        }

        [Fact]
        public async Task MissedCheckIn_WithNoRecord_CreatesTheRecord_AndTurnsAbsentIntoPresent()
        {
            var h = New();
            await Decide(h, 103, Wed);
            Assert.Equal(DailyStatus.Absent, Day(h, 103, Wed).Status);

            var req = await h.Svc.SubmitAsync(Staff, Req(Wed, CorrectionTypes.MissedCheckIn, "09:20", "18:40"));
            Assert.Null(req.Original.CheckIn);
            await h.Svc.ApproveAsync(Admin, req.Id, Note());

            var raw = Raw(h, 103, Wed);
            Assert.Equal(On(Wed, 9, 20), raw.CheckIn);
            Assert.Equal(On(Wed, 18, 40), raw.CheckOut);
            Assert.Null(raw.OriginalCheckIn);
            Assert.Equal(AttendanceRecordSources.Correction, raw.Source);
            Assert.Contains("#" + req.Id, raw.Remarks);
            Assert.Equal(DailyStatus.Present, Day(h, 103, Wed).Status);
            Assert.Equal(1m, Day(h, 103, Wed).PayableFraction);
        }

        [Fact]
        public async Task PunchTime_FixesLateCheckIn_AndASecondCorrectionKeepsTheFirstOriginal()
        {
            var h = New();
            Punch(h, 101, Mon, (10, 30), (18, 30));
            await Decide(h, 101, Mon);
            Assert.Equal(DailyStatus.Late, Day(h, 101, Mon).Status);

            var first = await h.Svc.SubmitAsync(Mentor, Req(Mon, CorrectionTypes.PunchTime, "09:25"));
            await h.Svc.ApproveAsync(Hr, first.Id, Note());
            Assert.Equal(DailyStatus.Present, Day(h, 101, Mon).Status);

            var second = await h.Svc.SubmitAsync(Mentor, Req(Mon, CorrectionTypes.PunchTime, @out: "18:45"));
            Assert.Equal("09:25", second.Original.CheckIn);
            await h.Svc.ApproveAsync(Hr2, second.Id, Note());

            var raw = Raw(h, 101, Mon);
            Assert.Equal(On(Mon, 9, 25), raw.CheckIn);
            Assert.Equal(On(Mon, 18, 45), raw.CheckOut);
            Assert.Equal(On(Mon, 10, 30), raw.OriginalCheckIn);
            Assert.Equal(On(Mon, 18, 30), raw.OriginalCheckOut);
            Assert.Equal(2, h.Db.AttendanceChangeLogs.Count());
        }

        [Fact]
        public async Task DayStatus_Approved_IsStoredAsAnOverride_WithTheRequestNumber()
        {
            var h = New();
            await Decide(h, 101, Wed);
            var req = await h.Svc.SubmitAsync(Mentor, Req(Wed, CorrectionTypes.DayStatus, status: "halfday", reason: "Worked half day off-site"));
            Assert.Equal(DailyStatus.Absent, req.Original.DayStatus);
            Assert.Equal(DailyStatus.HalfDay, req.Requested.DayStatus);

            await h.Svc.ApproveAsync(Hr, req.Id, Note());
            var day = Day(h, 101, Wed);
            Assert.Equal(DailyStatus.HalfDay, day.Status);
            Assert.Equal(0.5m, day.PayableFraction);
            Assert.Equal(AttendanceSummarySources.HrOverride, day.Source);
            Assert.StartsWith($"Correction #{req.Id}:", day.OverrideReason);
            Assert.Empty(h.Db.EmployeeAttendances);
        }

        // ------------------------------------------------------------------ validation

        [Fact]
        public async Task Submit_Validation()
        {
            var h = New();
            Punch(h, 101, Mon, (9, 25), (18, 30));
            Punch(h, 101, Tue, (9, 25));

            Assert.Equal("WRONG_TYPE", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Mon, CorrectionTypes.MissedCheckIn, "09:00")))).Code);
            Assert.Equal("WRONG_TYPE", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Mon, CorrectionTypes.MissedCheckOut, @out: "19:00")))).Code);
            Assert.Equal("WRONG_TYPE", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.PunchTime, "09:00")))).Code);
            Assert.Equal("NO_CHANGE", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Mon, CorrectionTypes.PunchTime, "09:25", "18:30")))).Code);
            Assert.Equal("INVALID_TIMES", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "09:00")))).Code);
            Assert.Equal("FUTURE_DATE", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Today.AddDays(1), CorrectionTypes.MissedCheckIn, "09:00")))).Code);
            Assert.Equal("TOO_OLD", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Today.AddDays(-31), CorrectionTypes.MissedCheckIn, "09:00")))).Code);
            Assert.Equal("FUTURE_TIME", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Today, CorrectionTypes.MissedCheckIn, "13:00")))).Code);
            var bad = await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Wed, "Teleport", "25:00", reason: " ")));
            Assert.Equal("VALIDATION_FAILED", bad.Code);
            var fields = Assert.IsType<Dictionary<string, string>>(bad.Details);
            Assert.Contains("type", fields.Keys);
            Assert.Contains("reason", fields.Keys);
            Assert.Contains("checkIn", fields.Keys);

            // Day status corrections: only past, scheduled, already decided days; never leave.
            await Decide(h, 101, Wed);
            Assert.Equal("VALIDATION_FAILED", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Wed, CorrectionTypes.DayStatus, status: "Leave")))).Code);
            Assert.Equal("NO_CHANGE", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Wed, CorrectionTypes.DayStatus, status: "Absent")))).Code);
            Assert.Equal("NOT_A_WORKING_DAY", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Sat, CorrectionTypes.DayStatus, status: "Present")))).Code);
            Assert.Equal("DAY_NOT_PROCESSED", (await Refused(() => h.Svc.SubmitAsync(Mentor2, Req(Wed, CorrectionTypes.DayStatus, status: "Present")))).Code);
            Assert.Equal("DAY_NOT_CLOSED", (await Refused(() => h.Svc.SubmitAsync(Mentor2, Req(Today, CorrectionTypes.DayStatus, status: "Present")))).Code);

            // A worked weekly off can still get its punches corrected.
            Assert.Equal(CorrectionStatus.Pending, (await h.Svc.SubmitAsync(Mentor, Req(Sat, CorrectionTypes.MissedCheckIn, "10:00", "13:00"))).Status);
            Assert.Equal(1, h.Db.AttendanceCorrectionRequests.Count());
        }

        [Fact]
        public async Task Submit_NotEmployed_AndInstituteAdminCantRequest()
        {
            var h = New();
            var profile = h.Db.EmployeeProfiles.Single(p => p.EmployeeId == 101);
            profile.JoiningDate = Tue.ToDateTime(TimeOnly.MinValue);
            h.Db.SaveChanges();
            Assert.Equal("NOT_EMPLOYED", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Mon, CorrectionTypes.MissedCheckIn, "09:00")))).Code);
            Assert.Equal(403, (await Refused(() => h.Svc.SubmitAsync(Admin, Req(Mon, CorrectionTypes.MissedCheckIn, "09:00")))).StatusCode);
        }

        // ------------------------------------------------------------------ duplicates and limits

        [Fact]
        public async Task OnePendingRequestPerDay_WithdrawFreesTheDay()
        {
            var h = New();
            var first = await h.Svc.SubmitAsync(Mentor, Req(Wed, CorrectionTypes.MissedCheckIn, "09:00"));
            Assert.Equal("CORRECTION_PENDING", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Wed, CorrectionTypes.MissedCheckIn, "09:10")))).Code);

            Assert.Equal(403, (await Refused(() => h.Svc.WithdrawAsync(Mentor2, first.Id))).StatusCode);
            Assert.Equal(CorrectionStatus.Withdrawn, (await h.Svc.WithdrawAsync(Mentor, first.Id)).Status);
            Assert.Equal("ALREADY_DECIDED", (await Refused(() => h.Svc.WithdrawAsync(Mentor, first.Id))).Code);
            Assert.Equal("ALREADY_DECIDED", (await Refused(() => h.Svc.ApproveAsync(Hr, first.Id, Note()))).Code);

            await h.Svc.SubmitAsync(Mentor, Req(Wed, CorrectionTypes.MissedCheckIn, "09:10"));
            // Another person's same day is independent.
            await h.Svc.SubmitAsync(Mentor2, Req(Wed, CorrectionTypes.MissedCheckIn, "09:10"));
            Assert.Equal(3, h.Db.AttendanceCorrectionRequests.Count());
        }

        [Fact]
        public async Task AtMostTenPendingPerPerson()
        {
            var h = New();
            for (var i = 1; i <= AttendanceCorrectionService.MaxPendingPerPerson; i++)
                await h.Svc.SubmitAsync(Mentor, Req(Today.AddDays(-i), CorrectionTypes.MissedCheckIn, "09:00"));
            Assert.Equal("TOO_MANY_PENDING", (await Refused(() => h.Svc.SubmitAsync(Mentor, Req(Today.AddDays(-11), CorrectionTypes.MissedCheckIn, "09:00")))).Code);
        }

        [Fact]
        public void PendingKey_IsAUniqueIndex()
        {
            var h = New();
            var entity = h.Db.Model.FindEntityType(typeof(AttendanceCorrectionRequest))!;
            Assert.Contains(entity.GetIndexes(), i => i.IsUnique && i.Properties.Single().Name == nameof(AttendanceCorrectionRequest.PendingKey));
            Assert.True(entity.FindProperty(nameof(AttendanceCorrectionRequest.Status))!.IsConcurrencyToken);
        }

        // ------------------------------------------------------------------ who decides

        [Fact]
        public async Task HrRequests_GoToTheInstituteAdminOnly()
        {
            var h = New();
            var req = await h.Svc.SubmitAsync(Hr, Req(Wed, CorrectionTypes.MissedCheckIn, "09:00"));
            Assert.Equal(CorrectionReviewerLevels.OrganizationAdmin, req.ReviewerLevel);

            Assert.DoesNotContain(await h.Svc.GetQueueAsync(Hr2), r => r.Id == req.Id);
            Assert.Equal("ADMIN_REVIEW_REQUIRED", (await Refused(() => h.Svc.ApproveAsync(Hr2, req.Id, Note()))).Code);
            Assert.Equal("ADMIN_REVIEW_REQUIRED", (await Refused(() => h.Svc.RejectAsync(Hr2, req.Id, Note("Not valid")))).Code);
            Assert.Equal("OWN_REQUEST", (await Refused(() => h.Svc.ApproveAsync(Hr, req.Id, Note()))).Code);

            var queued = Assert.Single(await h.Svc.GetQueueAsync(Admin));
            Assert.True(queued.CanDecide);
            Assert.Equal(CorrectionStatus.Approved, (await h.Svc.ApproveAsync(Admin, req.Id, Note())).Status);
        }

        [Fact]
        public async Task MentorRequests_HrDecides_MentorsAndOtherInstitutesCant()
        {
            var h = New();
            var req = await h.Svc.SubmitAsync(Mentor, Req(Wed, CorrectionTypes.MissedCheckIn, "09:00"));

            Assert.Equal(403, (await Refused(() => h.Svc.ApproveAsync(Mentor2, req.Id, Note()))).StatusCode);
            Assert.Equal(403, (await Refused(() => h.Svc.ApproveAsync(Mentor, req.Id, Note()))).StatusCode);
            Assert.Equal(404, (await Refused(() => h.Svc.ApproveAsync(OtherHr, req.Id, Note()))).StatusCode);
            Assert.Equal(404, (await Refused(() => h.Svc.GetAsync(OtherHr, req.Id))).StatusCode);
            Assert.Equal(404, (await Refused(() => h.Svc.GetAsync(Mentor2, req.Id))).StatusCode);
            Assert.Equal(403, (await Refused(() => h.Svc.GetQueueAsync(Mentor2))).StatusCode);
            Assert.Empty(await h.Svc.GetQueueAsync(OtherHr));

            var asHr = await h.Svc.GetAsync(Hr, req.Id);
            Assert.True(asHr.CanDecide);
            Assert.False(asHr.CanWithdraw);
            Assert.False((await h.Svc.GetAsync(Mentor, req.Id)).CanDecide);
            Assert.Single(await h.Svc.GetMineAsync(Mentor));
            Assert.Empty(await h.Svc.GetMineAsync(Mentor2));
            Assert.Single(await h.Svc.GetQueueAsync(Hr));
        }

        [Fact]
        public async Task Reject_NeedsAReason_AndLeavesAttendanceUntouched()
        {
            var h = New();
            Punch(h, 101, Tue, (9, 25));
            var req = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));
            Assert.Equal("REASON_REQUIRED", (await Refused(() => h.Svc.RejectAsync(Hr, req.Id, Note(" ")))).Code);

            var done = await h.Svc.RejectAsync(Hr, req.Id, Note("No record of you at the office"));
            Assert.Equal(CorrectionStatus.Rejected, done.Status);
            Assert.Equal("No record of you at the office", done.DecisionReason);
            Assert.Null(Raw(h, 101, Tue).CheckOut);
            Assert.Equal(AttendanceRecordSources.Punch, Raw(h, 101, Tue).Source);
            Assert.Empty(h.Db.AttendanceChangeLogs);
            Assert.Equal("ALREADY_DECIDED", (await Refused(() => h.Svc.ApproveAsync(Hr2, req.Id, Note()))).Code);
        }

        // ------------------------------------------------------------------ safety at approval

        [Fact]
        public async Task LockedMonth_RefusesSubmitAndApproval_ButAllowsRejection()
        {
            var h = New();
            var req = await h.Svc.SubmitAsync(Mentor, Req(Wed, CorrectionTypes.MissedCheckIn, "09:00"));
            h.Db.AttendanceMonthLocks.Add(new AttendanceMonthLock { OrganizationId = Org, Year = 2027, Month = 6, LockedBy = "OrganizationAdmin:1" });
            h.Db.SaveChanges();

            Assert.Equal("MONTH_LOCKED", (await Refused(() => h.Svc.SubmitAsync(Mentor2, Req(Wed, CorrectionTypes.MissedCheckIn, "09:00")))).Code);
            Assert.Equal("MONTH_LOCKED", (await Refused(() => h.Svc.ApproveAsync(Hr, req.Id, Note()))).Code);
            Assert.Equal(CorrectionStatus.Pending, (await h.Svc.GetAsync(Hr, req.Id)).Status);
            Assert.Empty(h.Db.EmployeeAttendances);

            Assert.Equal(CorrectionStatus.Rejected, (await h.Svc.RejectAsync(Hr, req.Id, Note("Month already locked"))).Status);
            // Another institute's lock doesn't matter.
            h.Db.AttendanceMonthLocks.Add(new AttendanceMonthLock { OrganizationId = OtherOrg, Year = 2027, Month = 5, LockedBy = "x" });
            h.Db.SaveChanges();
            await h.Svc.SubmitAsync(Mentor, Req(new DateOnly(2027, 5, 31), CorrectionTypes.MissedCheckIn, "09:00"));
        }

        [Fact]
        public async Task RecordChangedSinceTheRequest_IsRefused()
        {
            var h = New();
            var row = Punch(h, 101, Tue, (9, 25));
            var req = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckOut, @out: "18:35"));

            row.CheckOut = On(Tue, 17, 0); // HR edited the record directly meanwhile
            h.Db.SaveChanges();
            Assert.Equal("RECORD_CHANGED", (await Refused(() => h.Svc.ApproveAsync(Hr, req.Id, Note()))).Code);
            Assert.Equal(On(Tue, 17, 0), Raw(h, 101, Tue).CheckOut);
            Assert.Equal(CorrectionStatus.Pending, (await h.Svc.GetAsync(Hr, req.Id)).Status);
        }

        [Fact]
        public async Task HrOverride_IsOnlyReplacedWhenTheReviewerSaysSo()
        {
            var h = New();
            Punch(h, 101, Mon, (10, 30), (18, 30));
            await Decide(h, 101, Mon);
            var summary = h.Db.AttendanceDaySummaries.Single(s => s.EmployeeId == 101 && s.Date == Mon);
            await h.Summaries.OverrideAsync(Hr2, summary.AttendanceDaySummaryId, new OverrideDayDto { Status = "Absent", Reason = "Left without notice" });

            var req = await h.Svc.SubmitAsync(Mentor, Req(Mon, CorrectionTypes.PunchTime, "09:25"));
            var refused = await Refused(() => h.Svc.ApproveAsync(Hr, req.Id, Note()));
            Assert.Equal("DAY_OVERRIDDEN", refused.Code);
            Assert.Equal(On(Mon, 10, 30), Raw(h, 101, Mon).CheckIn);

            var done = await h.Svc.ApproveAsync(Hr, req.Id, Note(replace: true));
            Assert.True(done.ReplacedOverride);
            var day = Day(h, 101, Mon);
            Assert.Equal(AttendanceSummarySources.Rule, day.Source);
            Assert.Equal(DailyStatus.Present, day.Status);
            Assert.Null(day.OverrideReason);
            // Step 3: the override itself is logged too; the correction's entry is the second one.
            var log = Assert.Single(h.Db.AttendanceChangeLogs.AsNoTracking().Where(l => l.Source == AttendanceChangeSources.Correction));
            Assert.Single(h.Db.AttendanceChangeLogs.AsNoTracking().Where(l => l.Source == AttendanceChangeSources.DayOverride));
            Assert.Contains("\"daySource\":\"HROverride\"", log.BeforeJson);
            Assert.Contains("\"daySource\":\"Rule\"", log.AfterJson);
        }

        [Fact]
        public async Task TwoReviewersAtOnce_OnlyOneDecisionCounts()
        {
            var name = "hrms-p2-corr-race-" + Guid.NewGuid();
            var a = New(name);
            var req = await a.Svc.SubmitAsync(Mentor, Req(Wed, CorrectionTypes.MissedCheckIn, "09:00"));

            // Reviewer B has the request open (tracked) before reviewer A rejects it.
            var b = Wire(Db(name));
            b.Db.AttendanceCorrectionRequests.Single(r => r.AttendanceCorrectionRequestId == req.Id);
            await a.Svc.RejectAsync(Hr, req.Id, Note("Not valid"));

            Assert.Equal("ALREADY_DECIDED", (await Refused(() => b.Svc.RejectAsync(Hr2, req.Id, Note("Also not valid")))).Code);
            Assert.Equal("ALREADY_DECIDED", (await Refused(() => b.Svc.ApproveAsync(Hr2, req.Id, Note()))).Code);
            var stored = Db(name).AttendanceCorrectionRequests.Single();
            Assert.Equal(CorrectionStatus.Rejected, stored.Status);
            Assert.Equal("User:50", stored.ReviewedBy);
            Assert.Empty(Db(name).EmployeeAttendances);
        }

        // ------------------------------------------------------------------ change history

        [Fact]
        public async Task ChangeHistory_OwnOrHrOnly()
        {
            var h = New();
            var req = await h.Svc.SubmitAsync(Mentor, Req(Wed, CorrectionTypes.MissedCheckIn, "09:00", "18:00"));
            await h.Svc.ApproveAsync(Hr, req.Id, Note());
            var range = (Mon.ToString("yyyy-MM-dd"), Today.ToString("yyyy-MM-dd"));

            Assert.Single(await h.Svc.GetChangesAsync(Mentor, 101, range.Item1, range.Item2));
            Assert.Single(await h.Svc.GetChangesAsync(Hr, 101, range.Item1, range.Item2));
            Assert.Single(await h.Svc.GetChangesAsync(Admin, 101, range.Item1, range.Item2));
            Assert.Equal(403, (await Refused(() => h.Svc.GetChangesAsync(Mentor2, 101, range.Item1, range.Item2))).StatusCode);
            Assert.Empty(await h.Svc.GetChangesAsync(OtherHr, 101, range.Item1, range.Item2));
            Assert.Equal("INVALID_RANGE", (await Refused(() => h.Svc.GetChangesAsync(Hr, 101, range.Item2, range.Item1))).Code);
        }
    }
}
