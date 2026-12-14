using System.ComponentModel.DataAnnotations;

namespace TalentSphereAPI.Models.StaffAttendance
{
    // HRMS Phase 1: attendance rules for the two staff roles (HR, Mentor). Raw punches stay in EmployeeAttendance;
    // these tables add shifts, the work calendar, institute policy, one decided status per day, and staff device
    // security. All times are minutes or local (institute time zone) clock values; punches remain server time.

    /// <summary>D1: a working shift. Late = check-in after Start + Grace; early leave = check-out before End - EarlyLeave.</summary>
    public class Shift
    {
        public int ShiftId { get; set; }
        public int OrganizationId { get; set; }

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }

        /// <summary>Unpaid break inside the shift; scheduled minutes = shift length - break.</summary>
        public int BreakMinutes { get; set; }

        /// <summary>Check-in up to this many minutes after the start is still on time.</summary>
        public int GraceMinutes { get; set; } = 10;

        /// <summary>Check-out more than this many minutes before the end is an early departure.</summary>
        public int EarlyLeaveMinutes { get; set; } = 10;

        /// <summary>A completed day with fewer worked minutes than this is Absent (too short to count).</summary>
        public int HalfDayMinMinutes { get; set; } = 240;

        /// <summary>A completed day with at least the half-day minimum but fewer minutes than this is a Half-day.</summary>
        public int FullDayMinMinutes { get; set; } = 420;

        /// <summary>D1 option B: data ready for night shifts; the attendance date is the shift's start date.</summary>
        public bool CrossesMidnight { get; set; }

