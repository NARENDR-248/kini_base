using System.ComponentModel.DataAnnotations;

namespace TalentSphereAPI.Models
{
    public class Assessment
    {
        [Key]
        public int AssessmentId { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Description { get; set; }

        [Required]
        public int CourseId { get; set; }

        [Required]
        public int BatchId { get; set; }

        [Required]
        public int TotalMarks { get; set; }

        [Required]
        public int PassingMarks { get; set; }

        [Required]
        public int DurationMinutes { get; set; }

        [Required]
        [MaxLength(20)]
        public string AssessmentType { get; set; } = "MCQ";
        // MCQ | Coding | Mixed

        public DateTime StartDate { get; set; }

        public DateTime EndDate { get; set; }

        [MaxLength(20)]
        public string Status { get; set; } = "Draft";
        // Draft | Published | Completed

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        // ---- Phase 7J: exam security (defaults keep the previous behaviour) ----
        /// <summary>NULL = previous rule: a new attempt only after a failed one, no limit.</summary>
        public int? MaxAttempts { get; set; }
        public bool ShuffleQuestions { get; set; }
        public bool ShuffleOptions { get; set; }
        /// <summary>Suspicious browser events (tab switch, fullscreen exit and so on) before the attempt needs review.</summary>
        public int SuspiciousThreshold { get; set; } = 5;
        /// <summary>NULL = never. Otherwise the attempt is submitted after this many suspicious events.</summary>
        public int? AutoSubmitAfterViolations { get; set; }

        // Navigation Properties

        public Course Course { get; set; } = null!;

        public Batch Batch { get; set; } = null!;

        public ICollection<AssessmentQuestion> Questions { get; set; }
            = new List<AssessmentQuestion>();

        public ICollection<StudentAssessment> StudentAssessments { get; set; }
            = new List<StudentAssessment>();
    }
}