using System.ComponentModel.DataAnnotations;

namespace TalentSphereAPI.Models
{
    public class StudentAssessment
    {
        [Key]
        public int StudentAssessmentId { get; set; }

        public int AssessmentId { get; set; }

        public int StudentId { get; set; }

        public DateTime StartedAt { get; set; }

        public DateTime? SubmittedAt { get; set; }

        public decimal Score { get; set; }

        public decimal Percentage { get; set; }

        public string Result { get; set; } = "Pending";
        // Pending | Pass | Fail

        public string Status { get; set; } = "NotStarted";

        // ---- Phase 7J ----
        /// <summary>Set by the server at start: the earlier of start + duration and the exam window's end.</summary>
        public DateTime? DeadlineAt { get; set; }
        public int AttemptNo { get; set; } = 1;
        /// <summary>Keeps the shuffled question/option order the same for this attempt (refresh, other device).</summary>
        public int ShuffleSeed { get; set; }
        /// <summary>"Student", "Timer" (deadline passed) or "Violations" (configured limit reached).</summary>
        public string? SubmittedBy { get; set; }
        /// <summary>Phase 7I session that started (or last used) the attempt; a different one is recorded as a device change.</summary>
        public string? SessionId { get; set; }
        /// <summary>1 while InProgress, NULL afterwards. Unique (StudentId, AssessmentId, ActiveMarker) allows one in-progress attempt.</summary>
        public byte? ActiveMarker { get; set; }
        public int SuspiciousEvents { get; set; }
        public int TotalEvents { get; set; }
        /// <summary>"None", "NeedsReview" (threshold reached), "Flagged" or "Cleared" (set by a mentor or admin).</summary>
        public string ReviewStatus { get; set; } = "None";
        public string? ReviewNote { get; set; }
        public string? ReviewedBy { get; set; }
        public DateTime? ReviewedAt { get; set; }
        // NotStarted | InProgress | Submitted

        public Assessment Assessment { get; set; } = null!;

        public Student Student { get; set; } = null!;

        public ICollection<StudentAssessmentAnswer> Answers { get; set; }
            = new List<StudentAssessmentAnswer>();
    }
}