using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.StudentAssessment;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Assessments
{
    /// <summary>appsettings "ExamSecurity".</summary>
    public class ExamSecurityOptions
    {
        /// <summary>Network allowance after the deadline. Answers saved later than this are ignored.</summary>
        public int GraceSeconds { get; set; } = 30;
        public int MaxEventsPerAttempt { get; set; } = 2000;
        public int MaxEventsPerRequest { get; set; } = 50;
    }

    public class ExamEventInput
    {
        public string? Type { get; set; }
        public int Count { get; set; } = 1;
        public DateTime? ClientTime { get; set; }
        public string? Detail { get; set; }
    }

    public class SaveAnswerResultDto
    {
        public int QuestionId { get; set; }
        public int? SelectedOptionId { get; set; }
        public DateTime SavedAt { get; set; }
        public int RemainingSeconds { get; set; }
    }

    public class RecordEventsResultDto
    {
        public int Accepted { get; set; }
        public int SuspiciousEvents { get; set; }
        /// <summary>True when the configured violation limit was reached and the attempt was submitted.</summary>
        public bool AutoSubmitted { get; set; }
    }

    public interface IExamAttemptService
    {
        Task<int> StartAsync(int studentId, int assessmentId, string? sessionId, CancellationToken ct = default);
        Task<StudentAssessmentDto?> LoadAsync(int studentId, int attemptId, string? sessionId, CancellationToken ct = default);
        Task<SaveAnswerResultDto> SaveAnswerAsync(int studentId, int attemptId, int questionId, int? optionId, string? sessionId, CancellationToken ct = default);
        Task<AssessmentResultDto> SubmitAsync(int studentId, SubmitAssessmentDto dto, string? sessionId, CancellationToken ct = default);
        Task<RecordEventsResultDto> RecordEventsAsync(int studentId, int attemptId, List<ExamEventInput>? events, string? sessionId, CancellationToken ct = default);
        /// <summary>Submits attempts whose time ran out (grading the answers saved in time). Returns how many.</summary>
        Task<int> SubmitExpiredAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// Phase 7J: the protected exam attempt. The server owns the clock (DeadlineAt is set once at start), answers are
    /// saved as the student goes (so a refresh, a network drop or the timer never loses them), only answers saved
    /// before the deadline (plus a short network grace) are graded, and the database allows one in-progress attempt
    /// per student per exam and one answer per question. Browser activity is recorded for review only.
    /// Every request also passes the Phase 7I single-session check before it gets here.
    /// </summary>
    public class ExamAttemptService : IExamAttemptService
    {
        public const string InProgress = "InProgress";
        public const string Submitted = "Submitted";
        private const string Claimed = "Submitting";

        private readonly ApplicationDbContext _db;
        private readonly ExamSecurityOptions _options;
        private readonly TimeProvider _clock;

        public ExamAttemptService(ApplicationDbContext db, IOptions<ExamSecurityOptions>? options = null, TimeProvider? clock = null)
        {
            _db = db;
            _options = options?.Value ?? new ExamSecurityOptions();
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;
        private bool Relational => _db.Database.IsRelational();
        private TimeSpan Grace => TimeSpan.FromSeconds(_options.GraceSeconds);

        public static DateTime DeadlineOf(StudentAssessment attempt, Assessment assessment)
        {
            if (attempt.DeadlineAt is { } fixedDeadline) return fixedDeadline;
            var byDuration = attempt.StartedAt.AddMinutes(assessment.DurationMinutes);
            return byDuration <= assessment.EndDate ? byDuration : assessment.EndDate;
        }

        private static bool IsInProgress(StudentAssessment a) => string.Equals(a.Status, InProgress, StringComparison.OrdinalIgnoreCase);

        private async Task<int?> OrganizationOfAsync(Assessment assessment, CancellationToken ct) =>
            assessment.Course?.OrganizationId
            ?? await _db.Courses.AsNoTracking().Where(c => c.CourseId == assessment.CourseId).Select(c => (int?)c.OrganizationId).FirstOrDefaultAsync(ct);

        private async Task<(StudentAssessment Attempt, Assessment Assessment)> OwnedAttemptAsync(int studentId, int attemptId, CancellationToken ct)
        {
            var attempt = await _db.StudentAssessments.FirstOrDefaultAsync(a => a.StudentAssessmentId == attemptId, ct)
                ?? throw new ArgumentException("Assessment attempt not found.");
            if (attempt.StudentId != studentId) throw new UnauthorizedAccessException("This attempt belongs to another student.");
            var assessment = await _db.Assessments.Include(a => a.Course).Include(a => a.Batch)
                .FirstOrDefaultAsync(a => a.AssessmentId == attempt.AssessmentId, ct) ?? throw new ArgumentException("Assessment not found.");
            return (attempt, assessment);
        }

        private void AddEvent(StudentAssessment attempt, int? orgId, string type, string? detail = null, int count = 1, DateTime? clientTime = null)
        {
            var suspicious = AssessmentEventTypes.SuspiciousTypes.Contains(type);
            _db.AssessmentAttemptEvents.Add(new AssessmentAttemptEvent
            {
                StudentAssessmentId = attempt.StudentAssessmentId,
                AssessmentId = attempt.AssessmentId,
                StudentId = attempt.StudentId,
                OrganizationId = orgId,
                Type = type,
                Count = count,
                Suspicious = suspicious,
                Detail = detail is { Length: > 200 } ? detail[..200] : detail,
                ClientTime = clientTime,
                OccurredAt = Now,
            });
            attempt.TotalEvents += count;
            if (suspicious) attempt.SuspiciousEvents += count;
        }

        /// <summary>A request from a different Phase 7I session than the one that last used the attempt = another device.</summary>
        private void NoteSession(StudentAssessment attempt, int? orgId, string? sessionId)
        {
            if (string.IsNullOrEmpty(sessionId) || attempt.SessionId == sessionId) return;
            if (attempt.SessionId != null) AddEvent(attempt, orgId, AssessmentEventTypes.DeviceChanged, "Continued from another sign-in");
            attempt.SessionId = sessionId;
        }

        private async Task LockAttemptAsync(int attemptId, CancellationToken ct)
        {
            if (Relational)
                await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT `StudentAssessmentId` FROM `StudentAssessments` WHERE `StudentAssessmentId` = {attemptId} FOR UPDATE", ct);
        }

        // ---------------- Start ----------------

        public async Task<int> StartAsync(int studentId, int assessmentId, string? sessionId, CancellationToken ct = default)
        {
            if (studentId <= 0) throw new ArgumentException("Invalid student.");
            if (assessmentId <= 0) throw new ArgumentException("Invalid assessment.");
            var student = await _db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.StudentId == studentId, ct) ?? throw new ArgumentException("Student not found.");
            var assessment = await _db.Assessments.Include(a => a.Course).FirstOrDefaultAsync(a => a.AssessmentId == assessmentId, ct)
                ?? throw new ArgumentException("Assessment not found.");
            if (assessment.CourseId != student.CourseId) throw new UnauthorizedAccessException("This assessment is not assigned to your course.");
            if (assessment.BatchId != student.BatchId) throw new UnauthorizedAccessException("This assessment is not assigned to your batch.");
            if (!string.Equals(assessment.Status, "Published", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("This assessment is not published.");
            var now = Now;
            if (now < assessment.StartDate) throw new InvalidOperationException("This assessment has not started yet.");
            if (now > assessment.EndDate) throw new InvalidOperationException("This assessment has already ended.");
            var orgId = await OrganizationOfAsync(assessment, ct);

            var attempts = await _db.StudentAssessments.Where(a => a.StudentId == studentId && a.AssessmentId == assessmentId)
                .OrderByDescending(a => a.StartedAt).ThenByDescending(a => a.StudentAssessmentId).ToListAsync(ct);
            var current = attempts.FirstOrDefault(IsInProgress);
            if (current != null)
            {
                if (now > DeadlineOf(current, assessment) + Grace)
                {
                    await FinalizeClaimedAsync(current.StudentAssessmentId, "Timer", ct);
                    throw new InvalidOperationException("The assessment time has expired and the attempt was automatically submitted.");
                }
                AddEvent(current, orgId, AssessmentEventTypes.Resumed);
                NoteSession(current, orgId, sessionId);
                await _db.SaveChangesAsync(ct);
                return current.StudentAssessmentId;
            }

            var latest = attempts.FirstOrDefault();
            if (latest != null && string.Equals(latest.Result, "Pass", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("You have already passed this assessment. Retest is not required.");
            if (latest != null && !string.Equals(latest.Result, "Fail", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unable to start this assessment.");
            if (assessment.MaxAttempts is int max && attempts.Count >= max)
                throw new InvalidOperationException($"You have used all {max} attempt{(max == 1 ? "" : "s")} for this assessment.");

            var byDuration = now.AddMinutes(assessment.DurationMinutes);
            var attempt = new StudentAssessment
            {
                StudentId = studentId,
                AssessmentId = assessmentId,
                StartedAt = now,
                DeadlineAt = byDuration <= assessment.EndDate ? byDuration : assessment.EndDate,
                AttemptNo = attempts.Count + 1,
                ShuffleSeed = Random.Shared.Next(1, int.MaxValue),
                SessionId = sessionId,
                ActiveMarker = 1,
                Status = InProgress,
                Result = "Pending",
            };
            _db.StudentAssessments.Add(attempt);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Another request started this exam at the same moment: the unique index kept just one. Use it.
                _db.Entry(attempt).State = EntityState.Detached;
                var winner = await _db.StudentAssessments.AsNoTracking()
                    .FirstOrDefaultAsync(a => a.StudentId == studentId && a.AssessmentId == assessmentId && a.ActiveMarker == 1, ct)
                    ?? throw new InvalidOperationException("Unable to start this assessment. Please try again.");
                return winner.StudentAssessmentId;
            }
            AddEvent(attempt, orgId, AssessmentEventTypes.Started);
            await _db.SaveChangesAsync(ct);
            return attempt.StudentAssessmentId;
        }

        // ---------------- Load (also after a refresh) ----------------

        private static List<T> Shuffle<T>(IEnumerable<T> items, int seed)
        {
            var list = items.ToList();
            var rng = new Random(seed);
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }

        public async Task<StudentAssessmentDto?> LoadAsync(int studentId, int attemptId, string? sessionId, CancellationToken ct = default)
        {
            if (studentId <= 0 || attemptId <= 0) return null;
            var attempt = await _db.StudentAssessments.FirstOrDefaultAsync(a => a.StudentAssessmentId == attemptId, ct);
            if (attempt == null || attempt.StudentId != studentId) return null;
            var assessment = await _db.Assessments.Include(a => a.Course).Include(a => a.Batch).FirstOrDefaultAsync(a => a.AssessmentId == attempt.AssessmentId, ct);
            if (assessment == null) return null;

            var now = Now;
            var deadline = DeadlineOf(attempt, assessment);
            if (IsInProgress(attempt))
            {
                if (now > deadline + Grace)
                {
                    await FinalizeClaimedAsync(attempt.StudentAssessmentId, "Timer", ct);
                    await _db.Entry(attempt).ReloadAsync(ct);
                }
                else
                {
                    NoteSession(attempt, await OrganizationOfAsync(assessment, ct), sessionId);
                    await _db.SaveChangesAsync(ct);
                }
            }

            var questions = await _db.AssessmentQuestions.AsNoTracking().Include(q => q.Options)
                .Where(q => q.AssessmentId == assessment.AssessmentId).OrderBy(q => q.OrderNo).ThenBy(q => q.QuestionId).ToListAsync(ct);
            var ordered = assessment.ShuffleQuestions ? Shuffle(questions, attempt.ShuffleSeed) : questions;
            var saved = await _db.StudentAssessmentAnswers.AsNoTracking().Where(a => a.StudentAssessmentId == attempt.StudentAssessmentId)
                .Select(a => new SavedAnswerDto { QuestionId = a.QuestionId, SelectedOptionId = a.SelectedOptionId }).ToListAsync(ct);
            var inProgress = IsInProgress(attempt);

            var dto = new StudentAssessmentDto
            {
                StudentAssessmentId = attempt.StudentAssessmentId,
                AssessmentId = assessment.AssessmentId,
                StudentId = attempt.StudentId,
                Title = assessment.Title,
                Description = assessment.Description,
                CourseName = assessment.Course?.CourseName ?? string.Empty,
                BatchName = assessment.Batch?.BatchName ?? string.Empty,
                TotalMarks = assessment.TotalMarks,
                PassingMarks = assessment.PassingMarks,
                DurationMinutes = assessment.DurationMinutes,
                AssessmentType = assessment.AssessmentType,
                StartDate = assessment.StartDate,
                EndDate = assessment.EndDate,
                StartedAt = attempt.StartedAt,
                SubmissionDeadline = inProgress ? deadline : null,
                RemainingSeconds = inProgress ? Math.Max(0, (int)Math.Floor((deadline - now).TotalSeconds)) : 0,
                Status = attempt.Status,
                AttemptNo = attempt.AttemptNo,
                MaxAttempts = assessment.MaxAttempts,
                ServerTime = now,
                SavedAnswers = saved,
                Monitored = true,
            };
            var number = 1;
            foreach (var q in ordered)
            {
                var options = q.Options.OrderBy(o => o.OptionId).ToList();
                if (assessment.ShuffleOptions) options = Shuffle(options, attempt.ShuffleSeed ^ q.QuestionId);
                dto.Questions.Add(new StudentAssessmentQuestionDto
                {
                    QuestionId = q.QuestionId,
                    QuestionText = q.QuestionText,
                    QuestionType = q.QuestionType,
                    Difficulty = q.Difficulty,
                    Marks = q.Marks,
                    OrderNo = number++,
                    // NEVER expose IsCorrect or CorrectAnswer.
                    Options = options.Select(o => new StudentAssessmentOptionDto { OptionId = o.OptionId, OptionText = o.OptionText }).ToList(),
                });
            }
            return dto;
        }

        // ---------------- Autosave one answer ----------------

        public async Task<SaveAnswerResultDto> SaveAnswerAsync(int studentId, int attemptId, int questionId, int? optionId, string? sessionId, CancellationToken ct = default)
        {
            await using var tx = Relational ? await _db.Database.BeginTransactionAsync(ct) : null;
            await LockAttemptAsync(attemptId, ct);   // waits for a submit in progress, which then wins
            var (attempt, assessment) = await OwnedAttemptAsync(studentId, attemptId, ct);
            if (!IsInProgress(attempt)) throw new InvalidOperationException("This assessment has already been submitted.");
            var now = Now;
            var deadline = DeadlineOf(attempt, assessment);
            if (now > deadline + Grace) throw new InvalidOperationException("Time is up. Answers can no longer be changed.");

            var question = await _db.AssessmentQuestions.AsNoTracking().Include(q => q.Options)
                .FirstOrDefaultAsync(q => q.QuestionId == questionId && q.AssessmentId == assessment.AssessmentId, ct)
                ?? throw new ArgumentException("That question is not part of this assessment.");
            if (optionId is int oid && question.Options.All(o => o.OptionId != oid)) throw new ArgumentException("That option does not belong to this question.");

            var row = await _db.StudentAssessmentAnswers.FirstOrDefaultAsync(a => a.StudentAssessmentId == attemptId && a.QuestionId == questionId, ct);
            if (row == null)
                _db.StudentAssessmentAnswers.Add(row = new StudentAssessmentAnswer { StudentAssessmentId = attemptId, QuestionId = questionId });
            row.SelectedOptionId = optionId;
            row.SavedAt = now;
            NoteSession(attempt, await OrganizationOfAsync(assessment, ct), sessionId);
            await _db.SaveChangesAsync(ct);
            if (tx != null) await tx.CommitAsync(ct);
            return new SaveAnswerResultDto { QuestionId = questionId, SelectedOptionId = optionId, SavedAt = now, RemainingSeconds = Math.Max(0, (int)Math.Floor((deadline - now).TotalSeconds)) };
        }

        // ---------------- Final submit ----------------

        public async Task<AssessmentResultDto> SubmitAsync(int studentId, SubmitAssessmentDto dto, string? sessionId, CancellationToken ct = default)
        {
            if (studentId <= 0) throw new ArgumentException("Invalid student.");
            if (dto == null) throw new ArgumentException("Invalid submission.");
            var submitted = dto.Answers ?? new List<StudentAnswerDto>();
            if (submitted.GroupBy(a => a.QuestionId).Any(g => g.Count() > 1)) throw new ArgumentException("Only one answer is allowed per question.");

            await using var tx = Relational ? await _db.Database.BeginTransactionAsync(ct) : null;
            var (attempt, assessment) = await OwnedAttemptAsync(studentId, dto.StudentAssessmentId, ct);
            if (!await ClaimAsync(attempt, ct)) throw new InvalidOperationException("This assessment has already been submitted.");

            var now = Now;
            var deadline = DeadlineOf(attempt, assessment);
            var orgId = await OrganizationOfAsync(assessment, ct);
            var inTime = now <= deadline + Grace;
            var questions = await _db.AssessmentQuestions.AsNoTracking().Include(q => q.Options).Where(q => q.AssessmentId == assessment.AssessmentId).ToListAsync(ct);
            if (questions.Count == 0) throw new InvalidOperationException("This assessment has no questions.");

            if (inTime)
            {
                var byId = questions.ToDictionary(q => q.QuestionId);
                foreach (var a in submitted)
                {
                    if (!byId.TryGetValue(a.QuestionId, out var q)) throw new ArgumentException("One or more submitted questions do not belong to this assessment.");
                    if (q.Options.All(o => o.OptionId != a.SelectedOptionId)) throw new ArgumentException($"Selected option is invalid for question {q.QuestionId}.");
                }
                var rows = await _db.StudentAssessmentAnswers.Where(r => r.StudentAssessmentId == attempt.StudentAssessmentId).ToListAsync(ct);
                foreach (var a in submitted)
                {
                    var row = rows.FirstOrDefault(r => r.QuestionId == a.QuestionId);
                    if (row == null) _db.StudentAssessmentAnswers.Add(new StudentAssessmentAnswer { StudentAssessmentId = attempt.StudentAssessmentId, QuestionId = a.QuestionId, SelectedOptionId = a.SelectedOptionId, SavedAt = now });
                    else { row.SelectedOptionId = a.SelectedOptionId; row.SavedAt = now; }
                }
            }
            else if (submitted.Count > 0)
            {
                AddEvent(attempt, orgId, AssessmentEventTypes.LateAnswersIgnored, $"Submitted {Math.Round((now - deadline).TotalMinutes, 1)} min after the deadline; only answers saved in time count");
            }
            NoteSession(attempt, orgId, sessionId);
            await _db.SaveChangesAsync(ct);

            var result = await GradeAsync(attempt, assessment, questions, inTime ? "Student" : "Timer", orgId, ct);
            if (tx != null) await tx.CommitAsync(ct);
            return result;
        }

        /// <summary>Marks the attempt as being submitted, only if it is still in progress (row lock; the loser gets false).</summary>
        private async Task<bool> ClaimAsync(StudentAssessment attempt, CancellationToken ct)
        {
            if (Relational)
            {
                var claimed = await _db.StudentAssessments
                    .Where(a => a.StudentAssessmentId == attempt.StudentAssessmentId && a.Status == InProgress)
                    .ExecuteUpdateAsync(u => u.SetProperty(a => a.Status, Claimed), ct);
                if (claimed == 0) return false;
                await _db.Entry(attempt).ReloadAsync(ct);
                return true;
            }
            if (!IsInProgress(attempt)) return false;
            attempt.Status = Claimed;
            await _db.SaveChangesAsync(ct);
            return true;
        }

        /// <summary>Grades the answers saved for a claimed attempt and closes it.</summary>
        private async Task<AssessmentResultDto> GradeAsync(StudentAssessment attempt, Assessment assessment, List<AssessmentQuestion> questions, string by, int? orgId, CancellationToken ct)
        {
            var rows = await _db.StudentAssessmentAnswers.Where(r => r.StudentAssessmentId == attempt.StudentAssessmentId).ToListAsync(ct);
            decimal score = 0;
            foreach (var row in rows)
            {
                var q = questions.FirstOrDefault(x => x.QuestionId == row.QuestionId);
                var option = q?.Options.FirstOrDefault(o => o.OptionId == row.SelectedOptionId);
                row.IsCorrect = option?.IsCorrect == true;
                row.MarksAwarded = row.IsCorrect ? q!.Marks : 0;
                score += row.MarksAwarded;
            }
            var total = questions.Sum(q => q.Marks);
            attempt.Score = score;
            attempt.Percentage = total <= 0 ? 0 : Math.Round(score * 100 / total, 2);
            attempt.Result = score >= assessment.PassingMarks ? "Pass" : "Fail";
            attempt.Status = Submitted;
            attempt.SubmittedAt = Now;
            attempt.SubmittedBy = by;
            attempt.ActiveMarker = null;
            AddEvent(attempt, orgId, by == "Student" ? AssessmentEventTypes.Submitted : AssessmentEventTypes.AutoSubmitted, by == "Student" ? null : by == "Timer" ? "Time ran out" : "Violation limit reached");
            await _db.SaveChangesAsync(ct);
            var answered = rows.Count(r => r.SelectedOptionId != null);
            var correct = rows.Count(r => r.IsCorrect);
            return new AssessmentResultDto
            {
                StudentAssessmentId = attempt.StudentAssessmentId,
                Score = attempt.Score,
                Percentage = attempt.Percentage,
                Result = attempt.Result,
                TotalQuestions = questions.Count,
                CorrectAnswers = correct,
                // A cleared answer (no selected option) is skipped, not wrong.
                WrongAnswers = answered - correct,
                AnsweredCount = answered,
                SkippedCount = Math.Max(0, questions.Count - answered),
                TotalMarks = total,
                PassingMarks = assessment.PassingMarks,
                WasAutoSubmitted = by != "Student",
            };
        }

        /// <summary>Claims and grades one attempt in its own transaction (timer, violations, expiry on resume).</summary>
        private async Task<bool> FinalizeClaimedAsync(int attemptId, string by, CancellationToken ct)
        {
            await using var tx = Relational ? await _db.Database.BeginTransactionAsync(ct) : null;
            var attempt = await _db.StudentAssessments.FirstOrDefaultAsync(a => a.StudentAssessmentId == attemptId, ct);
            if (attempt == null || !await ClaimAsync(attempt, ct)) return false;
            var assessment = await _db.Assessments.Include(a => a.Course).FirstAsync(a => a.AssessmentId == attempt.AssessmentId, ct);
            var questions = await _db.AssessmentQuestions.AsNoTracking().Include(q => q.Options).Where(q => q.AssessmentId == assessment.AssessmentId).ToListAsync(ct);
            await GradeAsync(attempt, assessment, questions, by, await OrganizationOfAsync(assessment, ct), ct);
            if (tx != null) await tx.CommitAsync(ct);
            return true;
        }

        public async Task<int> SubmitExpiredAsync(CancellationToken ct = default)
        {
            var cutoff = Now - Grace;
            var due = await (from a in _db.StudentAssessments.AsNoTracking()
                             join x in _db.Assessments.AsNoTracking() on a.AssessmentId equals x.AssessmentId
                             where a.Status == InProgress
                             select new { a.StudentAssessmentId, a.DeadlineAt, a.StartedAt, x.DurationMinutes, x.EndDate })
                .Take(500).ToListAsync(ct);
            var done = 0;
            foreach (var d in due)
            {
                var deadline = d.DeadlineAt ?? Min(d.StartedAt.AddMinutes(d.DurationMinutes), d.EndDate);
                if (deadline > cutoff) continue;
                _db.ChangeTracker.Clear();
                if (await FinalizeClaimedAsync(d.StudentAssessmentId, "Timer", ct)) done++;
            }
            return done;
        }

        private static DateTime Min(DateTime a, DateTime b) => a <= b ? a : b;

        // ---------------- Browser activity ----------------

        public async Task<RecordEventsResultDto> RecordEventsAsync(int studentId, int attemptId, List<ExamEventInput>? events, string? sessionId, CancellationToken ct = default)
        {
            var (attempt, assessment) = await OwnedAttemptAsync(studentId, attemptId, ct);
            var result = new RecordEventsResultDto { SuspiciousEvents = attempt.SuspiciousEvents };
            if (!IsInProgress(attempt) || events == null || events.Count == 0) return result;
            if (Now > DeadlineOf(attempt, assessment) + Grace) return result;
            var orgId = await OrganizationOfAsync(assessment, ct);

            foreach (var e in events.Take(_options.MaxEventsPerRequest))
            {
                if (attempt.TotalEvents >= _options.MaxEventsPerAttempt) break;
                var type = AssessmentEventTypes.FromBrowser.FirstOrDefault(t => string.Equals(t, e.Type?.Trim(), StringComparison.OrdinalIgnoreCase));
                if (type == null) continue;
                var clientTime = e.ClientTime is { } ctime && Math.Abs((ctime.ToUniversalTime() - Now).TotalHours) < 24 ? ctime.ToUniversalTime() : (DateTime?)null;
                AddEvent(attempt, orgId, type, e.Detail, Math.Clamp(e.Count, 1, 100), clientTime);
                result.Accepted++;
            }
            NoteSession(attempt, orgId, sessionId);
            if (attempt.SuspiciousEvents >= assessment.SuspiciousThreshold && attempt.ReviewStatus == "None") attempt.ReviewStatus = "NeedsReview";
            await _db.SaveChangesAsync(ct);
            result.SuspiciousEvents = attempt.SuspiciousEvents;

            if (assessment.AutoSubmitAfterViolations is int limit && limit > 0 && attempt.SuspiciousEvents >= limit)
            {
                _db.ChangeTracker.Clear();
                result.AutoSubmitted = await FinalizeClaimedAsync(attemptId, "Violations", ct);
            }
            return result;
        }
    }
}
