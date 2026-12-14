using System.ComponentModel.DataAnnotations;

namespace TalentSphereAPI.Models.StaffAttendance
{
    // HRMS Phase 2: staff ask for a correction of their own office attendance; HR or the institute admin decides.
    // Requests are never deleted. Every change they make to attendance is written to AttendanceChangeLogs.
    // Teaching-time corrections stay in ClassSessionCorrection and are not part of this.

    public static class CorrectionTypes
    {
        /// <summary>No check-in was recorded (there may be no attendance row at all).</summary>
        public const string MissedCheckIn = "MissedCheckIn";
        /// <summary>Checked in, but no check-out was recorded.</summary>
        public const string MissedCheckOut = "MissedCheckOut";
        /// <summary>Both punches exist, but one or both times are wrong.</summary>
        public const string PunchTime = "PunchTime";
        /// <summary>The decided day status is wrong (the day must already be processed).</summary>
        public const string DayStatus = "DayStatus";

        public static readonly string[] All = { MissedCheckIn, MissedCheckOut, PunchTime, DayStatus };
    }

    public static class CorrectionStatus
    {
        public const string Pending = "Pending";
        public const string Approved = "Approved";
        public const string Rejected = "Rejected";
        public const string Withdrawn = "Withdrawn";
        /// <summary>Closed by the system, for example because the month was locked while the request waited.</summary>
        public const string Cancelled = "Cancelled";
    }

    /// <summary>Who may decide a request. Fixed when the request is made, from the requester's role.</summary>
    public static class CorrectionReviewerLevels
    {
        /// <summary>Employee and Mentor requests: HR or the institute admin.</summary>
        public const string Hr = "Hr";
        /// <summary>HR requests: the institute admin only (D2).</summary>
        public const string OrganizationAdmin = "OrganizationAdmin";
    }

    public class AttendanceCorrectionRequest
    {
        public int AttendanceCorrectionRequestId { get; set; }
        public int OrganizationId { get; set; }
        public int EmployeeId { get; set; }
        public DateOnly Date { get; set; }

        [Required, MaxLength(20)]
        public string Type { get; set; } = CorrectionTypes.PunchTime;

        /// <summary>The attendance row when the request was made; null when the day had none.</summary>
        public int? EmployeeAttendanceId { get; set; }

        // What the record said when the request was made. Approval refuses if it changed since (RECORD_CHANGED).
        public DateTime? OriginalCheckIn { get; set; }
        public DateTime? OriginalCheckOut { get; set; }
        [MaxLength(30)] public string? OriginalStatus { get; set; }
        [MaxLength(20)] public string? OriginalDayStatus { get; set; }

        public DateTime? RequestedCheckIn { get; set; }
        public DateTime? RequestedCheckOut { get; set; }
        [MaxLength(20)] public string? RequestedDayStatus { get; set; }

        [Required, MaxLength(500)]
        public string Reason { get; set; } = string.Empty;

        [Required, MaxLength(20), ConcurrencyCheck]
        public string Status { get; set; } = CorrectionStatus.Pending;

        [Required, MaxLength(20)]
        public string ReviewerLevel { get; set; } = CorrectionReviewerLevels.Hr;

        /// <summary>"org:employee:date" while pending, null afterwards: the unique index allows one pending request per day.</summary>
        [MaxLength(40)]
        public string? PendingKey { get; set; }

        public int RequestedByUserId { get; set; }
        public DateTime RequestedAtUtc { get; set; }

        public int? ReviewedByUserId { get; set; }
        [MaxLength(100)] public string? ReviewedBy { get; set; }
        public DateTime? ReviewedAtUtc { get; set; }
        /// <summary>The reviewer's note; required when rejecting.</summary>
        [MaxLength(500)] public string? DecisionReason { get; set; }

        public DateTime? AppliedAtUtc { get; set; }
        /// <summary>D4: the approval replaced an HR override of that day.</summary>
        public bool ReplacedOverride { get; set; }

        public static string KeyFor(int org, int employeeId, DateOnly date) => $"{org}:{employeeId}:{date:yyyyMMdd}";
    }

    /// <summary>Optional evidence for a request (D8). Same storage rules as leave attachments.</summary>
    public class AttendanceCorrectionAttachment
    {
        public int AttendanceCorrectionAttachmentId { get; set; }
        public int AttendanceCorrectionRequestId { get; set; }
        public int OrganizationId { get; set; }
        public int UploadedByUserId { get; set; }
        [Required, MaxLength(255)] public string OriginalFileName { get; set; } = string.Empty;
        [Required, MaxLength(100)] public string ContentType { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        [Required, MaxLength(64)] public string Sha256 { get; set; } = string.Empty;
        [Required, MaxLength(500)] public string StoragePath { get; set; } = string.Empty;
        public DateTime UploadedAtUtc { get; set; }
    }

    public static class AttendanceChangeSources
    {
        public const string Correction = "Correction";
        public const string HrEdit = "HrEdit";
        public const string HrMark = "HrMark";
        public const string DayOverride = "DayOverride";
        public const string Recompute = "Recompute";
    }

    /// <summary>
    /// Append-only history of every change to a staff member's attendance for one day: punches, raw status and the
    /// decided day status. No code path updates or deletes these rows.
    /// </summary>
    public class AttendanceChangeLog
    {
        public long AttendanceChangeLogId { get; set; }
        public int OrganizationId { get; set; }
        public int EmployeeId { get; set; }
        public DateOnly Date { get; set; }

        [Required, MaxLength(20)]
        public string Source { get; set; } = AttendanceChangeSources.Correction;

        public int? CorrectionRequestId { get; set; }

        /// <summary>JSON: checkIn, checkOut, status, dayStatus, payableFraction, dayFinal, daySource.</summary>
        [Required] public string BeforeJson { get; set; } = "{}";
        [Required] public string AfterJson { get; set; } = "{}";

        [Required, MaxLength(500)]
        public string Reason { get; set; } = string.Empty;

        public int? ActorUserId { get; set; }
        [Required, MaxLength(100)]
        public string Actor { get; set; } = string.Empty;
        public DateTime AtUtc { get; set; }
    }
}
