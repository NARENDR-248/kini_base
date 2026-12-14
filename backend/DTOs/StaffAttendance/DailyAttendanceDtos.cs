namespace TalentSphereAPI.DTOs.StaffAttendance
{
    /// <summary>HRMS Phase 1, Step 5: where a daily status shown on the board comes from.</summary>
    public static class DayOrigins
    {
        /// <summary>Today, before the cut-off: computed now, not stored.</summary>
        public const string Live = "Live";
        /// <summary>A past day the finalizer has not stored (processing off, or before its start date): computed now, not stored.</summary>
        public const string Preview = "Preview";
        /// <summary>Stored by the finalizer or a recompute.</summary>
        public const string Final = "Final";
        /// <summary>Stored, then set by HR with a reason.</summary>
        public const string Override = "Override";
    }

    /// <summary>Board-only status: the rules would say Absent, but the day is not tracked (see the row's note).</summary>
    public static class BoardStatuses
    {
        public const string NoRecord = "NoRecord";
    }

    public class DailyBoardRowDto
    {
        public int EmployeeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public int? DepartmentId { get; set; }
        public string? DepartmentName { get; set; }
        public string Date { get; set; } = string.Empty;
        public string? ShiftName { get; set; }
        public string? ShiftTime { get; set; }
        public string? HolidayName { get; set; }
        /// <summary>Local clock time, yyyy-MM-ddTHH:mm:ss.</summary>
        public string? CheckIn { get; set; }
        public string? CheckOut { get; set; }
        public int WorkedMinutes { get; set; }
        public bool IsLate { get; set; }
        public int LateMinutes { get; set; }
        public bool IsEarlyLeave { get; set; }
        public int EarlyMinutes { get; set; }
        public bool WorkedOnOffDay { get; set; }
        public string Status { get; set; } = string.Empty;
        public decimal PayableFraction { get; set; }
        public string Origin { get; set; } = string.Empty;
        public string? Note { get; set; }
        public long? SummaryId { get; set; }
        public string? OverrideBy { get; set; }
        public string? OverrideReason { get; set; }
        public DateTime? OverrideAtUtc { get; set; }
    }

    public class DailyBoardDto
    {
        public string Date { get; set; } = string.Empty;
        public bool IsToday { get; set; }
        /// <summary>Automatic processing start date for the institute; null = off.</summary>
        public string? ProcessingFrom { get; set; }
        public bool MonthLocked { get; set; }
        public int Total { get; set; }
        /// <summary>Counts per status over every tracked employee for the date (before the status filter).</summary>
        public Dictionary<string, int> Counts { get; set; } = new();
        public List<DailyBoardRowDto> Rows { get; set; } = new();
    }

    public class IncompleteDayDto
    {
        public long SummaryId { get; set; }
        public int EmployeeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string? ShiftName { get; set; }
        public string? CheckIn { get; set; }
        public bool IsLate { get; set; }
        public int LateMinutes { get; set; }
        /// <summary>False for the caller's own record or a locked month.</summary>
        public bool CanResolve { get; set; }
        public string? CannotResolveReason { get; set; }
    }

    public class OverrideDayDto
    {
        /// <summary>Present, Late, HalfDay, Absent or Leave.</summary>
        public string Status { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
    }

    public class RecomputeDaysDto
    {
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        /// <summary>Optional: only these employees. Empty = every tracked employee.</summary>
        public List<int>? EmployeeIds { get; set; }
    }

    public class RecomputeResultDto
    {
        public int Written { get; set; }
        public int Unchanged { get; set; }
        public int SkippedOverride { get; set; }
        public int SkippedLockedMonth { get; set; }
        public int SkippedNotClosed { get; set; }
        public int SkippedNoJoiningDate { get; set; }
        public int SkippedTeachingOnly { get; set; }
    }

    public class MyDayDto
    {
        public string Date { get; set; } = string.Empty;
        /// <summary>Null when the day has not been processed.</summary>
        public string? Status { get; set; }
        public string? Origin { get; set; }
        public bool IsLate { get; set; }
        public int LateMinutes { get; set; }
        public bool IsEarlyLeave { get; set; }
        public int EarlyMinutes { get; set; }
        public int WorkedMinutes { get; set; }
        public bool WorkedOnOffDay { get; set; }
    }
}
