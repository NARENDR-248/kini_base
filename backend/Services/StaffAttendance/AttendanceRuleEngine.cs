using System.Text.Json;

namespace TalentSphereAPI.Services.StaffAttendance
{
    /// <summary>HRMS Phase 1: the one decided status of a staff member's day.</summary>
    public static class DailyStatus
    {
        public const string Present = "Present";
        public const string Late = "Late";
        public const string HalfDay = "HalfDay";
        public const string Absent = "Absent";
        /// <summary>Checked in, never checked out, and the day is closed (D5).</summary>
        public const string Incomplete = "Incomplete";
        public const string Leave = "Leave";
        public const string Holiday = "Holiday";
        public const string WeeklyOff = "WeeklyOff";
        /// <summary>Before joining or after the exit date: not counted anywhere.</summary>
        public const string NotEmployed = "NotEmployed";
        /// <summary>The day is still open (before the cut-off) and nothing decides it yet.</summary>
        public const string Pending = "Pending";
        /// <summary>Step 6, S4 option A: a Teaching-only mentor's day without any class. Not counted anywhere.</summary>
        public const string NoClass = "NoClass";
        /// <summary>Step 6: never stored. A past day that can't be decided because employment data is missing (no joining date).</summary>
        public const string NoRecord = "NoRecord";

        /// <summary>Statuses that are scheduled working days (the denominator of the month).</summary>
        public static bool IsScheduled(string status) =>
            status is not (Holiday or WeeklyOff or NotEmployed or NoClass);
    }

    /// <summary>The shift rules that apply on one day (D1). Times are the institute's local clock.</summary>
    public sealed record ShiftRule(
        int? ShiftId,
        TimeOnly Start,
        TimeOnly End,
        int BreakMinutes,
        int GraceMinutes,
        int EarlyLeaveMinutes,
        int HalfDayMinMinutes,
        int FullDayMinMinutes,
        bool CrossesMidnight)
    {
        public DateTime StartOn(DateOnly date) => date.ToDateTime(Start);

        public DateTime EndOn(DateOnly date) =>
            (CrossesMidnight || End <= Start ? date.AddDays(1) : date).ToDateTime(End);

        public int ScheduledMinutes(DateOnly date) =>
            Math.Max(0, (int)(EndOn(date) - StartOn(date)).TotalMinutes - BreakMinutes);
    }

    /// <summary>The per-day policy switches the engine needs (D3, D5, D6). Monthly rules are in MonthlyAttendanceCalculator.</summary>
    public sealed record DayPolicy(bool HolidayPaid = true, bool WeeklyOffPaid = true, bool IncompleteIsPayable = false);

    /// <summary>Everything that decides one staff member's day. Check-in and check-out are local clock times.</summary>
    public sealed record DayInput
    {
        public DateOnly Date { get; init; }
        public ShiftRule? Shift { get; init; }
        public DateOnly? JoiningDate { get; init; }
        public DateOnly? ExitDate { get; init; }
        public bool IsHoliday { get; init; }
        public bool IsWeeklyOff { get; init; }
        /// <summary>An approved leave covers this date (Phase 1 reads approved leave; balances are Phase 3).</summary>
        public bool OnApprovedLeave { get; init; }
        public bool LeaveIsPaid { get; init; } = true;
        public DateTime? CheckIn { get; init; }
        public DateTime? CheckOut { get; init; }
        /// <summary>D7: "Office" or "TeachingOnly".</summary>
        public string AttendanceMode { get; init; } = "Office";
        /// <summary>D7: credited minutes of verified class sessions on this date (from the workload engine).</summary>
        public int TeachingMinutes { get; init; }
        /// <summary>D5: the cut-off has passed, so missing punches are final.</summary>
        public bool DayClosed { get; init; }
        public DayPolicy Policy { get; init; } = new();
    }

    public sealed record DayResult(
        string Status,
        int ScheduledMinutes,
        int WorkedMinutes,
        int TeachingMinutes,
        bool IsLate,
        int LateMinutes,
        bool IsEarlyLeave,
        int EarlyMinutes,
        bool WorkedOnOffDay,
        decimal PayableFraction,
        bool IsFinal,
        int RuleVersion);

    /// <summary>
    /// HRMS Phase 1 rules engine. Pure: no database, no clock. The order of precedence is
    /// not employed → holiday → weekly off → approved leave → (TeachingOnly mentors: verified teaching) → punches.
    /// </summary>
    public static class AttendanceRuleEngine
    {
        /// <summary>Bump when a rule changes, so stored summaries show which rules produced them.</summary>
        public const int RuleVersion = 1;

