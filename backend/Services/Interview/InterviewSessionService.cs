using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.Interview;
using TalentSphereAPI.Models.Interview;

namespace TalentSphereAPI.Services.Interview
{
    public interface IInterviewSessionService
    {
        Task<InterviewOptionsDto> GetOptionsAsync(InterviewStudent student, CancellationToken ct = default);
        Task<InterviewSessionDto> StartAsync(InterviewStudent student, StartInterviewInput input, CancellationToken ct = default);
        Task<InterviewHistoryPageDto> GetHistoryAsync(int studentId, int organizationId, int page, int pageSize, CancellationToken ct = default);
        Task<InterviewSessionDto> GetSessionAsync(int studentId, int organizationId, int sessionId, CancellationToken ct = default);
        Task<SubmitInterviewAnswerResultDto> SubmitAnswerAsync(InterviewStudent student, int sessionId, SubmitInterviewAnswerInput input, CancellationToken ct = default);
        Task<InterviewReportDto> CompleteAsync(InterviewStudent student, int sessionId, CancellationToken ct = default);
        Task<InterviewReportDto> GetReportAsync(int studentId, int organizationId, int sessionId, CancellationToken ct = default);
        /// <summary>The student's most recent completed interviews (oldest first) with trends, for the history charts.</summary>
        Task<InterviewProgressReportDto> GetProgressAsync(int studentId, int organizationId, int limit, CancellationToken ct = default);
        Task<List<MentorInterviewStudentDto>> GetAssignedStudentsAsync(InterviewMentor mentor, CancellationToken ct = default);
        /// <summary>The student who owns a session in this organization, or null.</summary>
        Task<int?> SessionOwnerAsync(int organizationId, int sessionId, CancellationToken ct = default);
    }

    /// <summary>
    /// AI Interview Coach, Phase 2: interview sessions for the signed-in student. Every method is scoped to the
    /// student and organization resolved by <see cref="IInterviewAccessGuard"/>; a session id that belongs to
    /// anyone else is reported as not found. Answers are scored by IInterviewEvaluationService (rubric + optional AI).
    /// </summary>
    public class InterviewSessionService : IInterviewSessionService
    {
        public const int MinQuestions = 3, MaxQuestions = 10, DefaultQuestions = 5, MaxAnswerLength = 5000, MaxTechnologies = 10;
        public const decimal StrongAt = 70, WeakBelow = 50;
        public const string Disclaimer =
            "These are practice scores from an automated rubric (and AI evaluation, where shown). They are feedback to help you prepare, not a validated measure of job readiness or employability.";

        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private readonly ApplicationDbContext _db;
        private readonly IInterviewScoringService _scoring;
        private readonly IInterviewEvaluationService _evaluation;
        private readonly IInterviewFollowUpService _followUps;
        private readonly Func<DateTime> _now;
        private readonly Random _random;

        public InterviewSessionService(ApplicationDbContext db, IInterviewScoringService scoring, IInterviewEvaluationService evaluation, IInterviewFollowUpService followUps)
            : this(db, scoring, evaluation, followUps, () => DateTime.UtcNow, Random.Shared) { }

        /// <summary>Rubric-only scoring and template follow-ups (no AI); used by tests.</summary>
        public InterviewSessionService(ApplicationDbContext db, IInterviewScoringService scoring, Func<DateTime> now, Random random)
            : this(db, scoring, InterviewEvaluationService.RubricOnly(scoring), InterviewFollowUpService.Deterministic(), now, random) { }

        public InterviewSessionService(ApplicationDbContext db, IInterviewScoringService scoring, IInterviewEvaluationService evaluation, Func<DateTime> now, Random random)
            : this(db, scoring, evaluation, InterviewFollowUpService.Deterministic(), now, random) { }

        public InterviewSessionService(ApplicationDbContext db, IInterviewScoringService scoring, IInterviewEvaluationService evaluation, IInterviewFollowUpService followUps, Func<DateTime> now, Random random)
        {
            _db = db;
            _scoring = scoring;
            _evaluation = evaluation;
            _followUps = followUps;
            _now = now;
            _random = random;
        }

