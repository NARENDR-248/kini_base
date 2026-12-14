using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.StudentAssessment;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Assessments;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Phase 7J: protected exam attempts.</summary>
    public class ExamAttemptTests
    {
        private sealed class Clock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private sealed class Env
        {
            private readonly DbContextOptions<ApplicationDbContext> _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            public readonly Clock Clock = new();
            public const int StudentA = 1, StudentB = 2, ExamId = 100;
            public int Q1, Q2, Q1Right, Q1Wrong, Q2Right, Q2Wrong;

            public Env(Action<Assessment>? configure = null)
            {
                using var db = Db();
                db.Courses.Add(new Course { CourseId = 10, OrganizationId = 3, CourseName = "Exam Course" });
                db.Batches.Add(new Batch { BatchId = 20, OrganizationId = 3, CourseId = 10, BatchName = "B1", StartDate = Clock.Now.UtcDateTime.AddDays(-1), EndDate = Clock.Now.UtcDateTime.AddDays(30) });
                db.Students.AddRange(
                    new Student { StudentId = StudentA, OrganizationId = 3, FirstName = "A", LastName = "S", Email = "a@kini-test.test", Phone = "", CourseId = 10, BatchId = 20, Status = "Active", PasswordHash = "" },
                    new Student { StudentId = StudentB, OrganizationId = 3, FirstName = "B", LastName = "S", Email = "b@kini-test.test", Phone = "", CourseId = 10, BatchId = 20, Status = "Active", PasswordHash = "" });
                var exam = new Assessment
                {
                    AssessmentId = ExamId, Title = "Exam", CourseId = 10, BatchId = 20, TotalMarks = 20, PassingMarks = 10, DurationMinutes = 30,
                    StartDate = Clock.Now.UtcDateTime.AddHours(-1), EndDate = Clock.Now.UtcDateTime.AddHours(5), Status = "Published",
                };
                configure?.Invoke(exam);
                db.Assessments.Add(exam);
                var q1 = new AssessmentQuestion { AssessmentId = ExamId, QuestionText = "Q1", Marks = 10, OrderNo = 1 };
                var q2 = new AssessmentQuestion { AssessmentId = ExamId, QuestionText = "Q2", Marks = 10, OrderNo = 2 };
                db.AssessmentQuestions.AddRange(q1, q2);
                db.SaveChanges();
                var o = new[]
                {
                    new AssessmentOption { QuestionId = q1.QuestionId, OptionText = "right", IsCorrect = true },
                    new AssessmentOption { QuestionId = q1.QuestionId, OptionText = "wrong" },
                    new AssessmentOption { QuestionId = q2.QuestionId, OptionText = "right", IsCorrect = true },
                    new AssessmentOption { QuestionId = q2.QuestionId, OptionText = "wrong" },
                };
                db.AssessmentOptions.AddRange(o);
                db.SaveChanges();
                (Q1, Q2, Q1Right, Q1Wrong, Q2Right, Q2Wrong) = (q1.QuestionId, q2.QuestionId, o[0].OptionId, o[1].OptionId, o[2].OptionId, o[3].OptionId);
            }

            public ApplicationDbContext Db() => new(_options);
            public ExamAttemptService Svc(ApplicationDbContext db) => new(db, Options.Create(new ExamSecurityOptions { GraceSeconds = 30 }), Clock);
            public T Run<T>(Func<ExamAttemptService, Task<T>> f) { using var db = Db(); return f(Svc(db)).GetAwaiter().GetResult(); }
            public StudentAssessment Attempt(int id) { using var db = Db(); return db.StudentAssessments.AsNoTracking().Single(a => a.StudentAssessmentId == id); }
        }

        [Fact]
        public void Start_sets_a_server_deadline_and_resuming_returns_the_same_attempt()
        {
            var env = new Env();
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, "sid-1"));
            var a = env.Attempt(id);
            Assert.Equal(env.Clock.Now.UtcDateTime.AddMinutes(30), a.DeadlineAt);
            Assert.Equal((byte?)1, a.ActiveMarker);
            Assert.Equal(id, env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, "sid-1")));
        }

        [Fact]
        public void Autosaved_answers_come_back_after_a_refresh_and_are_graded()
        {
            var env = new Env();
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, "sid-1"));
            env.Run(s => s.SaveAnswerAsync(Env.StudentA, id, env.Q1, env.Q1Right, "sid-1"));
            env.Run(s => s.SaveAnswerAsync(Env.StudentA, id, env.Q2, env.Q2Wrong, "sid-1"));
            env.Run(s => s.SaveAnswerAsync(Env.StudentA, id, env.Q2, env.Q2Right, "sid-1"));   // changed mind: one row per question
            var loaded = env.Run(s => s.LoadAsync(Env.StudentA, id, "sid-1"))!;
            Assert.Equal(2, loaded.SavedAnswers.Count);
            Assert.Equal(env.Q2Right, loaded.SavedAnswers.Single(x => x.QuestionId == env.Q2).SelectedOptionId);
            var result = env.Run(s => s.SubmitAsync(Env.StudentA, new SubmitAssessmentDto { StudentAssessmentId = id }, "sid-1"));
            Assert.Equal(20, result.Score);
            Assert.Equal("Pass", result.Result);
            Assert.False(result.WasAutoSubmitted);
        }

        [Fact]
        public void Second_submit_is_refused()
        {
            var env = new Env();
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null));
            env.Run(s => s.SubmitAsync(Env.StudentA, new SubmitAssessmentDto { StudentAssessmentId = id, Answers = new() { new StudentAnswerDto { QuestionId = env.Q1, SelectedOptionId = env.Q1Right } } }, null));
            var ex = Assert.Throws<InvalidOperationException>(() => env.Run(s => s.SubmitAsync(Env.StudentA, new SubmitAssessmentDto { StudentAssessmentId = id }, null)));
            Assert.Contains("already been submitted", ex.Message);
            Assert.Null(env.Attempt(id).ActiveMarker);
        }

        [Fact]
        public void Answers_sent_after_the_deadline_are_ignored_and_only_saved_ones_count()
        {
            var env = new Env();
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null));
            env.Run(s => s.SaveAnswerAsync(Env.StudentA, id, env.Q1, env.Q1Right, null));
            env.Clock.Now = env.Clock.Now.AddMinutes(45);   // well past deadline + grace
            Assert.Throws<InvalidOperationException>(() => env.Run(s => s.SaveAnswerAsync(Env.StudentA, id, env.Q2, env.Q2Right, null)));
            var result = env.Run(s => s.SubmitAsync(Env.StudentA, new SubmitAssessmentDto { StudentAssessmentId = id, Answers = new() { new StudentAnswerDto { QuestionId = env.Q2, SelectedOptionId = env.Q2Right } } }, null));
            Assert.Equal(10, result.Score);           // only Q1, saved in time
            Assert.True(result.WasAutoSubmitted);
            Assert.Equal("Timer", env.Attempt(id).SubmittedBy);
            using var db = env.Db();
            Assert.Contains(db.AssessmentAttemptEvents, e => e.StudentAssessmentId == id && e.Type == AssessmentEventTypes.LateAnswersIgnored);
        }

        [Fact]
        public void Answers_within_the_network_grace_still_count()
        {
            var env = new Env();
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null));
            env.Clock.Now = env.Clock.Now.AddMinutes(30).AddSeconds(20);
            var result = env.Run(s => s.SubmitAsync(Env.StudentA, new SubmitAssessmentDto { StudentAssessmentId = id, Answers = new() { new StudentAnswerDto { QuestionId = env.Q1, SelectedOptionId = env.Q1Right } } }, null));
            Assert.Equal(10, result.Score);
            Assert.False(result.WasAutoSubmitted);
        }

        [Fact]
        public void Timer_submits_abandoned_attempts_with_their_saved_answers()
        {
            var env = new Env();
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null));
            env.Run(s => s.SaveAnswerAsync(Env.StudentA, id, env.Q1, env.Q1Right, null));
            Assert.Equal(0, env.Run(s => s.SubmitExpiredAsync()));
            env.Clock.Now = env.Clock.Now.AddMinutes(31);
            Assert.Equal(1, env.Run(s => s.SubmitExpiredAsync()));
            var a = env.Attempt(id);
            Assert.Equal("Submitted", a.Status);
            Assert.Equal("Timer", a.SubmittedBy);
            Assert.Equal(10, a.Score);                // not zero any more
        }

        [Fact]
        public void Another_students_attempt_is_off_limits()
        {
            var env = new Env();
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null));
            Assert.Null(env.Run(s => s.LoadAsync(Env.StudentB, id, null)));
            Assert.Throws<UnauthorizedAccessException>(() => env.Run(s => s.SaveAnswerAsync(Env.StudentB, id, env.Q1, env.Q1Right, null)));
            Assert.Throws<UnauthorizedAccessException>(() => env.Run(s => s.SubmitAsync(Env.StudentB, new SubmitAssessmentDto { StudentAssessmentId = id }, null)));
            Assert.Throws<UnauthorizedAccessException>(() => env.Run(s => s.RecordEventsAsync(Env.StudentB, id, new() { new ExamEventInput { Type = "TabHidden" } }, null)));
        }

        [Fact]
        public void Max_attempts_is_enforced_and_unset_keeps_unlimited_retakes()
        {
            var limited = new Env(a => a.MaxAttempts = 1);
            var id = limited.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null));
            limited.Run(s => s.SubmitAsync(Env.StudentA, new SubmitAssessmentDto { StudentAssessmentId = id }, null));   // 0 marks: Fail
            var ex = Assert.Throws<InvalidOperationException>(() => limited.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null)));
            Assert.Contains("all 1 attempt", ex.Message);

            var open = new Env();
            for (var i = 0; i < 3; i++)
            {
                var a = open.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null));
                open.Run(s => s.SubmitAsync(Env.StudentA, new SubmitAssessmentDto { StudentAssessmentId = a }, null));
                Assert.Equal(i + 1, open.Attempt(a).AttemptNo);
            }
        }

        [Fact]
        public void Passed_exam_cannot_be_retaken()
        {
            var env = new Env();
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null));
            env.Run(s => s.SubmitAsync(Env.StudentA, new SubmitAssessmentDto { StudentAssessmentId = id, Answers = new() { new StudentAnswerDto { QuestionId = env.Q1, SelectedOptionId = env.Q1Right } } }, null));
            Assert.Throws<InvalidOperationException>(() => env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null)));
        }

        [Fact]
        public void Browser_events_are_recorded_and_reaching_the_threshold_only_asks_for_review()
        {
            var env = new Env(a => a.SuspiciousThreshold = 3);
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null));
            var r = env.Run(s => s.RecordEventsAsync(Env.StudentA, id, new()
            {
                new ExamEventInput { Type = "TabHidden", Count = 2 },
                new ExamEventInput { Type = "FullscreenEnter" },        // not suspicious
                new ExamEventInput { Type = "MadeUpEvent" },             // ignored
            }, null));
            Assert.Equal(2, r.Accepted);
            Assert.Equal(2, r.SuspiciousEvents);
            Assert.Equal("None", env.Attempt(id).ReviewStatus);
            r = env.Run(s => s.RecordEventsAsync(Env.StudentA, id, new() { new ExamEventInput { Type = "Paste" } }, null));
            Assert.Equal("NeedsReview", env.Attempt(id).ReviewStatus);
            Assert.False(r.AutoSubmitted);
            Assert.Equal("InProgress", env.Attempt(id).Status);   // never penalised automatically unless configured
        }

        [Fact]
        public void Configured_violation_limit_submits_the_attempt()
        {
            var env = new Env(a => a.AutoSubmitAfterViolations = 2);
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null));
            var r = env.Run(s => s.RecordEventsAsync(Env.StudentA, id, new() { new ExamEventInput { Type = "TabHidden", Count = 2 } }, null));
            Assert.True(r.AutoSubmitted);
            Assert.Equal("Violations", env.Attempt(id).SubmittedBy);
        }

        [Fact]
        public void Continuing_from_another_sign_in_is_recorded_as_a_device_change()
        {
            var env = new Env();
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, "sid-1"));
            env.Run(s => s.LoadAsync(Env.StudentA, id, "sid-2"));
            using var db = env.Db();
            Assert.Contains(db.AssessmentAttemptEvents, e => e.StudentAssessmentId == id && e.Type == AssessmentEventTypes.DeviceChanged);
            Assert.Equal("sid-2", env.Attempt(id).SessionId);
        }

        [Fact]
        public void Shuffled_order_is_stable_for_one_attempt()
        {
            var env = new Env(a => { a.ShuffleQuestions = true; a.ShuffleOptions = true; });
            var id = env.Run(s => s.StartAsync(Env.StudentA, Env.ExamId, null));
            var first = env.Run(s => s.LoadAsync(Env.StudentA, id, null))!;
            var again = env.Run(s => s.LoadAsync(Env.StudentA, id, null))!;
            Assert.Equal(first.Questions.Select(q => q.QuestionId), again.Questions.Select(q => q.QuestionId));
            Assert.Equal(first.Questions.SelectMany(q => q.Options).Select(o => o.OptionId), again.Questions.SelectMany(q => q.Options).Select(o => o.OptionId));
        }
    }
}
