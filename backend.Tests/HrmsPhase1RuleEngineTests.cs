using TalentSphereAPI.Services.StaffAttendance;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>HRMS Phase 1, step 2: the attendance rules engine, weekly-off patterns and the monthly calculator.</summary>
    public class HrmsPhase1RuleEngineTests
    {
        // 09:30-18:30 with a 60-minute break: 480 scheduled minutes; grace 10; early-leave 10;
        // half-day from 240 worked minutes, full day from 420.
        private static readonly ShiftRule DayShift = new(1, new TimeOnly(9, 30), new TimeOnly(18, 30),
            60, 10, 10, 240, 420, false);

        private static readonly DateOnly Mon = new(2027, 1, 4); // a Monday

        private static DateTime At(int h, int m, DateOnly? d = null) => (d ?? Mon).ToDateTime(new TimeOnly(h, m));

        private static DayInput Day(DateTime? inAt = null, DateTime? outAt = null, bool closed = true) =>
            new() { Date = Mon, Shift = DayShift, CheckIn = inAt, CheckOut = outAt, DayClosed = closed };

        // ------------------------------------------------------------------ punches (D1, D4)

        [Fact]
        public void OnTime_FullDay_IsPresent()
        {
            var r = AttendanceRuleEngine.Evaluate(Day(At(9, 30), At(18, 30)));
            Assert.Equal(DailyStatus.Present, r.Status);
            Assert.Equal(480, r.ScheduledMinutes);
            Assert.Equal(480, r.WorkedMinutes); // 540 attended - 60 break
            Assert.Equal(1m, r.PayableFraction);
            Assert.False(r.IsLate);
            Assert.False(r.IsEarlyLeave);
            Assert.True(r.IsFinal);
        }

        [Theory]
        [InlineData(9, 40, false, 0)]   // exactly at the grace limit: on time
        [InlineData(9, 41, true, 11)]   // one minute past grace: late, minutes counted from shift start
        [InlineData(9, 0, false, 0)]    // early arrival
        [InlineData(10, 30, true, 60)]
        public void LateArrival_UsesGraceBoundary(int h, int m, bool late, int minutes)
        {
            var r = AttendanceRuleEngine.Evaluate(Day(At(h, m), At(18, 30)));
            Assert.Equal(late, r.IsLate);
            Assert.Equal(minutes, r.LateMinutes);
            if (late && r.WorkedMinutes >= 420) Assert.Equal(DailyStatus.Late, r.Status);
        }

        [Theory]
        [InlineData(18, 20, false, 0)]  // exactly at the early-leave limit: fine
        [InlineData(18, 19, true, 11)]
        [InlineData(19, 0, false, 0)]   // stayed late
        public void EarlyDeparture_UsesThresholdBoundary(int h, int m, bool early, int minutes)
        {
            var r = AttendanceRuleEngine.Evaluate(Day(At(9, 0), At(h, m)));
            Assert.Equal(early, r.IsEarlyLeave);
            Assert.Equal(minutes, r.EarlyMinutes);
        }

        [Theory]
        [InlineData(13, 30, DailyStatus.Absent, 0)]     // 240 attended - 60 = 180 worked < 240
        [InlineData(14, 30, DailyStatus.HalfDay, 0.5)]  // 300 - 60 = 240: half-day minimum reached
        [InlineData(16, 29, DailyStatus.HalfDay, 0.5)]  // 419 - 60 = 359 < 420
        [InlineData(17, 30, DailyStatus.Present, 1)]    // 480 - 60 = 420: full day reached
        public void WorkedMinutes_DecideHalfDayAndAbsent(int outH, int outM, string status, double payable)
        {
            var r = AttendanceRuleEngine.Evaluate(Day(At(9, 30), At(outH, outM)));
            Assert.Equal(status, r.Status);
            Assert.Equal((decimal)payable, r.PayableFraction);
        }

        [Fact]
        public void LateButFullDay_IsLateAndFullyPayable()
        {
            var r = AttendanceRuleEngine.Evaluate(Day(At(10, 0), At(19, 0)));
            Assert.Equal(DailyStatus.Late, r.Status);
            Assert.Equal(1m, r.PayableFraction);
        }

        [Fact]
        public void LateAndShort_IsHalfDayButStillFlaggedLate()
        {
            var r = AttendanceRuleEngine.Evaluate(Day(At(11, 0), At(17, 0)));
            Assert.Equal(DailyStatus.HalfDay, r.Status);
            Assert.True(r.IsLate);
            Assert.Equal(90, r.LateMinutes);
        }

        // ------------------------------------------------------------------ missing punches (D5)

        [Fact]
        public void NoPunch_OpenDay_IsPendingAndNotFinal()
        {
            var r = AttendanceRuleEngine.Evaluate(Day(closed: false));
            Assert.Equal(DailyStatus.Pending, r.Status);
            Assert.False(r.IsFinal);
            Assert.Equal(0m, r.PayableFraction);
        }

        [Fact]
        public void NoPunch_ClosedDay_IsAbsent()
        {
            var r = AttendanceRuleEngine.Evaluate(Day(closed: true));
            Assert.Equal(DailyStatus.Absent, r.Status);
            Assert.True(r.IsFinal);
            Assert.Equal(0m, r.PayableFraction);
        }

        [Fact]
        public void CheckInOnly_OpenDay_IsPendingWithLatenessKnown()
        {
            var r = AttendanceRuleEngine.Evaluate(Day(At(10, 0), closed: false));
            Assert.Equal(DailyStatus.Pending, r.Status);
            Assert.True(r.IsLate);
            Assert.False(r.IsFinal);
        }

        [Theory]
        [InlineData(false, 0)]
        [InlineData(true, 1)]
        public void CheckInOnly_ClosedDay_IsIncomplete_PayableOnlyIfPolicySaysSo(bool incompletePayable, double payable)
        {
            var d = Day(At(9, 30), closed: true) with { Policy = new DayPolicy(IncompleteIsPayable: incompletePayable) };
            var r = AttendanceRuleEngine.Evaluate(d);
            Assert.Equal(DailyStatus.Incomplete, r.Status);
            Assert.Equal((decimal)payable, r.PayableFraction);
            Assert.Equal(0, r.WorkedMinutes);
        }

        // ------------------------------------------------------------------ calendar and leave (D3)

        [Theory]
        [InlineData(true, 1)]
        [InlineData(false, 0)]
        public void Holiday_TakesPrecedence_PaidPerPolicy(bool paid, double payable)
        {
            var d = Day(closed: true) with { IsHoliday = true, IsWeeklyOff = true, Policy = new DayPolicy(HolidayPaid: paid) };
            var r = AttendanceRuleEngine.Evaluate(d);
            Assert.Equal(DailyStatus.Holiday, r.Status);
            Assert.Equal((decimal)payable, r.PayableFraction);
            Assert.Equal(0, r.ScheduledMinutes);
        }

        [Fact]
        public void WorkOnHoliday_IsRecordedOnly()
        {
            var d = Day(At(9, 30), At(18, 30)) with { IsHoliday = true };
            var r = AttendanceRuleEngine.Evaluate(d);
            Assert.Equal(DailyStatus.Holiday, r.Status);
            Assert.True(r.WorkedOnOffDay);
            Assert.Equal(1m, r.PayableFraction); // no extra pay or comp-off in Phase 1
        }

        [Theory]
        [InlineData(true, 1)]
        [InlineData(false, 0)]
        public void WeeklyOff_PaidPerPolicy(bool paid, double payable)
        {
            var d = Day(closed: true) with { IsWeeklyOff = true, Policy = new DayPolicy(WeeklyOffPaid: paid) };
            var r = AttendanceRuleEngine.Evaluate(d);
            Assert.Equal(DailyStatus.WeeklyOff, r.Status);
            Assert.Equal((decimal)payable, r.PayableFraction);
        }

        [Theory]
        [InlineData(true, 1)]
        [InlineData(false, 0)]
        public void ApprovedLeave_BeatsMissingPunch(bool paid, double payable)
        {
            var d = Day(closed: true) with { OnApprovedLeave = true, LeaveIsPaid = paid };
            var r = AttendanceRuleEngine.Evaluate(d);
            Assert.Equal(DailyStatus.Leave, r.Status);
            Assert.Equal((decimal)payable, r.PayableFraction);
            Assert.Equal(480, r.ScheduledMinutes);
        }

        [Fact]
        public void WeeklyOff_BeatsLeave()
        {
            var d = Day(closed: true) with { IsWeeklyOff = true, OnApprovedLeave = true };
            Assert.Equal(DailyStatus.WeeklyOff, AttendanceRuleEngine.Evaluate(d).Status);
        }

        // ------------------------------------------------------------------ employment dates

        [Theory]
        [InlineData(2027, 1, 5, null, DailyStatus.NotEmployed)]        // joins tomorrow
        [InlineData(2027, 1, 4, null, DailyStatus.Absent)]             // joining day is a working day
        [InlineData(null, null, null, "2027-01-03", DailyStatus.NotEmployed)] // left yesterday
        [InlineData(null, null, null, "2027-01-04", DailyStatus.Absent)]      // last working day counts
        public void JoiningAndExitDates(int? jy, int? jm, int? jd, string? exit, string status)
        {
            var d = Day(closed: true) with
            {
                JoiningDate = jy.HasValue ? new DateOnly(jy.Value, jm!.Value, jd!.Value) : null,
                ExitDate = exit != null ? DateOnly.Parse(exit) : null,
                IsHoliday = false,
            };
            var r = AttendanceRuleEngine.Evaluate(d);
            Assert.Equal(status, r.Status);
            if (status == DailyStatus.NotEmployed) Assert.Equal(0m, r.PayableFraction);
        }

        [Fact]
        public void NotEmployed_BeatsHoliday()
        {
            var d = Day() with { ExitDate = Mon.AddDays(-1), IsHoliday = true };
            Assert.Equal(DailyStatus.NotEmployed, AttendanceRuleEngine.Evaluate(d).Status);
        }

        // ------------------------------------------------------------------ mentors (D7)

        [Fact]
        public void OfficeMentor_TeachingDoesNotMarkPresence_AndIsNotAddedToWorkedMinutes()
        {
            var d = Day(closed: true) with { TeachingMinutes = 120 };
            var r = AttendanceRuleEngine.Evaluate(d);
            Assert.Equal(DailyStatus.Absent, r.Status);
            Assert.Equal(120, r.TeachingMinutes);
            Assert.Equal(0, r.WorkedMinutes);

            var present = AttendanceRuleEngine.Evaluate(Day(At(9, 30), At(18, 30)) with { TeachingMinutes = 120 });
            Assert.Equal(480, present.WorkedMinutes); // office minutes only
            Assert.Equal(120, present.TeachingMinutes);
        }

        [Theory]
        [InlineData(90, true, DailyStatus.Present, 1)]
        [InlineData(0, true, DailyStatus.Absent, 0)]
        [InlineData(0, false, DailyStatus.Pending, 0)]
        public void TeachingOnlyMentor_VerifiedTeachingDecidesTheDay(int teaching, bool closed, string status, double payable)
        {
            var d = Day(closed: closed) with { AttendanceMode = "TeachingOnly", TeachingMinutes = teaching };
            var r = AttendanceRuleEngine.Evaluate(d);
            Assert.Equal(status, r.Status);
            Assert.Equal((decimal)payable, r.PayableFraction);
        }

        // ------------------------------------------------------------------ shifts across midnight (D1 option B)

        [Fact]
        public void NightShift_EndsNextDay()
        {
            var night = new ShiftRule(2, new TimeOnly(22, 0), new TimeOnly(6, 0), 30, 10, 10, 240, 420, true);
            var d = new DayInput
            {
                Date = Mon, Shift = night, DayClosed = true,
                CheckIn = At(22, 5), CheckOut = Mon.AddDays(1).ToDateTime(new TimeOnly(6, 0)),
            };
            var r = AttendanceRuleEngine.Evaluate(d);
            Assert.Equal(450, r.ScheduledMinutes);
            Assert.Equal(445, r.WorkedMinutes);
            Assert.Equal(DailyStatus.Present, r.Status);
            Assert.False(r.IsEarlyLeave);
        }

        [Fact]
        public void NoShift_CompletedDay_IsPresentWithoutLateRules()
        {
            var d = new DayInput { Date = Mon, CheckIn = At(13, 0), CheckOut = At(14, 0), DayClosed = true };
            var r = AttendanceRuleEngine.Evaluate(d);
            Assert.Equal(DailyStatus.Present, r.Status);
            Assert.False(r.IsLate);
            Assert.Equal(60, r.WorkedMinutes);
        }

        [Fact]
        public void CheckOutBeforeCheckIn_CountsNoWork()
        {
            Assert.Equal(0, AttendanceRuleEngine.WorkedMinutes(Day(At(18, 0), At(9, 0))));
        }

        [Fact]
        public void Results_CarryTheRuleVersion()
        {
            Assert.Equal(AttendanceRuleEngine.RuleVersion, AttendanceRuleEngine.Evaluate(Day()).RuleVersion);
        }

        // ------------------------------------------------------------------ weekly-off patterns (D3)

        [Theory]
        [InlineData("[{\"day\":\"Sunday\"}]", 2027, 1, 3, true)]
        [InlineData("[{\"day\":\"Sunday\"}]", 2027, 1, 4, false)]
        [InlineData("[{\"day\":\"Saturday\",\"weeks\":[2,4]}]", 2027, 1, 9, true)]   // 2nd Saturday
        [InlineData("[{\"day\":\"Saturday\",\"weeks\":[2,4]}]", 2027, 1, 2, false)]  // 1st Saturday
        [InlineData("[{\"day\":\"Saturday\",\"weeks\":[2,4]}]", 2027, 1, 23, true)]  // 4th Saturday
        [InlineData("[{\"day\":\"Saturday\",\"weeks\":[2,4]}]", 2027, 1, 30, false)] // 5th Saturday
        [InlineData("[{\"day\":\"sunday\"},{\"day\":\"saturday\",\"weeks\":[2,4]}]", 2027, 1, 10, true)]
        [InlineData("", 2027, 1, 3, false)]
        public void WeeklyOffPatterns(string json, int y, int m, int d, bool off)
        {
            Assert.Equal(off, WeeklyOffPattern.IsWeeklyOff(json, new DateOnly(y, m, d)));
        }

        [Theory]
        [InlineData("[{\"day\":\"Sunday\"}]", true)]
        [InlineData("[{\"day\":\"Funday\"}]", false)]
        [InlineData("[{\"day\":\"Saturday\",\"weeks\":[6]}]", false)]
        [InlineData("not json", false)]
        public void WeeklyOffPattern_Validation(string json, bool valid)
        {
            Assert.Equal(valid, WeeklyOffPattern.IsValid(json, out _));
        }

        // ------------------------------------------------------------------ monthly statement (D4, D6)

        private static MonthDay MD(int day, string status, decimal payable, bool late = false, bool final = true,
            int worked = 0, int teaching = 0) =>
            new(new DateOnly(2027, 1, day), new DayResult(status, status is DailyStatus.Holiday or DailyStatus.WeeklyOff ? 0 : 480,
                worked, teaching, late, late ? 20 : 0, false, 0, false, payable, final, AttendanceRuleEngine.RuleVersion));

        [Fact]
        public void Month_CountsAndPayableDays()
        {
            var days = new[]
            {
                MD(1, DailyStatus.Present, 1, worked: 480),
                MD(2, DailyStatus.Late, 1, late: true, worked: 470),
                MD(3, DailyStatus.WeeklyOff, 1),
                MD(4, DailyStatus.HalfDay, 0.5m, worked: 300),
                MD(5, DailyStatus.Absent, 0),
                MD(6, DailyStatus.Incomplete, 0),
                MD(7, DailyStatus.Leave, 1),
                MD(8, DailyStatus.Holiday, 1),
            };
            var s = MonthlyAttendanceCalculator.Calculate(days, new MonthPolicy(), monthLocked: true);
            Assert.Equal(6, s.ScheduledDays);
            Assert.Equal(1, s.PresentDays);
            Assert.Equal(1, s.LateDays);
            Assert.Equal(1, s.HalfDays);
            Assert.Equal(1, s.AbsentDays);
            Assert.Equal(1, s.IncompleteDays);
            Assert.Equal(1, s.LeaveDays);
            Assert.Equal(1, s.HolidayDays);
            Assert.Equal(1, s.WeeklyOffDays);
            Assert.Equal(1250, s.WorkedMinutes);
            Assert.Equal(5.5m, s.PayableDays); // 1 + 1 + 1 + 0.5 + 0 + 0 + 1 + 1
            Assert.False(s.IsProvisional);
        }

        [Fact]
        public void Month_PendingDaysAreProvisionalAndNotPayable()
        {
            var days = new[] { MD(1, DailyStatus.Present, 1), MD(2, DailyStatus.Pending, 0, final: false) };
            var s = MonthlyAttendanceCalculator.Calculate(days, new MonthPolicy(), monthLocked: true);
            Assert.True(s.IsProvisional);
            Assert.Equal(1, s.PendingDays);
            Assert.Equal(1m, s.PayableDays);
        }

        [Fact]
        public void Month_UnlockedIsAlwaysProvisional()
        {
            var s = MonthlyAttendanceCalculator.Calculate(new[] { MD(1, DailyStatus.Present, 1) }, new MonthPolicy(), monthLocked: false);
            Assert.True(s.IsProvisional);
        }

        [Theory]
        [InlineData(null, 5, 0)]    // rule off (default): no deduction
        [InlineData(3, 2, 0)]
        [InlineData(3, 3, 0.5)]
        [InlineData(3, 7, 1.0)]     // 7 lates / 3 = 2 half days
        public void Month_LatesRule(int? perHalfDay, int lates, double deduction)
        {
            var days = Enumerable.Range(1, lates).Select(d => MD(d, DailyStatus.Late, 1, late: true)).ToList();
            var s = MonthlyAttendanceCalculator.Calculate(days, new MonthPolicy(LatesPerHalfDay: perHalfDay), true);
            Assert.Equal((decimal)deduction, s.LateDeductionDays);
            Assert.Equal(lates - (decimal)deduction, s.PayableDays);
        }

        [Theory]
        [InlineData(false, 0)]  // sandwich rule off (default)
        [InlineData(true, 2)]   // Saturday + Sunday between two absences lose pay
        public void Month_SandwichRule(bool on, double deduction)
        {
            var days = new[]
            {
                MD(1, DailyStatus.Absent, 0),
                MD(2, DailyStatus.WeeklyOff, 1),
                MD(3, DailyStatus.WeeklyOff, 1),
                MD(4, DailyStatus.Absent, 0),
            };
            var s = MonthlyAttendanceCalculator.Calculate(days, new MonthPolicy(SandwichRule: on), true);
            Assert.Equal((decimal)deduction, s.SandwichDeductionDays);
            Assert.Equal(2 - (decimal)deduction, s.PayableDays);
        }

        [Fact]
        public void Month_SandwichNeedsAbsenceOnBothSides()
        {
            var days = new[]
            {
                MD(1, DailyStatus.Present, 1),
                MD(2, DailyStatus.Holiday, 1),
                MD(3, DailyStatus.Absent, 0),
                MD(4, DailyStatus.Absent, 0),
                MD(5, DailyStatus.Holiday, 1),
                MD(6, DailyStatus.Pending, 0, final: false),
            };
            var s = MonthlyAttendanceCalculator.Calculate(days, new MonthPolicy(SandwichRule: true), true);
            Assert.Equal(0m, s.SandwichDeductionDays);
        }

        [Fact]
        public void Month_TeachingMinutesReportedSeparately()
        {
            var days = new[] { MD(1, DailyStatus.Present, 1, worked: 480, teaching: 90), MD(2, DailyStatus.Present, 1, worked: 480, teaching: 60) };
            var s = MonthlyAttendanceCalculator.Calculate(days, new MonthPolicy(), true);
            Assert.Equal(960, s.WorkedMinutes);
            Assert.Equal(150, s.TeachingMinutes);
        }
    }
}