        // ── Options ────────────────────────────────────────────────────────────────────────────────

        private IQueryable<InterviewQuestionBank> Bank(int organizationId) =>
            _db.InterviewQuestionBank.AsNoTracking().Where(q => q.IsActive && (q.OrganizationId == null || q.OrganizationId == organizationId));

        public async Task<InterviewOptionsDto> GetOptionsAsync(InterviewStudent student, CancellationToken ct = default)
        {
            var rows = await Bank(student.OrganizationId)
                .Select(q => new { q.Mode, q.Difficulty, q.Technology, q.JobRolesJson })
                .ToListAsync(ct);
            static List<InterviewOptionCountDto> Count(IEnumerable<string> values) => values
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .GroupBy(v => v, StringComparer.OrdinalIgnoreCase)
                .Select(g => new InterviewOptionCountDto { Value = g.First(), Questions = g.Count() })
                .OrderByDescending(x => x.Questions).ThenBy(x => x.Value).ToList();
            return new InterviewOptionsDto
            {
                Modes = Count(rows.Select(r => r.Mode)),
                Difficulties = Count(rows.Select(r => r.Difficulty)),
                Technologies = Count(rows.Where(r => InterviewCategories.UsesTechnologies(r.Mode)).Select(r => r.Technology)),
                JobRoles = Count(rows.SelectMany(r => Read<string>(r.JobRolesJson))),
                MinQuestions = MinQuestions,
                MaxQuestions = MaxQuestions,
                DefaultQuestions = DefaultQuestions,
            };
        }

        // ── Start ──────────────────────────────────────────────────────────────────────────────────

