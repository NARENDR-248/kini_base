using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.DTOs.Interview;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.Interview;
using TalentSphereAPI.Services.Interview;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>AI Interview Coach, Phase 7: report skill dimensions and history trends.</summary>
    public class InterviewInsightsTests
    {
        private static readonly DateTime Now = new(2026, 12, 6, 9, 0, 0, DateTimeKind.Utc);
        private const string Role = "React Developer";

        private static string Criteria(params (string Key, decimal Score)[] c) =>
            InterviewSessionService.Write(c.Select(x => new RubricCriterionScore { Key = x.Key, Score = x.Score, Group = x.Key.StartsWith("ai.") ? "ai" : "rubric" }).ToList());

        private static InterviewQuestion Asked(string category, decimal final, decimal? ai, string criteria, bool skipped = false, bool answered = true) => new()
        {
            Category = category, Technology = "React Hooks",
            Answer = !answered ? null : new InterviewAnswer
            {
                IsSkipped = skipped,
                Evaluation = new InterviewEvaluation { FinalScore = final, AiScore = ai, CriteriaJson = criteria, MissingConceptsJson = "[]" },
            },
        };

        // ── Dimensions ─────────────────────────────────────────────────────────────────────────────

        [Fact]
        public void Dimensions_use_the_AI_criterion_where_the_AI_scored_and_the_rubric_otherwise()
        {
            var questions = new[]
            {
                Asked(InterviewCategories.ProblemSolving, 70, 72, Criteria(("conceptCoverage", 50), ("depth", 40), ("practicalExample", 100), ("ai.accuracy", 80), ("ai.clarity", 60), ("ai.depth", 70))),
                Asked(InterviewCategories.Fundamentals, 26, null, Criteria(("conceptCoverage", 30), ("depth", 50), ("practicalExample", 0))),
                Asked(InterviewCategories.Debugging, 0, null, "[]", skipped: true),
            };

            var d = InterviewInsights.Dimensions(questions).ToDictionary(x => x.Key);

            Assert.Equal(new[] { "technicalAccuracy", "problemSolving", "explanationQuality", "practicalUnderstanding" }, InterviewInsights.Dimensions(questions).Select(x => x.Key));
            Assert.Equal(36.67m, d["technicalAccuracy"].Score);        // (80 AI + 30 rubric + 0 skipped) / 3
            Assert.Equal(InterviewInsights.BasisMixed, d["technicalAccuracy"].Basis);
            Assert.Equal(36.67m, d["explanationQuality"].Score);       // (60 + 50 + 0) / 3
            Assert.Equal(23.33m, d["practicalUnderstanding"].Score);   // (70 + 0 + 0) / 3
            Assert.Equal(35m, d["problemSolving"].Score);              // final scores of the problem-solving and debugging questions: (70 + 0) / 2
            Assert.Equal(2, d["problemSolving"].Questions);
            Assert.Equal(InterviewInsights.BasisQuestions, d["problemSolving"].Basis);
        }

        [Fact]
        public void Without_AI_scores_the_basis_is_the_rubric_and_untested_dimensions_have_no_score()
        {
            var questions = new[]
            {
                Asked("Teamwork", 40, null, Criteria(("conceptCoverage", 40), ("depth", 60), ("practicalExample", 100))),
                Asked("Teamwork", 0, null, "[]", answered: false),   // still open when the student ended the interview
            };
            var d = InterviewInsights.Dimensions(questions).ToDictionary(x => x.Key);
            Assert.Equal(20m, d["technicalAccuracy"].Score);
            Assert.Equal(InterviewInsights.BasisRubric, d["technicalAccuracy"].Basis);
            Assert.Null(d["problemSolving"].Score);
            Assert.Equal(0, d["problemSolving"].Questions);
        }

        // ── Through the service: report and progress ───────────────────────────────────────────────

        private static TestHarness Harness()
        {
            var h = new TestHarness();
            using var db = h.FreshContext();
            Student S(int id, int org, int batch) => new()
            {
                StudentId = id, OrganizationId = org, FirstName = $"S{id}", LastName = "T", Email = $"s{id}@test", Phone = "9",
                CourseId = org == 1 ? 10 : 20, BatchId = batch, PasswordHash = "x",
            };
            db.Students.AddRange(S(501, 1, 100), S(502, 1, 100), S(601, 2, 200));
            var rubric = InterviewSessionService.Write(new InterviewRubric
            {
                MinWords = 10, IdealWords = 30,
                Concepts = new()
                {
                    new() { Name = "side effects", Keywords = new() { "side effect", "side effects" }, Weight = 1 },
                    new() { Name = "cleanup", Keywords = new() { "cleanup" }, Weight = 1 },
                    new() { Name = "dependency array", Keywords = new() { "dependency array" }, Weight = 2 },
                },
            });
            for (var id = 1; id <= 4; id++)
            {
                db.InterviewQuestionBank.Add(new InterviewQuestionBank
                {
                    InterviewQuestionBankId = id, Mode = InterviewModes.Technical, Difficulty = InterviewDifficulties.Beginner,
                    Technology = id <= 2 ? "React Hooks" : "React.js", Category = id == 4 ? InterviewCategories.ProblemSolving : InterviewCategories.Fundamentals,
                    JobRolesJson = InterviewSessionService.Write(new List<string> { Role }), QuestionText = $"Question {id}",
                    ExpectedConceptsJson = "[]", RubricJson = rubric, IsActive = true, CreatedAt = Now, UpdatedAt = Now,
                });
            }
            db.SaveChanges();
            return h;
        }

        private const string Good = "useEffect runs side effects after render; the dependency array controls re-runs and the cleanup runs before the next effect. For example a timer.";

        private static InterviewSessionService Svc(TestHarness h, DateTime at) => new(h.FreshContext(), new InterviewScoringService(), () => at, new Random(2));

        /// <summary>Runs one 3-question interview, answering each question with the given texts (null = skip), and completes it.</summary>
        private static async Task<InterviewReportDto> Interview(TestHarness h, int student, int org, DateTime at, params string?[] answers)
        {
            var me = new InterviewStudent(student, org);
            var s = await Svc(h, at).StartAsync(me, new StartInterviewInput { Mode = "Technical", JobRole = Role, Difficulty = "Beginner", QuestionCount = 3 });
            var q = s.CurrentQuestion;
            foreach (var a in answers)
            {
                if (q == null) break;
                var r = await Svc(h, at).SubmitAnswerAsync(me, s.Id, new SubmitInterviewAnswerInput { QuestionId = q.Id, Answer = a, Skip = a == null });
                q = r.NextQuestion;
            }
            return await Svc(h, at).CompleteAsync(me, s.Id);
        }

        [Fact]
        public async Task The_report_includes_the_four_dimensions()
        {
            using var h = Harness();
            var report = await Interview(h, 501, 1, Now, Good, Good, Good);
            Assert.Equal(4, report.Dimensions.Count);
            Assert.All(report.Dimensions.Where(d => d.Key != InterviewInsights.ProblemSolvingKey), d => Assert.Equal(InterviewInsights.BasisRubric, d.Basis));
            Assert.Equal(100m, report.Dimensions.Single(d => d.Key == "technicalAccuracy").Score);
            // Reading the report again gives the same dimensions.
            var again = await Svc(h, Now).GetReportAsync(501, 1, report.SessionId);
            Assert.Equal(report.Dimensions.Select(d => d.Score), again.Dimensions.Select(d => d.Score));
        }

        [Fact]
        public async Task Progress_lists_only_the_students_own_completed_interviews_oldest_first_with_trends()
        {
            using var h = Harness();
            var first = await Interview(h, 501, 1, Now.AddDays(-2), Good, null, null);
            var second = await Interview(h, 501, 1, Now.AddDays(-1), Good, Good, "It is about side effects in a component, nothing more to say");
            await Interview(h, 502, 1, Now, Good, Good, Good);           // another student in the same institute
            await Interview(h, 601, 2, Now, Good, Good, Good);           // another institute
            var open = await Svc(h, Now).StartAsync(new InterviewStudent(501, 1), new StartInterviewInput { Mode = "Technical", JobRole = Role, Difficulty = "Beginner", QuestionCount = 3 });

            var p = await Svc(h, Now).GetProgressAsync(501, 1, 20);

            Assert.Equal(2, p.TotalCompleted);
            Assert.Equal(new[] { first.SessionId, second.SessionId }, p.Sessions.Select(x => x.SessionId));   // the open one is left out
            Assert.DoesNotContain(open.Id, p.Sessions.Select(x => x.SessionId));
            Assert.Equal(new[] { first.OverallScore, second.OverallScore }, p.Sessions.Select(x => x.OverallScore));
            Assert.True(p.Sessions[1].OverallScore > p.Sessions[0].OverallScore);
            Assert.Equal(Now.AddDays(-2), p.Sessions[0].CompletedAt);
            Assert.All(p.Sessions, x => Assert.Equal(4, x.Dimensions.Count));
            Assert.Equal(first.Dimensions.Select(d => d.Score), p.Sessions[0].Dimensions.Select(d => d.Score));

            // Averages across the two interviews, areas weakest first, and the concepts missed most often.
            var accuracy = p.DimensionAverages.Single(d => d.Key == "technicalAccuracy");
            Assert.Equal(Math.Round((first.Dimensions[0].Score!.Value + second.Dimensions[0].Score!.Value) / 2, 2), accuracy.Score);
            Assert.Equal(p.Areas.OrderBy(a => a.Score).ThenBy(a => a.Area).Select(a => a.Area), p.Areas.Select(a => a.Area));
            Assert.Equal(6, p.Areas.Sum(a => a.Questions));
            var topMissed = p.RecurringMissingConcepts.First();
            Assert.Contains(topMissed.Concept, new[] { "side effects", "cleanup", "dependency array" });
            Assert.Contains("not a validated measure", p.Disclaimer);

            // The limit keeps the most recent interviews.
            var latest = await Svc(h, Now).GetProgressAsync(501, 1, 1);
            Assert.Equal(new[] { second.SessionId }, latest.Sessions.Select(x => x.SessionId));
            Assert.Equal(2, latest.TotalCompleted);

            // Someone with no completed interviews gets an empty, valid result.
            var none = await Svc(h, Now).GetProgressAsync(503, 1, 20);
            Assert.Equal(0, none.TotalCompleted);
            Assert.Empty(none.Sessions);
            Assert.All(none.DimensionAverages, d => Assert.Null(d.Score));
        }

        [Fact]
        public async Task The_progress_endpoint_uses_the_student_from_the_token()
        {
            using var h = Harness();
            await Interview(h, 501, 1, Now, Good, Good, Good);
            await Interview(h, 502, 1, Now, Good, null, null);
            using var db = h.FreshContext();
            var controller = new TalentSphereAPI.Controllers.InterviewController(new InterviewAccessGuard(db), Svc(h, Now), new InterviewMentorService(h.FreshContext(), Svc(h, Now)))
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                        {
                            new Claim(ClaimTypes.Role, "Student"), new Claim("StudentId", "502"), new Claim("OrganizationId", "1"), new Claim(ClaimTypes.NameIdentifier, "502"),
                        }, "test")),
                    },
                },
            };
            var result = Assert.IsType<OkObjectResult>(await controller.Progress(limit: 500));
            var data = (InterviewProgressReportDto)result.Value!.GetType().GetProperty("data")!.GetValue(result.Value)!;
            Assert.Single(data.Sessions);
            Assert.True(data.Sessions[0].OverallScore < 100);   // 502's own interview, not 501's perfect one
        }
    }
}