        public bool IsDefault { get; set; }
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        [MaxLength(100)] public string? CreatedBy { get; set; }
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
        [MaxLength(100)] public string? UpdatedBy { get; set; }
    }

    /// <summary>D2: one shift per employee per date range (EffectiveTo null = open-ended).</summary>
    public class ShiftAssignment
    {
        public int ShiftAssignmentId { get; set; }
        public int OrganizationId { get; set; }
        public int EmployeeId { get; set; }
        public int ShiftId { get; set; }
        public DateOnly EffectiveFrom { get; set; }
        public DateOnly? EffectiveTo { get; set; }

        [MaxLength(100)] public string? AssignedBy { get; set; }
        public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    }

    public static class HolidayTypes
    {
        public const string Public = "Public";
        public const string Optional = "Optional";
        public const string Restricted = "Restricted";
    }

    /// <summary>D3: an institute holiday, optionally limited to one department.</summary>
    public class Holiday
    {
        public int HolidayId { get; set; }
        public int OrganizationId { get; set; }
        public DateOnly Date { get; set; }

        [Required, MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string Type { get; set; } = HolidayTypes.Public;

        /// <summary>Null = the whole institute.</summary>
        public int? DepartmentId { get; set; }

        public bool IsActive { get; set; } = true;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        [MaxLength(100)] public string? CreatedBy { get; set; }
    }

    /// <summary>
    /// D3: a weekly-off pattern. <see cref="PatternJson"/> is a list of rules such as
    /// <c>[{"day":"Sunday"},{"day":"Saturday","weeks":[2,4]}]</c>; "weeks" (1–5, nth weekday of the month) is optional.
    /// </summary>
    public class WeeklyOffPolicy
    {
        public int WeeklyOffPolicyId { get; set; }
        public int OrganizationId { get; set; }

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(1000)]
        public string PatternJson { get; set; } = "[{\"day\":\"Sunday\"}]";

        public bool IsDefault { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
        [MaxLength(100)] public string? UpdatedBy { get; set; }
    }

    /// <summary>D3: an employee-specific weekly-off pattern for a date range (overrides the institute default).</summary>
    public class EmployeeWeeklyOff
    {
        public int EmployeeWeeklyOffId { get; set; }
        public int OrganizationId { get; set; }
        public int EmployeeId { get; set; }
        public int WeeklyOffPolicyId { get; set; }
        public DateOnly EffectiveFrom { get; set; }
        public DateOnly? EffectiveTo { get; set; }
    }

    /// <summary>
    /// D4–D8: per-institute attendance rules. The defaults reproduce today's behaviour: every new rule is off,
    /// holidays and weekly offs are paid, incomplete days are not payable.
    /// </summary>
    public class AttendancePolicy
    {
        [Key]
        public int OrganizationId { get; set; }

        /// <summary>D5: a day without check-out is closed this long after the shift end.</summary>
        public int MissedCheckoutGraceMinutes { get; set; } = 120;

        /// <summary>
        /// Step 5: first date the daily finalizer stores statuses for this institute. Null = automatic processing off.
        /// Only today or a later date can be set, so switching it on never creates historical absences.
        /// </summary>
        public DateOnly? DailyProcessingFrom { get; set; }

        /// <summary>D4 option B: every N late days in a month cost half a payable day. Null = off.</summary>
        public int? LatesPerHalfDay { get; set; }

        /// <summary>D5: whether an unresolved incomplete day is payable (recommended: no).</summary>
        public bool IncompleteIsPayable { get; set; }

        /// <summary>D6: holidays count as payable days.</summary>
        public bool HolidayPaid { get; set; } = true;

        /// <summary>D6: weekly offs count as payable days.</summary>
        public bool WeeklyOffPaid { get; set; } = true;

        /// <summary>D6: a holiday or weekly off between two absences is not payable (off by default).</summary>
        public bool SandwichRule { get; set; }

        /// <summary>D8: check-in only from a device HR has approved.</summary>
        public bool RequireApprovedDevice { get; set; }

        /// <summary>D8: a new staff sign-in ends the previous session.</summary>
        public bool SingleStaffSession { get; set; }

        /// <summary>D8 option C: JSON list of allowed IPs/CIDRs for check-in; null or empty = any network.</summary>
        [MaxLength(2000)]
        public string? CheckInIpAllowListJson { get; set; }

        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
        [MaxLength(100)] public string? UpdatedBy { get; set; }
    }

    public static class AttendanceSummarySources
    {
        public const string Rule = "Rule";
        public const string HrOverride = "HROverride";
    }

    /// <summary>D4–D6: the one decided status of one employee on one day.</summary>
    public class AttendanceDaySummary
    {
        public long AttendanceDaySummaryId { get; set; }
        public int OrganizationId { get; set; }
        public int EmployeeId { get; set; }
        public DateOnly Date { get; set; }
        public int? ShiftId { get; set; }

        /// <summary>See <see cref="TalentSphereAPI.Services.StaffAttendance.DailyStatus"/>.</summary>
        [Required, MaxLength(20)]
        public string Status { get; set; } = string.Empty;

        public int ScheduledMinutes { get; set; }
        public int WorkedMinutes { get; set; }

        /// <summary>D7: verified teaching minutes from the workload engine (informational in Office mode).</summary>
        public int TeachingMinutes { get; set; }

        public bool IsLate { get; set; }
        public int LateMinutes { get; set; }
        public bool IsEarlyLeave { get; set; }
        public int EarlyMinutes { get; set; }

        /// <summary>D3 option A: worked on a holiday or weekly off (recorded only).</summary>
        public bool WorkedOnOffDay { get; set; }

        /// <summary>0, 0.5 or 1 before monthly rules (lates, sandwich) are applied.</summary>
        public decimal PayableFraction { get; set; }

        [Required, MaxLength(20)]
        public string Source { get; set; } = AttendanceSummarySources.Rule;
        [MaxLength(100)] public string? OverrideBy { get; set; }
        [MaxLength(500)] public string? OverrideReason { get; set; }
        /// <summary>Step 5: when the HR override was made (UTC).</summary>
        public DateTime? OverrideAtUtc { get; set; }

        public bool IsFinal { get; set; }
        public int RuleVersion { get; set; }
        public DateTime ComputedAtUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>D5: a locked month is read-only and is the official payroll input.</summary>
    public class AttendanceMonthLock
    {
        public int AttendanceMonthLockId { get; set; }
        public int OrganizationId { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        [Required, MaxLength(100)] public string LockedBy { get; set; } = string.Empty;
        public DateTime LockedAtUtc { get; set; } = DateTime.UtcNow;
    }

    public static class StaffDeviceStatuses
    {
        public const string Pending = "Pending";
        public const string Approved = "Approved";
        public const string Revoked = "Revoked";
    }

    /// <summary>D8: a staff member's device. Only a hash of the browser's device id is stored.</summary>
    public class StaffDevice
    {
        public int StaffDeviceId { get; set; }
        public int OrganizationId { get; set; }
        public int EmployeeId { get; set; }

        [Required, MaxLength(64)]
        public string DeviceIdHash { get; set; } = string.Empty;

        [MaxLength(100)] public string? Label { get; set; }
        [MaxLength(300)] public string? UserAgent { get; set; }

        [Required, MaxLength(20)]
        public string Status { get; set; } = StaffDeviceStatuses.Pending;

        public DateTime RegisteredAtUtc { get; set; } = DateTime.UtcNow;
        [MaxLength(100)] public string? DecidedBy { get; set; }
        public DateTime? DecidedAtUtc { get; set; }
        public DateTime? LastSeenAtUtc { get; set; }
    }

    /// <summary>D8: one staff sign-in, modelled on StudentSession. Active = the one in Users.ActiveStaffSessionId.</summary>
    public class StaffSession
    {
        public long Id { get; set; }
        [Required, MaxLength(32)] public string SessionId { get; set; } = string.Empty;
        public int UserId { get; set; }
        public int OrganizationId { get; set; }
        [MaxLength(64)] public string? DeviceIdHash { get; set; }
        [MaxLength(300)] public string? UserAgent { get; set; }
        [MaxLength(45)] public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
        public DateTime? EndedAt { get; set; }
        [MaxLength(30)] public string? EndReason { get; set; }
    }

    public static class AttendanceModes
    {
        /// <summary>D7 default: office attendance follows the shift rules.</summary>
        public const string Office = "Office";
        /// <summary>D7 option B: payable days come from verified teaching days (online-only mentors).</summary>
        public const string TeachingOnly = "TeachingOnly";
    }
}