        public async Task<InterviewSessionDto> StartAsync(InterviewStudent student, StartInterviewInput input, CancellationToken ct = default)
        {
            var errors = new Dictionary<string, string>();
            var mode = InterviewModes.All.FirstOrDefault(m => m.Equals(input?.Mode?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (mode == null) errors["mode"] = "Choose Technical, HR, Coding or Project.";
            var difficulty = InterviewDifficulties.All.FirstOrDefault(d => d.Equals(input?.Difficulty?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (difficulty == null) errors["difficulty"] = "Choose Beginner, Intermediate or Advanced.";
            var role = input?.JobRole?.Trim();
            if (string.IsNullOrEmpty(role)) errors["jobRole"] = "Choose the job role you're preparing for.";
            else if (role.Length > 100) errors["jobRole"] = "Use 100 characters or fewer.";
            var techs = (input?.Technologies ?? new List<string>())
                .Select(t => t?.Trim() ?? string.Empty).Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (techs.Count > MaxTechnologies) errors["technologies"] = $"Choose up to {MaxTechnologies} technologies.";
            if (techs.Any(t => t.Length > 60)) errors["technologies"] = "Each technology must be 60 characters or fewer.";
            var count = input?.QuestionCount ?? DefaultQuestions;
            if (count < MinQuestions || count > MaxQuestions) errors["questionCount"] = $"Choose between {MinQuestions} and {MaxQuestions} questions.";
            if (errors.Count > 0)
                throw new InterviewException(400, "VALIDATION_FAILED", "Please correct the highlighted fields.", errors);

            var open = await _db.InterviewSessions.AsNoTracking()
                .Where(s => s.StudentId == student.StudentId && s.OrganizationId == student.OrganizationId && s.Status == InterviewSessionStatuses.InProgress)
                .Select(s => (int?)s.InterviewSessionId).FirstOrDefaultAsync(ct);
            if (open != null)
                throw new InterviewException(409, "SESSION_IN_PROGRESS", "You already have an interview in progress. Finish it before starting another.", payload: new { sessionId = open });

            var candidates = (await Bank(student.OrganizationId)
                    .Where(q => q.Mode == mode && q.Difficulty == difficulty)
                    .ToListAsync(ct))
                .Where(q => Read<string>(q.JobRolesJson).Contains(role!, StringComparer.OrdinalIgnoreCase))
                .Where(q => techs.Count == 0 || !InterviewCategories.UsesTechnologies(mode) || techs.Contains(q.Technology, StringComparer.OrdinalIgnoreCase))
                .OrderBy(q => q.InterviewQuestionBankId)
                .ToList();
            if (candidates.Count < MinQuestions)
                throw new InterviewException(409, "NOT_ENOUGH_QUESTIONS",
                    $"There aren't enough {difficulty} {mode} questions for {role}{(techs.Count > 0 && InterviewCategories.UsesTechnologies(mode) ? " with the chosen technologies" : "")} yet. Try another combination.",
                    payload: new { available = candidates.Count, required = MinQuestions });

            var picked = Shuffle(candidates).Take(Math.Min(count, candidates.Count)).ToList();
            var now = _now();
            var session = new InterviewSession
            {
                OrganizationId = student.OrganizationId,
                StudentId = student.StudentId,
                Mode = mode!,
                JobRole = role!,
                Difficulty = difficulty!,
                TechnologiesJson = Write(techs),
                Status = InterviewSessionStatuses.InProgress,
                PlannedQuestionIdsJson = Write(picked.Select(q => q.InterviewQuestionBankId).ToList()),
                PlannedQuestionCount = picked.Count,
                FollowUpLimit = InterviewFollowUpService.LimitFor(input!.AdaptiveFollowUps == true, picked.Count),
                StartedAt = now,
                LastActivityAt = now,
            };
            session.Questions.Add(Ask(picked[0], 1, now));
            _db.InterviewSessions.Add(session);
            await _db.SaveChangesAsync(ct);

            // Two starts at once (a double click, two tabs) can both pass the check above. Each request looks again
            // after saving; the later session gives way to the earlier one, so exactly one interview stays open.
            var earlier = await _db.InterviewSessions.AsNoTracking()
                .Where(s => s.StudentId == student.StudentId && s.OrganizationId == student.OrganizationId &&
                            s.Status == InterviewSessionStatuses.InProgress && s.InterviewSessionId < session.InterviewSessionId)
                .OrderBy(s => s.InterviewSessionId)
                .Select(s => (int?)s.InterviewSessionId).FirstOrDefaultAsync(ct);
            if (earlier != null)
            {
                _db.InterviewSessions.Remove(session);
                await _db.SaveChangesAsync(CancellationToken.None);
                throw new InterviewException(409, "SESSION_IN_PROGRESS", "You already have an interview in progress. Finish it before starting another.", payload: new { sessionId = earlier });
            }
            return ToSessionDto(session);
        }

        private List<T> Shuffle<T>(List<T> items)
        {
            var list = items.ToList();
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = _random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }

        private static InterviewQuestion Ask(InterviewQuestionBank q, int sequence, DateTime now) => new()
        {
            BankQuestionId = q.InterviewQuestionBankId,
            Sequence = sequence,
            QuestionText = q.QuestionText,
            Category = q.Category,
            Technology = q.Technology,
            Difficulty = q.Difficulty,
            ExpectedConceptsJson = q.ExpectedConceptsJson,
            RubricJson = q.RubricJson,
            ReferenceExplanation = q.ReferenceExplanation,
            AskedAt = now,
        };

        // ── Read ───────────────────────────────────────────────────────────────────────────────────

        private IQueryable<InterviewSession> Sessions(int studentId, int organizationId, bool tracking) =>
            (tracking ? _db.InterviewSessions : _db.InterviewSessions.AsNoTracking())
                .Where(s => s.StudentId == studentId && s.OrganizationId == organizationId);

        private static InterviewException SessionNotFound() => new(404, "SESSION_NOT_FOUND", "Interview not found.");

        private async Task<InterviewSession> LoadAsync(int studentId, int organizationId, int sessionId, bool tracking, CancellationToken ct) =>
            await Sessions(studentId, organizationId, tracking)
                .Include(s => s.Questions).ThenInclude(q => q.Answer).ThenInclude(a => a!.Evaluation)
                .Include(s => s.Report)
                .AsSplitQuery()
                .FirstOrDefaultAsync(s => s.InterviewSessionId == sessionId, ct)
            ?? throw SessionNotFound();

        public async Task<InterviewHistoryPageDto> GetHistoryAsync(int studentId, int organizationId, int page, int pageSize, CancellationToken ct = default)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 50);
            var query = Sessions(studentId, organizationId, tracking: false);
            var total = await query.CountAsync(ct);
            // long arithmetic: a huge page number would overflow int and make Skip throw (a 500 instead of an empty page).
            var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);
            var rows = await query
                .OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.InterviewSessionId)
                .Skip(skip).Take(pageSize)
                .Include(s => s.Questions).ThenInclude(q => q.Answer)
                .Include(s => s.Report)
                .AsSplitQuery()
                .ToListAsync(ct);
            return new InterviewHistoryPageDto { Items = rows.Select(ToSummary).ToList(), Page = page, PageSize = pageSize, Total = total };
        }

