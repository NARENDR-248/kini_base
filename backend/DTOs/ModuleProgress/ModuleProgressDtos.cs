namespace TalentSphereAPI.DTOs.ModuleProgress
{
    // ── Requests ──────────────────────────────────────────────────────────────

    public class SubmitClassReportDto
    {
        /// <summary>FullyCompleted | PartiallyCompleted | NotConducted</summary>
        public string Status { get; set; } = string.Empty;
        public List<int> TopicIds { get; set; } = new();
        public string? Remarks { get; set; }
    }

    public class UpdateSyllabusVersionDto
    {
        /// <summary>Module ids in teaching order.</summary>
        public List<int> ModuleIds { get; set; } = new();
        public string? Notes { get; set; }
    }

    public class CreateSyllabusVersionDto
    {
        public string? Notes { get; set; }
    }

    public class AssignBatchVersionDto
    {
        public int SyllabusVersionId { get; set; }
    }

    public class AssignModuleMentorDto
    {
        public int MentorId { get; set; }
    }

    public class CloseBatchDto
    {
        /// <summary>Close even though not every module has been delivered (a reason is then required).</summary>
        public bool Force { get; set; }
        public string? Reason { get; set; }
    }

    // ── Responses ─────────────────────────────────────────────────────────────

    public class ProgressValueDto
    {
        public int Completed { get; set; }
        public int Total { get; set; }
        /// <summary>0–100, one decimal. 0 when Total is 0 (see HasModules).</summary>
        public decimal Percentage { get; set; }
        public bool HasModules { get; set; }
    }

    public class TopicOptionDto
    {
        public int TopicId { get; set; }
        public int TopicNumber { get; set; }
        public string TopicName { get; set; } = string.Empty;
        public bool IsMandatory { get; set; }
        public bool IsCovered { get; set; }
    }

    public class ModuleOptionDto
    {
        public int ModuleId { get; set; }
        public int SequenceNumber { get; set; }
        public string ModuleName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int AssignedMentorId { get; set; }
        public string AssignedMentorName { get; set; } = string.Empty;
        public int? EstimatedDurationMinutes { get; set; }
        public List<TopicOptionDto> Topics { get; set; } = new();
    }

    public class ModuleOptionsResponseDto
    {
        public int BatchId { get; set; }
        public string ClassType { get; set; } = string.Empty;
        public int? SyllabusVersionId { get; set; }
        public int? SyllabusVersionNumber { get; set; }
        /// <summary>Why no module can be offered (no approved syllabus, all modules delivered, none assigned to you), or null.</summary>
        public string? EmptyReason { get; set; }
        public List<ModuleOptionDto> Modules { get; set; } = new();
    }

    public class ClassReportDto
    {
        public int ClassCompletionReportId { get; set; }
        public int LiveClassId { get; set; }
        public int BatchId { get; set; }
        public int ModuleId { get; set; }
        public string ModuleName { get; set; } = string.Empty;
        public string ClassType { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string ModuleStatusAfter { get; set; } = string.Empty;
        public string? Remarks { get; set; }
        public DateTime SubmittedAtUtc { get; set; }
        public List<TopicOptionDto> CoveredTopics { get; set; } = new();
        public ReportAttendanceDto Attendance { get; set; } = new();
    }

    public class ReportAttendanceDto
    {
        public int Total { get; set; }
        public int Present { get; set; }
        public int Late { get; set; }
        public int Absent { get; set; }
        public int Excused { get; set; }
        public int LeftEarly { get; set; }
        public int Pending { get; set; }
    }

    public class ClassReportContextDto
    {
        public int LiveClassId { get; set; }
        public string ClassTitle { get; set; } = string.Empty;
        public string ClassType { get; set; } = string.Empty;
        public string ClassStatus { get; set; } = string.Empty;
        public int ModuleId { get; set; }
        public string ModuleName { get; set; } = string.Empty;
        public string ModuleStatus { get; set; } = string.Empty;
        public bool CanSubmit { get; set; }
        public string? CannotSubmitReason { get; set; }
        public List<TopicOptionDto> Topics { get; set; } = new();
        public ReportAttendanceDto Attendance { get; set; } = new();
        public ClassReportDto? Report { get; set; }
    }

    public class ModuleProgressItemDto
    {
        public int ModuleId { get; set; }
        public int SequenceNumber { get; set; }
        public string ModuleName { get; set; } = string.Empty;
        /// <summary>Delivery status for the batch: Pending | InProgress | Completed.</summary>
        public string Status { get; set; } = string.Empty;
        public int AssignedMentorId { get; set; }
        public string AssignedMentorName { get; set; } = string.Empty;
        public int RequiredTopics { get; set; }
        public int CoveredTopics { get; set; }
        public int ClassesHeld { get; set; }
    }

    public class StudentModuleItemDto
    {
        public int ModuleId { get; set; }
        public int SequenceNumber { get; set; }
        public string ModuleName { get; set; } = string.Empty;
        public string DeliveryStatus { get; set; } = string.Empty;
        public string MyStatus { get; set; } = string.Empty;
        public int RequiredTopics { get; set; }
        public int CoveredTopics { get; set; }
        public List<string> MissingTopics { get; set; } = new();
    }

    public class UpcomingClassDto
    {
        public int LiveClassId { get; set; }
        public string ClassTitle { get; set; } = string.Empty;
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public int ModuleId { get; set; }
        public string ModuleName { get; set; } = string.Empty;
        public string ClassType { get; set; } = string.Empty;
        public DateTime ScheduledDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class StudentProgressDto
    {
        public int StudentId { get; set; }
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public int CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public int? SyllabusVersionNumber { get; set; }
        public ProgressValueDto StudentProgress { get; set; } = new();
        public ProgressValueDto CurriculumProgress { get; set; } = new();
        public decimal StudentProgressPercentage => StudentProgress.Percentage;
        public decimal CurriculumProgressPercentage => CurriculumProgress.Percentage;
        public bool IsEnrollmentComplete { get; set; }
        public List<StudentModuleItemDto> Modules { get; set; } = new();
        public List<UpcomingClassDto> UpcomingClasses { get; set; } = new();
    }

    public class MentorBatchProgressDto
    {
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public int CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public string BatchStatus { get; set; } = string.Empty;
        public ProgressValueDto CurriculumProgress { get; set; } = new();
        public ProgressValueDto MyModules { get; set; } = new();
        public List<ModuleProgressItemDto> Modules { get; set; } = new();
    }

    public class PendingReportDto
    {
        public int LiveClassId { get; set; }
        public string ClassTitle { get; set; } = string.Empty;
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public string ModuleName { get; set; } = string.Empty;
        public string ClassType { get; set; } = string.Empty;
        public DateTime ScheduledDate { get; set; }
        public TimeSpan StartTime { get; set; }
    }

    public class MentorProgressDto
    {
        public int MentorId { get; set; }
        public string MentorName { get; set; } = string.Empty;
        public ProgressValueDto MentorProgress { get; set; } = new();
        public decimal MentorProgressPercentage => MentorProgress.Percentage;
        public int AssignedModules { get; set; }
        public int CompletedModules { get; set; }
        public int InProgressModules { get; set; }
        public int PendingModules { get; set; }
        public bool IsAssignmentComplete { get; set; }
        public List<MentorBatchProgressDto> Batches { get; set; } = new();
        public List<UpcomingClassDto> UpcomingClasses { get; set; } = new();
        public List<PendingReportDto> PendingReports { get; set; } = new();
    }

    public class PersonProgressDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public ProgressValueDto Progress { get; set; } = new();
    }

    public class BatchProgressDto
    {
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public int CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public string BatchStatus { get; set; } = string.Empty;
        public int? SyllabusVersionId { get; set; }
        public int? SyllabusVersionNumber { get; set; }
        public ProgressValueDto CurriculumProgress { get; set; } = new();
        public decimal CurriculumProgressPercentage => CurriculumProgress.Percentage;
        public bool IsCurriculumComplete { get; set; }
        public int CompletedModules { get; set; }
        public int InProgressModules { get; set; }
        public int PendingModules { get; set; }
        public decimal? AverageStudentProgress { get; set; }
        public decimal? AverageMentorProgress { get; set; }
        public List<ModuleProgressItemDto> Modules { get; set; } = new();
        public List<PersonProgressDto> Students { get; set; } = new();
        public List<PersonProgressDto> Mentors { get; set; } = new();
    }

    public class CourseProgressSummaryDto
    {
        public int CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public decimal? AverageCurriculumProgress { get; set; }
        public List<BatchProgressDto> Batches { get; set; } = new();
    }

    public class OrganizationProgressDto
    {
        public decimal? AverageCurriculumProgress { get; set; }
        public decimal? AverageMentorProgress { get; set; }
        public decimal? AverageStudentProgress { get; set; }
        public int CompletedModules { get; set; }
        public int PendingModules { get; set; }
        public int CompletedBatches { get; set; }
        public int ActiveBatches { get; set; }
        public List<CourseProgressSummaryDto> Courses { get; set; } = new();
        public List<PersonProgressDto> Mentors { get; set; } = new();
    }

    public class SyllabusVersionModuleDto
    {
        public int ModuleId { get; set; }
        public int SequenceNumber { get; set; }
        public string ModuleName { get; set; } = string.Empty;
        public bool IsArchived { get; set; }
    }

    public class SyllabusVersionDto
    {
        public int SyllabusVersionId { get; set; }
        public int CourseId { get; set; }
        public int VersionNumber { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime? SubmittedAtUtc { get; set; }
        public DateTime? ApprovedAtUtc { get; set; }
        public int BatchCount { get; set; }
        public List<SyllabusVersionModuleDto> Modules { get; set; } = new();
    }
}
