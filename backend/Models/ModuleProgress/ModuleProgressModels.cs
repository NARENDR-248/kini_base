using System.ComponentModel.DataAnnotations;

namespace TalentSphereAPI.Models.ModuleProgress
{
    public static class SyllabusVersionStatus
    {
        public const string Draft = "Draft";
        public const string PendingApproval = "PendingApproval";
        public const string Published = "Published";
        public const string Superseded = "Superseded";
    }

    public static class ModuleDeliveryStatus
    {
        public const string Pending = "Pending";
        public const string InProgress = "InProgress";
        public const string Completed = "Completed";
    }

    public static class ClassTypes
    {
        public const string Regular = "Regular";
        public const string Revision = "Revision";

        public static string? Normalize(string? value) =>
            string.IsNullOrWhiteSpace(value) ? Regular
            : value.Trim().Equals(Regular, StringComparison.OrdinalIgnoreCase) ? Regular
            : value.Trim().Equals(Revision, StringComparison.OrdinalIgnoreCase) ? Revision
            : null;
    }

    public static class ClassReportStatus
    {
        public const string FullyCompleted = "FullyCompleted";
        public const string PartiallyCompleted = "PartiallyCompleted";
        public const string NotConducted = "NotConducted";

        public static readonly string[] All = { FullyCompleted, PartiallyCompleted, NotConducted };
    }

    /// <summary>An approved (or draft) list of the modules a course is taught with.</summary>
    public class CourseSyllabusVersion
    {
        [Key]
        public int SyllabusVersionId { get; set; }

        public int CourseId { get; set; }

        public int OrganizationId { get; set; }

        public int VersionNumber { get; set; }

        [MaxLength(20)]
        public string Status { get; set; } = SyllabusVersionStatus.Draft;

        [MaxLength(1000)]
        public string? Notes { get; set; }

        [MaxLength(100)]
        public string CreatedBy { get; set; } = string.Empty;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        [MaxLength(100)]
        public string? SubmittedBy { get; set; }

        public DateTime? SubmittedAtUtc { get; set; }

        [MaxLength(100)]
        public string? ApprovedBy { get; set; }

        public DateTime? ApprovedAtUtc { get; set; }

        public ICollection<CourseSyllabusVersionModule> Modules { get; set; } = new List<CourseSyllabusVersionModule>();
    }

    public class CourseSyllabusVersionModule
    {
        [Key]
        public int SyllabusVersionModuleId { get; set; }

        public int SyllabusVersionId { get; set; }

        public int ModuleId { get; set; }

        public int SequenceNumber { get; set; }

        public CourseSyllabusVersion SyllabusVersion { get; set; } = null!;
    }

    /// <summary>The mentor responsible for one module of one batch. No row = the batch mentor.</summary>
    public class BatchModuleAssignment
    {
        [Key]
        public int BatchModuleAssignmentId { get; set; }

        public int BatchId { get; set; }

        public int ModuleId { get; set; }

        public int MentorId { get; set; }

        [MaxLength(100)]
        public string AssignedBy { get; set; } = string.Empty;

        public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>What actually happened in a live class. One per class.</summary>
    public class ClassCompletionReport
    {
        [Key]
        public int ClassCompletionReportId { get; set; }

        public int LiveClassId { get; set; }

        public int OrganizationId { get; set; }

        public int BatchId { get; set; }

        public int ModuleId { get; set; }

        public int MentorId { get; set; }

        [MaxLength(20)]
        public string ClassType { get; set; } = ClassTypes.Regular;

        [MaxLength(30)]
        public string Status { get; set; } = ClassReportStatus.PartiallyCompleted;

        [MaxLength(2000)]
        public string? Remarks { get; set; }

        // Batch module status after this report (Pending | InProgress | Completed).
        [MaxLength(20)]
        public string ModuleStatusAfter { get; set; } = ModuleDeliveryStatus.Pending;

        [MaxLength(100)]
        public string SubmittedBy { get; set; } = string.Empty;

        public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;

        public ICollection<ClassCompletionReportTopic> Topics { get; set; } = new List<ClassCompletionReportTopic>();
    }

    public class ClassCompletionReportTopic
    {
        [Key]
        public int ClassCompletionReportTopicId { get; set; }

        public int ClassCompletionReportId { get; set; }

        public int TopicId { get; set; }

        public ClassCompletionReport Report { get; set; } = null!;
    }

    /// <summary>Snapshot of a student's progress on one module of their batch, refreshed by the progress service.</summary>
    public class StudentModuleProgress
    {
        [Key]
        public int StudentModuleProgressId { get; set; }

        public int OrganizationId { get; set; }

        public int StudentId { get; set; }

        public int BatchId { get; set; }

        public int ModuleId { get; set; }

        [MaxLength(20)]
        public string Status { get; set; } = ModuleDeliveryStatus.Pending;

        public int CoveredMandatoryTopics { get; set; }

        public int RequiredMandatoryTopics { get; set; }

        public DateTime? CompletedAtUtc { get; set; }

        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    }

    public class ModuleProgressAuditLog
    {
        [Key]
        public long ModuleProgressAuditLogId { get; set; }

        public int OrganizationId { get; set; }

        [MaxLength(50)]
        public string EntityType { get; set; } = string.Empty;

        public int EntityId { get; set; }

        [MaxLength(50)]
        public string Action { get; set; } = string.Empty;

        [MaxLength(4000)]
        public string? Details { get; set; }

        [MaxLength(100)]
        public string Actor { get; set; } = string.Empty;

        public DateTime AtUtc { get; set; } = DateTime.UtcNow;
    }
}