        public async Task<InterviewSessionDto> GetSessionAsync(int studentId, int organizationId, int sessionId, CancellationToken ct = default) =>
            ToSessionDto(await LoadAsync(studentId, organizationId, sessionId, tracking: false, ct));

        // ── Answer ─────────────────────────────────────────────────────────────────────────────────

        public async Task<SubmitInterviewAnswerResultDto> SubmitAnswerAsync(InterviewStudent student, int sessionId, SubmitInterviewAnswerInput input, CancellationToken ct = default)
        {
            if (input == null) throw new InterviewException(400, "VALIDATION_FAILED", "Send the answer.");
            var session = await LoadAsync(student.StudentId, student.OrganizationId, sessionId, tracking: true, ct);
            if (session.Status != InterviewSessionStatuses.InProgress)
                throw new InterviewException(409, "SESSION_NOT_IN_PROGRESS", "This interview is already finished.");

            var question = session.Questions.FirstOrDefault(q => q.InterviewQuestionId == input.QuestionId)
                ?? throw new InterviewException(404, "QUESTION_NOT_FOUND", "That question isn't part of this interview.");
            if (question.Answer != null)
                throw new InterviewException(409, "ALREADY_ANSWERED", "You've already answered this question.");
            var current = Current(session);
            if (current == null || current.InterviewQuestionId != question.InterviewQuestionId)
                throw new InterviewException(409, "NOT_CURRENT_QUESTION", "Answer the current question first.");

            var text = input.Answer?.Trim();
            if (!input.Skip)
            {
                var errors = new Dictionary<string, string>();
                if (string.IsNullOrEmpty(text)) errors["answer"] = "Write your answer, or skip the question.";
                else if (text.Length > MaxAnswerLength) errors["answer"] = $"Keep your answer under {MaxAnswerLength} characters.";
                if (errors.Count > 0) throw new InterviewException(400, "VALIDATION_FAILED", "Please correct the highlighted fields.", errors);
            }
            var seconds = input.TimeTakenSeconds is { } t ? Math.Clamp(t, 0, 24 * 3600) : (int?)null;

            var now = _now();
            var answer = new InterviewAnswer
            {
                InterviewQuestionId = question.InterviewQuestionId,
                AnswerText = input.Skip ? null : text,
                IsSkipped = input.Skip,
                TimeTakenSeconds = seconds,
                SubmittedAt = now,
            };
            answer.Evaluation = await _evaluation.EvaluateAsync(session, question, answer, now, ct);
            question.Answer = answer;

            // A partly-right answer gets one adaptive follow-up before the next planned question.
            InterviewQuestion? next = null;
            var missing = _followUps.Targets(session, question, answer);
            if (missing.Count > 0)
            {
                var guidance = question.BankQuestionId is { } bankId
                    ? await _db.InterviewQuestionBank.AsNoTracking().Where(b => b.InterviewQuestionBankId == bankId).Select(b => b.FollowUpGuidance).FirstOrDefaultAsync(ct)
                    : null;
                next = await _followUps.CreateAsync(session, question, answer, missing, guidance, session.Questions.Max(q => q.Sequence) + 1, now, ct);
                session.Questions.Add(next);
                session.FollowUpsAsked++;
            }

            // Otherwise the next planned question, if any remain.
            var planned = Read<int>(session.PlannedQuestionIdsJson);
            var askedBank = session.Questions.Where(q => q.BankQuestionId != null && !q.IsFollowUp).Select(q => q.BankQuestionId!.Value).ToHashSet();
            var nextId = next == null ? planned.FirstOrDefault(id => !askedBank.Contains(id)) : 0;
            if (nextId != 0)
            {
                var bank = await _db.InterviewQuestionBank.AsNoTracking().FirstOrDefaultAsync(q => q.InterviewQuestionBankId == nextId, ct);
                if (bank != null)
                {
                    next = Ask(bank, session.Questions.Max(q => q.Sequence) + 1, now);
                    session.Questions.Add(next);
                }
            }
            Touch(session, now);
            await SaveOrConflictAsync(ct, "This answer was already submitted. Refresh to continue.");

            return new SubmitInterviewAnswerResultDto
            {
                QuestionId = question.InterviewQuestionId,
                IsSkipped = answer.IsSkipped,
                NextQuestion = next == null ? null : ToQuestionDto(next),
                Progress = Progress(session),
                AllQuestionsAnswered = next == null && Current(session) == null,
            };
        }

