using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.StudentAssessment;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Assessments;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// The student result (submit response and GET result) carries every figure the result page shows:
    /// score out of total marks, correct / wrong / answered / skipped, and the pass mark.
    /// </summary>
    public class AssessmentResultCountsTests
    {
        private const int Student = 1, OtherStudent = 2, Exam = 100;

        private sealed class Env
        {
            private readonly DbContextOptions<ApplicationDbContext> _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            public readonly List<(int Question, int Right, int Wrong)> Questions = new();

            public Env(int[] marks, int passingMarks)
            {
                using var db = Db();
                var now = DateTime.UtcNow;
                db.Courses.Add(new Course { CourseId = 10, OrganizationId = 3, CourseName = "Course" });
                db.Batches.Add(new Batch { BatchId = 20, OrganizationId = 3, CourseId = 10, BatchName = "B1", StartDate = now.AddDays(-1), EndDate = now.AddDays(30) });
                foreach (var id in new[] { Student, OtherStudent })
                    db.Students.Add(new Student { StudentId = id, OrganizationId = 3, FirstName = "S", LastName = id.ToString(), Email = $"s{id}@kini-test.test", Phone = "", CourseId = 10, BatchId = 20, Status = "Active", PasswordHash = "" });
                db.Assessments.Add(new Assessment
                {
                    AssessmentId = Exam, Title = "Exam", CourseId = 10, BatchId = 20, TotalMarks = marks.Sum(), PassingMarks = passingMarks,
                    DurationMinutes = 30, StartDate = now.AddHours(-1), EndDate = now.AddHours(5), Status = "Published",
                });
                db.SaveChanges();
                var order = 1;
                foreach (var mark in marks)
                {
                    var question = new AssessmentQuestion { AssessmentId = Exam, QuestionText = "Q" + order, Marks = mark, OrderNo = order++ };
                    db.AssessmentQuestions.Add(question);
                    db.SaveChanges();
                    var right = new AssessmentOption { QuestionId = question.QuestionId, OptionText = "right", IsCorrect = true };
                    var wrong = new AssessmentOption { QuestionId = question.QuestionId, OptionText = "wrong" };
                    db.AssessmentOptions.AddRange(right, wrong);
                    db.SaveChanges();
                    Questions.Add((question.QuestionId, right.OptionId, wrong.OptionId));
                }
            }

            public ApplicationDbContext Db() => new(_options);

            public T Run<T>(Func<ExamAttemptService, Task<T>> f)
            {
                using var db = Db();
                return f(new ExamAttemptService(db)).GetAwaiter().GetResult();
            }

            public AssessmentResultDto? Result(int studentId, int attemptId)
            {
                using var db = Db();
                var tenant = new Mock<ITenantContext>();
                tenant.SetupGet(t => t.OrganizationId).Returns(3);
                return new StudentAssessmentService(new StudentAssessmentRepository(db, tenant.Object), new ExamAttemptService(db))
                    .GetResultAsync(studentId, attemptId).GetAwaiter().GetResult();
            }

            /// <summary>One letter per question: C correct, W wrong, S skipped.</summary>
            public (int AttemptId, AssessmentResultDto Submitted) Take(string pattern)
            {
                var id = Run(s => s.StartAsync(Student, Exam, null));
                var answers = new List<StudentAnswerDto>();
                for (var i = 0; i < pattern.Length; i++)
                    if (pattern[i] != 'S')
                        answers.Add(new StudentAnswerDto { QuestionId = Questions[i].Question, SelectedOptionId = pattern[i] == 'C' ? Questions[i].Right : Questions[i].Wrong });
                return (id, Run(s => s.SubmitAsync(Student, new SubmitAssessmentDto { StudentAssessmentId = id, Answers = answers }, null)));
            }
        }

        private static void AssertResult(AssessmentResultDto r, decimal score, int totalMarks, decimal percentage, string result, int correct, int wrong, int answered, int skipped, int passingMarks)
        {
            Assert.Equal(score, r.Score);
            Assert.Equal(totalMarks, r.TotalMarks);
            Assert.Equal(percentage, r.Percentage);
            Assert.Equal(result, r.Result);
            Assert.Equal(correct, r.CorrectAnswers);
            Assert.Equal(wrong, r.WrongAnswers);
            Assert.Equal(answered, r.AnsweredCount);
            Assert.Equal(skipped, r.SkippedCount);
            Assert.Equal(passingMarks, r.PassingMarks);
            Assert.Equal(correct + wrong + skipped, r.TotalQuestions);
        }

        // Five questions, five marks each, pass at 70% (18 of 25 marks).
        [Theory]
        [InlineData("CCCCC", 25, 100, "Pass", 5, 0, 5, 0)]
        [InlineData("WWWWW", 0, 0, "Fail", 0, 5, 5, 0)]
        [InlineData("CCCCW", 20, 80, "Pass", 4, 1, 5, 0)]
        [InlineData("CCCWS", 15, 60, "Fail", 3, 1, 4, 1)]
        [InlineData("SSSSS", 0, 0, "Fail", 0, 0, 0, 5)]
        public void Submit_and_result_report_the_same_complete_figures(string pattern, int score, int percentage, string result, int correct, int wrong, int answered, int skipped)
        {
            var env = new Env(new[] { 5, 5, 5, 5, 5 }, passingMarks: 18);

            var (attemptId, submitted) = env.Take(pattern);

            AssertResult(submitted, score, 25, percentage, result, correct, wrong, answered, skipped, 18);
            AssertResult(env.Result(Student, attemptId)!, score, 25, percentage, result, correct, wrong, answered, skipped, 18);
        }

        [Fact]
        public void Questions_with_different_marks_score_by_marks_not_by_count()
        {
            var env = new Env(new[] { 1, 2, 3, 4, 10 }, passingMarks: 14);

            var (attemptId, submitted) = env.Take("CWCWC");

            AssertResult(submitted, 14, 20, 70, "Pass", 3, 2, 5, 0, 14);
            AssertResult(env.Result(Student, attemptId)!, 14, 20, 70, "Pass", 3, 2, 5, 0, 14);
        }

        [Fact]
        public void An_answer_cleared_before_submitting_is_skipped_not_wrong()
        {
            var env = new Env(new[] { 5, 5 }, passingMarks: 5);
            var id = env.Run(s => s.StartAsync(Student, Exam, null));
            env.Run(s => s.SaveAnswerAsync(Student, id, env.Questions[0].Question, env.Questions[0].Right, null));
            env.Run(s => s.SaveAnswerAsync(Student, id, env.Questions[1].Question, env.Questions[1].Wrong, null));
            env.Run(s => s.SaveAnswerAsync(Student, id, env.Questions[1].Question, null, null));

            var submitted = env.Run(s => s.SubmitAsync(Student, new SubmitAssessmentDto { StudentAssessmentId = id }, null));

            AssertResult(submitted, 5, 10, 50, "Pass", 1, 0, 1, 1, 5);
            AssertResult(env.Result(Student, id)!, 5, 10, 50, "Pass", 1, 0, 1, 1, 5);
        }

        [Fact]
        public void A_retake_keeps_each_attempts_own_result_and_another_student_cannot_read_it()
        {
            var env = new Env(new[] { 5, 5, 5, 5, 5 }, passingMarks: 18);

            var (first, _) = env.Take("WWWWW");
            var (second, _) = env.Take("CCCCC");

            Assert.NotEqual(first, second);
            AssertResult(env.Result(Student, first)!, 0, 25, 0, "Fail", 0, 5, 5, 0, 18);
            AssertResult(env.Result(Student, second)!, 25, 25, 100, "Pass", 5, 0, 5, 0, 18);
            Assert.Null(env.Result(OtherStudent, second));
        }

        [Fact]
        public void Result_says_when_the_attempt_was_submitted_by_the_timer()
        {
            var env = new Env(new[] { 5, 5 }, passingMarks: 5);
            var (attemptId, _) = env.Take("CC");
            Assert.False(env.Result(Student, attemptId)!.WasAutoSubmitted);

            using (var db = env.Db())
            {
                db.StudentAssessments.Single(a => a.StudentAssessmentId == attemptId).SubmittedBy = "Timer";
                db.SaveChanges();
            }

            Assert.True(env.Result(Student, attemptId)!.WasAutoSubmitted);
        }
    }
}