        public static DayResult Evaluate(DayInput d)
        {
            var scheduled = d.Shift?.ScheduledMinutes(d.Date) ?? 0;
            var worked = WorkedMinutes(d);
            var hasPunch = d.CheckIn.HasValue;
            DayResult Make(string status, decimal payable, int sched, bool late = false, int lateMin = 0,
                bool early = false, int earlyMin = 0, bool workedOff = false, bool final = true) =>
                new(status, sched, worked, d.TeachingMinutes, late, lateMin, early, earlyMin, workedOff, payable, final, RuleVersion);

            // 1. Not employed on this date.
            if ((d.JoiningDate.HasValue && d.Date < d.JoiningDate.Value) ||
                (d.ExitDate.HasValue && d.Date > d.ExitDate.Value))
                return Make(DailyStatus.NotEmployed, 0m, 0);

            // 2-3. Holiday, then weekly off (D3: work on them is recorded only).
            var workedOff = hasPunch || d.TeachingMinutes > 0;
            if (d.IsHoliday)
                return Make(DailyStatus.Holiday, d.Policy.HolidayPaid ? 1m : 0m, 0, workedOff: workedOff);
            if (d.IsWeeklyOff)
                return Make(DailyStatus.WeeklyOff, d.Policy.WeeklyOffPaid ? 1m : 0m, 0, workedOff: workedOff);

            // 4. Approved leave.
            if (d.OnApprovedLeave)
                return Make(DailyStatus.Leave, d.LeaveIsPaid ? 1m : 0m, scheduled);

            // 5. D7 TeachingOnly mentors: a verified class day is a present day; office punches are not needed.
            if (string.Equals(d.AttendanceMode, "TeachingOnly", StringComparison.OrdinalIgnoreCase))
            {
                if (d.TeachingMinutes > 0) return Make(DailyStatus.Present, 1m, scheduled);
                return d.DayClosed ? Make(DailyStatus.Absent, 0m, scheduled) : Make(DailyStatus.Pending, 0m, scheduled, final: false);
            }

            // 6. Office punches.
            if (!hasPunch)
                return d.DayClosed ? Make(DailyStatus.Absent, 0m, scheduled) : Make(DailyStatus.Pending, 0m, scheduled, final: false);

            var (late, lateMinutes) = Lateness(d);

            if (!d.CheckOut.HasValue)
            {
                return d.DayClosed
                    ? Make(DailyStatus.Incomplete, d.Policy.IncompleteIsPayable ? 1m : 0m, scheduled, late, lateMinutes)
                    : Make(DailyStatus.Pending, 0m, scheduled, late, lateMinutes, final: false);
            }

            var (early, earlyMinutes) = EarlyLeave(d);

            if (d.Shift == null)
                return Make(DailyStatus.Present, 1m, scheduled);

            if (worked < d.Shift.HalfDayMinMinutes)
                return Make(DailyStatus.Absent, 0m, scheduled, late, lateMinutes, early, earlyMinutes);
            if (worked < d.Shift.FullDayMinMinutes)
                return Make(DailyStatus.HalfDay, 0.5m, scheduled, late, lateMinutes, early, earlyMinutes);
            return Make(late ? DailyStatus.Late : DailyStatus.Present, 1m, scheduled, late, lateMinutes, early, earlyMinutes);
        }

        /// <summary>Attended duration minus the shift's break (never negative). Zero without both punches.</summary>
        public static int WorkedMinutes(DayInput d)
        {
            if (d.CheckIn is not DateTime ci || d.CheckOut is not DateTime co || co <= ci) return 0;
            var minutes = (int)(co - ci).TotalMinutes;
            return Math.Max(0, minutes - (d.Shift?.BreakMinutes ?? 0));
        }

        private static (bool, int) Lateness(DayInput d)
        {
            if (d.Shift == null || d.CheckIn is not DateTime ci) return (false, 0);
            var start = d.Shift.StartOn(d.Date);
            var minutesAfterStart = (int)Math.Floor((ci - start).TotalMinutes);
            return minutesAfterStart > d.Shift.GraceMinutes ? (true, minutesAfterStart) : (false, 0);
        }

        private static (bool, int) EarlyLeave(DayInput d)
        {
            if (d.Shift == null || d.CheckOut is not DateTime co) return (false, 0);
            var end = d.Shift.EndOn(d.Date);
            var minutesBeforeEnd = (int)Math.Floor((end - co).TotalMinutes);
            return minutesBeforeEnd > d.Shift.EarlyLeaveMinutes ? (true, minutesBeforeEnd) : (false, 0);
        }
    }

    /// <summary>D3: weekly-off patterns, e.g. <c>[{"day":"Sunday"},{"day":"Saturday","weeks":[2,4]}]</c>.</summary>
    public static class WeeklyOffPattern
    {
        private sealed record Rule(string Day, int[]? Weeks);

        public static bool IsValid(string? json, out string? error)
        {
            error = null;
            try
            {
                var rules = Parse(json);
                foreach (var r in rules)
                {
                    if (!Enum.TryParse<DayOfWeek>(r.Day, true, out _)) { error = $"Unknown day '{r.Day}'."; return false; }
                    if (r.Weeks != null && r.Weeks.Any(w => w is < 1 or > 5)) { error = "Weeks must be between 1 and 5."; return false; }
                }
                return true;
            }
            catch (JsonException) { error = "The pattern is not valid JSON."; return false; }
        }

        public static bool IsWeeklyOff(string? json, DateOnly date)
        {
            foreach (var r in Parse(json))
            {
                if (!Enum.TryParse<DayOfWeek>(r.Day, true, out var day) || day != date.DayOfWeek) continue;
                if (r.Weeks == null || r.Weeks.Length == 0) return true;
                var nth = (date.Day - 1) / 7 + 1; // 1st..5th occurrence of this weekday in the month
                if (r.Weeks.Contains(nth)) return true;
            }
            return false;
        }

        private static IReadOnlyList<Rule> Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return Array.Empty<Rule>();
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return JsonSerializer.Deserialize<List<Rule>>(json, opts) ?? new List<Rule>();
        }
    }
}