        // ── Complete and report ────────────────────────────────────────────────────────────────────

        public async Task<InterviewReportDto> CompleteAsync(InterviewStudent student, int sessionId, CancellationToken ct = default)
        {
            var session = await LoadAsync(student.StudentId, student.OrganizationId, sessionId, tracking: true, ct);
            if (session.Status != InterviewSessionStatuses.InProgress)
                throw new InterviewException(409, "SESSION_NOT_IN_PROGRESS", "This interview is already finished.");

            var now = _now();
            session.Status = InterviewSessionStatuses.Completed;
            session.CompletedAt = now;
            session.Report = BuildReport(session, now);
            Touch(session, now);
            await SaveOrConflictAsync(ct, "This interview was changed at the same time. Refresh and try again.");
            return ToReportDto(session);
        }

        public async Task<InterviewReportDto> GetReportAsync(int studentId, int organizationId, int sessionId, CancellationToken ct = default)
        {
            var session = await LoadAsync(studentId, organizationId, sessionId, tracking: false, ct);
            if (session.Status != InterviewSessionStatuses.Completed || session.Report == null)
                throw new InterviewException(409, "SESSION_NOT_COMPLETED", "Finish the interview to see its report.");
            var dto = ToReportDto(session);
            dto.MentorFeedback = await InterviewMentorService.Feedback(_db.InterviewMentorReviews.AsNoTracking()
                    .Where(r => r.InterviewSessionId == sessionId && (r.IsReviewed || r.RecommendedMode != null)))
                .OrderByDescending(f => f.UpdatedAt)
                .ToListAsync(ct);
            return dto;
        }

        public const int MaxProgressSessions = 50, DefaultProgressSessions = 20;

        public async Task<InterviewProgressReportDto> GetProgressAsync(int studentId, int organizationId, int limit, CancellationToken ct = default)
        {
            limit = Math.Clamp(limit, 1, MaxProgressSessions);
            var completed = Sessions(studentId, organizationId, tracking: false)
                .Where(s => s.Status == InterviewSessionStatuses.Completed && s.Report != null);
            var total = await completed.CountAsync(ct);
            var recent = await completed
                .OrderByDescending(s => s.CompletedAt).ThenByDescending(s => s.InterviewSessionId)
                .Take(limit)
                .Include(s => s.Questions).ThenInclude(q => q.Answer).ThenInclude(a => a!.Evaluation)
                .Include(s => s.Report)
                .AsSplitQuery()
                .ToListAsync(ct);
            recent.Reverse();
            return InterviewInsights.Progress(recent, total);
        }

