namespace TalentSphereAPI.DTOs.CoursePlanning
{
    public class CreateSessionCorrectionDto
    {
        /// <summary>HH:mm on the class date, institute time.</summary>
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
    }

    public class SessionCorrectionDto
    {
        public int CorrectionId { get; set; }
        public int LiveClassId { get; set; }
        public int MentorId { get; set; }
        public string MentorName { get; set; } = string.Empty;
        public string ClassTitle { get; set; } = string.Empty;
        public string BatchName { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string ScheduledStart { get; set; } = string.Empty;
        public string ScheduledEnd { get; set; } = string.Empty;
        public DateTime RequestedStartUtc { get; set; }
        public DateTime RequestedEndUtc { get; set; }
        public int RequestedMinutes { get; set; }
        /// <summary>The recorded times the request replaces (null = no check-in).</summary>
        public DateTime? RecordedStartUtc { get; set; }
        public DateTime? RecordedEndUtc { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime RequestedAtUtc { get; set; }
        public DateTime? ReviewedAtUtc { get; set; }
        public string? ReviewNote { get; set; }
    }

    public class CreateWorkLogDto
    {
        /// <summary>AssessmentEvaluation | DoubtClarification | ContentPreparation | Other</summary>
        public string Activity { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public int Minutes { get; set; }
        public string Description { get; set; } = string.Empty;
    }

    public class WorkLogDto
    {
        public int WorkLogId { get; set; }
        public int MentorId { get; set; }
        public string MentorName { get; set; } = string.Empty;
        public string Activity { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public int Minutes { get; set; }
        public string Description { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? ReviewNote { get; set; }
    }

    public class ReviewDecisionDto
    {
        public bool Approve { get; set; }
        /// <summary>Required when rejecting.</summary>
        public string? Note { get; set; }
        /// <summary>Flagged sessions only: teaching time to count, at most what the session could count for.</summary>
        public int? CreditedMinutes { get; set; }
    }

    /// <summary>Everything waiting for a decision, whatever its date.</summary>
    public class ReviewQueueDto
    {
        public List<TeachingSessionRowDto> Sessions { get; set; } = new();
        public List<SessionCorrectionDto> Corrections { get; set; } = new();
        public List<WorkLogDto> WorkLogs { get; set; } = new();
    }

    /// <summary>What happened to a class: Scheduled | InProgress | Completed | PartiallyCompleted | Missed | Cancelled.</summary>
    public static class ClassOutcome
    {
        public const string Scheduled = "Scheduled";
        public const string InProgress = "InProgress";
        public const string Completed = "Completed";
        public const string PartiallyCompleted = "PartiallyCompleted";
        public const string Missed = "Missed";
        public const string Cancelled = "Cancelled";
    }

    public class InstituteClassDto : PlanningClassDto
    {
        public int MentorId { get; set; }
        public string MentorName { get; set; } = string.Empty;
        public string Outcome { get; set; } = string.Empty;
        public int ScheduledMinutes { get; set; }
        public int? ActualMinutes { get; set; }
        public int VerifiedMinutes { get; set; }
        public string? Verification { get; set; }
    }

    public class MentorWorkloadDto
    {
        public int MentorId { get; set; }
        public string MentorName { get; set; } = string.Empty;
        public int CompletedClasses { get; set; }
        public int UpcomingClasses { get; set; }
        public int CancelledClasses { get; set; }
        public int MissedClasses { get; set; }
        public int ScheduledMinutes { get; set; }
        public int ActualMinutes { get; set; }
        public int VerifiedMinutes { get; set; }
        /// <summary>Teaching time recorded but not counted yet (flagged or waiting for verification).</summary>
        public int UnverifiedMinutes { get; set; }
        public int AssessmentMinutes { get; set; }
        public int DoubtMinutes { get; set; }
        public int PreparationMinutes { get; set; }
        public int OtherMinutes { get; set; }
        /// <summary>Verified teaching + approved additional work.</summary>
        public int TotalApprovedMinutes { get; set; }
    }

    public class InstituteOverviewDto
    {
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public int InProgress { get; set; }
        public int Upcoming { get; set; }
        public int Completed { get; set; }
        public int Missed { get; set; }
        public int Cancelled { get; set; }
        public int VerifiedMinutes { get; set; }
        /// <summary>Flagged/pending sessions, corrections and work logs waiting for a decision (any date).</summary>
        public int PendingReviews { get; set; }
        /// <summary>False when a course or batch filter is on: additional work isn't linked to a course.</summary>
        public bool IncludesAdditionalWork { get; set; }
        public List<MentorWorkloadDto> Mentors { get; set; } = new();
        public List<InstituteClassDto> Classes { get; set; } = new();
    }

    public class TimeRangeDto
    {
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
    }

    public class BusyClassDto : TimeRangeDto
    {
        public string ClassTitle { get; set; } = string.Empty;
        public string BatchName { get; set; } = string.Empty;
    }

    public class MentorDayDto
    {
        public int MentorId { get; set; }
        public string MentorName { get; set; } = string.Empty;
        /// <summary>False until the mentor has set a weekly pattern.</summary>
        public bool HasAvailability { get; set; }
        public bool OnLeave { get; set; }
        public List<TimeRangeDto> Available { get; set; } = new();
        public List<BusyClassDto> Classes { get; set; } = new();
        /// <summary>Available for the whole asked time and not teaching then. Null when no time was asked.</summary>
        public bool? FreeForTime { get; set; }
    }

    public class InstituteDayDto
    {
        public string Date { get; set; } = string.Empty;
        public string? Holiday { get; set; }
        public List<MentorDayDto> Mentors { get; set; } = new();
    }
}
