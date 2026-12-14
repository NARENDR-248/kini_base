namespace TalentSphereAPI.DTOs.CoursePlanning
{
    // ── Context ─────────────────────────────────────────────────────────────────────────────────

    public class PlanningContextDto
    {
        /// <summary>Mentor | OrganizationAdmin | Staff.</summary>
        public string ActorKind { get; set; } = string.Empty;
        /// <summary>The mentor the page is about: the caller (mentor) or the requested mentor (organization side).</summary>
        public int? MentorId { get; set; }
        public string? MentorName { get; set; }
        public bool CanEditAvailability { get; set; }
        public bool CanChooseMentor { get; set; }
        public List<PlanningMentorDto> Mentors { get; set; } = new();
        public List<PlanningCourseDto> Courses { get; set; } = new();
    }

    public class PlanningMentorDto
    {
        public int MentorId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class PlanningCourseDto
    {
        public int CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public string CourseCode { get; set; } = string.Empty;
        public List<PlanningBatchDto> Batches { get; set; } = new();
    }

    public class PlanningBatchDto
    {
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
    }

    // ── Plan summary ────────────────────────────────────────────────────────────────────────────

    /// <summary>Planning status of a module: NotStarted | Scheduled | InProgress | Completed.</summary>
    public static class PlanModuleStatus
    {
        public const string NotStarted = "NotStarted";
        public const string Scheduled = "Scheduled";
        public const string InProgress = "InProgress";
        public const string Completed = "Completed";
    }

    public class PlanSummaryDto
    {
        public int CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public int? BatchId { get; set; }
        public string? BatchName { get; set; }
        public int? SyllabusVersionNumber { get; set; }

        public int TotalModules { get; set; }
        public int CompletedModules { get; set; }
        /// <summary>Modules with no planned class count (left out of the scheduling percentage).</summary>
        public int ModulesWithoutPlan { get; set; }
        public int TotalPlannedClasses { get; set; }
        /// <summary>Regular classes with an active schedule that have not been reported as held yet.</summary>
        public int ScheduledClasses { get; set; }
        /// <summary>Regular classes reported as held (fully or partly completed).</summary>
        public int CompletedClasses { get; set; }
        public int RemainingUnscheduledClasses { get; set; }
        public int EstimatedMinutes { get; set; }
        /// <summary>Scheduled length of the classes reported as held.</summary>
        public int DeliveredMinutes { get; set; }
        /// <summary>Verified teaching time from class check-in/out (sessions verified for these batches).</summary>
        public int? VerifiedMinutes { get; set; }

        /// <summary>Completed modules ÷ modules × 100 for the batch. Null without a batch or modules.</summary>
        public decimal? CompletionPercentage { get; set; }
        /// <summary>Planned sessions scheduled or held ÷ planned sessions × 100. Null when nothing is planned.</summary>
        public decimal? SchedulingPercentage { get; set; }

        public List<PlanModuleDto> Modules { get; set; } = new();
    }

    public class PlanModuleDto
    {
        public int ModuleId { get; set; }
        public int ModuleNumber { get; set; }
        public int Sequence { get; set; }
        public string ModuleName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? PlannedClasses { get; set; }
        public int? EstimatedMinutes { get; set; }
        public int ScheduledClasses { get; set; }
        public int CompletedClasses { get; set; }
        public int DeliveredMinutes { get; set; }
        public string Status { get; set; } = PlanModuleStatus.NotStarted;
        public int TotalTopics { get; set; }
        public int CoveredTopics { get; set; }
        public List<PlanTopicDto> Topics { get; set; } = new();
    }

    public class PlanTopicDto
    {
        public int TopicId { get; set; }
        public int TopicNumber { get; set; }
        public string TopicName { get; set; } = string.Empty;
        public bool IsMandatory { get; set; }
        /// <summary>Covered by a held class for the selected batch.</summary>
        public bool Covered { get; set; }
    }

    // ── Availability ────────────────────────────────────────────────────────────────────────────

    public class AvailabilitySlotDto
    {
        /// <summary>"HH:mm", institute time.</summary>
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
        /// <summary>Available | Break.</summary>
        public string Kind { get; set; } = "Available";
    }

    public class AvailabilityDayDto
    {
        /// <summary>0 = Sunday … 6 = Saturday.</summary>
        public int DayOfWeek { get; set; }
        public List<AvailabilitySlotDto> Slots { get; set; } = new();
    }

    public class AvailabilityExceptionDto
    {
        public int ExceptionId { get; set; }
        public string Kind { get; set; } = string.Empty;
        /// <summary>"yyyy-MM-dd".</summary>
        public string StartDate { get; set; } = string.Empty;
        public string EndDate { get; set; } = string.Empty;
        public string? Start { get; set; }
        public string? End { get; set; }
        public string? Reason { get; set; }
    }

    public class MentorAvailabilityDto
    {
        public int MentorId { get; set; }
        public string MentorName { get; set; } = string.Empty;
        public bool HasWeeklyPattern { get; set; }
        public DateTime? UpdatedAtUtc { get; set; }
        public List<AvailabilityDayDto> Days { get; set; } = new();
        public List<AvailabilityExceptionDto> Exceptions { get; set; } = new();
        /// <summary>Upcoming classes that fall outside this availability (they are never cancelled automatically).</summary>
        public List<AvailabilityConflictDto> Conflicts { get; set; } = new();
    }

    public class SaveWeeklyAvailabilityDto
    {
        public List<AvailabilityDayDto> Days { get; set; } = new();
        /// <summary>Save even though upcoming classes fall outside the new availability.</summary>
        public bool AcknowledgeConflicts { get; set; }
    }

    public class CreateAvailabilityExceptionDto
    {
        public string Kind { get; set; } = string.Empty;
        public string StartDate { get; set; } = string.Empty;
        public string? EndDate { get; set; }
        public string? Start { get; set; }
        public string? End { get; set; }
        public string? Reason { get; set; }
        public bool AcknowledgeConflicts { get; set; }
    }

    public class AvailabilityConflictDto
    {
        public int LiveClassId { get; set; }
        public string ClassTitle { get; set; } = string.Empty;
        public string BatchName { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
    }

    // ── Calendar ────────────────────────────────────────────────────────────────────────────────

    public class PlanningClassDto
    {
        public int LiveClassId { get; set; }
        public string ClassTitle { get; set; } = string.Empty;
        public int CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public int ModuleId { get; set; }
        public int? ModuleNumber { get; set; }
        public string? ModuleName { get; set; }
        public string? TopicName { get; set; }
        /// <summary>"yyyy-MM-dd".</summary>
        public string Date { get; set; } = string.Empty;
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string ClassType { get; set; } = string.Empty;
        public string? MeetingPlatform { get; set; }
        /// <summary>Completion report status, when the class has been reported.</summary>
        public string? ReportStatus { get; set; }
        public int? TopicId { get; set; }
        public string DeliveryMode { get; set; } = "Online";
        public string? Classroom { get; set; }
        public string? SeriesId { get; set; }
        /// <summary>Send back when rescheduling, so a stale screen can't overwrite someone else's move.</summary>
        public int Version { get; set; }
        /// <summary>Still scheduled, not reported and not in the past: it can be moved or cancelled.</summary>
        public bool CanChange { get; set; }
    }

    public class PlanningHolidayDto
    {
        public string Title { get; set; } = string.Empty;
        public string StartDate { get; set; } = string.Empty;
        public string EndDate { get; set; } = string.Empty;
    }

    public class PlanningCalendarDto
    {
        public int MentorId { get; set; }
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public List<PlanningClassDto> Classes { get; set; } = new();
        public List<PlanningHolidayDto> Holidays { get; set; } = new();
    }

    // ── Scheduling ──────────────────────────────────────────────────────────────────────────────

    public static class DeliveryModes
    {
        public const string Online = "Online";
        public const string Offline = "Offline";
        public const string Hybrid = "Hybrid";
        public static readonly string[] All = { Online, Offline, Hybrid };
    }

    public static class ScheduleIssueSeverity
    {
        /// <summary>The class can't be scheduled at this time.</summary>
        public const string Block = "Block";
        /// <summary>Allowed, but worth knowing.</summary>
        public const string Warn = "Warn";
    }

    public class ScheduleClassDto
    {
        public int BatchId { get; set; }
        public int ModuleId { get; set; }
        public int? TopicId { get; set; }
        /// <summary>Regular or Revision.</summary>
        public string ClassType { get; set; } = "Regular";
        /// <summary>Defaults to the module (and topic) name.</summary>
        public string? ClassTitle { get; set; }
        public string? Description { get; set; }
        /// <summary>"yyyy-MM-dd": the first class of a series.</summary>
        public string Date { get; set; } = string.Empty;
        /// <summary>"HH:mm".</summary>
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
        public string DeliveryMode { get; set; } = DeliveryModes.Online;
        public string? Classroom { get; set; }
        /// <summary>Required for Online and Hybrid classes (Zoom, Jitsi, Teams, Google Meet…).</summary>
        public string? MeetingPlatform { get; set; }
        public string? MeetingLink { get; set; }
        public string? MeetingPassword { get; set; }
        public bool RecordingEnabled { get; set; }
        /// <summary>Repeat weekly: how many classes in total (1 = just this one). At most 26.</summary>
        public int Occurrences { get; set; } = 1;
        /// <summary>Institute admins only: allow times outside the mentor's availability.</summary>
        public bool OverrideAvailability { get; set; }
    }

    public class ScheduleIssueDto
    {
        public string Code { get; set; } = string.Empty;
        public string Severity { get; set; } = ScheduleIssueSeverity.Block;
        public string Message { get; set; } = string.Empty;
    }

    public class ScheduleOccurrenceCheckDto
    {
        public string Date { get; set; } = string.Empty;
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
        public List<ScheduleIssueDto> Issues { get; set; } = new();
        public bool Blocked => Issues.Any(i => i.Severity == ScheduleIssueSeverity.Block);
    }

    public class ScheduleCheckResultDto
    {
        public int MentorId { get; set; }
        public string MentorName { get; set; } = string.Empty;
        public bool CanSchedule { get; set; }
        public List<ScheduleOccurrenceCheckDto> Occurrences { get; set; } = new();
    }

    public class ScheduleResultDto
    {
        public string? SeriesId { get; set; }
        public List<int> LiveClassIds { get; set; } = new();
        /// <summary>Warnings accepted when the classes were created.</summary>
        public List<ScheduleOccurrenceCheckDto> Occurrences { get; set; } = new();
    }

    public class RescheduleClassDto
    {
        public string Date { get; set; } = string.Empty;
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
        public string? Reason { get; set; }
        /// <summary>The class's Version as last read.</summary>
        public int Version { get; set; }
        public bool OverrideAvailability { get; set; }
        /// <summary>Only check, don't move.</summary>
        public bool CheckOnly { get; set; }
    }

    public class CancelClassDto
    {
        public string? Reason { get; set; }
    }

    public class ScheduleChangeDto
    {
        public string ChangeType { get; set; } = string.Empty;
        public string? FromDate { get; set; }
        public string? FromStart { get; set; }
        public string? FromEnd { get; set; }
        public string? ToDate { get; set; }
        public string? ToStart { get; set; }
        public string? ToEnd { get; set; }
        public string? Reason { get; set; }
        public string ChangedBy { get; set; } = string.Empty;
        public DateTime ChangedAtUtc { get; set; }
    }
    // ── Class check-in / check-out ─────────────────────────────────────────────────────────────

    public class ClassSessionDto
    {
        public int ClassSessionId { get; set; }
        public int LiveClassId { get; set; }
        public int MentorId { get; set; }
        /// <summary>Active | Ended | MissedCheckout</summary>
        public string Status { get; set; } = string.Empty;
        /// <summary>Pending | Verified | Flagged | Rejected</summary>
        public string Verification { get; set; } = string.Empty;
        public List<string> Flags { get; set; } = new();
        public DateTime StartedAtUtc { get; set; }
        public DateTime? EndedAtUtc { get; set; }
        public int ScheduledMinutes { get; set; }
        public int? ActualMinutes { get; set; }
        public int CreditedMinutes { get; set; }
        public string? Notes { get; set; }
        public string? Homework { get; set; }
        public bool FollowUpRequired { get; set; }
        public string? ReviewNote { get; set; }
    }

    /// <summary>Everything the before / during / end-class views need for one class.</summary>
    public class ClassroomDto
    {
        public int LiveClassId { get; set; }
        public string ClassTitle { get; set; } = string.Empty;
        public string ClassType { get; set; } = string.Empty;
        public string ClassStatus { get; set; } = string.Empty;
        public int CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public int ModuleId { get; set; }
        public string ModuleName { get; set; } = string.Empty;
        public string? TopicName { get; set; }
        public int MentorId { get; set; }
        public string Date { get; set; } = string.Empty;
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
        public string DeliveryMode { get; set; } = string.Empty;
        public string? Classroom { get; set; }
        public string? MeetingLink { get; set; }
        public string? MeetingPlatform { get; set; }

        /// <summary>The server's clock, so the live timer does not depend on the device clock.</summary>
        public DateTime ServerNowUtc { get; set; }
        public bool CanStart { get; set; }
        public string? CannotStartReason { get; set; }
        public bool CanEnd { get; set; }
        public ClassSessionDto? Session { get; set; }
        /// <summary>Topics, attendance and the completion report, as used by End Class. Null for callers who can't report.</summary>
        public TalentSphereAPI.DTOs.ModuleProgress.ClassReportContextDto? Report { get; set; }
    }

    public class EndClassDto
    {
        /// <summary>FullyCompleted | PartiallyCompleted</summary>
        public string Status { get; set; } = string.Empty;
        public List<int> TopicIds { get; set; } = new();
        /// <summary>Pending topics / remarks for the completion report.</summary>
        public string? Remarks { get; set; }
        public string? Notes { get; set; }
        public string? Homework { get; set; }
        public bool FollowUpRequired { get; set; }
    }

    public class TeachingPolicyDto
    {
        public int EarlyStartMinutes { get; set; }
        public int LateStartGraceMinutes { get; set; }
        public int MinDurationPercent { get; set; }
        public int MinDurationMinutes { get; set; }
        public int MissedCheckoutGraceMinutes { get; set; }
        public int OvertimeAllowanceMinutes { get; set; }
        public bool SingleDevice { get; set; }
        public bool RequireAttendance { get; set; }
        public bool AutoVerifyCleanSessions { get; set; }
        /// <summary>False while the institute uses the defaults.</summary>
        public bool IsCustom { get; set; }
    }

    public class TeachingSessionRowDto : ClassSessionDto
    {
        public string ClassTitle { get; set; } = string.Empty;
        public string BatchName { get; set; } = string.Empty;
        public string MentorName { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
    }

    /// <summary>Teaching time from class sessions. Only verified minutes count as teaching hours.</summary>
    public class TeachingHoursDto
    {
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public int? MentorId { get; set; }
        public int VerifiedMinutes { get; set; }
        public int PendingMinutes { get; set; }
        public int FlaggedMinutes { get; set; }
        public int ScheduledMinutes { get; set; }
        public int Sessions { get; set; }
        public List<TeachingSessionRowDto> Rows { get; set; } = new();
    }
}