        /// <summary>Scores every planned question: unanswered and skipped questions count as 0.</summary>
        private InterviewReport BuildReport(InterviewSession s, DateTime now)
        {
            var asked = s.Questions.OrderBy(q => q.Sequence).ToList();
            var evals = asked.Select(q => (Q: q, E: q.Answer?.Evaluation)).ToList();
            var answered = asked.Count(q => q.Answer is { IsSkipped: false });
            var skipped = asked.Count(q => q.Answer is { IsSkipped: true });
            var denominator = Math.Max(s.PlannedQuestionCount + asked.Count(q => q.IsFollowUp), asked.Count);
            decimal Avg(Func<InterviewEvaluation, decimal> pick) =>
                denominator == 0 ? 0 : Math.Round(evals.Where(x => x.E != null).Sum(x => pick(x.E!)) / denominator, 2);

            var aiScored = evals.Where(x => x.E?.AiScore != null).ToList();
            var areas = evals
                .GroupBy(x => x.Q.Technology, StringComparer.OrdinalIgnoreCase)
                .Select(g => new InterviewAreaScoreDto { Area = g.Key, Questions = g.Count(), Score = Math.Round(g.Average(x => x.E?.FinalScore ?? 0), 2) })
                .OrderByDescending(a => a.Score).ToList();
            var missing = evals.Where(x => x.E != null)
                .SelectMany(x => Read<string>(x.E!.MissingConceptsJson))
                .GroupBy(c => c, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                .Select(g => g.First()).Take(10).ToList();
            var strong = areas.Where(a => a.Score >= StrongAt).Select(a => a.Area).ToList();
            var weak = areas.Where(a => a.Score < WeakBelow).OrderBy(a => a.Score).Select(a => a.Area).ToList();
            var recommended = weak.Concat(missing).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToList();
            var complete = answered == denominator && asked.Count >= s.PlannedQuestionCount;

            return new InterviewReport
            {
                OverallScore = Avg(e => e.FinalScore),
                RubricAverage = Avg(e => e.RubricScore),
                AiAverage = aiScored.Count == 0 ? null : Math.Round(aiScored.Average(x => x.E!.AiScore!.Value), 2),
                QuestionsAsked = asked.Count,
                QuestionsAnswered = answered,
                QuestionsSkipped = skipped,
                CompletionStatus = complete ? "Complete" : "Partial",
                AreaScoresJson = Write(areas),
                StrongAreasJson = Write(strong),
                WeakAreasJson = Write(weak),
                MissingConceptsJson = Write(missing),
                RecommendedTopicsJson = Write(recommended),
                ScoringVersion = _scoring.Version,
                GeneratedAt = now,
            };
        }

        // ── Mentor ─────────────────────────────────────────────────────────────────────────────────

        public async Task<List<MentorInterviewStudentDto>> GetAssignedStudentsAsync(InterviewMentor mentor, CancellationToken ct = default)
        {
            var students = await _db.Students.AsNoTracking()
                .Where(s => s.OrganizationId == mentor.OrganizationId && !s.IsDeleted &&
                            (s.MentorId == mentor.MentorId || s.Batch.MentorId == mentor.MentorId))
                .Select(s => new { s.StudentId, s.FirstName, s.LastName, BatchName = s.Batch.BatchName })
                .OrderBy(s => s.FirstName).ThenBy(s => s.LastName)
                .ToListAsync(ct);
            var ids = students.Select(s => s.StudentId).ToList();
            var sessions = await _db.InterviewSessions.AsNoTracking()
                .Where(x => x.OrganizationId == mentor.OrganizationId && ids.Contains(x.StudentId))
                .Select(x => new { x.InterviewSessionId, x.StudentId, x.Status, x.StartedAt, Score = x.Report == null ? (decimal?)null : x.Report.OverallScore, x.CompletedAt })
                .ToListAsync(ct);
            var sessionIds = sessions.Select(x => x.InterviewSessionId).ToList();
            var reviewed = (await _db.InterviewMentorReviews.AsNoTracking()
                    .Where(r => r.MentorId == mentor.MentorId && r.IsReviewed && sessionIds.Contains(r.InterviewSessionId))
                    .Select(r => r.InterviewSessionId).ToListAsync(ct))
                .ToHashSet();
            return students.Select(s =>
            {
                var mine = sessions.Where(x => x.StudentId == s.StudentId).ToList();
                var done = mine.Where(x => x.Score != null).OrderByDescending(x => x.CompletedAt).ToList();
                return new MentorInterviewStudentDto
                {
                    StudentId = s.StudentId,
                    Name = $"{s.FirstName} {s.LastName}".Trim(),
                    BatchName = s.BatchName,
                    Sessions = mine.Count,
                    Completed = done.Count,
                    LatestScore = done.FirstOrDefault()?.Score,
                    AverageScore = done.Count == 0 ? null : Math.Round(done.Average(x => x.Score!.Value), 2),
                    LastInterviewAt = mine.Count == 0 ? null : mine.Max(x => x.StartedAt),
                    ScoreChange = done.Count < 2 ? null : done[0].Score!.Value - done[1].Score!.Value,
                    AwaitingReview = done.Count(x => !reviewed.Contains(x.InterviewSessionId)),
                };
            }).ToList();
        }

        public Task<int?> SessionOwnerAsync(int organizationId, int sessionId, CancellationToken ct = default) =>
            _db.InterviewSessions.AsNoTracking()
                .Where(x => x.InterviewSessionId == sessionId && x.OrganizationId == organizationId)
                .Select(x => (int?)x.StudentId).FirstOrDefaultAsync(ct);

        // ── Helpers ────────────────────────────────────────────────────────────────────────────────

        private static InterviewQuestion? Current(InterviewSession s) =>
            s.Status == InterviewSessionStatuses.InProgress ? s.Questions.OrderBy(q => q.Sequence).LastOrDefault(q => q.Answer == null) : null;

        private static void Touch(InterviewSession s, DateTime now)
        {
            s.LastActivityAt = now;
            s.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        }

        private async Task SaveOrConflictAsync(CancellationToken ct, string message)
        {
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new InterviewException(409, "CONCURRENT_UPDATE", message);
            }
            catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("Duplicate", StringComparison.OrdinalIgnoreCase) == true)
            {
                throw new InterviewException(409, "CONCURRENT_UPDATE", message);
            }
        }

