namespace TalentSphereAPI.DTOs.StudentAssessment
{
    public class StudentAssessmentDto
    {
        public int StudentAssessmentId { get; set; }

        public int AssessmentId { get; set; }

        public int StudentId { get; set; }

        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        public string CourseName { get; set; } = string.Empty;

        public string BatchName { get; set; } = string.Empty;

        public int TotalMarks { get; set; }

        public int PassingMarks { get; set; }

        public int DurationMinutes { get; set; }

        public string AssessmentType { get; set; } = string.Empty;

        public DateTime StartDate { get; set; }

        public DateTime EndDate { get; set; }

        public DateTime StartedAt { get; set; }

        public DateTime? SubmissionDeadline { get; set; }

        public int RemainingSeconds { get; set; }

        public string Status { get; set; } = string.Empty;

        // ---- Phase 7J ----
        public int AttemptNo { get; set; }
        public int? MaxAttempts { get; set; }
        /// <summary>Server clock when this was produced; the page counts down from RemainingSeconds, never its own clock.</summary>
        public DateTime ServerTime { get; set; }
        /// <summary>Answers already saved for this attempt (restored after a refresh or on another device).</summary>
        public List<SavedAnswerDto> SavedAnswers { get; set; } = new();
        /// <summary>The page records activity (tab switches, fullscreen exits…) for review. Shown to the student before starting.</summary>
        public bool Monitored { get; set; }

        public List<StudentAssessmentQuestionDto> Questions { get; set; }
            = new();
    }

    public class StudentAssessmentQuestionDto
    {
        public int QuestionId { get; set; }

        public string QuestionText { get; set; } = string.Empty;

        public string QuestionType { get; set; } = string.Empty;

        public string Difficulty { get; set; } = string.Empty;

        public int Marks { get; set; }

        public int OrderNo { get; set; }

        public List<StudentAssessmentOptionDto> Options { get; set; }
            = new();
    }

    public class StudentAssessmentOptionDto
    {
        public int OptionId { get; set; }

        public string OptionText { get; set; } = string.Empty;
    }

    public class SavedAnswerDto
    {
        public int QuestionId { get; set; }
        public int? SelectedOptionId { get; set; }
    }
}
