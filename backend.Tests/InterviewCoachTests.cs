using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.DTOs.Interview;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.Interview;
using TalentSphereAPI.Services.Interview;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// AI Interview Coach, Phase 2 (foundation). Seeded on top of the harness (org 1 "KINI", org 2 "Other"):
    /// batch 100 (org 1, mentor 1) and batch 101 (org 1, mentor 2);
    /// student 501 in batch 100; 502 in batch 101 with Student.MentorId = 1; 503 in batch 101; 504 deleted; 601 in org 2.
    /// Mentors 1 and 2 (org 1, users 9001/9002) and 3 (org 2, user 9003). User 9010 is an employee with no mentor record.
    /// </summary>
    public class InterviewCoachTests
    {
        private static readonly DateTime Now = new(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);
        private const string Role = "React Developer";

        private static string Rubric(params (string Name, string[] Keywords, decimal Weight)[] concepts) =>
            InterviewSessionService.Write(new InterviewRubric
            {
                MinWords = 10, IdealWords = 30,
                Concepts = concepts.Select(c => new InterviewRubricConcept { Name = c.Name, Keywords = c.Keywords.ToList(), Weight = c.Weight }).ToList(),
            });

        private static readonly string HooksRubric = Rubric(
            ("dependency array", new[] { "dependency array", "dependencies" }, 2),
            ("cleanup", new[] { "cleanup", "clean up" }, 1),
            ("side effects", new[] { "side effect", "side effects" }, 1));

        private static InterviewQuestionBank Q(int id, string tech = "React Hooks", string mode = InterviewModes.Technical, string diff = InterviewDifficulties.Beginner,
            string[]? roles = null, int? org = null, bool active = true) => new()
        {
            InterviewQuestionBankId = id, OrganizationId = org, Mode = mode, Difficulty = diff, Technology = tech, Category = "Fundamentals",
            JobRolesJson = InterviewSessionService.Write((roles ?? new[] { Role, "Frontend Developer" }).ToList()),
            QuestionText = $"Question {id}: explain useEffect.", ExpectedConceptsJson = InterviewSessionService.Write(new List<string> { "dependency array", "cleanup", "side effects" }),
            RubricJson = HooksRubric, ReferenceExplanation = $"Reference {id}", IsActive = active, CreatedAt = Now, UpdatedAt = Now,
        };

        private static TestHarness Harness(bool seedBank = true)
        {
            var h = new TestHarness();
            using var db = h.FreshContext();
            db.Batches.Add(new Batch { BatchId = 101, OrganizationId = 1, CourseId = 10, BatchName = "B2", MentorId = 2, Capacity = 30, Status = BatchStatus.Active });
            Student S(int id, int org, int batch, int? mentor = null, bool deleted = false) => new()
            {
                StudentId = id, OrganizationId = org, FirstName = $"S{id}", LastName = "Test", Email = $"s{id}@test", Phone = "9",
                CourseId = org == 1 ? 10 : 20, BatchId = batch, MentorId = mentor, PasswordHash = "x", IsDeleted = deleted,
            };
            db.Students.AddRange(S(501, 1, 100), S(502, 1, 101, mentor: 1), S(503, 1, 101), S(504, 1, 100, deleted: true), S(601, 2, 200));
            Employee E(int id, int org, int user) => new() { EmployeeId = id, OrganizationId = org, UserId = user, FirstName = $"E{id}", Email = $"e{id}@test" };
            db.Employees.AddRange(E(11, 1, 9001), E(12, 1, 9002), E(13, 2, 9003), E(14, 1, 9010));
            db.Mentors.AddRange(
                new Mentor { MentorId = 1, OrganizationId = 1, EmployeeId = 11, FirstName = "M1", Email = "m1@test" },
                new Mentor { MentorId = 2, OrganizationId = 1, EmployeeId = 12, FirstName = "M2", Email = "m2@test" },
                new Mentor { MentorId = 3, OrganizationId = 2, EmployeeId = 13, FirstName = "M3", Email = "m3@test" });
            if (seedBank)
            {
                db.InterviewQuestionBank.AddRange(
                    Q(1), Q(2), Q(3), Q(4, tech: "Redux Toolkit"),
                    Q(5, org: 1, tech: "React Router"),                     // KINI's own question
                    Q(6, org: 2), Q(7, active: false),                      // other institute's, inactive
                    Q(8, diff: InterviewDifficulties.Advanced), Q(9, mode: InterviewModes.Hr, tech: "Communication"),
                    Q(10, roles: new[] { "Data Analyst" }));
            }
            db.SaveChanges();
            return h;
        }

        private static InterviewSessionService Service(TestHarness h, int seed = 7) =>
            new(h.FreshContext(), new InterviewScoringService(), () => Now, new Random(seed));

        private static InterviewStudent Kini(int studentId = 501) => new(studentId, 1);

        private static StartInterviewInput Start(int count = 5, params string[] techs) => new()
        {
            Mode = "technical", JobRole = Role, Difficulty = "beginner", QuestionCount = count, Technologies = techs.ToList(),
        };

        private const string GoodAnswer =
            "useEffect runs side effects after render. The dependency array controls when it re-runs, and the cleanup function " +
            "returned from the effect runs before the next effect and on unmount. For example: useEffect(() => { const id = setInterval(tick, 1000); return () => clearInterval(id); }, []);";

        // ── Scoring ────────────────────────────────────────────────────────────────────────────────

        [Fact]
        public void Rubric_scoring_is_deterministic_and_bounded()
        {
            var scoring = new InterviewScoringService();
            var full = scoring.ScoreRubric(HooksRubric, GoodAnswer);
            Assert.Equal(100m, full.Score);
            Assert.Equal(new[] { "dependency array", "cleanup", "side effects" }, full.Matched);
            Assert.Equal(full.Score, scoring.ScoreRubric(HooksRubric, GoodAnswer).Score);

            Assert.Equal(0m, scoring.ScoreRubric(HooksRubric, "").Score);
            Assert.Equal(0m, scoring.ScoreRubric(HooksRubric, null).Score);

            // 10 words, only "side effects" (weight 1 of 4), no example: 0.7*0.25 + 0.2*0.5 + 0 = 27.5
            var weak = scoring.ScoreRubric(HooksRubric, "It is used for side effects in a React component");
            Assert.Equal(27.5m, weak.Score);
            Assert.Equal(new[] { "dependency array", "cleanup" }, weak.Missing);
        }

        [Fact]
        public void Keywords_match_whole_words_and_symbols_and_a_broken_rubric_does_not_throw()
        {
            var scoring = new InterviewScoringService();
            var rubric = Rubric(("state", new[] { "state" }, 1), ("empty array", new[] { "[]" }, 1));
            var r = scoring.ScoreRubric(rubric, "This statement passes [] as the second argument");
            Assert.Equal(new[] { "empty array" }, r.Matched);   // "statement" is not "state"
            Assert.Contains("state", scoring.ScoreRubric(rubric, "Local STATE updates re-render").Matched);

            var broken = scoring.ScoreRubric("{not json", "one two three four five six seven eight nine ten");
            Assert.Equal(30m, broken.Score);   // default targets (15/60 words): depth = 0.5*10/15, coverage follows depth: 0.9*depth
        }

        [Fact]
        public void Final_score_is_40_percent_rubric_plus_60_percent_ai_and_rubric_alone_without_ai()
        {
            var scoring = new InterviewScoringService();
            Assert.Equal(50m, scoring.Aggregate(50, null));
            Assert.Equal(80m, scoring.Aggregate(50, 100));
            Assert.Equal(100m, scoring.Aggregate(100, 250));    // an out-of-range AI score is clamped
            Assert.Equal(0m, scoring.Aggregate(-10, -5));
        }

        // ── Starting ───────────────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task Start_validates_the_choices()
        {
            using var h = Harness();
            var ex = await Assert.ThrowsAsync<InterviewException>(() => Service(h).StartAsync(Kini(),
                new StartInterviewInput { Mode = "Chat", Difficulty = "Expert", JobRole = " ", QuestionCount = 50, Technologies = Enumerable.Range(1, 11).Select(i => $"T{i}").ToList() }));
            Assert.Equal(400, ex.StatusCode);
            foreach (var f in new[] { "mode", "difficulty", "jobRole", "questionCount", "technologies" }) Assert.True(ex.Errors.ContainsKey(f), f);
            Assert.False(await h.FreshContext().InterviewSessions.AnyAsync());
        }

        [Fact]
        public async Task Start_uses_only_matching_active_questions_of_this_institute_and_the_platform()
        {
            using var h = Harness();
            var session = await Service(h).StartAsync(Kini(), Start(count: 10));

            Assert.Equal(InterviewSessionStatuses.InProgress, session.Status);
            Assert.Equal(5, session.Progress.Planned);   // 1, 2, 3, 4 (global) and 5 (KINI's own): not 6-10
            var row = await h.FreshContext().InterviewSessions.SingleAsync();
            var planned = InterviewSessionService.Read<int>(row.PlannedQuestionIdsJson);
            Assert.Equal(new[] { 1, 2, 3, 4, 5 }, planned.OrderBy(x => x));
            Assert.Equal(501, row.StudentId);
            Assert.Equal(1, row.OrganizationId);
            Assert.NotNull(session.CurrentQuestion);
            Assert.Equal(1, session.CurrentQuestion!.Sequence);
            Assert.Single(session.Questions);

            // Technology filter.
            using var h2 = Harness();
            var hooksOnly = await Service(h2).StartAsync(Kini(), Start(5, "React Hooks"));
            Assert.Equal(3, hooksOnly.Progress.Planned);
        }

        [Fact]
        public async Task Start_refuses_too_few_questions_and_a_second_open_interview()
        {
            using var h = Harness();
            var few = await Assert.ThrowsAsync<InterviewException>(() => Service(h).StartAsync(Kini(), Start(5, "Redux Toolkit")));
            Assert.Equal(409, few.StatusCode);
            Assert.Equal("NOT_ENOUGH_QUESTIONS", few.Code);

            var first = await Service(h).StartAsync(Kini(), Start());
            var again = await Assert.ThrowsAsync<InterviewException>(() => Service(h).StartAsync(Kini(), Start()));
            Assert.Equal("SESSION_IN_PROGRESS", again.Code);
            Assert.Equal(1, await h.FreshContext().InterviewSessions.CountAsync());
            // Another student can still start one.
            Assert.NotEqual(first.Id, (await Service(h).StartAsync(Kini(502), Start())).Id);
        }

        // ── Answering, completing, reporting ───────────────────────────────────────────────────────

        [Fact]
        public async Task Full_interview_scores_each_answer_with_the_rubric_and_reports_on_completion()
        {
            using var h = Harness();
            var session = await Service(h).StartAsync(Kini(), Start(3, "React Hooks"));
            var q = session.CurrentQuestion!;

            var r1 = await Service(h).SubmitAnswerAsync(Kini(), session.Id, new SubmitInterviewAnswerInput { QuestionId = q.Id, Answer = GoodAnswer, TimeTakenSeconds = 95 });
            Assert.NotNull(r1.NextQuestion);
            Assert.Equal(2, r1.NextQuestion!.Sequence);
            var r2 = await Service(h).SubmitAnswerAsync(Kini(), session.Id, new SubmitInterviewAnswerInput { QuestionId = r1.NextQuestion.Id, Answer = "It is used for side effects in a React component" });
            var r3 = await Service(h).SubmitAnswerAsync(Kini(), session.Id, new SubmitInterviewAnswerInput { QuestionId = r2.NextQuestion!.Id, Skip = true });
            Assert.Null(r3.NextQuestion);
            Assert.True(r3.AllQuestionsAnswered);
            Assert.Equal(new InterviewProgressDto { Asked = 3, Answered = 2, Skipped = 1, Planned = 3, Remaining = 0 }.Remaining, r3.Progress.Remaining);

            // Before completion the session view shows answers but no scores or reference answers.
            var midway = await Service(h).GetSessionAsync(501, 1, session.Id);
            Assert.Null(midway.CurrentQuestion);
            Assert.Equal(GoodAnswer, midway.Questions[0].Answer);
            var before = await Assert.ThrowsAsync<InterviewException>(() => Service(h).GetReportAsync(501, 1, session.Id));
            Assert.Equal("SESSION_NOT_COMPLETED", before.Code);

            var report = await Service(h).CompleteAsync(Kini(), session.Id);
            Assert.Equal(42.5m, report.OverallScore);            // (100 + 27.5 + 0) / 3
            Assert.Equal(42.5m, report.RubricAverage);
            Assert.Null(report.AiAverage);
            Assert.Equal("Partial", report.CompletionStatus);      // one question was skipped
            Assert.Equal(2, report.QuestionsAnswered);
            Assert.Equal(1, report.QuestionsSkipped);
            Assert.Equal(new[] { "React Hooks" }, report.WeakAreas);
            Assert.Contains("dependency array", report.MissingConcepts);
            Assert.Contains("React Hooks", report.RecommendedTopics);
            Assert.Equal(InterviewEvaluationStatuses.RubricOnly, report.Questions[0].Evaluation!.Status);
            Assert.Equal(InterviewEvaluationStatuses.Skipped, report.Questions[2].Evaluation!.Status);
            Assert.Equal(3, report.Questions[0].Evaluation!.Criteria.Count);
            Assert.StartsWith("Reference", report.Questions[0].ReferenceExplanation);
            Assert.Contains("not a validated measure", report.Disclaimer);

            using var db = h.FreshContext();
            Assert.Equal(3, await db.InterviewEvaluations.CountAsync());
            Assert.Equal(1, await db.InterviewReports.CountAsync());
            Assert.Equal(InterviewSessionStatuses.Completed, (await db.InterviewSessions.SingleAsync()).Status);

            // Finished interviews accept nothing more.
            Assert.Equal("SESSION_NOT_IN_PROGRESS", (await Assert.ThrowsAsync<InterviewException>(() => Service(h).CompleteAsync(Kini(), session.Id))).Code);
            Assert.Equal(42.5m, (await Service(h).GetReportAsync(501, 1, session.Id)).OverallScore);
        }

        [Fact]
        public async Task Answers_are_validated_and_each_question_is_answered_once_in_order()
        {
            using var h = Harness();
            var session = await Service(h).StartAsync(Kini(), Start(3, "React Hooks"));
            var q = session.CurrentQuestion!.Id;

            var empty = await Assert.ThrowsAsync<InterviewException>(() => Service(h).SubmitAnswerAsync(Kini(), session.Id, new SubmitInterviewAnswerInput { QuestionId = q, Answer = "   " }));
            Assert.Equal(400, empty.StatusCode);
            Assert.True(empty.Errors.ContainsKey("answer"));
            var huge = await Assert.ThrowsAsync<InterviewException>(() => Service(h).SubmitAnswerAsync(Kini(), session.Id, new SubmitInterviewAnswerInput { QuestionId = q, Answer = new string('a', 5001) }));
            Assert.Equal(400, huge.StatusCode);
            Assert.Equal(404, (await Assert.ThrowsAsync<InterviewException>(() => Service(h).SubmitAnswerAsync(Kini(), session.Id, new SubmitInterviewAnswerInput { QuestionId = 99999, Answer = "x" }))).StatusCode);

            var r1 = await Service(h).SubmitAnswerAsync(Kini(), session.Id, new SubmitInterviewAnswerInput { QuestionId = q, Answer = GoodAnswer });
            var dup = await Assert.ThrowsAsync<InterviewException>(() => Service(h).SubmitAnswerAsync(Kini(), session.Id, new SubmitInterviewAnswerInput { QuestionId = q, Answer = "again" }));
            Assert.Equal("ALREADY_ANSWERED", dup.Code);
            Assert.Equal(1, await h.FreshContext().InterviewAnswers.CountAsync());
            Assert.NotNull(r1.NextQuestion);
        }

        [Fact]
        public async Task Two_simultaneous_submissions_to_one_session_cannot_both_succeed()
        {
            using var h = Harness();
            var session = await Service(h).StartAsync(Kini(), Start(3, "React Hooks"));
            var input = new SubmitInterviewAnswerInput { QuestionId = session.CurrentQuestion!.Id, Answer = GoodAnswer };

            // Both requests load the session before either saves.
            var a = Service(h);
            var b = Service(h);
            var first = a.SubmitAnswerAsync(Kini(), session.Id, input);
            var second = b.SubmitAnswerAsync(Kini(), session.Id, input);
            var results = await Task.WhenAll(Wrap(first), Wrap(second));

            Assert.Single(results, r => r == null);
            Assert.Single(results, r => r is { StatusCode: 409 });
            Assert.Equal(1, await h.FreshContext().InterviewAnswers.CountAsync());
            Assert.Equal(1, await h.FreshContext().InterviewEvaluations.CountAsync());

            static async Task<InterviewException?> Wrap(Task t)
            {
                try { await t; return null; }
                catch (InterviewException ex) { return ex; }
            }
        }

        [Fact]
        public async Task Two_simultaneous_starts_leave_exactly_one_interview_open()
        {
            using var h = Harness();
            // The service reads its clock after the "already in progress" check and before saving: the rival request
            // runs right there, as a second tab or double click would, and saves its interview first.
            int? rivalId = null;
            DateTime Clock()
            {
                if (rivalId == null)
                {
                    rivalId = -1;
                    rivalId = Service(h).StartAsync(Kini(), Start(3, "React Hooks")).GetAwaiter().GetResult().Id;
                }
                return Now;
            }

            var loser = new InterviewSessionService(h.FreshContext(), new InterviewScoringService(), Clock, new Random(3));
            var ex = await Assert.ThrowsAsync<InterviewException>(() => loser.StartAsync(Kini(), Start(3, "React Hooks")));

            Assert.Equal((409, "SESSION_IN_PROGRESS"), (ex.StatusCode, ex.Code));
            using var db = h.FreshContext();
            var open = db.InterviewSessions.Where(s => s.StudentId == 501 && s.Status == InterviewSessionStatuses.InProgress).Select(s => s.InterviewSessionId).ToList();
            Assert.Equal(new[] { rivalId!.Value }, open);
            Assert.All(db.InterviewQuestions.ToList(), q => Assert.Equal(rivalId, q.InterviewSessionId));   // the losing session left nothing behind
        }

        [Fact]
        public async Task Completing_early_counts_unanswered_questions_as_zero()
        {
            using var h = Harness();
            var session = await Service(h).StartAsync(Kini(), Start(3, "React Hooks"));
            await Service(h).SubmitAnswerAsync(Kini(), session.Id, new SubmitInterviewAnswerInput { QuestionId = session.CurrentQuestion!.Id, Answer = GoodAnswer });
            var report = await Service(h).CompleteAsync(Kini(), session.Id);
            Assert.Equal(33.33m, report.OverallScore);   // 100 / 3 planned
            Assert.Equal("Partial", report.CompletionStatus);
            Assert.Equal(2, report.QuestionsAsked);      // the second question was open when the student stopped
            Assert.Equal(1, report.QuestionsAnswered);
        }

        // ── Ownership (IDOR) and history ───────────────────────────────────────────────────────────

        [Fact]
        public async Task Students_can_only_reach_their_own_sessions()
        {
            using var h = Harness();
            var mine = await Service(h).StartAsync(Kini(501), Start());
            var q = mine.CurrentQuestion!.Id;

            foreach (var (student, org) in new[] { (502, 1), (601, 2), (501, 2) })
            {
                Assert.Equal(404, (await Assert.ThrowsAsync<InterviewException>(() => Service(h).GetSessionAsync(student, org, mine.Id))).StatusCode);
                Assert.Equal(404, (await Assert.ThrowsAsync<InterviewException>(() => Service(h).SubmitAnswerAsync(new InterviewStudent(student, org), mine.Id, new SubmitInterviewAnswerInput { QuestionId = q, Answer = "x" }))).StatusCode);
                Assert.Equal(404, (await Assert.ThrowsAsync<InterviewException>(() => Service(h).CompleteAsync(new InterviewStudent(student, org), mine.Id))).StatusCode);
                Assert.Equal(404, (await Assert.ThrowsAsync<InterviewException>(() => Service(h).GetReportAsync(student, org, mine.Id))).StatusCode);
            }
            Assert.False(await h.FreshContext().InterviewAnswers.AnyAsync());
            Assert.Empty((await Service(h).GetHistoryAsync(502, 1, 1, 10)).Items);
        }

        [Fact]
        public async Task History_lists_own_sessions_newest_first_with_paging()
        {
            using var h = Harness();
            var ids = new List<int>();
            for (var i = 0; i < 3; i++)
            {
                var s = await new InterviewSessionService(h.FreshContext(), new InterviewScoringService(), () => Now.AddMinutes(i), new Random(i)).StartAsync(Kini(), Start(3, "React Hooks"));
                await Service(h).CompleteAsync(Kini(), s.Id);
                ids.Add(s.Id);
            }
            var page1 = await Service(h).GetHistoryAsync(501, 1, 1, 2);
            Assert.Equal(3, page1.Total);
            Assert.Equal(new[] { ids[2], ids[1] }, page1.Items.Select(x => x.Id));
            Assert.All(page1.Items, x => Assert.Equal(0m, x.OverallScore));
            Assert.Equal(new[] { ids[0] }, (await Service(h).GetHistoryAsync(501, 1, 2, 2)).Items.Select(x => x.Id));

            // Out-of-range paging is clamped, never an error (a huge page number used to overflow the offset).
            var far = await Service(h).GetHistoryAsync(501, 1, int.MaxValue, 50);
            Assert.Empty(far.Items);
            Assert.Equal(3, far.Total);
            var odd = await Service(h).GetHistoryAsync(501, 1, -5, 0);
            Assert.Equal((1, 1), (odd.Page, odd.PageSize));
        }

        // ── Guard: student identity, mentor identity and assignment ────────────────────────────────

        private static ClaimsPrincipal User(string role, params (string Type, string Value)[] claims) =>
            new(new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)).Append(new Claim(ClaimTypes.Role, role)), "test"));

        private static ClaimsPrincipal StudentUser(int studentId, int org) => User("Student", ("StudentId", studentId.ToString()), ("OrganizationId", org.ToString()), (ClaimTypes.NameIdentifier, "77"));
        private static ClaimsPrincipal MentorUser(int userId, int org) => User("Mentor", (ClaimTypes.NameIdentifier, userId.ToString()), ("OrganizationId", org.ToString()));

        [Fact]
        public async Task Student_identity_comes_from_the_token_and_must_match_a_live_student_of_that_institute()
        {
            using var h = Harness();
            var guard = new InterviewAccessGuard(h.FreshContext());
            Assert.Equal(new InterviewStudent(501, 1), await guard.StudentAsync(StudentUser(501, 1)));
            foreach (var bad in new[] { StudentUser(601, 1), StudentUser(504, 1), StudentUser(9999, 1), User("Student", ("OrganizationId", "1")), User("Mentor", ("StudentId", "501"), ("OrganizationId", "1")) })
                Assert.Equal(403, (await Assert.ThrowsAsync<InterviewException>(() => guard.StudentAsync(bad))).StatusCode);
        }

        [Fact]
        public async Task Mentors_are_assigned_through_the_student_or_the_students_batch_within_their_institute()
        {
            using var h = Harness();
            var guard = new InterviewAccessGuard(h.FreshContext());
            var m1 = await guard.MentorAsync(MentorUser(9001, 1));
            var m2 = await guard.MentorAsync(MentorUser(9002, 1));
            var m3 = await guard.MentorAsync(MentorUser(9003, 2));
            Assert.Equal(new InterviewMentor(1, 1), m1);

            Assert.True(await guard.IsAssignedAsync(m1, 501));    // batch 100's mentor
            Assert.True(await guard.IsAssignedAsync(m1, 502));    // Student.MentorId
            Assert.False(await guard.IsAssignedAsync(m1, 503));
            Assert.False(await guard.IsAssignedAsync(m1, 504));   // deleted
            Assert.True(await guard.IsAssignedAsync(m2, 503));
            Assert.True(await guard.IsAssignedAsync(m2, 502));    // batch 101's mentor
            Assert.False(await guard.IsAssignedAsync(m3, 501));   // other institute
            Assert.False(await guard.IsAssignedAsync(m3, 601));   // batch 200 has mentor 1 of org 1, not mentor 3

            Assert.Equal(403, (await Assert.ThrowsAsync<InterviewException>(() => guard.MentorAsync(MentorUser(9010, 1)))).StatusCode);   // employee, not a mentor
            Assert.Equal(403, (await Assert.ThrowsAsync<InterviewException>(() => guard.MentorAsync(MentorUser(9001, 2)))).StatusCode);   // wrong institute
            Assert.Equal(403, (await Assert.ThrowsAsync<InterviewException>(() => guard.MentorAsync(StudentUser(501, 1)))).StatusCode);   // not a mentor
        }

        // ── Controllers ────────────────────────────────────────────────────────────────────────────

        private static T WithUser<T>(T controller, ClaimsPrincipal user) where T : ControllerBase
        {
            controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } };
            return controller;
        }

        private static InterviewController StudentApi(TestHarness h, ClaimsPrincipal user) =>
            WithUser(new InterviewController(new InterviewAccessGuard(h.FreshContext()), Service(h), new InterviewMentorService(h.FreshContext(), Service(h))), user);

        private static MentorInterviewController MentorApi(TestHarness h, ClaimsPrincipal user) =>
            WithUser(new MentorInterviewController(new InterviewAccessGuard(h.FreshContext()), Service(h), new InterviewMentorService(h.FreshContext(), Service(h))), user);

        private static T Data<T>(IActionResult result)
        {
            var value = Assert.IsAssignableFrom<ObjectResult>(result).Value!;
            return (T)value.GetType().GetProperty("data")!.GetValue(value)!;
        }

        [Fact]
        public void Routes_require_the_right_role_and_take_no_identity_from_the_request()
        {
            Assert.Equal("api/v1/interviews", typeof(InterviewController).GetCustomAttribute<RouteAttribute>()!.Template);
            Assert.Equal("Student", typeof(InterviewController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
            Assert.Equal("api/v1/mentor/interviews", typeof(MentorInterviewController).GetCustomAttribute<RouteAttribute>()!.Template);
            Assert.Equal("Mentor", typeof(MentorInterviewController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
            foreach (var m in typeof(InterviewController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                Assert.DoesNotContain(m.GetParameters(), p => p.Name is "studentId" or "organizationId" or "mentorId");
            foreach (var t in new[] { typeof(StartInterviewInput), typeof(SubmitInterviewAnswerInput) })
                Assert.DoesNotContain(t.GetProperties(), p => p.Name.Contains("Student") || p.Name.Contains("Organization") || p.Name.Contains("Mentor"));
        }

        [Fact]
        public async Task Student_api_runs_a_whole_interview_with_real_status_codes()
        {
            using var h = Harness();
            var api = StudentApi(h, StudentUser(501, 1));
            var options = Data<InterviewOptionsDto>(await api.Options(default));
            Assert.Contains(options.JobRoles, r => r.Value == Role);
            Assert.DoesNotContain(options.Technologies, t => t.Value == "Communication" && t.Questions > 1);

            var created = await api.Start(Start(3, "React Hooks"), default);
            Assert.Equal(201, Assert.IsType<ObjectResult>(created).StatusCode);
            var session = Data<InterviewSessionDto>(created);
            Assert.Equal(409, Assert.IsType<ObjectResult>(await api.Start(Start(3, "React Hooks"), default)).StatusCode);

            var q = session.CurrentQuestion!.Id;
            for (var i = 0; i < 3; i++)
            {
                var res = Data<SubmitInterviewAnswerResultDto>(await api.Answer(session.Id, new SubmitInterviewAnswerInput { QuestionId = q, Answer = GoodAnswer }, default));
                q = res.NextQuestion?.Id ?? 0;
            }
            Assert.Equal(409, Assert.IsType<ObjectResult>(await api.Report(session.Id, default)).StatusCode);
            var report = Data<InterviewReportDto>(await api.Complete(session.Id, default));
            Assert.Equal(100m, report.OverallScore);
            Assert.Equal("Complete", report.CompletionStatus);
            Assert.Equal(new[] { "React Hooks" }, report.StrongAreas);
            Assert.IsType<OkObjectResult>(await api.Report(session.Id, default));
            Assert.Single(Data<InterviewHistoryPageDto>(await api.History(1, 10, default)).Items);

            // Another student gets "not found", and a mentor token is refused by the guard.
            Assert.Equal(404, Assert.IsType<ObjectResult>(await StudentApi(h, StudentUser(502, 1)).Report(session.Id, default)).StatusCode);
            Assert.Equal(403, Assert.IsType<ObjectResult>(await StudentApi(h, MentorUser(9001, 1)).History(1, 10, default)).StatusCode);
        }

        [Fact]
        public async Task Mentor_api_shows_only_assigned_students_and_their_interviews()
        {
            using var h = Harness();
            var s501 = await Service(h).StartAsync(Kini(501), Start(3, "React Hooks"));
            await Service(h).CompleteAsync(Kini(501), s501.Id);
            var s503 = await Service(h).StartAsync(Kini(503), Start(3, "React Hooks"));

            var m1 = MentorApi(h, MentorUser(9001, 1));
            var students = Data<List<MentorInterviewStudentDto>>(await m1.Students(default));
            Assert.Equal(new[] { 501, 502 }, students.Select(s => s.StudentId).OrderBy(x => x));
            var row = students.Single(s => s.StudentId == 501);
            Assert.Equal(1, row.Sessions);
            Assert.Equal(1, row.Completed);
            Assert.Equal(0m, row.LatestScore);
            Assert.Equal("B1", row.BatchName);

            Assert.Single(Data<MentorSessionsPageDto>(await m1.StudentSessions(501, 1, 10, default)).Items);
            Assert.IsType<OkObjectResult>(await m1.Session(s501.Id, default));
            Assert.IsType<OkObjectResult>(await m1.Report(s501.Id, default));

            // Not assigned: 403 for the student, "not found" for the session.
            Assert.Equal(403, Assert.IsType<ObjectResult>(await m1.StudentSessions(503, 1, 10, default)).StatusCode);
            Assert.Equal(404, Assert.IsType<ObjectResult>(await m1.Session(s503.Id, default)).StatusCode);
            // Another institute's mentor sees nothing of KINI.
            var m3 = MentorApi(h, MentorUser(9003, 2));
            Assert.Empty(Data<List<MentorInterviewStudentDto>>(await m3.Students(default)));
            Assert.Equal(404, Assert.IsType<ObjectResult>(await m3.Report(s501.Id, default)).StatusCode);
            // A student token can't use mentor routes.
            Assert.Equal(403, Assert.IsType<ObjectResult>(await MentorApi(h, StudentUser(501, 1)).Students(default)).StatusCode);
        }
    }
}