        private static InterviewProgressDto Progress(InterviewSession s)
        {
            var asked = s.Questions.Count;
            var answered = s.Questions.Count(q => q.Answer is { IsSkipped: false });
            var skipped = s.Questions.Count(q => q.Answer is { IsSkipped: true });
            var plannedTotal = Math.Max(s.PlannedQuestionCount + s.Questions.Count(q => q.IsFollowUp), asked);
            return new InterviewProgressDto
            {
                Asked = asked, Answered = answered, Skipped = skipped, Planned = plannedTotal,
                Remaining = Math.Max(0, plannedTotal - answered - skipped),
            };
        }

        public static InterviewQuestionDto ToQuestionDto(InterviewQuestion q) => new()
        {
            Id = q.InterviewQuestionId, Sequence = q.Sequence, Text = q.QuestionText, Category = q.Category,
            Technology = q.Technology, Difficulty = q.Difficulty, IsFollowUp = q.IsFollowUp, ParentQuestionId = q.ParentQuestionId, AskedAt = q.AskedAt,
        };

        public static InterviewSessionSummaryDto ToSummary(InterviewSession s) => Fill(new InterviewSessionSummaryDto(), s);

        private static T Fill<T>(T dto, InterviewSession s) where T : InterviewSessionSummaryDto
        {
            dto.Id = s.InterviewSessionId;
            dto.Mode = s.Mode;
            dto.JobRole = s.JobRole;
            dto.Difficulty = s.Difficulty;
            dto.Technologies = Read<string>(s.TechnologiesJson);
            dto.Status = s.Status;
            dto.StartedAt = s.StartedAt;
            dto.CompletedAt = s.CompletedAt;
            dto.OverallScore = s.Report?.OverallScore;
            dto.CompletionStatus = s.Report?.CompletionStatus;
            dto.FollowUpLimit = s.FollowUpLimit;
            dto.FollowUpsAsked = s.FollowUpsAsked;
            dto.Progress = Progress(s);
            return dto;
        }

