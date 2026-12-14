using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TalentSphereAPI.Data.Seed;
using TalentSphereAPI.DTOs.Interview;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.Interview;
using TalentSphereAPI.Services.Interview;
using Xunit;
using Xunit.Abstractions;

namespace TalentSphereAPI.Tests
{
    /// <summary>AI Interview Coach, Phase 3: the starter question bank content and its insert-only seeder.</summary>
    public class InterviewQuestionBankSeedTests
    {
        private static readonly DateTime Now = new(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);
        private static IReadOnlyList<InterviewSeedQuestion> Bank => InterviewQuestionBankSeed.Questions;
        private readonly ITestOutputHelper _out;

        public InterviewQuestionBankSeedTests(ITestOutputHelper output) => _out = output;

        // ── Content ────────────────────────────────────────────────────────────────────────────────

        [Fact]
        public void Every_question_is_complete_and_uses_known_values()
        {
            Assert.Equal(90, Bank.Count);
            foreach (var q in Bank)
            {
                var at = q.QuestionText;
                Assert.Contains(q.Mode, InterviewModes.All);
                Assert.Contains(q.Difficulty, InterviewDifficulties.All);
                Assert.Contains(q.Category, InterviewCategories.All);
                if (InterviewCategories.UsesTechnologies(q.Mode))
                    Assert.True(InterviewQuestionBankSeed.Technologies.Contains(q.Technology), at);
                else
                    Assert.Equal(q.Mode == InterviewModes.Hr ? InterviewQuestionBankSeed.ProfessionalSkills : InterviewQuestionBankSeed.Projects, q.Technology);

                Assert.NotEmpty(q.JobRoles);
                Assert.All(q.JobRoles, r => Assert.Contains(r, InterviewQuestionBankSeed.JobRoles));
                Assert.Equal(q.JobRoles.Count, q.JobRoles.Distinct().Count());

                Assert.InRange(q.QuestionText.Length, 15, 2000);
                Assert.True(q.ReferenceExplanation.Length >= 80, $"Reference too short: {at}");
                Assert.InRange(q.FollowUpGuidance.Length, 20, 2000);

                Assert.InRange(q.Rubric.Concepts.Count, 3, 6);
                Assert.True(q.Rubric.MinWords >= 15 && q.Rubric.IdealWords > q.Rubric.MinWords, at);
                Assert.All(q.Rubric.Concepts, c =>
                {
                    Assert.False(string.IsNullOrWhiteSpace(c.Name));
                    Assert.True(c.Weight > 0);
                    Assert.NotEmpty(c.Keywords);
                    Assert.All(c.Keywords, k => Assert.False(string.IsNullOrWhiteSpace(k)));
                });
                Assert.Equal(q.Rubric.Concepts.Count, q.Rubric.Concepts.Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
                Assert.Equal(q.Rubric.Concepts.Select(c => c.Name), q.ExpectedConcepts);
            }
            Assert.Equal(Bank.Count, Bank.Select(q => q.QuestionText).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(InterviewCategories.All.OrderBy(x => x), Bank.Select(q => q.Category).Distinct().OrderBy(x => x));
        }

        [Fact]
        public void Stored_rubric_round_trips_through_the_scoring_parser()
        {
            foreach (var q in Bank)
            {
                var row = InterviewQuestionBankSeeder.ToEntity(q, Now);
                var parsed = InterviewScoringService.ParseRubric(row.RubricJson);
                Assert.Equal(q.Rubric.MinWords, parsed.MinWords);
                Assert.Equal(q.Rubric.IdealWords, parsed.IdealWords);
                Assert.Equal(q.Rubric.Concepts.Select(c => (c.Name, c.Weight, string.Join("|", c.Keywords))),
                    parsed.Concepts.Select(c => (c.Name, c.Weight, string.Join("|", c.Keywords))));
                Assert.Equal(q.ExpectedConcepts, InterviewSessionService.Read<string>(row.ExpectedConceptsJson));
                Assert.Equal(q.JobRoles, InterviewSessionService.Read<string>(row.JobRolesJson));
            }
        }

        [Fact]
        public void Every_role_mode_and_difficulty_has_enough_questions_for_an_interview()
        {
            foreach (var role in InterviewQuestionBankSeed.JobRoles)
            foreach (var mode in InterviewModes.All)
            foreach (var difficulty in InterviewDifficulties.All)
            {
                var n = Bank.Count(q => q.Mode == mode && q.Difficulty == difficulty && q.JobRoles.Contains(role));
                Assert.True(n >= InterviewSessionService.MinQuestions, $"{role} / {mode} / {difficulty}: {n}");
            }
            foreach (var tech in InterviewQuestionBankSeed.Technologies)
            foreach (var difficulty in InterviewDifficulties.All)
                Assert.Equal(2, Bank.Count(q => q.Mode == InterviewModes.Technical && q.Technology == tech && q.Difficulty == difficulty));
        }

        /// <summary>
        /// The rubric's keywords must be reachable: the model explanation of each technical/coding question
        /// covers most of its own concepts. (HR and project rubrics score a candidate's own story, which the
        /// third-person reference text isn't, so they are excluded.)
        /// </summary>
        [Fact]
        public void Reference_explanations_cover_their_own_rubric()
        {
            var scoring = new InterviewScoringService();
            var weak = new List<string>();
            foreach (var q in Bank.Where(q => InterviewCategories.UsesTechnologies(q.Mode)))
            {
                var r = scoring.ScoreRubric(InterviewQuestionBankSeeder.ToEntity(q, Now).RubricJson, q.ReferenceExplanation);
                var coverage = r.Criteria.Single(c => c.Key == "conceptCoverage").Score;
                if (coverage < 75) weak.Add($"{coverage,6} {q.QuestionText} — missing: {string.Join(", ", r.Missing)}");
            }
            weak.ForEach(_out.WriteLine);
            Assert.Empty(weak);
        }

        // ── Seeder ─────────────────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task Seeder_is_insert_only_and_idempotent()
        {
            using var h = new TestHarness();
            var first = Bank[0].QuestionText;
            using (var db = h.FreshContext())
            {
                // An administrator already edited and deactivated a platform copy of question 1,
                // and an institute owns a private question with the text of question 2.
                db.InterviewQuestionBank.AddRange(
                    new InterviewQuestionBank { OrganizationId = null, Mode = InterviewModes.Technical, Technology = "HTML", Category = "Fundamentals",
                        Difficulty = InterviewDifficulties.Beginner, QuestionText = "  " + first.Replace(" ", "  ") + " ", RubricJson = "{\"custom\":true}",
                        IsActive = false, Version = 7, CreatedAt = Now, UpdatedAt = Now },
                    new InterviewQuestionBank { OrganizationId = 1, Mode = InterviewModes.Technical, Technology = "HTML", Category = "Fundamentals",
                        Difficulty = InterviewDifficulties.Beginner, QuestionText = Bank[1].QuestionText, CreatedAt = Now, UpdatedAt = Now });
                await db.SaveChangesAsync();
            }

            using (var db = h.FreshContext())
                Assert.Equal(Bank.Count - 1, await InterviewQuestionBankSeeder.SeedAsync(db, Now));
            using (var db = h.FreshContext())
                Assert.Equal(0, await InterviewQuestionBankSeeder.SeedAsync(db, Now.AddDays(1)));

            using var check = h.FreshContext();
            var platform = await check.InterviewQuestionBank.Where(q => q.OrganizationId == null).ToListAsync();
            Assert.Equal(Bank.Count, platform.Count);
            var edited = platform.Single(q => q.Version == 7);
            Assert.False(edited.IsActive);
            Assert.Equal("{\"custom\":true}", edited.RubricJson);
            Assert.All(platform.Where(q => q.Version != 7), q =>
            {
                Assert.True(q.IsActive);
                Assert.Equal(InterviewQuestionBankSeed.ContentVersion, q.Version);
                Assert.Equal(Now, q.CreatedAt);
            });
            Assert.Equal(1, await check.InterviewQuestionBank.CountAsync(q => q.OrganizationId == 1));
        }

        [Fact]
        public void Seeder_is_off_unless_configured()
        {
            IConfiguration Config(string? value) => new ConfigurationBuilder()
                .AddInMemoryCollection(value == null ? new Dictionary<string, string?>() : new Dictionary<string, string?> { [InterviewQuestionBankSeeder.Setting] = value })
                .Build();
            Assert.False(InterviewQuestionBankSeeder.IsEnabled(Config(null)));
            Assert.False(InterviewQuestionBankSeeder.IsEnabled(Config("false")));
            Assert.True(InterviewQuestionBankSeeder.IsEnabled(Config("true")));
        }

        // ── Seeded bank through the interview service ──────────────────────────────────────────────

        private static async Task<TestHarness> SeededAsync()
        {
            var h = new TestHarness();
            using var db = h.FreshContext();
            db.Students.Add(new Student { StudentId = 501, OrganizationId = 1, FirstName = "S", LastName = "T", Email = "s@test", Phone = "9", CourseId = 10, BatchId = 100, PasswordHash = "x" });
            await db.SaveChangesAsync();
            await InterviewQuestionBankSeeder.SeedAsync(db, Now);
            return h;
        }

        private static InterviewSessionService Service(TestHarness h) => new(h.FreshContext(), new InterviewScoringService(), () => Now, new Random(3));

        [Fact]
        public async Task Options_list_only_real_technologies_and_all_roles()
        {
            using var h = await SeededAsync();
            var options = await Service(h).GetOptionsAsync(new InterviewStudent(501, 1));
            Assert.Equal(InterviewQuestionBankSeed.Technologies.OrderBy(x => x), options.Technologies.Select(t => t.Value).OrderBy(x => x));
            Assert.Equal(InterviewQuestionBankSeed.JobRoles.OrderBy(x => x), options.JobRoles.Select(t => t.Value).OrderBy(x => x));
            Assert.Equal(InterviewModes.All.OrderBy(x => x), options.Modes.Select(m => m.Value).OrderBy(x => x));
        }

        [Theory]
        [InlineData("Technical", "React Developer", "Intermediate", new[] { "React Hooks", "Redux Toolkit" })]
        [InlineData("Technical", "Junior Software Engineer", "Beginner", new[] { "Git", "Testing" })]
        [InlineData("Coding", "JavaScript Developer", "Advanced", new[] { "JavaScript ES6+" })]
        [InlineData("HR", "Full Stack Developer", "Advanced", new[] { "React.js" })]
        [InlineData("Project", "Frontend Developer", "Beginner", new[] { "React.js" })] // technologies don't narrow Project questions
        public async Task Seeded_bank_supports_real_interviews(string mode, string role, string difficulty, string[] techs)
        {
            using var h = await SeededAsync();
            var session = await Service(h).StartAsync(new InterviewStudent(501, 1),
                new StartInterviewInput { Mode = mode, JobRole = role, Difficulty = difficulty, Technologies = techs.ToList(), QuestionCount = 3 });
            Assert.Equal(3, session.Progress.Planned);
            Assert.NotNull(session.CurrentQuestion);
            Assert.Equal(difficulty, session.CurrentQuestion!.Difficulty);
            if (InterviewCategories.UsesTechnologies(mode))
                Assert.Contains(session.CurrentQuestion.Technology, techs);
        }
    }
}
