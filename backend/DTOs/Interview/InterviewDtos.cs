namespace TalentSphereAPI.DTOs.Interview
{
    // ── Requests (never carry a student, mentor or organization id: those come from the token) ──

    public class StartInterviewInput
    {
        public string? Mode { get; set; }
        public string? JobRole { get; set; }
        public string? Difficulty { get; set; }
        public List<string>? Technologies { get; set; }
        public int? QuestionCount { get; set; }
        /// <summary>Ask adaptive follow-up questions on partly-right answers. Off when omitted.</summary>
        public bool? AdaptiveFollowUps { get; set; }
    }

    public class SubmitInterviewAnswerInput
    {
        public int QuestionId { get; set; }
        public string? Answer { get; set; }
        public bool Skip { get; set; }
        public int? TimeTakenSeconds { get; set; }
    }

    // ── Responses ──

    public class InterviewOptionCountDto
    {
        public string Value { get; set; } = string.Empty;
        public int Questions { get; set; }
    }

    public class InterviewOptionsDto
    {
        public List<InterviewOptionCountDto> Modes { get; set; } = new();
        public List<InterviewOptionCountDto> JobRoles { get; set; } = new();
        public List<InterviewOptionCountDto> Technologies { get; set; } = new();
        public List<InterviewOptionCountDto> Difficulties { get; set; } = new();
        public int MinQuestions { get; set; }
        public int MaxQuestions { get; set; }
        public int DefaultQuestions { get; set; }
    }

    /// <summary>A question as the student sees it during the interview (no rubric or reference answer).</summary>
    public class InterviewQuestionDto
    {
        public int Id { get; set; }
        public int Sequence { get; set; }
        public string Text { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Technology { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        public bool IsFollowUp { get; set; }
        /// <summary>For a follow-up, the question it follows up on.</summary>
        public int? ParentQuestionId { get; set; }
        public DateTime AskedAt { get; set; }
    }

    public class InterviewProgressDto
    {
        public int Asked { get; set; }
        public int Answered { get; set; }
        public int Skipped { get; set; }
        public int Planned { get; set; }
        public int Remaining { get; set; }
    }

    public class InterviewSessionSummaryDto
    {
        public int Id { get; set; }
        public string Mode { get; set; } = string.Empty;
        public string JobRole { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        public List<string> Technologies { get; set; } = new();
        public string Status { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public decimal? OverallScore { get; set; }
        public string? CompletionStatus { get; set; }
        /// <summary>Maximum follow-up questions for this interview (0 = adaptive follow-ups off).</summary>
        public int FollowUpLimit { get; set; }
        public int FollowUpsAsked { get; set; }
        public InterviewProgressDto Progress { get; set; } = new();
    }

    public class InterviewAskedQuestionDto
    {
        public InterviewQuestionDto Question { get; set; } = new();
        public string? Answer { get; set; }
        public bool IsSkipped { get; set; }
        public bool IsAnswered { get; set; }
        public DateTime? SubmittedAt { get; set; }
    }

    public class InterviewSessionDto : InterviewSessionSummaryDto
    {
        /// <summary>The question waiting for an answer; null when none is open.</summary>
        public InterviewQuestionDto? CurrentQuestion { get; set; }
        public List<InterviewAskedQuestionDto> Questions { get; set; } = new();
        public bool CanComplete { get; set; }
        public string? StudentName { get; set; }
    }

    public class SubmitInterviewAnswerResultDto
    {
        public int QuestionId { get; set; }
        public bool IsSkipped { get; set; }
        public InterviewQuestionDto? NextQuestion { get; set; }
        public InterviewProgressDto Progress { get; set; } = new();
        /// <summary>True once every planned question has been answered or skipped.</summary>
        public bool AllQuestionsAnswered { get; set; }
    }

    public class InterviewCriterionDto
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public decimal Score { get; set; }
        public decimal Weight { get; set; }
        /// <summary>"rubric" or "ai".</summary>
        public string Group { get; set; } = "rubric";
    }

    public class InterviewEvaluationDto
    {
        public string Status { get; set; } = string.Empty;
        public decimal RubricScore { get; set; }
        public decimal? AiScore { get; set; }
        public decimal FinalScore { get; set; }
        public List<InterviewCriterionDto> Criteria { get; set; } = new();
        public List<string> MatchedConcepts { get; set; } = new();
        public List<string> MissingConcepts { get; set; } = new();
        public string? Feedback { get; set; }
        public string ScoringVersion { get; set; } = string.Empty;
    }

    public class InterviewReportQuestionDto
    {
        public InterviewQuestionDto Question { get; set; } = new();
        public string? Answer { get; set; }
        public bool IsSkipped { get; set; }
        public bool IsAnswered { get; set; }
        public InterviewEvaluationDto? Evaluation { get; set; }
        public List<string> ExpectedConcepts { get; set; } = new();
        public string? ReferenceExplanation { get; set; }
    }

    public class InterviewAreaScoreDto
    {
        public string Area { get; set; } = string.Empty;
        public decimal Score { get; set; }
        public int Questions { get; set; }
    }

    public class InterviewReportDto
    {
        public int SessionId { get; set; }
        public string Mode { get; set; } = string.Empty;
        public string JobRole { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public decimal OverallScore { get; set; }
        public decimal RubricAverage { get; set; }
        public decimal? AiAverage { get; set; }
        public int QuestionsAsked { get; set; }
        public int QuestionsAnswered { get; set; }
        public int QuestionsSkipped { get; set; }
        public int QuestionsPlanned { get; set; }
        public string CompletionStatus { get; set; } = string.Empty;
        public List<InterviewAreaScoreDto> AreaScores { get; set; } = new();
        public List<string> StrongAreas { get; set; } = new();
        public List<string> WeakAreas { get; set; } = new();
        public List<string> MissingConcepts { get; set; } = new();
        public List<string> RecommendedTopics { get; set; } = new();
        /// <summary>Mentors who reviewed this interview or recommended another (Phase 8). Mentor comments are never included.</summary>
        public List<InterviewMentorFeedbackDto> MentorFeedback { get; set; } = new();
        /// <summary>Technical accuracy, problem solving, explanation quality and practical understanding (Phase 7).</summary>
        public List<InterviewDimensionScoreDto> Dimensions { get; set; } = new();
        public List<InterviewReportQuestionDto> Questions { get; set; } = new();
        public string ScoringVersion { get; set; } = string.Empty;
        /// <summary>Shown with every report: these are practice scores, not a validated employability measure.</summary>
        public string Disclaimer { get; set; } = string.Empty;
        public DateTime GeneratedAt { get; set; }
    }

    /// <summary>One skill dimension. Score is null when nothing in the interview tested it.</summary>
    public class InterviewDimensionScoreDto
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal? Score { get; set; }
        /// <summary>Questions the score is averaged over.</summary>
        public int Questions { get; set; }
        /// <summary>"ai", "rubric", "mixed" (some answers each) or "questions" (final scores of matching questions).</summary>
        public string Basis { get; set; } = string.Empty;
    }

    public class InterviewProgressPointDto
    {
        public int SessionId { get; set; }
        public DateTime CompletedAt { get; set; }
        public string Mode { get; set; } = string.Empty;
        public string JobRole { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        public decimal OverallScore { get; set; }
        public decimal RubricAverage { get; set; }
        public decimal? AiAverage { get; set; }
        public string CompletionStatus { get; set; } = string.Empty;
        public int Questions { get; set; }
        public List<InterviewDimensionScoreDto> Dimensions { get; set; } = new();
    }

    public class InterviewProgressAreaDto
    {
        public string Area { get; set; } = string.Empty;
        public decimal Score { get; set; }
        public int Questions { get; set; }
        public int Sessions { get; set; }
    }

    public class InterviewRecurringConceptDto
    {
        public string Concept { get; set; } = string.Empty;
        /// <summary>Answers that missed it.</summary>
        public int Times { get; set; }
        public int Sessions { get; set; }
    }

    /// <summary>The student's completed interviews over time (oldest first), for the history charts.</summary>
    public class InterviewProgressReportDto
    {
        /// <summary>All completed interviews; Sessions holds the most recent of them (up to the requested limit).</summary>
        public int TotalCompleted { get; set; }
        public List<InterviewProgressPointDto> Sessions { get; set; } = new();
        public List<InterviewDimensionScoreDto> DimensionAverages { get; set; } = new();
        /// <summary>Weakest first.</summary>
        public List<InterviewProgressAreaDto> Areas { get; set; } = new();
        public List<InterviewRecurringConceptDto> RecurringMissingConcepts { get; set; } = new();
        public string Disclaimer { get; set; } = string.Empty;
    }

    public class InterviewHistoryPageDto
    {
        public List<InterviewSessionSummaryDto> Items { get; set; } = new();
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int Total { get; set; }
    }

    public class MentorInterviewStudentDto
    {
        public int StudentId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? BatchName { get; set; }
        public int Sessions { get; set; }
        public int Completed { get; set; }
        public decimal? LatestScore { get; set; }
        public decimal? AverageScore { get; set; }
        public DateTime? LastInterviewAt { get; set; }
        /// <summary>Latest completed score minus the one before it; null with fewer than two.</summary>
        public decimal? ScoreChange { get; set; }
        /// <summary>Completed interviews this mentor hasn't marked as reviewed.</summary>
        public int AwaitingReview { get; set; }
    }

    /// <summary>A mentor's own review of one interview. The comment is private to that mentor.</summary>
    public class MentorInterviewReviewDto
    {
        public int SessionId { get; set; }
        public int StudentId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string? Comment { get; set; }
        public bool IsReviewed { get; set; }
        public string? RecommendedMode { get; set; }
        public string? RecommendedDifficulty { get; set; }
        public string? RecommendedTopic { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class SaveMentorInterviewReviewInput
    {
        public string? Comment { get; set; }
        public bool IsReviewed { get; set; }
        public string? RecommendedMode { get; set; }
        public string? RecommendedDifficulty { get; set; }
        public string? RecommendedTopic { get; set; }
    }

    /// <summary>A student's interview with this mentor's review status (never another mentor's comment).</summary>
    public class MentorSessionSummaryDto : InterviewSessionSummaryDto
    {
        public bool ReviewedByMe { get; set; }
        public bool HasMyComment { get; set; }
        public bool HasMyRecommendation { get; set; }
    }

    public class MentorSessionsPageDto
    {
        public List<MentorSessionSummaryDto> Items { get; set; } = new();
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int Total { get; set; }
    }

    /// <summary>What a student sees of a mentor's review: whether it was reviewed and any recommendation, never the comment.</summary>
    public class InterviewMentorFeedbackDto
    {
        public int SessionId { get; set; }
        public string MentorName { get; set; } = string.Empty;
        public bool IsReviewed { get; set; }
        public string? RecommendedMode { get; set; }
        public string? RecommendedDifficulty { get; set; }
        public string? RecommendedTopic { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
