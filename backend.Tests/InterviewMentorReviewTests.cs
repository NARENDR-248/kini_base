using System.Security.Claims;
using System.Text.Json;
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
    /// AI Interview Coach, Phase 8: mentor reviews. Org 1: batch 100 (mentor 1), batch 101 (mentor 2).
    /// Student 501 in batch 100 (mentor 1); 502 in batch 101 with Student.MentorId = 1 (so mentors 1 and 2); 503 in batch 101 (mentor 2).
    /// 601 is in org 2 with mentor 3. Mentor users: 9001, 9002, 9003.
    /// </summary>
    public class InterviewMentorReviewTests
    {
        private static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
        private const string Role = "React Developer";
        private const string Secret = "Private note: talk to 501 about time management.";

        private static TestHarness Harness()
        {
            var h = new TestHarness();
            using var db = h.FreshContext();
            db.Batches.Add(new Batch { BatchId = 101, OrganizationId = 1, CourseId = 10, BatchName = "B2", MentorId = 2, Capacity = 30, Status = BatchStatus.Active });
            Student S(int id, int org, int batch, int? mentor = null) => new()
            {
                StudentId = id, OrganizationId = org, FirstName = $"S{id}", LastName = "Test", Email = $"s{id}@test", Phone = "9",
                CourseId = org == 1 ? 10 : 20, BatchId = batch, MentorId = mentor, PasswordHash = "x",
            };
            db.Students.AddRange(S(501, 1, 100), S(502, 1, 101, mentor: 1), S(503, 1, 101), S(601, 2, 200));
            Employee E(int id, int org, int user) => new() { EmployeeId = id, OrganizationId = org, UserId = user, FirstName = $"E{id}", Email = $"e{id}@test" };
            db.Employees.AddRange(E(11, 1, 9001), E(12, 1, 9002), E(13, 2, 9003));
            db.Mentors.AddRange(
                new Mentor { MentorId = 1, OrganizationId = 1, EmployeeId = 11, FirstName = "Asha", LastName = "Rao", Email = "m1@test" },
                new Mentor { MentorId = 2, OrganizationId = 1, EmployeeId = 12, FirstName = "Ben", LastName = "Lee", Email = "m2@test" },
                new Mentor { MentorId = 3, OrganizationId = 2, EmployeeId = 13, FirstName = "Cy", LastName = "Do", Email = "m3@test" });
            var rubric = InterviewSessionService.Write(new InterviewRubric
            {
                MinWords = 5, IdealWords = 20,
                Concepts = new() { new() { Name = "dependency array", Keywords = new() { "dependency array" }, Weight = 1 }, new() { Name = "cleanup", Keywords = new() { "cleanup" }, Weight = 1 } },
            });
            for (var id = 1; id <= 3; id++)
            {
                db.InterviewQuestionBank.Add(new InterviewQuestionBank
                {
                    InterviewQuestionBankId = id, Mode = InterviewModes.Technical, Difficulty = InterviewDifficulties.Beginner,
                    Technology = "React Hooks", Category = InterviewCategories.Fundamentals,
                    JobRolesJson = InterviewSessionService.Write(new List<string> { Role }), QuestionText = $"Question {id}",
                    ExpectedConceptsJson = "[]", RubricJson = rubric, IsActive = true, CreatedAt = Now, UpdatedAt = Now,
                });
            }
            db.SaveChanges();
            return h;
        }

        private static InterviewSessionService Sessions(TestHarness h, DateTime? at = null) => new(h.FreshContext(), new InterviewScoringService(), () => at ?? Now, new Random(4));
        private static InterviewMentorService Mentoring(TestHarness h) => new(h.FreshContext(), Sessions(h), () => Now);

        private static async Task<int> Completed(TestHarness h, int student, int org, string answer, DateTime? at = null)
        {
            var me = new InterviewStudent(student, org);
            var s = await Sessions(h, at).StartAsync(me, new StartInterviewInput { Mode = "Technical", JobRole = Role, Difficulty = "Beginner", QuestionCount = 3 });
            var q = s.CurrentQuestion;
            while (q != null)
            {
                q = (await Sessions(h, at).SubmitAnswerAsync(me, s.Id, new SubmitInterviewAnswerInput { QuestionId = q.Id, Answer = answer })).NextQuestion;
            }
            await Sessions(h, at).CompleteAsync(me, s.Id);
            return s.Id;
        }

        private static ClaimsPrincipal User(string role, params (string Type, string Value)[] claims) =>
            new(new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)).Append(new Claim(ClaimTypes.Role, role)), "test"));
        private static ClaimsPrincipal MentorUser(int userId, int org) => User("Mentor", (ClaimTypes.NameIdentifier, userId.ToString()), ("OrganizationId", org.ToString()));
        private static ClaimsPrincipal StudentUser(int studentId, int org) => User("Student", ("StudentId", studentId.ToString()), ("OrganizationId", org.ToString()), (ClaimTypes.NameIdentifier, "77"));

        private static T WithUser<T>(T controller, ClaimsPrincipal user) where T : ControllerBase
        {
            controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } };
            return controller;
        }

        private static MentorInterviewController MentorApi(TestHarness h, ClaimsPrincipal user) =>
            WithUser(new MentorInterviewController(new InterviewAccessGuard(h.FreshContext()), Sessions(h), Mentoring(h)), user);
        private static InterviewController StudentApi(TestHarness h, ClaimsPrincipal user) =>
            WithUser(new InterviewController(new InterviewAccessGuard(h.FreshContext()), Sessions(h), Mentoring(h)), user);

        private static T Data<T>(IActionResult result)
        {
            var value = Assert.IsAssignableFrom<ObjectResult>(result).Value!;
            return (T)value.GetType().GetProperty("data")!.GetValue(value)!;
        }
        private static int Status(IActionResult result) => Assert.IsAssignableFrom<ObjectResult>(result).StatusCode ?? 200;

        private static SaveMentorInterviewReviewInput Review(string? comment = Secret, bool reviewed = true, string? mode = "hr", string? difficulty = "intermediate", string? topic = "Explaining trade-offs") =>
            new() { Comment = comment, IsReviewed = reviewed, RecommendedMode = mode, RecommendedDifficulty = difficulty, RecommendedTopic = topic };

        // ── Saving and reading a review ────────────────────────────────────────────────────────────

        [Fact]
        public async Task A_mentor_reviews_an_assigned_students_interview_and_the_review_is_stored_once_and_updated()
        {
            using var h = Harness();
            var session = await Completed(h, 501, 1, "The dependency array controls re-runs.");
            var m1 = MentorApi(h, MentorUser(9001, 1));

            var empty = Data<MentorInterviewReviewDto>(await m1.GetReview(session, default));
            Assert.False(empty.IsReviewed);
            Assert.Equal((501, "S501 Test"), (empty.StudentId, empty.StudentName));
            Assert.Null(empty.Comment);
            Assert.Equal(1, Data<List<MentorInterviewStudentDto>>(await m1.Students(default)).Single(s => s.StudentId == 501).AwaitingReview);

            var saved = Data<MentorInterviewReviewDto>(await m1.SaveReview(session, Review("  " + Secret + "  "), default));
            Assert.Equal(Secret, saved.Comment);   // trimmed
            Assert.True(saved.IsReviewed);
            Assert.Equal(("HR", "Intermediate", "Explaining trade-offs"), (saved.RecommendedMode, saved.RecommendedDifficulty, saved.RecommendedTopic));
            Assert.Equal(Now, saved.UpdatedAt);

            var reread = Data<MentorInterviewReviewDto>(await MentorApi(h, MentorUser(9001, 1)).GetReview(session, default));
            Assert.Equal(Secret, reread.Comment);
            Assert.Equal(0, Data<List<MentorInterviewStudentDto>>(await m1.Students(default)).Single(s => s.StudentId == 501).AwaitingReview);
            var page = Data<MentorSessionsPageDto>(await m1.StudentSessions(501, 1, 10, default));
            Assert.True(page.Items.Single().ReviewedByMe);
            Assert.True(page.Items.Single().HasMyComment);
            Assert.True(page.Items.Single().HasMyRecommendation);

            // Saving again updates the same row; clearing the mode clears the whole recommendation.
            var updated = Data<MentorInterviewReviewDto>(await m1.SaveReview(session, Review(comment: "", reviewed: false, mode: null, difficulty: null, topic: null), default));
            Assert.Null(updated.Comment);
            Assert.False(updated.IsReviewed);
            Assert.Null(updated.RecommendedMode);
            using var db = h.FreshContext();
            Assert.Equal(1, await db.InterviewMentorReviews.CountAsync());
        }

        [Fact]
        public async Task Reviews_are_validated_and_need_a_finished_interview()
        {
            using var h = Harness();
            var done = await Completed(h, 501, 1, "The dependency array controls re-runs.");
            var m1 = MentorApi(h, MentorUser(9001, 1));

            var bad = await m1.SaveReview(done, Review(comment: new string('x', 4001), mode: "Chat", difficulty: "Expert"), default);
            Assert.Equal(400, Status(bad));
            var errors = (IReadOnlyDictionary<string, string>)Assert.IsAssignableFrom<ObjectResult>(bad).Value!.GetType().GetProperty("errors")!.GetValue(Assert.IsAssignableFrom<ObjectResult>(bad).Value)!;
            Assert.True(errors.ContainsKey("comment"));
            Assert.True(errors.ContainsKey("recommendedMode"));
            Assert.True(errors.ContainsKey("recommendedDifficulty"));
            var topicOnly = await m1.SaveReview(done, Review(mode: null, difficulty: null, topic: "Closures"), default);
            Assert.Equal(400, Status(topicOnly));
            Assert.Equal(400, Status(await m1.SaveReview(done, Review(topic: new string('t', 121)), default)));
            Assert.Equal(400, Status(await m1.SaveReview(done, null!, default)));

            // An interview still in progress can't be reviewed yet.
            var open = await Sessions(h).StartAsync(new InterviewStudent(501, 1), new StartInterviewInput { Mode = "Technical", JobRole = Role, Difficulty = "Beginner", QuestionCount = 3 });
            Assert.Equal(409, Status(await m1.SaveReview(open.Id, Review(), default)));
            using var db = h.FreshContext();
            Assert.Equal(0, await db.InterviewMentorReviews.CountAsync());
        }

        // ── Assignment and tenant checks on every request ─────────────────────────────────────────

        [Fact]
        public async Task Only_mentors_assigned_to_the_student_can_read_or_write_reviews()
        {
            using var h = Harness();
            var s501 = await Completed(h, 501, 1, "The dependency array controls re-runs.");
            var s601 = await Completed(h, 601, 2, "The dependency array controls re-runs.");
            await MentorApi(h, MentorUser(9001, 1)).SaveReview(s501, Review(), default);

            var m2 = MentorApi(h, MentorUser(9002, 1));   // same institute, not 501's mentor
            Assert.Equal(404, Status(await m2.GetReview(s501, default)));
            Assert.Equal(404, Status(await m2.SaveReview(s501, Review("hijack"), default)));
            Assert.Equal(403, Status(await m2.StudentProgress(501, 20, default)));
            Assert.Equal(403, Status(await m2.StudentSessions(501, 1, 10, default)));

            var m3 = MentorApi(h, MentorUser(9003, 2));   // another institute
            Assert.Equal(404, Status(await m3.GetReview(s501, default)));
            Assert.Equal(404, Status(await m3.SaveReview(s501, Review(), default)));
            Assert.Equal(404, Status(await MentorApi(h, MentorUser(9001, 1)).SaveReview(s601, Review(), default)));   // KINI mentor, other institute's interview

            // A student token can't use any mentor action.
            var student = MentorApi(h, StudentUser(501, 1));
            Assert.Equal(403, Status(await student.SaveReview(s501, Review(), default)));
            Assert.Equal(403, Status(await student.GetReview(s501, default)));
            Assert.Equal(403, Status(await student.StudentProgress(501, 20, default)));

            using var db = h.FreshContext();
            var stored = await db.InterviewMentorReviews.SingleAsync();
            Assert.Equal(1, stored.MentorId);
            Assert.Equal(Secret, stored.Comment);
        }

        [Fact]
        public async Task Two_mentors_of_one_student_each_keep_their_own_private_review()
        {
            using var h = Harness();
            var s502 = await Completed(h, 502, 1, "The dependency array controls re-runs.");   // mentors 1 (direct) and 2 (batch)
            await MentorApi(h, MentorUser(9001, 1)).SaveReview(s502, Review(Secret), default);
            var m2 = MentorApi(h, MentorUser(9002, 1));

            var mine = Data<MentorInterviewReviewDto>(await m2.GetReview(s502, default));
            Assert.Null(mine.Comment);                 // mentor 2 doesn't see mentor 1's comment
            Assert.False(mine.IsReviewed);
            await m2.SaveReview(s502, Review("Mentor 2 note", reviewed: false, mode: null, difficulty: null, topic: null), default);
            Assert.Equal(Secret, Data<MentorInterviewReviewDto>(await MentorApi(h, MentorUser(9001, 1)).GetReview(s502, default)).Comment);
            using var db = h.FreshContext();
            Assert.Equal(2, await db.InterviewMentorReviews.CountAsync());
        }

        // ── What the student sees ──────────────────────────────────────────────────────────────────

        [Fact]
        public async Task The_student_sees_the_reviewed_mark_and_the_recommendation_but_never_the_comment()
        {
            using var h = Harness();
            var s501 = await Completed(h, 501, 1, "The dependency array controls re-runs.");
            await MentorApi(h, MentorUser(9001, 1)).SaveReview(s501, Review(), default);

            var report = Data<InterviewReportDto>(await StudentApi(h, StudentUser(501, 1)).Report(s501, default));
            var feedback = Assert.Single(report.MentorFeedback);
            Assert.Equal("Asha Rao", feedback.MentorName);
            Assert.True(feedback.IsReviewed);
            Assert.Equal("HR", feedback.RecommendedMode);
            Assert.DoesNotContain(Secret, JsonSerializer.Serialize(report));

            var recs = Data<List<InterviewMentorFeedbackDto>>(await StudentApi(h, StudentUser(501, 1)).Recommendations(default));
            Assert.Equal(s501, Assert.Single(recs).SessionId);
            Assert.DoesNotContain(Secret, JsonSerializer.Serialize(recs));
            Assert.Empty(Data<List<InterviewMentorFeedbackDto>>(await StudentApi(h, StudentUser(503, 1)).Recommendations(default)));

            // A mentor's own comment-only draft (not reviewed, no recommendation) is not shown to the student at all.
            await MentorApi(h, MentorUser(9001, 1)).SaveReview(s501, Review(reviewed: false, mode: null, difficulty: null, topic: null), default);
            Assert.Empty(Data<InterviewReportDto>(await StudentApi(h, StudentUser(501, 1)).Report(s501, default)).MentorFeedback);
            Assert.Empty(Data<List<InterviewMentorFeedbackDto>>(await StudentApi(h, StudentUser(501, 1)).Recommendations(default)));
        }

        // ── Tracking improvement ───────────────────────────────────────────────────────────────────

        [Fact]
        public async Task Mentors_see_each_students_trend_and_progress()
        {
            using var h = Harness();
            await Completed(h, 501, 1, "It is about effects.", Now.AddDays(-2));
            await Completed(h, 501, 1, "The dependency array controls re-runs and the cleanup runs on unmount.", Now.AddDays(-1));
            var m1 = MentorApi(h, MentorUser(9001, 1));

            var row = Data<List<MentorInterviewStudentDto>>(await m1.Students(default)).Single(s => s.StudentId == 501);
            Assert.Equal(2, row.Completed);
            Assert.True(row.ScoreChange > 0);
            Assert.Equal(2, row.AwaitingReview);

            var progress = Data<InterviewProgressReportDto>(await m1.StudentProgress(501, 20, default));
            Assert.Equal(2, progress.TotalCompleted);
            Assert.Equal(row.ScoreChange, progress.Sessions[1].OverallScore - progress.Sessions[0].OverallScore);
            Assert.Null(Data<List<MentorInterviewStudentDto>>(await m1.Students(default)).Single(s => s.StudentId == 502).ScoreChange);
        }
    }
}
