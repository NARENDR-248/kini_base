using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.StaffAttendance;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// HRMS Phase 1, Step 3: shift, calendar and policy configuration. EF InMemory enforces no unique indexes, so the
    /// service's own duplicate checks are what is tested here (the institute-wide holiday check is needed on MySQL too,
    /// because its unique index allows repeated empty departments).
    /// </summary>
    public class HrmsPhase1SetupTests
    {
        private const int Org = 1;
        private const int OtherOrg = 2;
        private static readonly DateTimeService Clock = new();
        private static DateOnly Today => Clock.Today();

        private static readonly OrganizationActor Admin = new(Org, "OrganizationAdmin:1", true);
        private static readonly OrganizationActor Hr = new(Org, "User:50", false, 50);
        private static readonly OrganizationActor OtherAdmin = new(OtherOrg, "OrganizationAdmin:2", true);

        // ------------------------------------------------------------------ helpers

        private static ApplicationDbContext NewDb()
        {
            var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase("hrms-p1-setup-" + Guid.NewGuid()).Options);
            db.Users.Add(new User { UserId = 50, OrganizationId = Org, FirstName = "Hari", LastName = "R", Email = "hr@t", Phone = "9000000050", Role = UserRole.HR, PasswordHash = "x" });
            AddEmployee(db, 101, Org, "Asha");
            AddEmployee(db, 102, Org, "Bala");
            AddEmployee(db, 103, Org, "Chitra", "RESIGNED");
            AddEmployee(db, 201, OtherOrg, "Other");
            db.Departments.Add(new Models.Department { DepartmentId = 7, OrganizationId = Org, Name = "Training" });
            db.Departments.Add(new Models.Department { DepartmentId = 9, OrganizationId = OtherOrg, Name = "Elsewhere" });
            db.SaveChanges();
            return db;
        }

        private static void AddEmployee(ApplicationDbContext db, int id, int org, string name, string status = "Active") =>
            db.Employees.Add(new Employee { EmployeeId = id, OrganizationId = org, FirstName = name, LastName = "T", Email = $"{id}@t", Phone = "9", Role = "Mentor", Status = status });

        private static AttendanceSetupService Svc(ApplicationDbContext db) => new(db, new WorkCalendarService(db), Clock);

        private static SaveShiftDto Day(string name = "General", string start = "09:30", string end = "18:30") =>
            new() { Name = name, StartTime = start, EndTime = end, BreakMinutes = 60, GraceMinutes = 10, EarlyLeaveMinutes = 10, HalfDayMinMinutes = 240, FullDayMinMinutes = 420 };

        private static string D(DateOnly d) => AttendanceSetupService.DateText(d);

        private static async Task<StaffAttendanceException> Refused(Func<Task> act) => await Assert.ThrowsAsync<StaffAttendanceException>(act);

        // ------------------------------------------------------------------ shifts

        [Fact]
        public async Task Shift_FirstBecomesDefault_SecondDoesNot()
        {
            var svc = Svc(NewDb());
            var first = await svc.CreateShiftAsync(Admin, Day());
            var second = await svc.CreateShiftAsync(Admin, Day("Morning", "07:00", "15:00"));
            Assert.True(first.IsDefault);
            Assert.False(second.IsDefault);
            Assert.Equal(480, first.ScheduledMinutes); // 9h less a 60-minute break
            Assert.Equal("Institute admin", first.UpdatedBy);
        }

        [Theory]
        [InlineData("22:00", "06:00", 60, 240, 420, "endTime")]       // night shift (D1: not yet)
        [InlineData("09:30", "09:30", 0, 240, 420, "endTime")]        // zero length
        [InlineData("09:30", "18:30", 540, 240, 420, "breakMinutes")] // break as long as the shift
        [InlineData("09:30", "18:30", 60, 420, 420, "halfDayMinMinutes")]
        [InlineData("09:30", "18:30", 60, 240, 481, "fullDayMinMinutes")] // more than the 480 working minutes
        [InlineData("9.30", "18:30", 60, 240, 420, "startTime")]
        public async Task Shift_InvalidValues_Refused(string start, string end, int brk, int half, int full, string field)
        {
            var dto = Day(start: start, end: end);
            dto.BreakMinutes = brk; dto.HalfDayMinMinutes = half; dto.FullDayMinMinutes = full;
            var ex = await Refused(() => Svc(NewDb()).CreateShiftAsync(Admin, dto));
            Assert.Equal(400, ex.StatusCode);
            Assert.Contains(field, ((Dictionary<string, string>)ex.Details!).Keys);
        }

        [Fact]
        public async Task Shift_CrossesMidnightFlag_Refused()
        {
            var dto = Day(); dto.CrossesMidnight = true;
            var ex = await Refused(() => Svc(NewDb()).CreateShiftAsync(Admin, dto));
            Assert.Equal("VALIDATION_FAILED", ex.Code);
        }

        [Fact]
        public async Task Shift_GraceOver120_Refused()
        {
            var dto = Day(); dto.GraceMinutes = 121;
            var ex = await Refused(() => Svc(NewDb()).CreateShiftAsync(Admin, dto));
            Assert.Contains("graceMinutes", ((Dictionary<string, string>)ex.Details!).Keys);
        }

        [Fact]
        public async Task Shift_DuplicateName_CaseInsensitive_Refused()
        {
            var svc = Svc(NewDb());
            await svc.CreateShiftAsync(Admin, Day("General"));
            var ex = await Refused(() => svc.CreateShiftAsync(Admin, Day("general")));
            Assert.Equal("SHIFT_NAME_TAKEN", ex.Code);
        }

        [Fact]
        public async Task Shift_SameNameInAnotherInstitute_Allowed()
        {
            var db = NewDb();
            await Svc(db).CreateShiftAsync(Admin, Day("General"));
            var other = await Svc(db).CreateShiftAsync(OtherAdmin, Day("General"));
            Assert.True(other.IsDefault);
        }

        [Fact]
        public async Task Shift_SetDefault_MovesTheFlag()
        {
            var svc = Svc(NewDb());
            var a = await svc.CreateShiftAsync(Admin, Day("A"));
            var b = await svc.CreateShiftAsync(Admin, Day("B", "08:00", "17:00"));
            await svc.SetDefaultShiftAsync(Hr, b.ShiftId);
            var list = await svc.GetShiftsAsync(Admin, false);
            Assert.False(list.Single(s => s.ShiftId == a.ShiftId).IsDefault);
            Assert.True(list.Single(s => s.ShiftId == b.ShiftId).IsDefault);
            Assert.Equal("Hari R", list.Single(s => s.ShiftId == b.ShiftId).UpdatedBy);
        }

        [Fact]
        public async Task Shift_OtherInstitute_NotFound()
        {
            var db = NewDb();
            var a = await Svc(db).CreateShiftAsync(Admin, Day());
            var ex = await Refused(() => Svc(db).UpdateShiftAsync(OtherAdmin, a.ShiftId, Day("Hijack")));
            Assert.Equal(404, ex.StatusCode);
            Assert.Empty(await Svc(db).GetShiftsAsync(OtherAdmin, true));
        }

        [Fact]
        public async Task Shift_DeleteDefault_Refused()
        {
            var svc = Svc(NewDb());
            var a = await svc.CreateShiftAsync(Admin, Day());
            Assert.Equal("SHIFT_IS_DEFAULT", (await Refused(() => svc.DeleteShiftAsync(Admin, a.ShiftId))).Code);
        }

        [Fact]
        public async Task Shift_DeleteWhileAssigned_Refused()
        {
            var svc = Svc(NewDb());
            await svc.CreateShiftAsync(Admin, Day());
            var b = await svc.CreateShiftAsync(Admin, Day("Late", "11:00", "20:00"));
            await svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = b.ShiftId, EffectiveFrom = D(Today) });
            Assert.Equal("SHIFT_IN_USE", (await Refused(() => svc.DeleteShiftAsync(Admin, b.ShiftId))).Code);
        }

        [Fact]
        public async Task Shift_DeleteUsedInPast_Deactivates_UnusedIsDeleted()
        {
            var db = NewDb();
            var svc = Svc(db);
            await svc.CreateShiftAsync(Admin, Day());
            var past = await svc.CreateShiftAsync(Admin, Day("Past", "08:00", "17:00"));
            var unused = await svc.CreateShiftAsync(Admin, Day("Unused", "10:00", "19:00"));
            db.ShiftAssignments.Add(new ShiftAssignment { OrganizationId = Org, EmployeeId = 101, ShiftId = past.ShiftId, EffectiveFrom = Today.AddDays(-40), EffectiveTo = Today.AddDays(-10) });
            db.SaveChanges();

            Assert.Contains("deactivated", await svc.DeleteShiftAsync(Admin, past.ShiftId));
            Assert.Contains("deleted", await svc.DeleteShiftAsync(Admin, unused.ShiftId));
            var all = await svc.GetShiftsAsync(Admin, true);
            Assert.False(all.Single(s => s.ShiftId == past.ShiftId).IsActive);
            Assert.DoesNotContain(all, s => s.ShiftId == unused.ShiftId);
            Assert.DoesNotContain(await svc.GetShiftsAsync(Admin, false), s => s.ShiftId == past.ShiftId);
        }

        // ------------------------------------------------------------------ assignments (D2)

        private static async Task<(AttendanceSetupService Svc, ApplicationDbContext Db, int A, int B)> TwoShifts()
        {
            var db = NewDb();
            var svc = Svc(db);
            var a = await svc.CreateShiftAsync(Admin, Day("General"));
            var b = await svc.CreateShiftAsync(Admin, Day("Morning", "07:00", "15:00"));
            return (svc, db, a.ShiftId, b.ShiftId);
        }

        [Fact]
        public async Task Assign_Bulk_CreatesOnePerEmployee_AndRecordsWho()
        {
            var (svc, _, _, b) = await TwoShifts();
            var r = await svc.AssignShiftAsync(Hr, new CreateAssignmentDto { EmployeeIds = { 101, 102, 101 }, ShiftId = b, EffectiveFrom = D(Today) });
            Assert.Equal(2, r.Created);
            var list = await svc.GetShiftAssignmentsAsync(Admin, null);
            Assert.Equal(2, list.Count);
            Assert.All(list, a => Assert.Equal("Hari R", a.AssignedBy));
        }

        [Fact]
        public async Task Assign_ChangeFromDate_EndsOpenEndedPrevious()
        {
            var (svc, _, a, b) = await TwoShifts();
            await svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = a, EffectiveFrom = D(Today.AddDays(-30)) });
            var r = await svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = b, EffectiveFrom = D(Today.AddDays(5)) });
            Assert.Equal(new[] { "Asha T" }, r.ClosedPrevious);
            var list = await svc.GetShiftAssignmentsAsync(Admin, 101);
            Assert.Equal(D(Today.AddDays(4)), list.Single(x => x.ShiftId == a).EffectiveTo);
            Assert.Null(list.Single(x => x.ShiftId == b).EffectiveTo);
        }

        [Fact]
        public async Task Assign_TemporaryChange_ResumesPreviousShiftAfter()
        {
            var (svc, _, a, b) = await TwoShifts();
            await svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = a, EffectiveFrom = D(Today.AddDays(-30)) });
            await svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = b, EffectiveFrom = D(Today.AddDays(2)), EffectiveTo = D(Today.AddDays(8)) });
            var list = (await svc.GetShiftAssignmentsAsync(Admin, 101)).OrderBy(x => x.EffectiveFrom).ToList();
            Assert.Equal(3, list.Count);
            Assert.Equal((a, D(Today.AddDays(1))), (list[0].ShiftId, list[0].EffectiveTo));
            Assert.Equal((b, D(Today.AddDays(8))), (list[1].ShiftId, list[1].EffectiveTo));
            Assert.Equal((a, D(Today.AddDays(9)), (string?)null), (list[2].ShiftId, list[2].EffectiveFrom, list[2].EffectiveTo));
        }

        [Fact]
        public async Task Assign_OverlapWithDatedRange_Refused_AndNothingSaved()
        {
            var (svc, _, a, b) = await TwoShifts();
            await svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = a, EffectiveFrom = D(Today), EffectiveTo = D(Today.AddDays(10)) });
            var ex = await Refused(() => svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 102, 101 }, ShiftId = b, EffectiveFrom = D(Today.AddDays(5)) }));
            Assert.Equal("ASSIGNMENT_OVERLAP", ex.Code);
            Assert.Contains("Asha T", ex.Message);
            Assert.Single(await svc.GetShiftAssignmentsAsync(Admin, null)); // Bala's was not saved either
        }

        [Fact]
        public async Task Assign_SameStartAsOpenEnded_Refused()
        {
            var (svc, _, a, b) = await TwoShifts();
            await svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = a, EffectiveFrom = D(Today) });
            Assert.Equal("ASSIGNMENT_OVERLAP", (await Refused(() => svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = b, EffectiveFrom = D(Today) }))).Code);
        }

        [Theory]
        [InlineData(201)] // another institute's employee
        [InlineData(103)] // resigned
        [InlineData(999)] // unknown
        public async Task Assign_NotActiveStaffOfInstitute_Refused(int employeeId)
        {
            var (svc, _, a, _) = await TwoShifts();
            Assert.Equal("EMPLOYEE_NOT_FOUND", (await Refused(() => svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { employeeId }, ShiftId = a, EffectiveFrom = D(Today) }))).Code);
        }

        [Fact]
        public async Task Assign_EndBeforeStart_Refused()
        {
            var (svc, _, a, _) = await TwoShifts();
            var ex = await Refused(() => svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = a, EffectiveFrom = D(Today), EffectiveTo = D(Today.AddDays(-1)) }));
            Assert.Contains("effectiveTo", ((Dictionary<string, string>)ex.Details!).Keys);
        }

        [Fact]
        public async Task Assign_OtherInstitutesShift_NotFound()
        {
            var db = NewDb();
            var foreign = await Svc(db).CreateShiftAsync(OtherAdmin, Day());
            Assert.Equal(404, (await Refused(() => Svc(db).AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = foreign.ShiftId, EffectiveFrom = D(Today) }))).StatusCode);
        }

        [Fact]
        public async Task Assign_IntoLockedMonth_Refused_DeleteToo()
        {
            var (svc, db, a, _) = await TwoShifts();
            var last = Today.AddMonths(-1);
            db.ShiftAssignments.Add(new ShiftAssignment { OrganizationId = Org, EmployeeId = 102, ShiftId = a, EffectiveFrom = new DateOnly(last.Year, last.Month, 1), EffectiveTo = new DateOnly(last.Year, last.Month, 20) });
            db.AttendanceMonthLocks.Add(new AttendanceMonthLock { OrganizationId = Org, Year = last.Year, Month = last.Month, LockedBy = "x" });
            db.SaveChanges();
            var ex = await Refused(() => svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = a, EffectiveFrom = D(new DateOnly(last.Year, last.Month, 15)) }));
            Assert.Equal("MONTH_LOCKED", ex.Code);
            var existing = (await svc.GetShiftAssignmentsAsync(Admin, 102)).Single();
            Assert.Equal("MONTH_LOCKED", (await Refused(() => svc.DeleteShiftAssignmentAsync(Admin, existing.ShiftAssignmentId))).Code);
            // Starting this month is still allowed.
            Assert.Equal(1, (await svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = a, EffectiveFrom = D(new DateOnly(Today.Year, Today.Month, 1)) })).Created);
        }

        [Fact]
        public async Task Assign_LockInAnotherInstitute_DoesNotBlock()
        {
            var (svc, db, a, _) = await TwoShifts();
            db.AttendanceMonthLocks.Add(new AttendanceMonthLock { OrganizationId = OtherOrg, Year = Today.Year, Month = Today.Month, LockedBy = "x" });
            db.SaveChanges();
            Assert.Equal(1, (await svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = a, EffectiveFrom = D(Today) })).Created);
        }

        // ------------------------------------------------------------------ holidays (D3)

        private static SaveHolidayDto Hol(DateOnly date, string name = "Festival", string type = "Public", int? dept = null) =>
            new() { Date = D(date), Name = name, Type = type, DepartmentId = dept };

        [Fact]
        public async Task Holiday_Create_ListByYear_OnlyThisInstitute()
        {
            var db = NewDb();
            var date = new DateOnly(Today.Year, 12, 25);
            var h = await Svc(db).CreateHolidayAsync(Hr, Hol(date, "Christmas"));
            await Svc(db).CreateHolidayAsync(OtherAdmin, Hol(date, "Theirs"));
            var list = await Svc(db).GetHolidaysAsync(Admin, Today.Year);
            Assert.Equal("Christmas", Assert.Single(list).Name);
            Assert.Equal(date.DayOfWeek.ToString(), h.Weekday);
            Assert.Equal("Hari R", h.CreatedBy);
        }

        [Fact]
        public async Task Holiday_InstituteWideDuplicate_Refused_ThoughMySqlIndexWouldAllowIt()
        {
            var svc = Svc(NewDb());
            var date = Today.AddDays(20);
            await svc.CreateHolidayAsync(Admin, Hol(date));
            var ex = await Refused(() => svc.CreateHolidayAsync(Admin, Hol(date, "Again")));
            Assert.Equal("HOLIDAY_EXISTS", ex.Code);
            Assert.Contains("whole institute", ex.Message);
        }

        [Fact]
        public async Task Holiday_DepartmentOnInstituteWideDate_Refused_AndViceVersa()
        {
            var svc = Svc(NewDb());
            var d1 = Today.AddDays(20);
            var d2 = Today.AddDays(21);
            await svc.CreateHolidayAsync(Admin, Hol(d1));
            Assert.Equal("HOLIDAY_EXISTS", (await Refused(() => svc.CreateHolidayAsync(Admin, Hol(d1, dept: 7)))).Code);
            await svc.CreateHolidayAsync(Admin, Hol(d2, dept: 7));
            Assert.Equal("HOLIDAY_EXISTS", (await Refused(() => svc.CreateHolidayAsync(Admin, Hol(d2)))).Code);
        }

        [Fact]
        public async Task Holiday_OtherInstitutesDepartment_Refused()
        {
            var ex = await Refused(() => Svc(NewDb()).CreateHolidayAsync(Admin, Hol(Today.AddDays(3), dept: 9)));
            Assert.Contains("departmentId", ((Dictionary<string, string>)ex.Details!).Keys);
        }

        [Theory]
        [InlineData("2026-13-01", "Bad", "Public", "date")]
        [InlineData("2026-12-25", "", "Public", "name")]
        [InlineData("2026-12-25", "X", "Floating", "type")]
        public async Task Holiday_InvalidFields_Refused(string date, string name, string type, string field)
        {
            var ex = await Refused(() => Svc(NewDb()).CreateHolidayAsync(Admin, new SaveHolidayDto { Date = date, Name = name, Type = type }));
            Assert.Contains(field, ((Dictionary<string, string>)ex.Details!).Keys);
        }

        [Fact]
        public async Task Holiday_TypeIsCaseInsensitive_AndStoredCanonical()
        {
            var h = await Svc(NewDb()).CreateHolidayAsync(Admin, Hol(Today.AddDays(9), type: "optional"));
            Assert.Equal("Optional", h.Type);
        }

        [Fact]
        public async Task Holiday_UpdateMovesDate_AndChecksClash()
        {
            var svc = Svc(NewDb());
            var a = await svc.CreateHolidayAsync(Admin, Hol(Today.AddDays(10), "A"));
            await svc.CreateHolidayAsync(Admin, Hol(Today.AddDays(11), "B"));
            Assert.Equal("HOLIDAY_EXISTS", (await Refused(() => svc.UpdateHolidayAsync(Admin, a.HolidayId, Hol(Today.AddDays(11), "A")))).Code);
            var moved = await svc.UpdateHolidayAsync(Admin, a.HolidayId, Hol(Today.AddDays(12), "A renamed"));
            Assert.Equal((D(Today.AddDays(12)), "A renamed"), (moved.Date, moved.Name));
            // Saving without changing the date does not clash with itself.
            await svc.UpdateHolidayAsync(Admin, a.HolidayId, Hol(Today.AddDays(12), "A again"));
        }

        [Fact]
        public async Task Holiday_DeleteInLockedMonth_Refused_OpenMonthAllowed()
        {
            var db = NewDb();
            var svc = Svc(db);
            var lockedDay = new DateOnly(Today.AddMonths(-1).Year, Today.AddMonths(-1).Month, 10);
            db.Holidays.Add(new Holiday { OrganizationId = Org, Date = lockedDay, Name = "Old", Type = HolidayTypes.Public });
            db.AttendanceMonthLocks.Add(new AttendanceMonthLock { OrganizationId = Org, Year = lockedDay.Year, Month = lockedDay.Month, LockedBy = "x" });
            db.SaveChanges();
            var old = db.Holidays.Single(h => h.Name == "Old");
            Assert.Equal("MONTH_LOCKED", (await Refused(() => svc.DeleteHolidayAsync(Admin, old.HolidayId))).Code);
            Assert.Equal("MONTH_LOCKED", (await Refused(() => svc.CreateHolidayAsync(Admin, Hol(lockedDay.AddDays(1))))).Code);
            var open = await svc.CreateHolidayAsync(Admin, Hol(Today.AddDays(4)));
            await svc.DeleteHolidayAsync(Admin, open.HolidayId);
            Assert.DoesNotContain(await svc.GetHolidaysAsync(Admin, Today.AddDays(4).Year), h => h.HolidayId == open.HolidayId);
        }

        [Fact]
        public async Task Holiday_Import_AllOrNothing_WithRowErrors()
        {
            var db = NewDb();
            var svc = Svc(db);
            var y = Today.Year + 1;
            await svc.CreateHolidayAsync(Admin, Hol(new DateOnly(y, 1, 26), "Republic Day"));
            var ex = await Refused(() => svc.ImportHolidaysAsync(Admin, new ImportHolidaysDto
            {
                Rows =
                {
                    Hol(new DateOnly(y, 8, 15), "Independence Day"),
                    Hol(new DateOnly(y, 1, 26), "Republic Day again"), // already exists
                    new SaveHolidayDto { Date = "15/08", Name = "Bad date" },
                    Hol(new DateOnly(y, 10, 2), "Gandhi Jayanti"),
                    Hol(new DateOnly(y, 10, 2), "Duplicate in file"),
                },
            }));
            Assert.Equal("IMPORT_ROWS_INVALID", ex.Code);
            Assert.StartsWith("3 of 5 rows", ex.Message);
            Assert.Single(await svc.GetHolidaysAsync(Admin, y)); // nothing imported

            var n = await svc.ImportHolidaysAsync(Admin, new ImportHolidaysDto { Rows = { Hol(new DateOnly(y, 8, 15), "Independence Day"), Hol(new DateOnly(y, 10, 2), "Gandhi Jayanti", "Restricted") } });
            Assert.Equal(2, n);
            Assert.Equal(3, (await svc.GetHolidaysAsync(Admin, y)).Count);
        }

        [Fact]
        public async Task Holiday_Import_EmptyOrTooMany_Refused()
        {
            var svc = Svc(NewDb());
            Assert.Equal("INVALID_IMPORT", (await Refused(() => svc.ImportHolidaysAsync(Admin, new ImportHolidaysDto()))).Code);
            var many = new ImportHolidaysDto { Rows = Enumerable.Range(0, 367).Select(i => Hol(new DateOnly(2030, 1, 1).AddDays(i))).ToList() };
            Assert.Equal("INVALID_IMPORT", (await Refused(() => svc.ImportHolidaysAsync(Admin, many))).Code);
        }

        // ------------------------------------------------------------------ weekly offs (D3)

        private static SaveWeeklyOffPolicyDto Pattern(string name, params (string Day, int[]? Weeks)[] rules) =>
            new() { Name = name, Rules = rules.Select(r => new WeeklyOffRuleDto { Day = r.Day, Weeks = r.Weeks?.ToList() }).ToList() };

        [Fact]
        public async Task WeeklyOff_Create_FirstIsDefault_Described()
        {
            var svc = Svc(NewDb());
            var p = await svc.CreateWeeklyOffPolicyAsync(Admin, Pattern("Standard", ("sunday", null), ("Saturday", new[] { 4, 2, 2 })));
            Assert.True(p.IsDefault);
            Assert.Equal("Sunday; 2nd and 4th Saturday", p.Description);
            Assert.Equal(new List<int> { 2, 4 }, p.Rules.Single(r => r.Day == "Saturday").Weeks);
            var second = await svc.CreateWeeklyOffPolicyAsync(Admin, Pattern("Sunday only", ("Sunday", null)));
            Assert.False(second.IsDefault);
        }

        [Theory]
        [InlineData("Funday", null, "Unknown day")]
        [InlineData("Saturday", 6, "between 1 and 5")]
        public async Task WeeklyOff_InvalidRule_Refused(string day, int? week, string message)
        {
            var dto = Pattern("P", (day, week is int w ? new[] { w } : null));
            var ex = await Refused(() => Svc(NewDb()).CreateWeeklyOffPolicyAsync(Admin, dto));
            Assert.Contains(message, ((Dictionary<string, string>)ex.Details!)["rules"]);
        }

        [Fact]
        public async Task WeeklyOff_SameDayTwice_Refused_DuplicateName_Refused()
        {
            var svc = Svc(NewDb());
            var ex = await Refused(() => svc.CreateWeeklyOffPolicyAsync(Admin, Pattern("P", ("Saturday", new[] { 2 }), ("saturday", new[] { 4 }))));
            Assert.Contains("only once", ((Dictionary<string, string>)ex.Details!)["rules"]);
            await svc.CreateWeeklyOffPolicyAsync(Admin, Pattern("Standard", ("Sunday", null)));
            Assert.Equal("POLICY_NAME_TAKEN", (await Refused(() => svc.CreateWeeklyOffPolicyAsync(Admin, Pattern("STANDARD", ("Sunday", null))))).Code);
        }

        [Fact]
        public async Task WeeklyOff_NoRules_IsAllowed_MeansNoWeeklyOff()
        {
            var p = await Svc(NewDb()).CreateWeeklyOffPolicyAsync(Admin, Pattern("Seven days"));
            Assert.Equal("No weekly off", p.Description);
        }

        [Fact]
        public async Task WeeklyOff_DeleteDefaultOrInUse_Refused()
        {
            var svc = Svc(NewDb());
            var std = await svc.CreateWeeklyOffPolicyAsync(Admin, Pattern("Standard", ("Sunday", null)));
            var alt = await svc.CreateWeeklyOffPolicyAsync(Admin, Pattern("Alt", ("Friday", null)));
            Assert.Equal("POLICY_IS_DEFAULT", (await Refused(() => svc.DeleteWeeklyOffPolicyAsync(Admin, std.WeeklyOffPolicyId))).Code);
            await svc.AssignWeeklyOffAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, WeeklyOffPolicyId = alt.WeeklyOffPolicyId, EffectiveFrom = D(Today) });
            Assert.Equal("POLICY_IN_USE", (await Refused(() => svc.DeleteWeeklyOffPolicyAsync(Admin, alt.WeeklyOffPolicyId))).Code);
            var assignment = (await svc.GetEmployeeWeeklyOffsAsync(Admin, 101)).Single();
            Assert.Equal("Alt", assignment.PolicyName);
            await svc.DeleteEmployeeWeeklyOffAsync(Admin, assignment.EmployeeWeeklyOffId);
            await svc.DeleteWeeklyOffPolicyAsync(Admin, alt.WeeklyOffPolicyId);
            Assert.Single(await svc.GetWeeklyOffPoliciesAsync(Admin));
        }

        [Fact]
        public async Task WeeklyOff_AssignmentOverlap_UsesSameRules()
        {
            var svc = Svc(NewDb());
            var alt = await svc.CreateWeeklyOffPolicyAsync(Admin, Pattern("Alt", ("Friday", null)));
            await svc.AssignWeeklyOffAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, WeeklyOffPolicyId = alt.WeeklyOffPolicyId, EffectiveFrom = D(Today), EffectiveTo = D(Today.AddDays(30)) });
            Assert.Equal("ASSIGNMENT_OVERLAP", (await Refused(() => svc.AssignWeeklyOffAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, WeeklyOffPolicyId = alt.WeeklyOffPolicyId, EffectiveFrom = D(Today.AddDays(3)) }))).Code);
        }

        // ------------------------------------------------------------------ policy (D4–D6)

        [Fact]
        public async Task Policy_DefaultsBeforeSaving_ReproduceTodaysBehaviour()
        {
            var p = await Svc(NewDb()).GetPolicyAsync(Hr);
            Assert.False(p.IsSaved);
            Assert.False(p.CanEdit);
            Assert.Equal(120, p.MissedCheckoutGraceMinutes);
            Assert.Null(p.LatesPerHalfDay);
            Assert.False(p.IncompleteIsPayable);
            Assert.True(p.HolidayPaid && p.WeeklyOffPaid);
            Assert.False(p.SandwichRule || p.RequireApprovedDevice || p.SingleStaffSession);
        }

        [Fact]
        public async Task Policy_HrCannotSave_EvenWithShiftsEdit()
        {
            var ex = await Refused(() => Svc(NewDb()).SavePolicyAsync(Hr, new SaveAttendancePolicyDto()));
            Assert.Equal(403, ex.StatusCode);
        }

        [Fact]
        public async Task Policy_AdminSaves_PerInstitute()
        {
            var db = NewDb();
            var saved = await Svc(db).SavePolicyAsync(Admin, new SaveAttendancePolicyDto { LatesPerHalfDay = 3, SandwichRule = true, MissedCheckoutGraceMinutes = 90 });
            Assert.True(saved.IsSaved);
            Assert.Equal((3, true, 90), (saved.LatesPerHalfDay, saved.SandwichRule, saved.MissedCheckoutGraceMinutes));
            Assert.Equal("Institute admin", saved.UpdatedBy);
            Assert.False((await Svc(db).GetPolicyAsync(OtherAdmin)).IsSaved);
        }

        [Theory]
        [InlineData(0, 120, "latesPerHalfDay")]
        [InlineData(32, 120, "latesPerHalfDay")]
        [InlineData(null, 721, "missedCheckoutGraceMinutes")]
        public async Task Policy_InvalidValues_Refused(int? lates, int grace, string field)
        {
            var ex = await Refused(() => Svc(NewDb()).SavePolicyAsync(Admin, new SaveAttendancePolicyDto { LatesPerHalfDay = lates, MissedCheckoutGraceMinutes = grace }));
            Assert.Contains(field, ((Dictionary<string, string>)ex.Details!).Keys);
        }

        // ------------------------------------------------------------------ work calendar

        [Fact]
        public async Task Calendar_DefaultShiftAndWeeklyOff_Apply_WithoutAssignments()
        {
            var svc = Svc(NewDb());
            await svc.CreateShiftAsync(Admin, Day());
            await svc.CreateWeeklyOffPolicyAsync(Admin, Pattern("Standard", ("Sunday", null), ("Saturday", new[] { 2, 4 })));
            await svc.CreateHolidayAsync(Admin, Hol(new DateOnly(2026, 12, 25), "Christmas"));
            var cal = await svc.GetWorkCalendarAsync(Admin, 101, 2026, 12);
            // December 2026: 31 days, 4 Sundays, 2 of its 4 Saturdays (12th, 26th), Christmas on a Friday.
            Assert.Equal(31, cal.Days.Count);
            Assert.Equal((6, 1, 24), (cal.WeeklyOffs, cal.Holidays, cal.ScheduledDays));
            var christmas = cal.Days.Single(d => d.Date == "2026-12-25");
            Assert.False(christmas.IsScheduled);
            Assert.Equal("Christmas", christmas.Holiday);
            Assert.True(cal.Days.Single(d => d.Date == "2026-12-05").IsScheduled); // 1st Saturday works
            Assert.True(cal.Days.Single(d => d.Date == "2026-12-12").IsWeeklyOff);
            var monday = cal.Days.Single(d => d.Date == "2026-12-14");
            Assert.Equal(("General", "09:30–18:30", 480), (monday.ShiftName, monday.ShiftTime, monday.ScheduledMinutes));
        }

        [Fact]
        public async Task Calendar_AssignmentAndOverride_BeatDefaults_OnlyInTheirRange()
        {
            var svc = Svc(NewDb());
            await svc.CreateShiftAsync(Admin, Day());
            var morning = await svc.CreateShiftAsync(Admin, Day("Morning", "07:00", "15:00"));
            await svc.CreateWeeklyOffPolicyAsync(Admin, Pattern("Standard", ("Sunday", null)));
            var friday = await svc.CreateWeeklyOffPolicyAsync(Admin, Pattern("Friday off", ("Friday", null)));
            await svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, ShiftId = morning.ShiftId, EffectiveFrom = "2026-12-10", EffectiveTo = "2026-12-20" });
            await svc.AssignWeeklyOffAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 101 }, WeeklyOffPolicyId = friday.WeeklyOffPolicyId, EffectiveFrom = "2026-12-14" });

            var cal = await svc.GetWorkCalendarAsync(Admin, 101, 2026, 12);
            Assert.Equal("General", cal.Days.Single(d => d.Date == "2026-12-09").ShiftName);
            Assert.Equal("Morning", cal.Days.Single(d => d.Date == "2026-12-10").ShiftName);
            Assert.Equal("General", cal.Days.Single(d => d.Date == "2026-12-21").ShiftName);
            Assert.True(cal.Days.Single(d => d.Date == "2026-12-13").IsWeeklyOff);  // Sunday, before the override
            Assert.False(cal.Days.Single(d => d.Date == "2026-12-20").IsWeeklyOff); // Sunday, override says Friday
            Assert.True(cal.Days.Single(d => d.Date == "2026-12-18").IsWeeklyOff);  // Friday under the override
            Assert.Equal(4, (await svc.GetWorkCalendarAsync(Admin, 102, 2026, 12)).Days.Count(d => d.IsWeeklyOff)); // Bala keeps the Sunday default
        }

        [Fact]
        public async Task Calendar_OptionalHolidayIsWorkingDay_DepartmentHolidayOnlyForThatDepartment()
        {
            var db = NewDb();
            db.EmployeeProfiles.Add(new Models.EmployeeProfile.EmployeeProfile { OrganizationId = Org, EmployeeId = 101, EmployeeCode = "E1", DepartmentId = 7 });
            db.SaveChanges();
            var svc = Svc(db);
            await svc.CreateHolidayAsync(Admin, Hol(new DateOnly(2026, 12, 15), "Optional", "Optional"));
            await svc.CreateHolidayAsync(Admin, Hol(new DateOnly(2026, 12, 16), "Training day off", dept: 7));
            var asha = await svc.GetWorkCalendarAsync(Admin, 101, 2026, 12);
            var bala = await svc.GetWorkCalendarAsync(Admin, 102, 2026, 12);
            Assert.True(asha.Days.Single(d => d.Date == "2026-12-15").IsScheduled);
            Assert.False(asha.Days.Single(d => d.Date == "2026-12-16").IsScheduled);
            Assert.True(bala.Days.Single(d => d.Date == "2026-12-16").IsScheduled);
        }

        [Fact]
        public async Task Calendar_JoiningAndExitDates_LimitEmployment()
        {
            var db = NewDb();
            db.EmployeeProfiles.Add(new Models.EmployeeProfile.EmployeeProfile { OrganizationId = Org, EmployeeId = 101, EmployeeCode = "E1", JoiningDate = new DateTime(2026, 12, 8) });
            db.Employees.Find(101)!.ExitDate = new DateOnly(2026, 12, 22);
            db.SaveChanges();
            var cal = await Svc(db).GetWorkCalendarAsync(Admin, 101, 2026, 12);
            Assert.False(cal.Days.Single(d => d.Date == "2026-12-07").Employed);
            Assert.True(cal.Days.Single(d => d.Date == "2026-12-08").Employed);
            Assert.True(cal.Days.Single(d => d.Date == "2026-12-22").Employed);
            Assert.False(cal.Days.Single(d => d.Date == "2026-12-23").Employed);
            Assert.Equal(15, cal.ScheduledDays); // 8th–22nd, no shift or weekly off configured
        }

        [Fact]
        public async Task Calendar_OtherInstitutesEmployee_NotFound()
        {
            Assert.Equal(404, (await Refused(() => Svc(NewDb()).GetWorkCalendarAsync(Admin, 201, 2026, 12))).StatusCode);
        }

        [Fact]
        public async Task Calendar_RangeOver62Days_Refused()
        {
            var db = NewDb();
            var ex = await Refused(() => new WorkCalendarService(db).ResolveAsync(Org, new[] { 101 }, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 5)));
            Assert.Equal("INVALID_RANGE", ex.Code);
        }

        // ------------------------------------------------------------------ overview and staff list

        [Fact]
        public async Task Employees_ExcludeResignedAndOtherInstitutes_ShowTodaysShift()
        {
            var svc = Svc(NewDb());
            await svc.CreateShiftAsync(Admin, Day());
            var morning = await svc.CreateShiftAsync(Admin, Day("Morning", "07:00", "15:00"));
            await svc.AssignShiftAsync(Admin, new CreateAssignmentDto { EmployeeIds = { 102 }, ShiftId = morning.ShiftId, EffectiveFrom = D(Today) });
            var staff = await svc.GetEmployeesAsync(Admin);
            Assert.Equal(new[] { 101, 102 }, staff.Select(s => s.EmployeeId).OrderBy(x => x));
            Assert.Equal(("General", true), (staff.Single(s => s.EmployeeId == 101).ShiftName, staff.Single(s => s.EmployeeId == 101).IsDefaultShift));
            Assert.Equal(("Morning", false), (staff.Single(s => s.EmployeeId == 102).ShiftName, staff.Single(s => s.EmployeeId == 102).IsDefaultShift));

            var overview = await svc.GetOverviewAsync(Hr);
            Assert.Equal((2, "General", 2, 1, false), (overview.ActiveShifts, overview.DefaultShift, overview.Staff, overview.StaffOnDefaultShift, overview.CanEditPolicy));
            Assert.Equal("Training", Assert.Single(overview.Departments).Name);
        }

        // ------------------------------------------------------------------ authorization

        private static ClaimsPrincipal Principal(int userId, string role) =>
            new(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, role),
                new Claim("OrganizationId", Org.ToString()),
            }, "Test"));

        private static IAuthorizationService Authz(ApplicationDbContext db)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAuthorization();
            services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
            services.AddScoped(_ => db);
            services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
            return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<IAuthorizationService>();
        }

        private static ApplicationDbContext AuthDb(bool grantView, bool grantEdit)
        {
            var db = NewDb();
            db.Users.Add(new User { UserId = 60, OrganizationId = Org, FirstName = "Org", LastName = "User", Email = "o@t", Phone = "9000000060", Role = UserRole.Organization, PasswordHash = "x" });
            db.Employees.Add(new Employee { EmployeeId = 150, OrganizationId = Org, UserId = 50, FirstName = "Hari", LastName = "R", Email = "hr@t", Phone = "9", Role = "HR", Status = "Active" });
            var shifts = new Permission { Module = "Shifts", IsActive = true };
            db.Permissions.Add(shifts);
            db.SaveChanges();
            // The migration seeds this global row: Organization role only, no HR default.
            db.RolePermissions.Add(new RolePermission { Role = UserRole.Organization, OrganizationId = null, PermissionId = shifts.PermissionId, CanView = true, CanAdd = true, CanEdit = true, CanDelete = true, CanAccess = true });
            if (grantView || grantEdit)
                db.EmployeePermissions.Add(new EmployeePermission { EmployeeId = 150, PermissionId = shifts.PermissionId, CanView = grantView, CanEdit = grantEdit, CanAccess = true });
            db.SaveChanges();
            return db;
        }

        private static async Task<bool> Allowed(ApplicationDbContext db, ClaimsPrincipal user, string action) =>
            (await Authz(db).AuthorizeAsync(user, null, $"Permission:Shifts:{action}")).Succeeded;

        [Fact]
        public async Task Authz_HrWithoutGrant_Denied_NoDefault()
        {
            var db = AuthDb(false, false);
            Assert.False(await Allowed(db, Principal(50, "HR"), "View"));
            Assert.False(await Allowed(db, Principal(50, "HR"), "Edit"));
        }

        [Fact]
        public async Task Authz_HrWithViewOnly_CanViewNotEdit()
        {
            var db = AuthDb(true, false);
            Assert.True(await Allowed(db, Principal(50, "HR"), "View"));
            Assert.False(await Allowed(db, Principal(50, "HR"), "Edit"));
        }

        [Fact]
        public async Task Authz_OrganizationAdminAndOrganizationRole_Allowed()
        {
            var db = AuthDb(false, false);
            Assert.True(await Allowed(db, Principal(1, "OrganizationAdmin"), "Delete"));
            Assert.True(await Allowed(db, Principal(60, "Organization"), "Edit"));
        }

        [Fact]
        public void Controller_EveryAction_RequiresAShiftsPermission()
        {
            var actions = typeof(AttendanceSetupController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes().Any(a => a is Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute)).ToList();
            Assert.True(actions.Count >= 25);
            foreach (var m in actions)
            {
                var policy = m.GetCustomAttribute<HasPermissionAttribute>()?.Policy;
                Assert.True(policy?.StartsWith("Permission:Shifts:") == true, $"{m.Name} has no Shifts permission");
                var isRead = m.GetCustomAttributes().OfType<HttpGetAttribute>().Any();
                Assert.Equal(isRead, policy == "Permission:Shifts:View");
            }
            Assert.NotNull(typeof(AttendanceSetupController).GetCustomAttribute<StaffAttendanceErrorsAttribute>());
        }

        [Theory]
        [InlineData("/api/hr/shifts", FeatureCodes.HrAttendance)]
        [InlineData("/api/hr/shift-assignments/4", FeatureCodes.HrAttendance)]
        [InlineData("/api/hr/attendance-policy", FeatureCodes.HrAttendance)]
        [InlineData("/api/hr/attendance-setup/overview", FeatureCodes.HrAttendance)]
        [InlineData("/api/hr/holidays/import", FeatureCodes.HrHolidays)]
        [InlineData("/api/hr/weekly-offs", FeatureCodes.HrHolidays)]
        [InlineData("/api/hr/calendar/holidays", FeatureCodes.HrHolidays)]
        public void FeatureGate_NewRoutes_BelongToHrFeatures(string path, string feature) =>
            Assert.Equal(feature, FeatureRouteMap.FeatureFor(new PathString(path)));

        [Fact]
        public void Errors_Filter_MapsRefusalToStatusAndCode()
        {
            var filter = new StaffAttendanceErrorsAttribute();
            var ctx = new Microsoft.AspNetCore.Mvc.Filters.ExceptionContext(
                new ActionContext(new DefaultHttpContext(), new Microsoft.AspNetCore.Routing.RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()),
                new List<Microsoft.AspNetCore.Mvc.Filters.IFilterMetadata>())
            { Exception = StaffAttendanceException.Conflict("SHIFT_IN_USE", "x") };
            filter.OnException(ctx);
            Assert.True(ctx.ExceptionHandled);
            Assert.Equal(409, ((ObjectResult)ctx.Result!).StatusCode);
        }
    }
}
