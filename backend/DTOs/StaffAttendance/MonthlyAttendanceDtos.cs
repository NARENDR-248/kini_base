namespace TalentSphereAPI.DTOs.StaffAttendance
{
    // HRMS Phase 1, Step 6: monthly attendance statements, finalization, locking and the month audit trail.

    public static class MonthStates
    {
        /// <summary>The month has not ended, or some shift cut-offs have not passed yet.</summary>
        public const string Open = "Open";
        /// <summary>Ended and not locked: statements are provisional.</summary>
        public const string Closed = "Closed";
        /// <summary>Locked: statements show the saved snapshot.</summary>
        public const string Locked = "Locked";
    }

    /// <summary>Where a day in a statement comes from.</summary>
    public static class MonthDayOrigins
    {
        public const string Final = DayOrigins.Final;
        public const string Override = DayOrigins.Override;
        /// <summary>A closed day not saved yet: evaluated now with the Step 5 rules.</summary>
        public const string Preview = DayOrigins.Preview;
        /// <summary>Today, before the cut-off.</summary>
        public const string Live = DayOrigins.Live;
        /// <summary>A future day.</summary>
        public const string Upcoming = "Upcoming";
        /// <summary>Can't be decided: employment data is missing.</summary>
        public const string NoRecord = "NoRecord";
    }

    public static class MonthIssueCodes
    {
        public const string NoJoiningDate = "NoJoiningDate";
        public const string InactiveWithoutExitDate = "InactiveWithoutExitDate";
    }

    public static class LockCheckCodes
    {
        public const string NotLocked = "NOT_LOCKED";
        public const string MonthEnded = "MONTH_ENDED";
        public const string EmploymentResolved = "EMPLOYMENT_RESOLVED";
        public const string AllDaysSaved = "ALL_DAYS_SAVED";
        public const string NoIncomplete = "NO_INCOMPLETE";
        public const string NoPendingTeaching = "NO_PENDING_TEACHING";
    }

    public class LockCheckDto
    {
        public string Code { get; set; } = string.Empty;
        public bool Ok { get; set; }
        public int Count { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>The figures of one statement, or the institute totals.</summary>
    public class MonthFiguresDto
    {
        public int ScheduledDays { get; set; }
        public int PresentDays { get; set; }
        public int LateDays { get; set; }
        public int HalfDays { get; set; }
        public int AbsentDays { get; set; }
        public int IncompleteDays { get; set; }
        public int PaidLeaveDays { get; set; }
        public int UnpaidLeaveDays { get; set; }
        public int HolidayDays { get; set; }
        public int WeeklyOffDays { get; set; }
        public int NotEmployedDays { get; set; }
        public int NoClassDays { get; set; }
        public int PendingDays { get; set; }
        public int PreviewDays { get; set; }
        public int NoRecordDays { get; set; }
        public int WorkedOnOffDays { get; set; }
        public int EarlyLeaveDays { get; set; }
        public int OverrideDays { get; set; }
        public int ScheduledMinutes { get; set; }
        public int WorkedMinutes { get; set; }
        public int LateMinutes { get; set; }
        public int EarlyMinutes { get; set; }
        public int ScheduledClasses { get; set; }
        public int HeldClasses { get; set; }
        public int MissedClasses { get; set; }
        public int VerifiedClasses { get; set; }
        public int PendingReviews { get; set; }
        public int ScheduledTeachingMinutes { get; set; }
        public int CreditedTeachingMinutes { get; set; }
        public decimal BasePayableDays { get; set; }
        public decimal LateDeductionDays { get; set; }
        public decimal SandwichDeductionDays { get; set; }
        public decimal PayableDays { get; set; }
    }

    public class MonthPolicyDto
    {
        public int? LatesPerHalfDay { get; set; }
        public bool SandwichRule { get; set; }
        public bool HolidayPaid { get; set; }
        public bool WeeklyOffPaid { get; set; }
        public bool IncompleteIsPayable { get; set; }
        public int MissedCheckoutGraceMinutes { get; set; }
    }

    public class MonthTeachingDayDto
    {
        public int Classes { get; set; }
        public int Held { get; set; }
        public int Missed { get; set; }
        public int Verified { get; set; }
        public int Rejected { get; set; }
        public int PendingReviews { get; set; }
        public int ScheduledMinutes { get; set; }
        public int CreditedMinutes { get; set; }
    }

    public class MonthDayDto
    {
        public string Date { get; set; } = string.Empty;
        public string Weekday { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Origin { get; set; } = string.Empty;
        public decimal PayableFraction { get; set; }
        public string? ShiftName { get; set; }
        public string? HolidayName { get; set; }
        public string? CheckIn { get; set; }
        public string? CheckOut { get; set; }
        public int ScheduledMinutes { get; set; }
        public int WorkedMinutes { get; set; }
        public bool IsLate { get; set; }
        public int LateMinutes { get; set; }
        public bool IsEarlyLeave { get; set; }
        public int EarlyMinutes { get; set; }
        public bool WorkedOnOffDay { get; set; }
        /// <summary>S7: provisional until Phase 3.</summary>
        public bool? LeaveIsPaid { get; set; }
        public string? OverrideBy { get; set; }
        public string? OverrideReason { get; set; }
        public DateTime? OverrideAtUtc { get; set; }
        public string? Note { get; set; }
        /// <summary>Why the day counts as it does.</summary>
        public string Explanation { get; set; } = string.Empty;
        public MonthTeachingDayDto? Teaching { get; set; }
    }

    public class MonthTeachingDto
    {
        public int MentorId { get; set; }
        public int ScheduledClasses { get; set; }
        public int HeldClasses { get; set; }
        public int MissedClasses { get; set; }
        public int CancelledClasses { get; set; }
        public int VerifiedClasses { get; set; }
        public int RejectedClasses { get; set; }
        public int PendingReviews { get; set; }
        public int ScheduledMinutes { get; set; }
        public int CreditedMinutes { get; set; }
        /// <summary>Held classes as a percentage of scheduled (not cancelled) classes that are over.</summary>
        public decimal? CompletionPercent { get; set; }
    }

    public class MonthDriftDto
    {
        public string Date { get; set; } = string.Empty;
        public string What { get; set; } = string.Empty;
        public string Locked { get; set; } = string.Empty;
        public string Now { get; set; } = string.Empty;
    }

    /// <summary>One staff member's monthly statement with the day-by-day breakdown.</summary>
    public class MonthStatementDto
    {
        public int EmployeeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string AttendanceMode { get; set; } = "Office";
        public int Year { get; set; }
        public int Month { get; set; }
        public bool IsLocked { get; set; }
        public bool IsProvisional { get; set; }
        public int? Version { get; set; }
        public string? LockedBy { get; set; }
        public DateTime? LockedAtUtc { get; set; }
        /// <summary>An employment problem that blocks an official statement (see <see cref="MonthIssueCodes"/>).</summary>
        public string? Issue { get; set; }
        public string? IssueMessage { get; set; }
        public bool LeaveIsProvisional { get; set; } = true;
        public int RuleVersion { get; set; }
        public MonthPolicyDto Policy { get; set; } = new();
        public MonthFiguresDto Figures { get; set; } = new();
        public List<string> Explanation { get; set; } = new();
        public List<MonthDayDto> Days { get; set; } = new();
        public MonthTeachingDto? Teaching { get; set; }
        /// <summary>Locked months only: what changed in the underlying data after the lock (the saved statement is unchanged).</summary>
        public List<MonthDriftDto> ChangedAfterLock { get; set; } = new();
    }

    public class MonthRowDto
    {
        public int EmployeeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string AttendanceMode { get; set; } = "Office";
        public List<string> Shifts { get; set; } = new();
        public bool IsMentor { get; set; }
        public bool IsProvisional { get; set; }
        public string? Issue { get; set; }
        public string? IssueMessage { get; set; }
        public bool ChangedAfterLock { get; set; }
        public MonthFiguresDto Figures { get; set; } = new();
    }

    public class MonthOverviewDto
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public string State { get; set; } = MonthStates.Open;
        public string? ProcessingFrom { get; set; }
        public int? Version { get; set; }
        public string? LockedBy { get; set; }
        public DateTime? LockedAtUtc { get; set; }
        public bool CanFinalize { get; set; }
        public bool CanRecompute { get; set; }
        public bool CanLock { get; set; }
        public bool CanUnlock { get; set; }
        /// <summary>Every lock precondition, met or not.</summary>
        public List<LockCheckDto> Checks { get; set; } = new();
        public MonthFiguresDto Totals { get; set; } = new();
        public int Total { get; set; }
        public List<MonthRowDto> Rows { get; set; } = new();
        public List<string> ShiftNames { get; set; } = new();
    }

    public class FinalizeMonthDto
    {
        /// <summary>Institute admin only: re-evaluate days already saved by the rules (HR overrides are always kept).</summary>
        public bool Recompute { get; set; }
        /// <summary>Optional: only these staff (all tracked staff when empty).</summary>
        public List<int>? EmployeeIds { get; set; }
    }

    public class FinalizeMonthResultDto : RecomputeResultDto
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public int Staff { get; set; }
    }

    public class UnlockMonthDto
    {
        public string? Reason { get; set; }
    }

    public class MonthEventDto
    {
        public long Id { get; set; }
        public string Event { get; set; } = string.Empty;
        public string Actor { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public DateTime AtUtc { get; set; }
        public string? Reason { get; set; }
        public string? Details { get; set; }
        public int? SnapshotVersion { get; set; }
    }
}
