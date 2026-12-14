using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace TalentSphereAPI.Services.Interview
{
    /// <summary>A question's deterministic rubric (stored as InterviewQuestionBank.RubricJson).</summary>
    public class InterviewRubric
    {
        public int MinWords { get; set; } = 15;
        public int IdealWords { get; set; } = 60;
        public List<InterviewRubricConcept> Concepts { get; set; } = new();
    }

    public class InterviewRubricConcept
    {
        public string Name { get; set; } = string.Empty;
        /// <summary>Any of these (case-insensitive) counts as covering the concept.</summary>
        public List<string> Keywords { get; set; } = new();
        public decimal Weight { get; set; } = 1;
    }

    public class RubricCriterionScore
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        /// <summary>0-100.</summary>
        public decimal Score { get; set; }
        /// <summary>Share of its group's score, 0-1.</summary>
        public decimal Weight { get; set; }
        /// <summary>"rubric" (deterministic) or "ai" (AI evaluation).</summary>
        public string Group { get; set; } = "rubric";
    }

    public class RubricResult
    {
        public decimal Score { get; set; }
        public List<RubricCriterionScore> Criteria { get; set; } = new();
        public List<string> Matched { get; set; } = new();
        public List<string> Missing { get; set; } = new();
        public int Words { get; set; }
    }

    public interface IInterviewScoringService
    {
        string Version { get; }
        RubricResult ScoreRubric(string? rubricJson, string? answer);
        /// <summary>Final score: rubric alone when there is no AI score, otherwise the weighted aggregate.</summary>
        decimal Aggregate(decimal rubricScore, decimal? aiScore);
    }

    /// <summary>
    /// Deterministic rubric scoring (same answer, same score, every time):
    /// 70% concept coverage (weighted keyword matches), 20% depth (word count against the rubric's targets),
    /// 10% practical example (a code snippet or an explicit example). The AI never decides the final score:
    /// Final = 40% rubric + 60% AI evaluation when an AI score exists.
    /// </summary>
    public class InterviewScoringService : IInterviewScoringService
    {
        public const decimal RubricWeight = 0.4m, AiWeight = 0.6m;
        public const decimal CoverageWeight = 0.7m, DepthWeight = 0.2m, PracticalWeight = 0.1m;
        public string Version => "rubric-v1;final-40r-60ai";

        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { NumberHandling = JsonNumberHandling.AllowReadingFromString };
        private static readonly Regex Word = new(@"[\p{L}\p{N}][\p{L}\p{N}'+#.-]*", RegexOptions.Compiled);
        private static readonly Regex ExampleCue = new(
            @"(```|`[^`\n]+`|\bfor example\b|\bfor instance\b|\be\.g\.|\bsuch as\b|\bin my (last |previous |recent )?project\b|\bi (built|used|implemented|wrote)\b|=>|\bconst\b|\bfunction\s*\(|<\w+[^>]*>)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static InterviewRubric ParseRubric(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new InterviewRubric();
            try
            {
                var r = JsonSerializer.Deserialize<InterviewRubric>(json, Json) ?? new InterviewRubric();
                r.Concepts = r.Concepts.Where(c => !string.IsNullOrWhiteSpace(c.Name) && c.Weight > 0).ToList();
                if (r.MinWords < 1) r.MinWords = 1;
                if (r.IdealWords <= r.MinWords) r.IdealWords = r.MinWords + 1;
                return r;
            }
            catch (JsonException)
            {
                return new InterviewRubric();
            }
        }

        public RubricResult ScoreRubric(string? rubricJson, string? answer)
        {
            var rubric = ParseRubric(rubricJson);
            var text = (answer ?? string.Empty).Trim();
            var lower = text.ToLowerInvariant();
            var words = Word.Matches(text).Count;

            var matched = new List<string>();
            var missing = new List<string>();
            decimal total = 0, covered = 0;
            foreach (var c in rubric.Concepts)
            {
                total += c.Weight;
                var hit = (c.Keywords.Count > 0 ? c.Keywords : new List<string> { c.Name }).Any(k => Contains(lower, k));
                if (hit) { covered += c.Weight; matched.Add(c.Name); }
                else missing.Add(c.Name);
            }

            decimal depth = words == 0 ? 0
                : words >= rubric.IdealWords ? 1
                : words < rubric.MinWords ? 0.5m * words / rubric.MinWords
                : 0.5m + 0.5m * (words - rubric.MinWords) / (rubric.IdealWords - rubric.MinWords);
            // Without concepts the rubric can only judge depth, so coverage follows depth.
            decimal coverage = total > 0 ? covered / total : depth;
            decimal practical = words > 0 && ExampleCue.IsMatch(text) ? 1 : 0;

            var criteria = new List<RubricCriterionScore>
            {
                new() { Key = "conceptCoverage", Label = "Concept coverage", Score = Pct(coverage), Weight = CoverageWeight },
                new() { Key = "depth", Label = "Depth of explanation", Score = Pct(depth), Weight = DepthWeight },
                new() { Key = "practicalExample", Label = "Practical example", Score = Pct(practical), Weight = PracticalWeight },
            };
            var score = Math.Round(100 * (CoverageWeight * coverage + DepthWeight * depth + PracticalWeight * practical), 2);
            return new RubricResult { Score = Clamp(score), Criteria = criteria, Matched = matched, Missing = missing, Words = words };
        }

        public decimal Aggregate(decimal rubricScore, decimal? aiScore) =>
            aiScore is { } ai ? Clamp(Math.Round(RubricWeight * Clamp(rubricScore) + AiWeight * Clamp(ai), 2)) : Clamp(rubricScore);

        private static decimal Pct(decimal v) => Math.Round(100 * v, 2);
        private static decimal Clamp(decimal v) => Math.Min(100, Math.Max(0, v));

        /// <summary>Whole-word match for plain words and phrases; substring match for symbols such as "[]" or "=>".</summary>
        private static bool Contains(string lowerText, string keyword)
        {
            var k = (keyword ?? string.Empty).Trim().ToLowerInvariant();
            if (k.Length == 0) return false;
            if (Regex.IsMatch(k, @"^[\p{L}\p{N}][\p{L}\p{N} '\-]*[\p{L}\p{N}]$|^[\p{L}\p{N}]$"))
                return Regex.IsMatch(lowerText, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(k).Replace("\\ ", @"\s+")}(?![\p{{L}}\p{{N}}])");
            return lowerText.Contains(k, StringComparison.Ordinal);
        }
    }
}
