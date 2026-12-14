namespace TalentSphereAPI.DTOs.StaffAttendance
{
    // HRMS Phase 2: attendance correction requests. Dates are "yyyy-MM-dd"; times are "HH:mm" on that date (institute time).

    public class CreateCorrectionDto
    {
        public string? Date { get; set; }
        /// <summary>MissedCheckIn, MissedCheckOut, PunchTime or DayStatus.</summary>
        public string? Type { get; set; }
        public string? CheckIn { get; set; }
        public string? CheckOut { get; set; }
        /// <summary>DayStatus requests: Present, Late, HalfDay or Absent.</summary>
        public string? DayStatus { get; set; }
        public string? Reason { get; set; }
    }

    public class DecideCorrectionDto
    {
        /// <summary>Required when rejecting (3–500 characters); optional when approving.</summary>
        public string? Note { get; set; }
        /// <summary>D4: approve even though HR overrode that day; the override is replaced.</summary>
        public bool ReplaceOverride { get; set; }
    }

    public class CorrectionValuesDto
    {
        public string? CheckIn { get; set; }
        public string? CheckOut { get; set; }
        public string? Status { get; set; }
        public string? DayStatus { get; set; }
    }

    public class CorrectionDto
    {
        public int Id { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string ReviewerLevel { get; set; } = string.Empty;
        public CorrectionValuesDto Original { get; set; } = new();
        public CorrectionValuesDto Requested { get; set; } = new();
        public string Reason { get; set; } = string.Empty;
        public DateTime RequestedAtUtc { get; set; }
        public string? ReviewedBy { get; set; }
        /// <summary>The reviewer's name for display (ReviewedBy is the stored key, such as User:38).</summary>
        public string? ReviewedByName { get; set; }
        public DateTime? ReviewedAtUtc { get; set; }
        public string? DecisionReason { get; set; }
        public DateTime? AppliedAtUtc { get; set; }
        public bool ReplacedOverride { get; set; }
        public int AttachmentCount { get; set; }
        public bool CanWithdraw { get; set; }
        public bool CanDecide { get; set; }
    }

    public class AttendanceChangeDto
    {
        public long Id { get; set; }
        public int EmployeeId { get; set; }
        public string Date { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public int? CorrectionRequestId { get; set; }
        public string Before { get; set; } = "{}";
        public string After { get; set; } = "{}";
        public string Reason { get; set; } = string.Empty;
        public string Actor { get; set; } = string.Empty;
        /// <summary>Who made the change, for display.</summary>
        public string ActorName { get; set; } = string.Empty;
        public DateTime AtUtc { get; set; }
    }
}

namespace TalentSphereAPI.DTOs.StaffAttendance
{
    public class CorrectionAttachmentDto
    {
        public int Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public DateTime UploadedAtUtc { get; set; }
    }
}
