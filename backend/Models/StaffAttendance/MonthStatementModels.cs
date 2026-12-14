using System.ComponentModel.DataAnnotations;

namespace TalentSphereAPI.Models.StaffAttendance
{
    // HRMS Phase 1, Step 6: monthly attendance statements, month locking and the month audit trail.

    public static class AttendanceMonthEventTypes
    {
        public const string Finalize = "Finalize";
        public const string Lock = "Lock";
        public const string Unlock = "Unlock";
        public const string Export = "Export";
    }

    /// <summary>
    /// S1: the saved copy of one staff member's statement, written when the month is locked. Payroll (Phase 5-6) reads
    /// this, never a live recalculation. Unlocking marks it superseded (kept); the next lock writes a new version.
    /// Only one active row exists per institute, staff member and month: <see cref="ActiveKey"/> is true while active
    /// and NULL once superseded, and the unique index includes it (MySQL allows several NULLs in a unique index).
    /// </summary>
    public class AttendanceMonthStatement
    {
        public long AttendanceMonthStatementId { get; set; }
        public int OrganizationId { get; set; }
        public int EmployeeId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        /// <summary>1 for the first lock of the month, then 2, 3, ... after each unlock and relock.</summary>
        public int Version { get; set; }
        public bool? ActiveKey { get; set; } = true;

        [Required, MaxLength(20)] public string AttendanceMode { get; set; } = "Office";

        public int ScheduledDays { get; set; }
        public int PresentDays { get; set; }
        public int LateDays { get; set; }
        public int HalfDays { get; set; }
        public int AbsentDays { get; set; }
        public int IncompleteDays { get; set; }
        /// <summary>S7: paid / unpaid split is provisional until Phase 3 (leave types are free text).</summary>
        public int PaidLeaveDays { get; set; }
        public int UnpaidLeaveDays { get; set; }
        public int HolidayDays { get; set; }
        public int WeeklyOffDays { get; set; }
        public int NotEmployedDays { get; set; }
        public int NoClassDays { get; set; }
        public int WorkedOnOffDays { get; set; }
        public int EarlyLeaveDays { get; set; }
        public int OverrideDays { get; set; }

        public int ScheduledMinutes { get; set; }
        public int WorkedMinutes { get; set; }
        public int LateMinutes { get; set; }
        public int EarlyMinutes { get; set; }

        /// <summary>D7: teaching, reported separately and never added to worked minutes or payable days.</summary>
        public int ScheduledClasses { get; set; }
        public int HeldClasses { get; set; }
        public int MissedClasses { get; set; }
        public int VerifiedClasses { get; set; }
        public int ScheduledTeachingMinutes { get; set; }
        public int CreditedTeachingMinutes { get; set; }

        public decimal BasePayableDays { get; set; }
        public decimal LateDeductionDays { get; set; }
        public decimal SandwichDeductionDays { get; set; }
        public decimal PayableDays { get; set; }

        public int RuleVersion { get; set; }
        /// <summary>The policy values used (JSON).</summary>
        [Required] public string PolicyJson { get; set; } = "{}";
        /// <summary>The whole statement: totals, every day with its source and explanation, and teaching (JSON).</summary>
        [Required] public string StatementJson { get; set; } = "{}";
        /// <summary>SHA-256 of the day rows, to detect any change after the lock.</summary>
        [Required, MaxLength(64)] public string DayHash { get; set; } = string.Empty;

        [Required, MaxLength(100)] public string LockedBy { get; set; } = string.Empty;
        public DateTime LockedAtUtc { get; set; }
        public DateTime? SupersededAtUtc { get; set; }
        [MaxLength(100)] public string? SupersededBy { get; set; }
    }

    /// <summary>Append-only audit of month finalization, locking, unlocking and exports. Never updated or deleted by the application.</summary>
    public class AttendanceMonthEvent
    {
        public long AttendanceMonthEventId { get; set; }
        public int OrganizationId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        [Required, MaxLength(20)] public string Event { get; set; } = string.Empty;
        public int? ActorUserId { get; set; }
        [Required, MaxLength(50)] public string ActorRole { get; set; } = string.Empty;
        [Required, MaxLength(100)] public string ActorName { get; set; } = string.Empty;
        public DateTime AtUtc { get; set; }
        /// <summary>Required for Unlock.</summary>
        [MaxLength(500)] public string? Reason { get; set; }
        /// <summary>Counts and other details (JSON).</summary>
        public string? DetailsJson { get; set; }
        /// <summary>The statement version written (Lock) or superseded (Unlock).</summary>
        public int? SnapshotVersion { get; set; }
    }
}