        /// <summary>The session as its student sees it. Scores and reference answers stay hidden until it is completed (see the report).</summary>
        public static InterviewSessionDto ToSessionDto(InterviewSession s)
        {
            var dto = Fill(new InterviewSessionDto(), s);
            var current = Current(s);
            dto.CurrentQuestion = current == null ? null : ToQuestionDto(current);
            dto.Questions = s.Questions.OrderBy(q => q.Sequence).Select(q => new InterviewAskedQuestionDto
            {
                Question = ToQuestionDto(q),
                Answer = q.Answer?.AnswerText,
                IsSkipped = q.Answer?.IsSkipped == true,
                IsAnswered = q.Answer != null,
                SubmittedAt = q.Answer?.SubmittedAt,
            }).ToList();
            dto.CanComplete = s.Status == InterviewSessionStatuses.InProgress;
            return dto;
        }

        public static InterviewReportDto ToReportDto(InterviewSession s)
        {
            var r = s.Report!;
            return new InterviewReportDto
            {
                SessionId = s.InterviewSessionId,
                Mode = s.Mode, JobRole = s.JobRole, Difficulty = s.Difficulty,
                StartedAt = s.StartedAt, CompletedAt = s.CompletedAt,
                OverallScore = r.OverallScore, RubricAverage = r.RubricAverage, AiAverage = r.AiAverage,
                QuestionsAsked = r.QuestionsAsked, QuestionsAnswered = r.QuestionsAnswered, QuestionsSkipped = r.QuestionsSkipped,
                QuestionsPlanned = s.PlannedQuestionCount,
                CompletionStatus = r.CompletionStatus,
                AreaScores = Read<InterviewAreaScoreDto>(r.AreaScoresJson),
                StrongAreas = Read<string>(r.StrongAreasJson),
                WeakAreas = Read<string>(r.WeakAreasJson),
                MissingConcepts = Read<string>(r.MissingConceptsJson),
                RecommendedTopics = Read<string>(r.RecommendedTopicsJson),
                Dimensions = InterviewInsights.Dimensions(s.Questions),
                Questions = s.Questions.OrderBy(q => q.Sequence).Select(q => new InterviewReportQuestionDto
                {
                    Question = ToQuestionDto(q),
                    Answer = q.Answer?.AnswerText,
                    IsSkipped = q.Answer?.IsSkipped == true,
                    IsAnswered = q.Answer != null,
                    ExpectedConcepts = Read<string>(q.ExpectedConceptsJson),
                    ReferenceExplanation = q.ReferenceExplanation,
                    Evaluation = q.Answer?.Evaluation is { } e ? new InterviewEvaluationDto
                    {
                        Status = e.Status, RubricScore = e.RubricScore, AiScore = e.AiScore, FinalScore = e.FinalScore,
                        Criteria = Read<InterviewCriterionDto>(e.CriteriaJson),
                        MatchedConcepts = Read<string>(e.MatchedConceptsJson),
                        MissingConcepts = Read<string>(e.MissingConceptsJson),
                        Feedback = e.Feedback, ScoringVersion = e.ScoringVersion,
                    } : null,
                }).ToList(),
                ScoringVersion = r.ScoringVersion,
                Disclaimer = Disclaimer,
                GeneratedAt = r.GeneratedAt,
            };
        }

        public static string Write<T>(T value) => JsonSerializer.Serialize(value, Json);

        public static List<T> Read<T>(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<T>();
            try { return JsonSerializer.Deserialize<List<T>>(json, Json) ?? new List<T>(); }
            catch (JsonException) { return new List<T>(); }
        }
    }
}
