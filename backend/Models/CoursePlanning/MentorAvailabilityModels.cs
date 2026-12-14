using System.ComponentModel.DataAnnotations;

namespace TalentSphereAPI.Models.CoursePlanning
{
    /// <summary>Kinds of weekly slot: time a mentor can teach, or a break inside it.</summary>
    public static class AvailabilitySlotKind
    {
        public const string Available = "Available";
        public const string Break = "Break";
        public static readonly string[] All = { Available, Break };
    }

    /// <summary>Kinds of date-specific exception to the weekly pattern.</summary>
    public static class AvailabilityExceptionKind
    {
        /// <summary>Not available (whole day, or the given time window).</summary>
        public const string Unavailable = "Unavailable";
        /// <summary>Temporary leave over a date range (always whole days).</summary>
        public const string Leave = "Leave";
        /// <summary>Extra availability on a date, outside the weekly pattern.</summary>
        public const string ExtraAvailability = "ExtraAvailability";
        public static readonly string[] All = { Unavailable, Leave, ExtraAvailability };
    }

    /// <summary>
    /// A mentor's recurring weekly availability. Times are wall-clock times in the institute's time zone,
    /// the same convention as <see cref="LiveClass.StartTime"/>. Availability only says when classes can be
    /// scheduled; it is never attendance or working time.
    /// </summary>
    public class MentorAvailabilitySlot
    {
        [Key]
        public int MentorAvailabilitySlotId { get; set; }
        public int OrganizationId { get; set; }
        public int MentorId { get; set; }
        /// <summary>0 = Sunday … 6 = Saturday (System.DayOfWeek).</summary>
        public int DayOfWeek { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        [MaxLength(20)]
        public string Kind { get; set; } = AvailabilitySlotKind.Available;
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
        [MaxLength(100)]
        public string UpdatedBy { get; set; } = string.Empty;
    }

    /// <summary>A date-specific change to a mentor's weekly availability (unavailable day, leave, or extra time).</summary>
    public class MentorAvailabilityException
    {
        [Key]
        public int MentorAvailabilityExceptionId { get; set; }
        public int OrganizationId { get; set; }
        public int MentorId { get; set; }
        [MaxLength(20)]
        public string Kind { get; set; } = AvailabilityExceptionKind.Unavailable;
        /// <summary>First day (date only).</summary>
        public DateTime StartDate { get; set; }
        /// <summary>Last day, inclusive (date only).</summary>
        public DateTime EndDate { get; set; }
        /// <summary>Null with <see cref="EndTime"/> null = the whole day.</summary>
        public TimeSpan? StartTime { get; set; }
        public TimeSpan? EndTime { get; set; }
        [MaxLength(300)]
        public string? Reason { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        [MaxLength(100)]
        public string CreatedBy { get; set; } = string.Empty;
    }
}

namespace TalentSphereAPI.Models.CoursePlanning
{
    /// <summary>What happened to a class's schedule.</summary>
    public static class ScheduleChangeType
    {
        public const string Scheduled = "Scheduled";
        public const string Rescheduled = "Rescheduled";
        public const string Cancelled = "Cancelled";
    }

    /// <summary>
    /// History of a class's schedule: when it was scheduled, every move (old and new time, with the reason) and
    /// cancellation. Rows are only added, never changed.
    /// </summary>
    public class LiveClassScheduleChange
    {
        [Key]
        public int LiveClassScheduleChangeId { get; set; }

        public int LiveClassId { get; set; }

        public int OrganizationId { get; set; }

        [Required, MaxLength(20)]
        public string ChangeType { get; set; } = ScheduleChangeType.Scheduled;

        public DateTime? FromDate { get; set; }
        public TimeSpan? FromStartTime { get; set; }
        public TimeSpan? FromEndTime { get; set; }

        public DateTime? ToDate { get; set; }
        public TimeSpan? ToStartTime { get; set; }
        public TimeSpan? ToEndTime { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }

        [Required, MaxLength(100)]
        public string ChangedBy { get; set; } = string.Empty;

        public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
    }
}

namespace TalentSphereAPI.Models.CoursePlanning
{
    public static class ClassSessionStatus
    {
        /// <summary>Checked in, class running.</summary>
        public const string Active = "Active";
        /// <summary>Checked out with End Class.</summary>
        public const string Ended = "Ended";
        /// <summary>Never checked out; closed by the server long after the scheduled end.</summary>
        public const string MissedCheckout = "MissedCheckout";
    }

