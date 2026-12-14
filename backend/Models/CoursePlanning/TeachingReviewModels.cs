using System.ComponentModel.DataAnnotations;

namespace TalentSphereAPI.Models.CoursePlanning
{
    public static class ReviewStatus
    {
        public const string Pending = "Pending";
        public const string Approved = "Approved";
        public const string Rejected = "Rejected";
        public const string Withdrawn = "Withdrawn";
    }

    /// <summary>
    /// A mentor's request to correct the recorded start/end of a class they taught (or to record one that has a
    /// completion report but no check-in). Nothing changes until institute staff approve it; the times that were
    /// replaced stay on this row.
    /// </summary>
    public class ClassSessionCorrection
    {
        [Key]
        public int ClassSessionCorrectionId { get; set; }
        public int OrganizationId { get; set; }
        public int LiveClassId { get; set; }
        public int MentorId { get; set; }

        public DateTime RequestedStartUtc { get; set; }
        public DateTime RequestedEndUtc { get; set; }

        /// <summary>Times on the session when the request was approved. Null when there was no check-in.</summary>
        public DateTime? OriginalStartUtc { get; set; }
        public DateTime? OriginalEndUtc { get; set; }

        [Required, MaxLength(500)]
        public string Reason { get; set; } = string.Empty;

        /// <summary>Concurrency token: two reviewers can't both decide the same request.</summary>
        [Required, MaxLength(20), ConcurrencyCheck]
        public string Status { get; set; } = ReviewStatus.Pending;

        public DateTime RequestedAtUtc { get; set; }
        [MaxLength(100)]
        public string? ReviewedBy { get; set; }
        public DateTime? ReviewedAtUtc { get; set; }
        [MaxLength(500)]
        public string? ReviewNote { get; set; }
    }

    public static class WorkActivity
    {
        public const string AssessmentEvaluation = "AssessmentEvaluation";
        public const string DoubtClarification = "DoubtClarification";
        public const string ContentPreparation = "ContentPreparation";
        public const string Other = "Other";
        public static readonly string[] All = { AssessmentEvaluation, DoubtClarification, ContentPreparation, Other };
    }

    /// <summary>
    /// Academic work other than teaching, entered by the mentor. Counts toward approved academic work only once
    /// institute staff approve it. Not employee attendance and not payroll.
    /// </summary>
    public class MentorWorkLog
    {
        [Key]
        public int MentorWorkLogId { get; set; }
        public int OrganizationId { get; set; }
        public int MentorId { get; set; }

        [Required, MaxLength(30)]
        public string Activity { get; set; } = WorkActivity.Other;
        public DateTime WorkDate { get; set; }
        public int Minutes { get; set; }
        [Required, MaxLength(500)]
        public string Description { get; set; } = string.Empty;

        [Required, MaxLength(20), ConcurrencyCheck]
        public string Status { get; set; } = ReviewStatus.Pending;

        public DateTime CreatedAtUtc { get; set; }
        [MaxLength(100)]
        public string? ReviewedBy { get; set; }
        public DateTime? ReviewedAtUtc { get; set; }
        [MaxLength(500)]
        public string? ReviewNote { get; set; }
    }
}
