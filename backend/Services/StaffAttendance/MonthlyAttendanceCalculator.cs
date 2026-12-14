namespace TalentSphereAPI.Services.StaffAttendance
{
    /// <summary>The month-level switches (D4, D6).</summary>
    public sealed record MonthPolicy(int? LatesPerHalfDay = null, bool SandwichRule = false);

    /// <summary>One day of a month as the calculator sees it (a stored summary or a fresh engine result).</summary>
    public sealed record MonthDay(DateOnly Date, DayResult Result);

    /// <summary>A provisional or locked monthly attendance statement for one employee (D6).</summary>
    public sealed record MonthStatement
    {
        public int ScheduledDays { get; init; }
        public int PresentDays { get; init; }
        public int LateDays { get; init; }
        public int HalfDays { get; init; }
        public int AbsentDays { get; init; }
        public int IncompleteDays { get; init; }
        public int LeaveDays { get; init; }
        /// <summary>Step 6 (S7): leave days split by payable fraction; provisional until Phase 3.</summary>
        public int PaidLeaveDays { get; init; }
        public int UnpaidLeaveDays { get; init; }
        public int NotEmployedDays { get; init; }
        /// <summary>S4 option A: Teaching-only days without a class.</summary>
        public int NoClassDays { get; init; }
        /// <summary>Days that can't be decided because employment data is missing.</summary>
        public int NoRecordDays { get; init; }
        public int HolidayDays { get; init; }
        public int WeeklyOffDays { get; init; }
        public int PendingDays { get; init; }
        public int WorkedOnOffDays { get; init; }
        public int EarlyLeaveDays { get; init; }
        public int LateMinutes { get; init; }
        public int EarlyMinutes { get; init; }
        public int ScheduledMinutes { get; init; }
        public int WorkedMinutes { get; init; }
        /// <summary>D7: credited teaching minutes, reported separately and never added to worked minutes.</summary>
        public int TeachingMinutes { get; init; }
        /// <summary>Sum of final days' payable fractions before monthly rules.</summary>
        public decimal BasePayableDays { get; init; }
        /// <summary>D4 option B: half days removed for repeated lateness.</summary>
        public decimal LateDeductionDays { get; init; }
        /// <summary>D6: paid holidays or weekly offs made unpaid by the sandwich rule.</summary>
        public decimal SandwichDeductionDays { get; init; }
        public decimal PayableDays { get; init; }
        /// <summary>True while any day is still pending (not final) or the month is not locked.</summary>
        public bool IsProvisional { get; init; }
    }

    /// <summary>HRMS Phase 1: turns daily results into the monthly statement. Pure, like the rules engine.</summary>
    public static class MonthlyAttendanceCalculator
    {
        public static MonthStatement Calculate(IEnumerable<MonthDay> days, MonthPolicy policy, bool monthLocked)
        {
            var list = days.OrderBy(d => d.Date).ToList();
            var final = list.Where(d => d.Result.IsFinal).ToList();
            int Count(string status) => list.Count(d => d.Result.Status == status);

            var lateDays = list.Count(d => d.Result.IsLate && d.Result.IsFinal);
            var lateDeduction = policy.LatesPerHalfDay is int n && n > 0 ? (lateDays / n) * 0.5m : 0m;
            var sandwich = policy.SandwichRule ? SandwichDeduction(list) : 0m;
            var basePayable = final.Sum(d => d.Result.PayableFraction);
            var payable = Math.Max(0m, basePayable - lateDeduction - sandwich);

            return new MonthStatement
            {
                ScheduledDays = list.Count(d => DailyStatus.IsScheduled(d.Result.Status)),
                PresentDays = Count(DailyStatus.Present),
                LateDays = Count(DailyStatus.Late),
                HalfDays = Count(DailyStatus.HalfDay),
                AbsentDays = Count(DailyStatus.Absent),
                IncompleteDays = Count(DailyStatus.Incomplete),
                LeaveDays = Count(DailyStatus.Leave),
                PaidLeaveDays = list.Count(d => d.Result.Status == DailyStatus.Leave && d.Result.PayableFraction > 0),
                UnpaidLeaveDays = list.Count(d => d.Result.Status == DailyStatus.Leave && d.Result.PayableFraction <= 0),
                NotEmployedDays = Count(DailyStatus.NotEmployed),
                NoClassDays = Count(DailyStatus.NoClass),
                NoRecordDays = Count(DailyStatus.NoRecord),
                HolidayDays = Count(DailyStatus.Holiday),
                WeeklyOffDays = Count(DailyStatus.WeeklyOff),
                PendingDays = Count(DailyStatus.Pending),
                WorkedOnOffDays = list.Count(d => d.Result.WorkedOnOffDay),
                EarlyLeaveDays = list.Count(d => d.Result.IsEarlyLeave),
                LateMinutes = list.Sum(d => d.Result.LateMinutes),
                EarlyMinutes = list.Sum(d => d.Result.EarlyMinutes),
                ScheduledMinutes = list.Sum(d => d.Result.ScheduledMinutes),
                WorkedMinutes = list.Sum(d => d.Result.WorkedMinutes),
                TeachingMinutes = list.Sum(d => d.Result.TeachingMinutes),
                BasePayableDays = basePayable,
                LateDeductionDays = lateDeduction,
                SandwichDeductionDays = sandwich,
                PayableDays = payable,
                IsProvisional = !monthLocked || list.Any(d => !d.Result.IsFinal),
            };
        }

        /// <summary>
        /// D6 sandwich rule: a run of holidays/weekly offs whose nearest scheduled days on both sides (within the
        /// month's data) are both final absences loses the pay of each paid off day in the run.
        /// </summary>
        private static decimal SandwichDeduction(IReadOnlyList<MonthDay> list)
        {
            decimal total = 0m;
            var i = 0;
            while (i < list.Count)
            {
                if (!IsOff(list[i])) { i++; continue; }
                var start = i;
                while (i < list.Count && IsOff(list[i])) i++;
                var before = start - 1 >= 0 ? list[start - 1] : null;
                var after = i < list.Count ? list[i] : null;
                if (IsFinalAbsence(before) && IsFinalAbsence(after))
                    total += list.Skip(start).Take(i - start).Sum(d => d.Result.PayableFraction);
            }
            return total;
        }

        private static bool IsOff(MonthDay d) => d.Result.Status is DailyStatus.Holiday or DailyStatus.WeeklyOff;

        private static bool IsFinalAbsence(MonthDay? d) =>
            d != null && d.Result.IsFinal && d.Result.Status == DailyStatus.Absent;
    }
}
