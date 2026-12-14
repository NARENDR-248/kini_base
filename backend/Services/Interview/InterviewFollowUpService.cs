using TalentSphereAPI.Models.Interview;
using TalentSphereAPI.Services.Interview.Ai;

namespace TalentSphereAPI.Services.Interview
{
    /// <summary>
    /// Adaptive follow-ups (Phase 6). After a scored answer that is partly right (some rubric concepts missing), the
    /// interviewer asks one follow-up on those concepts before moving to the next planned question. At most
    /// InterviewSession.FollowUpLimit per session, one level deep (a follow-up never gets its own follow-up).
    /// The question comes from the AI when it is enabled and returns a valid question; otherwise from a fixed template.
    /// A follow-up is scored like any question, on the parent's rubric concepts it targets.
    /// </summary>
    public interface IInterviewFollowUpService
    {
        /// <summary>The answer's missing rubric concepts, most important first, or empty when no follow-up should be asked.</summary>
        IReadOnlyList<string> Targets(InterviewSession session, InterviewQuestion question, InterviewAnswer answer);

        Task<InterviewQuestion> CreateAsync(InterviewSession session, InterviewQuestion parent, InterviewAnswer answer,
            IReadOnlyList<string> missing, string? guidance, int sequence, DateTime now, CancellationToken ct = default);
    }

    public class InterviewFollowUpService : IInterviewFollowUpService
    {
        /// <summary>Follow up only on answers in this final-score range: weaker answers move on, strong ones need nothing more.</summary>
        public const decimal MinScore = 20, MaxScore = 85;
        public const int MaxTargets = 2;

        private readonly IAIInterviewService _ai;
        private readonly ILogger<InterviewFollowUpService>? _logger;

        public InterviewFollowUpService(IAIInterviewService ai, ILogger<InterviewFollowUpService> logger)
        {
            _ai = ai;
            _logger = logger;
        }

        private InterviewFollowUpService(IAIInterviewService ai)
        {
            _ai = ai;
        }

        /// <summary>Template follow-ups only (AI switched off); used by tests and as the default.</summary>
        public static InterviewFollowUpService Deterministic() => new(InterviewEvaluationService.DisabledAi.Instance);

        /// <summary>How many follow-ups a session may ask: about one for every three planned questions.</summary>
        public static int LimitFor(bool adaptive, int plannedQuestions) => adaptive ? Math.Max(1, plannedQuestions / 3) : 0;

        public IReadOnlyList<string> Targets(InterviewSession session, InterviewQuestion question, InterviewAnswer answer)
        {
            if (session.FollowUpsAsked >= session.FollowUpLimit || question.IsFollowUp || answer.IsSkipped) return Array.Empty<string>();
            var e = answer.Evaluation;
            if (e == null || e.FinalScore < MinScore || e.FinalScore > MaxScore) return Array.Empty<string>();
            var missing = InterviewSessionService.Read<string>(e.MissingConceptsJson);
            if (missing.Count == 0) return Array.Empty<string>();

            // Most important missing concepts first (rubric weight), keeping the rubric's order on ties.
            var concepts = InterviewScoringService.ParseRubric(question.RubricJson).Concepts;
            return missing
                .Select(m => (Name: m, Index: concepts.FindIndex(c => c.Name.Equals(m, StringComparison.OrdinalIgnoreCase))))
                .Where(x => x.Index >= 0)
                .OrderByDescending(x => concepts[x.Index].Weight).ThenBy(x => x.Index)
                .Select(x => concepts[x.Index].Name)
                .ToList();
        }

        public async Task<InterviewQuestion> CreateAsync(InterviewSession session, InterviewQuestion parent, InterviewAnswer answer,
            IReadOnlyList<string> missing, string? guidance, int sequence, DateTime now, CancellationToken ct = default)
        {
            string text;
            IReadOnlyList<string> targets;
            var ai = await _ai.GenerateFollowUpAsync(new AiFollowUpInput(
                session.Mode, session.JobRole, parent.Difficulty, parent.Technology, parent.Category, parent.QuestionText,
                InterviewSessionService.Read<string>(parent.ExpectedConceptsJson), missing, guidance, answer.AnswerText ?? string.Empty), ct);
            if (ai.Generated && ai.Question != null && ai.TargetConcepts.Count > 0)
            {
                text = ai.Question;
                targets = ai.TargetConcepts;
            }
            else
            {
                if (_ai.IsEnabled) _logger?.LogInformation("Interview follow-up used the template question: {Reason}", ai.Error ?? "no AI question");
                targets = new[] { missing[0] };
                text = TemplateQuestion(session.Mode, missing[0]);
            }

            var rubric = InterviewScoringService.ParseRubric(parent.RubricJson);
            var minWords = Math.Max(5, rubric.MinWords / 2);
            var followUpRubric = new InterviewRubric
            {
                MinWords = minWords,
                IdealWords = Math.Max(minWords + 5, rubric.IdealWords / 2),
                Concepts = rubric.Concepts.Where(c => targets.Contains(c.Name, StringComparer.OrdinalIgnoreCase)).ToList(),
            };

            return new InterviewQuestion
            {
                BankQuestionId = parent.BankQuestionId,
                ParentQuestionId = parent.InterviewQuestionId,
                ParentQuestion = parent,
                IsFollowUp = true,
                Sequence = sequence,
                QuestionText = text,
                Category = parent.Category,
                Technology = parent.Technology,
                Difficulty = parent.Difficulty,
                ExpectedConceptsJson = InterviewSessionService.Write(targets.ToList()),
                RubricJson = InterviewSessionService.Write(followUpRubric),
                ReferenceExplanation = parent.ReferenceExplanation,
                AskedAt = now,
            };
        }

        /// <summary>
        /// The fallback question when there is no AI question. It targets the single most important missing concept and
        /// quotes its rubric name, so it reads correctly whatever the concept is called.
        /// </summary>
        public static string TemplateQuestion(string mode, string concept) => mode switch
        {
            InterviewModes.Hr or InterviewModes.Project =>
                $"Let's go a little deeper into that example, especially \"{concept}\". What exactly happened? Be specific about what you did.",
            InterviewModes.Coding =>
                $"Let's go one step deeper into your solution, especially \"{concept}\". How does your code handle it? Explain your reasoning.",
            _ => $"Let's go one step deeper on \"{concept}\". How does it apply to this question? Explain briefly, with an example.",
        };
    }
}
