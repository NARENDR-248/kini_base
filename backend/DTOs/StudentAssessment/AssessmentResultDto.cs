namespace TalentSphereAPI.DTOs.StudentAssessment
{
    public class AssessmentResultDto
    {
        public int StudentAssessmentId { get; set; }

        public decimal Score { get; set; }

        public decimal Percentage { get; set; }

        public string Result { get; set; } = string.Empty;

        public int TotalQuestions { get; set; }

        public int CorrectAnswers { get; set; }

        public int WrongAnswers { get; set; }

        /// <summary>Questions with a selected option.</summary>
        public int AnsweredCount { get; set; }

        /// <summary>Questions left without a selected option.</summary>
        public int SkippedCount { get; set; }

        /// <summary>Sum of the question marks: what Score is out of.</summary>
        public int TotalMarks { get; set; }

        /// <summary>Marks needed to pass (Score >= PassingMarks).</summary>
        public int PassingMarks { get; set; }

        public bool WasAutoSubmitted { get; set; }
    }
}