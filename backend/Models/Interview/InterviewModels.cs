namespace TalentSphereAPI.Models.Interview
{
    // AI Interview Coach (Phase 2: foundation). Values are stored as strings so the database stays readable.

    public static class InterviewModes
    {
        public const string Technical = "Technical", Hr = "HR", Coding = "Coding", Project = "Project";
        public static readonly string[] All = { Technical, Hr, Coding, Project };
    }

    public static class InterviewDifficulties
    {
        public const string Beginner = "Beginner", Intermediate = "Intermediate", Advanced = "Advanced";
        public static readonly string[] All = { Beginner, Intermediate, Advanced };
    }

    public static class InterviewCategories
    {
        public const string Fundamentals = "Fundamentals", Practical = "Practical knowledge", ProblemSolving = "Problem solving",
            Debugging = "Debugging", RealWorld = "Real-world scenarios", ProjectExperience = "Project experience";
        public static readonly string[] All = { Fundamentals, Practical, ProblemSolving, Debugging, RealWorld, ProjectExperience };

        /// <summary>Technical and Coding questions are about a technology the student chooses; HR and Project questions are general.</summary>
        public static bool UsesTechnologies(string? mode) => mode == InterviewModes.Technical || mode == InterviewModes.Coding;
    }

    public static class InterviewSessionStatuses
    {
        public const string InProgress = "InProgress", Completed = "Completed";
    }

    public static class InterviewEvaluationStatuses
    {
        /// <summary>Only the deterministic rubric scored the answer (no AI evaluation exists for it).</summary>
        public const string RubricOnly = "RubricOnly";
        /// <summary>Rubric and AI both scored it; the final score is the backend's weighted aggregate.</summary>
        public const string Scored = "Scored";
        /// <summary>The AI evaluation was attempted and failed; the final score is the rubric score.</summary>
        public const string AiUnavailable = "AiUnavailable";
        /// <summary>The student skipped the question (score 0).</summary>
        public const string Skipped = "Skipped";
    }

    /// <summary>
    /// A question in the interview question bank. OrganizationId NULL = available to every institute.
    /// RubricJson holds the deterministic scoring rubric (weighted concepts with keywords, word targets).
    /// </summary>
    public class InterviewQuestionBank
    {
        public int InterviewQuestionBankId { get; set; }
        public int? OrganizationId { get; set; }
        public Organization? Organization { get; set; }

        public string Mode { get; set; } = InterviewModes.Technical;
        /// <summary>JSON array of job roles this question suits, e.g. ["React Developer","Frontend Developer"].</summary>
        public string JobRolesJson { get; set; } = "[]";
        public string Technology { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Difficulty { get; set; } = InterviewDifficulties.Beginner;

        public string QuestionText { get; set; } = string.Empty;
        /// <summary>JSON array of concept names a good answer covers.</summary>
        public string ExpectedConceptsJson { get; set; } = "[]";
        public string RubricJson { get; set; } = "{}";
        public string? ReferenceExplanation { get; set; }
        public string? FollowUpGuidance { get; set; }

        public int Version { get; set; } = 1;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>One mock interview taken by a student. The student and institute come from the login token.</summary>
    public class InterviewSession
    {
        public int InterviewSessionId { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public int StudentId { get; set; }
        public Student? Student { get; set; }

        public string Mode { get; set; } = InterviewModes.Technical;
        public string JobRole { get; set; } = string.Empty;
        public string Difficulty { get; set; } = InterviewDifficulties.Beginner;
        public string TechnologiesJson { get; set; } = "[]";
        public string Status { get; set; } = InterviewSessionStatuses.InProgress;

        /// <summary>Bank question ids chosen when the session started, in the order they are asked.</summary>
        public string PlannedQuestionIdsJson { get; set; } = "[]";
        public int PlannedQuestionCount { get; set; }
        /// <summary>Maximum adaptive follow-ups for this session (used from Phase 6).</summary>
        public int FollowUpLimit { get; set; }
        public int FollowUpsAsked { get; set; }

        public DateTime StartedAt { get; set; }
        public DateTime LastActivityAt { get; set; }
        public DateTime? CompletedAt { get; set; }

        /// <summary>Changes on every write; two concurrent submissions to one session can't both succeed.</summary>
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");

        public ICollection<InterviewQuestion> Questions { get; set; } = new List<InterviewQuestion>();
        public InterviewReport? Report { get; set; }
        public ICollection<InterviewMentorReview> MentorReviews { get; set; } = new List<InterviewMentorReview>();
    }

    /// <summary>A question as it was asked in a session (a snapshot, so later bank edits don't change old scores).</summary>
    public class InterviewQuestion
    {
        public int InterviewQuestionId { get; set; }
        public int InterviewSessionId { get; set; }
        public InterviewSession? Session { get; set; }
        public int? BankQuestionId { get; set; }
        public InterviewQuestionBank? BankQuestion { get; set; }
        /// <summary>The question this one follows up on (Phase 6); NULL for planned questions.</summary>
        public int? ParentQuestionId { get; set; }
        public InterviewQuestion? ParentQuestion { get; set; }

        public int Sequence { get; set; }
        public bool IsFollowUp { get; set; }
        public string QuestionText { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Technology { get; set; } = string.Empty;
        public string Difficulty { get; set; } = InterviewDifficulties.Beginner;
        public string ExpectedConceptsJson { get; set; } = "[]";
        public string RubricJson { get; set; } = "{}";
        public string? ReferenceExplanation { get; set; }
        public DateTime AskedAt { get; set; }

        public InterviewAnswer? Answer { get; set; }
    }

    /// <summary>The student's answer to one question; at most one per question.</summary>
    public class InterviewAnswer
    {
        public int InterviewAnswerId { get; set; }
        public int InterviewQuestionId { get; set; }
        public InterviewQuestion? Question { get; set; }
        public string? AnswerText { get; set; }
        public bool IsSkipped { get; set; }
        public int? TimeTakenSeconds { get; set; }
        public DateTime SubmittedAt { get; set; }

        public InterviewEvaluation? Evaluation { get; set; }
    }

    /// <summary>The evaluation of one answer; at most one per answer (no duplicate evaluation).</summary>
    public class InterviewEvaluation
    {
        public int InterviewEvaluationId { get; set; }
        public int InterviewAnswerId { get; set; }
        public InterviewAnswer? Answer { get; set; }

        public string Status { get; set; } = InterviewEvaluationStatuses.RubricOnly;
        public decimal RubricScore { get; set; }
        public decimal? AiScore { get; set; }
        public decimal FinalScore { get; set; }
        /// <summary>JSON: per-criterion rubric (and later AI) scores.</summary>
        public string CriteriaJson { get; set; } = "[]";
        public string MatchedConceptsJson { get; set; } = "[]";
        public string MissingConceptsJson { get; set; } = "[]";
        public string? Feedback { get; set; }

        public string ScoringVersion { get; set; } = string.Empty;
        public string? AiProvider { get; set; }
        public string? AiModel { get; set; }
        public string? AiPromptVersion { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>The performance report of a completed session; one per session.</summary>
    public class InterviewReport
    {
        public int InterviewReportId { get; set; }
        public int InterviewSessionId { get; set; }
        public InterviewSession? Session { get; set; }

        public decimal OverallScore { get; set; }
        public decimal RubricAverage { get; set; }
        public decimal? AiAverage { get; set; }
        public int QuestionsAsked { get; set; }
        public int QuestionsAnswered { get; set; }
        public int QuestionsSkipped { get; set; }
        /// <summary>Complete (every planned question answered) or Partial.</summary>
        public string CompletionStatus { get; set; } = "Partial";
        public string AreaScoresJson { get; set; } = "[]";
        public string StrongAreasJson { get; set; } = "[]";
        public string WeakAreasJson { get; set; } = "[]";
        public string MissingConceptsJson { get; set; } = "[]";
        public string RecommendedTopicsJson { get; set; } = "[]";
        public string ScoringVersion { get; set; } = string.Empty;
        public DateTime GeneratedAt { get; set; }
    }

    /// <summary>A mentor's private review of an assigned student's session (actions arrive in Phase 8).</summary>
    public class InterviewMentorReview
    {
        public int InterviewMentorReviewId { get; set; }
        public int InterviewSessionId { get; set; }
        public InterviewSession? Session { get; set; }
        public int MentorId { get; set; }
        public Mentor? Mentor { get; set; }

        public string? Comment { get; set; }
        public bool IsReviewed { get; set; }
        public string? RecommendedMode { get; set; }
        public string? RecommendedDifficulty { get; set; }
        public string? RecommendedTopic { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
