using System.Text.Json;
using TalentSphereAPI.Models.Interview;
using TalentSphereAPI.Services.Interview.Ai;

namespace TalentSphereAPI.Services.Interview
{
    /// <summary>
    /// Scores one submitted answer. The deterministic rubric always runs; the AI evaluation runs when it is enabled.
    /// The backend alone computes the final score: 40% rubric + 60% AI, or the rubric score when there is no AI score.
    /// If the answer tries to steer the grader, the AI score can't exceed the rubric score.
    /// </summary>
    public interface IInterviewEvaluationService
    {
        Task<InterviewEvaluation> EvaluateAsync(InterviewSession session, InterviewQuestion question, InterviewAnswer answer, DateTime now, CancellationToken ct = default);
    }

    public class InterviewEvaluationService : IInterviewEvaluationService
    {
        public const string SteeringNote = "Part of your answer gave instructions to the grader; only your interview content was scored.";

        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private readonly IInterviewScoringService _scoring;
        private readonly IAIInterviewService _ai;

        public InterviewEvaluationService(IInterviewScoringService scoring, IAIInterviewService ai)
        {
            _scoring = scoring;
            _ai = ai;
        }

        /// <summary>Rubric-only evaluation (AI switched off), used by tests and as the default.</summary>
        public static InterviewEvaluationService RubricOnly(IInterviewScoringService scoring) => new(scoring, DisabledAi.Instance);

        public async Task<InterviewEvaluation> EvaluateAsync(InterviewSession session, InterviewQuestion question, InterviewAnswer answer, DateTime now, CancellationToken ct = default)
        {
            var concepts = Read(question.ExpectedConceptsJson);
            if (answer.IsSkipped)
            {
                return new InterviewEvaluation
                {
                    Status = InterviewEvaluationStatuses.Skipped,
                    RubricScore = 0, FinalScore = 0,
                    MissingConceptsJson = JsonSerializer.Serialize(concepts, Json),
                    Feedback = "Skipped.",
                    ScoringVersion = _scoring.Version,
                    CreatedAt = now,
                };
            }

            var rubric = _scoring.ScoreRubric(question.RubricJson, answer.AnswerText);
            var ai = await _ai.EvaluateAnswerAsync(new AiAnswerInput(
                session.Mode, session.JobRole, question.Difficulty, question.Technology, question.Category,
                question.QuestionText, concepts, question.ReferenceExplanation, answer.AnswerText ?? string.Empty), ct);

            decimal? aiScore = ai.Outcome == AiEvaluationOutcome.Scored ? ai.Score : null;
            if (aiScore != null && ai.ManipulationSuspected) aiScore = Math.Min(aiScore.Value, rubric.Score);

            var status = ai.Outcome switch
            {
                AiEvaluationOutcome.Scored => InterviewEvaluationStatuses.Scored,
                AiEvaluationOutcome.Failed => InterviewEvaluationStatuses.AiUnavailable,
                _ => InterviewEvaluationStatuses.RubricOnly,
            };
            var feedback = ai.Outcome == AiEvaluationOutcome.Scored ? ai.Feedback! : RubricFeedback(rubric);
            if (ai.Outcome == AiEvaluationOutcome.Scored && ai.ManipulationSuspected) feedback = $"{SteeringNote} {feedback}";

            return new InterviewEvaluation
            {
                Status = status,
                RubricScore = rubric.Score,
                AiScore = aiScore,
                FinalScore = _scoring.Aggregate(rubric.Score, aiScore),
                CriteriaJson = JsonSerializer.Serialize(rubric.Criteria.Concat(ai.Criteria).ToList(), Json),
                MatchedConceptsJson = JsonSerializer.Serialize(rubric.Matched, Json),
                MissingConceptsJson = JsonSerializer.Serialize(rubric.Missing, Json),
                Feedback = feedback,
                ScoringVersion = _scoring.Version,
                AiProvider = ai.Outcome is AiEvaluationOutcome.Scored or AiEvaluationOutcome.Failed ? ai.Provider : null,
                AiModel = ai.Outcome is AiEvaluationOutcome.Scored or AiEvaluationOutcome.Failed ? Truncate(ai.Model, 120) : null,
                AiPromptVersion = ai.Outcome is AiEvaluationOutcome.Scored or AiEvaluationOutcome.Failed ? _ai.PromptVersion : null,
                CreatedAt = now,
            };
        }

        public static string RubricFeedback(RubricResult r)
        {
            var parts = new List<string>();
            if (r.Matched.Count > 0) parts.Add($"You covered: {string.Join(", ", r.Matched)}.");
            if (r.Missing.Count > 0) parts.Add($"Not covered: {string.Join(", ", r.Missing)}.");
            if (r.Criteria.FirstOrDefault(c => c.Key == "practicalExample")?.Score == 0) parts.Add("A short example or snippet would strengthen this answer.");
            return string.Join(" ", parts);
        }

        private static List<string> Read(string? json)
        {
            try { return JsonSerializer.Deserialize<List<string>>(json ?? "[]", Json) ?? new(); }
            catch (JsonException) { return new(); }
        }

        private static string? Truncate(string? s, int max) => s == null || s.Length <= max ? s : s[..max];

        internal sealed class DisabledAi : IAIInterviewService
        {
            public static readonly DisabledAi Instance = new();
            public bool IsEnabled => false;
            public string PromptVersion => AIInterviewService.Version;
            public Task<AiAnswerEvaluation> EvaluateAnswerAsync(AiAnswerInput input, CancellationToken ct = default) =>
                Task.FromResult(new AiAnswerEvaluation { Outcome = AiEvaluationOutcome.Disabled });
            public Task<AiFollowUpResult> GenerateFollowUpAsync(AiFollowUpInput input, CancellationToken ct = default) =>
                Task.FromResult(AiFollowUpResult.None());
        }
    }
}