    public static class SessionVerification
    {
        public const string Pending = "Pending";
        public const string Verified = "Verified";
        public const string Flagged = "Flagged";
        public const string Rejected = "Rejected";
    }

    public static class SessionFlags
    {
        public const string LateStart = "LATE_START";
        public const string ShortClass = "SHORT_CLASS";
        public const string MissedCheckout = "MISSED_CHECKOUT";
        public const string NoAttendance = "NO_ATTENDANCE";
        public const string DeviceChanged = "DEVICE_CHANGED";
    }

    /// <summary>
    /// A mentor's check-in / check-out for one class: the actual teaching time on the server clock and how much of
    /// it counts as verified teaching. One per class; a mentor has at most one active session (unique
    /// <see cref="ActiveMentorId"/>, cleared when the session closes). Separate from employee day attendance.
    /// </summary>
    public class ClassSession
    {
        [Key]
        public int ClassSessionId { get; set; }

        public int OrganizationId { get; set; }

        public int LiveClassId { get; set; }

        public int MentorId { get; set; }

        /// <summary>The mentor's id while the session is active, otherwise null (unique: one active session per mentor).</summary>
        public int? ActiveMentorId { get; set; }

        [Required, MaxLength(20)]
        public string Status { get; set; } = ClassSessionStatus.Active;

        [Required, MaxLength(20)]
        public string Verification { get; set; } = SessionVerification.Pending;

        /// <summary>Comma-separated <see cref="SessionFlags"/> codes.</summary>
        [MaxLength(200)]
        public string? Flags { get; set; }

        public DateTime StartedAtUtc { get; set; }
        public DateTime? EndedAtUtc { get; set; }

        /// <summary>Scheduled length of the class when it started.</summary>
        public int ScheduledMinutes { get; set; }

        /// <summary>Server-measured time between check-in and check-out.</summary>
        public int? ActualMinutes { get; set; }

        /// <summary>Teaching time this session can count for (capped near the scheduled length). Counted only when Verified.</summary>
        public int CreditedMinutes { get; set; }

        [MaxLength(2000)]
        public string? Notes { get; set; }

        [MaxLength(1000)]
        public string? Homework { get; set; }

        public bool FollowUpRequired { get; set; }

        [MaxLength(64)]
        public string? StartIp { get; set; }
        [MaxLength(300)]
        public string? StartDevice { get; set; }
        [MaxLength(64)]
        public string? EndIp { get; set; }
        [MaxLength(300)]
        public string? EndDevice { get; set; }

        [Required, MaxLength(100)]
        public string StartedBy { get; set; } = string.Empty;
        [MaxLength(100)]
        public string? EndedBy { get; set; }

        [MaxLength(100)]
        public string? ReviewedBy { get; set; }
        public DateTime? ReviewedAtUtc { get; set; }
        [MaxLength(500)]
        public string? ReviewNote { get; set; }

        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Per-institute rules for class check-in/out. Defaults apply until an institute admin saves its own.</summary>
    public class TeachingPolicy
    {
        [Key]
        public int OrganizationId { get; set; }

        /// <summary>How early before the scheduled start a mentor may start the class.</summary>
        public int EarlyStartMinutes { get; set; } = 15;

        /// <summary>Starting later than this after the scheduled start flags the session.</summary>
        public int LateStartGraceMinutes { get; set; } = 15;

        /// <summary>A class shorter than this share of its scheduled length is flagged as short.</summary>
        public int MinDurationPercent { get; set; } = 50;

        /// <summary>A class shorter than this is always flagged as short.</summary>
        public int MinDurationMinutes { get; set; } = 15;

        /// <summary>Ending later than this after the scheduled end flags a missed check-out.</summary>
        public int MissedCheckoutGraceMinutes { get; set; } = 60;

        /// <summary>Teaching time beyond the scheduled length that still counts.</summary>
        public int OvertimeAllowanceMinutes { get; set; } = 15;

        /// <summary>Flag sessions that end on a different device than they started on.</summary>
        public bool SingleDevice { get; set; }

        /// <summary>Flag sessions where no student attended (needs reliable meeting or manual attendance).</summary>
        public bool RequireAttendance { get; set; }

        /// <summary>Verify sessions without flags automatically; otherwise they wait for review.</summary>
        public bool AutoVerifyCleanSessions { get; set; } = true;

        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

        [MaxLength(100)]
        public string? UpdatedBy { get; set; }
    }
}
