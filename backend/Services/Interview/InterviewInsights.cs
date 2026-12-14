using TalentSphereAPI.DTOs.Interview;
using TalentSphereAPI.Models.Interview;

namespace TalentSphereAPI.Services.Interview
{
    /// <summary>
    /// Phase 7: skill dimensions and history trends, derived at read time from the stored per-answer criteria
    /// (no extra storage, so old reports get them too). Each dimension says what it was based on:
    /// the AI criterion where the AI scored the answer, otherwise the matching rubric criterion.
    /// Skipped and unanswered questions count as 0, as in the overall score.
    /// </summary>
    public static class InterviewInsights
    {
        public const string BasisAi = "ai", BasisRubric = "rubric", BasisMixed = "mixed", BasisQuestions = "questions";

        /// <summary>Question categories that test problem solving.</summary>
        public static readonly string[] ProblemSolvingCategories =
            { InterviewCategories.ProblemSolving, InterviewCategories.Debugging, InterviewCategories.RealWorld };

        // Key, label, AI criterion, rubric fallback, what it means.
        private static readonly (string Key, string Label, string Ai, string Rubric, string Meaning)[] CriterionDimensions =
        {
            ("technicalAccuracy", "Technical accuracy", "ai.accuracy", "conceptCoverage", "Correct, relevant content and the key concepts covered."),
            ("explanationQuality", "Explanation quality", "ai.clarity", "depth", "How clearly and fully you explained your answer."),
            ("practicalUnderstanding", "Practical understanding", "ai.depth", "practicalExample", "Examples, reasoning and real-world use."),
        };
        public const string ProblemSolvingKey = "problemSolving";

        public static List<InterviewDimensionScoreDto> Dimensions(IEnumerable<InterviewQuestion> asked)
        {
            var questions = asked.ToList();
            var result = new List<InterviewDimensionScoreDto>();
            foreach (var (key, label, ai, rubric, meaning) in CriterionDimensions)
            {
                var values = questions.Select(q => Criterion(q, ai, rubric)).ToList();
                var bases = values.Where(v => v.Basis != null).Select(v => v.Basis!).Distinct().ToList();
                result.Add(new InterviewDimensionScoreDto
                {
                    Key = key, Label = label, Description = meaning,
                    Score = values.Count == 0 ? null : Math.Round(values.Average(v => v.Score), 2),
                    Questions = values.Count,
                    Basis = bases.Count switch { 0 => BasisRubric, 1 => bases[0], _ => BasisMixed },
                });
            }

            var solving = questions.Where(q => ProblemSolvingCategories.Contains(q.Category, StringComparer.OrdinalIgnoreCase)).ToList();
            result.Insert(1, new InterviewDimensionScoreDto
            {
                Key = ProblemSolvingKey, Label = "Problem solving",
                Description = "Your final scores on problem-solving, debugging and real-world scenario questions.",
                Score = solving.Count == 0 ? null : Math.Round(solving.Average(q => q.Answer?.Evaluation?.FinalScore ?? 0), 2),
                Questions = solving.Count,
                Basis = BasisQuestions,
            });
            return result;
        }

        /// <summary>The AI criterion when the AI scored the answer, else the rubric criterion; 0 for skipped or unanswered.</summary>
        private static (decimal Score, string? Basis) Criterion(InterviewQuestion q, string aiKey, string rubricKey)
        {
            var e = q.Answer?.Evaluation;
            if (e == null || q.Answer!.IsSkipped) return (0, null);
            var criteria = InterviewSessionService.Read<InterviewCriterionDto>(e.CriteriaJson);
            if (e.AiScore != null && criteria.FirstOrDefault(c => c.Key == aiKey) is { } a) return (a.Score, BasisAi);
            return (criteria.FirstOrDefault(c => c.Key == rubricKey)?.Score ?? 0, BasisRubric);
        }

        public static InterviewProgressReportDto Progress(IReadOnlyList<InterviewSession> completedOldestFirst, int totalCompleted)
        {
            var points = completedOldestFirst.Where(s => s.Report != null).Select(s => new InterviewProgressPointDto
            {
                SessionId = s.InterviewSessionId,
                CompletedAt = s.CompletedAt ?? s.Report!.GeneratedAt,
                Mode = s.Mode, JobRole = s.JobRole, Difficulty = s.Difficulty,
                OverallScore = s.Report!.OverallScore,
                RubricAverage = s.Report.RubricAverage,
                AiAverage = s.Report.AiAverage,
                CompletionStatus = s.Report.CompletionStatus,
                Questions = s.Questions.Count,
                Dimensions = Dimensions(s.Questions),
            }).ToList();

            var asked = completedOldestFirst.SelectMany(s => s.Questions.Select(q => (Session: s.InterviewSessionId, Q: q))).ToList();
            var areas = asked
                .GroupBy(x => x.Q.Technology, StringComparer.OrdinalIgnoreCase)
                .Select(g => new InterviewProgressAreaDto
                {
                    Area = g.First().Q.Technology,
                    Score = Math.Round(g.Average(x => x.Q.Answer?.Evaluation?.FinalScore ?? 0), 2),
                    Questions = g.Count(),
                    Sessions = g.Select(x => x.Session).Distinct().Count(),
                })
                .OrderBy(a => a.Score).ThenBy(a => a.Area).ToList();

            var missing = asked
                .Where(x => x.Q.Answer?.Evaluation != null)
                .SelectMany(x => InterviewSessionService.Read<string>(x.Q.Answer!.Evaluation!.MissingConceptsJson).Select(c => (x.Session, Concept: c)))
                .GroupBy(x => x.Concept, StringComparer.OrdinalIgnoreCase)
                .Select(g => new InterviewRecurringConceptDto { Concept = g.First().Concept, Times = g.Count(), Sessions = g.Select(x => x.Session).Distinct().Count() })
                .OrderByDescending(c => c.Sessions).ThenByDescending(c => c.Times).ThenBy(c => c.Concept)
                .Take(8).ToList();

            var dimensionAverages = points.SelectMany(p => p.Dimensions)
                .GroupBy(d => d.Key)
                .Select(g =>
                {
                    var scored = g.Where(d => d.Score != null).ToList();
                    var first = g.First();
                    return new InterviewDimensionScoreDto
                    {
                        Key = first.Key, Label = first.Label, Description = first.Description,
                        Score = scored.Count == 0 ? null : Math.Round(scored.Average(d => d.Score!.Value), 2),
                        Questions = scored.Sum(d => d.Questions),
                        Basis = scored.Select(d => d.Basis).Distinct().Count() switch { 0 => first.Basis, 1 => scored[0].Basis, _ => BasisMixed },
                    };
                }).ToList();

            return new InterviewProgressReportDto
            {
                TotalCompleted = totalCompleted,
                Sessions = points,
                DimensionAverages = dimensionAverages,
                Areas = areas,
                RecurringMissingConcepts = missing,
                Disclaimer = InterviewSessionService.Disclaimer,
            };
        }
    }
}
