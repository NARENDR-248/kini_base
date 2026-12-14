using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Assessments
{
    public class ExamMonitorAttemptDto
    {
        public int AttemptId { get; set; }
        public int StudentId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string? Email { get; set; }
        public int AttemptNo { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime StartedAt { get; set; }
        public DateTime Deadline { get; set; }
        public int RemainingSeconds { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public string? SubmittedBy { get; set; }
        public decimal Score { get; set; }
        public decimal Percentage { get; set; }
        public string Result { get; set; } = string.Empty;
        public int Answered { get; set; }
        public int SuspiciousEvents { get; set; }
        public int TotalEvents { get; set; }
        public Dictionary<string, int> EventCounts { get; set; } = new();
        public string ReviewStatus { get; set; } = "None";
        public string? ReviewNote { get; set; }
        public string? ReviewedBy { get; set; }
        public DateTime? ReviewedAt { get; set; }
    }

    public class ExamMonitorDto
    {
        public int AssessmentId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? BatchName { get; set; }
        public int DurationMinutes { get; set; }
        public int TotalQuestions { get; set; }
        public int SuspiciousThreshold { get; set; }
        public int? AutoSubmitAfterViolations { get; set; }
        public int? MaxAttempts { get; set; }
        public int InProgress { get; set; }
        public int Submitted { get; set; }
        public int NeedsReview { get; set; }
        public DateTime ServerTime { get; set; }
        public List<ExamMonitorAttemptDto> Attempts { get; set; } = new();
    }

    public class ExamEventDto
    {
        public long Id { get; set; }
        public string Type { get; set; } = string.Empty;
        public int Count { get; set; }
        public bool Suspicious { get; set; }
        public string? Detail { get; set; }
        public DateTime OccurredAt { get; set; }
    }

    public class ExamTimelineDto
    {
        public ExamMonitorAttemptDto Attempt { get; set; } = new();
        public string AssessmentTitle { get; set; } = string.Empty;
        public List<ExamEventDto> Events { get; set; } = new();
    }

    public class ExamReviewInput
    {
        /// <summary>"flag" or "clear".</summary>
        public string? Action { get; set; }
        public string? Note { get; set; }
    }

    public class ExamReportRowDto
    {
        public int AssessmentId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? BatchName { get; set; }
        public DateTime EndDate { get; set; }
        public int Attempts { get; set; }
        public int InProgress { get; set; }
        public int Submitted { get; set; }
        public int TimerSubmitted { get; set; }
        public int ViolationSubmitted { get; set; }
        public int NeedsReview { get; set; }
        public int Flagged { get; set; }
        public int Passed { get; set; }
        public decimal? AveragePercentage { get; set; }
        public int SuspiciousEvents { get; set; }
    }

    public class ExamReportDto
    {
        public int Assessments { get; set; }
        public int Attempts { get; set; }
        public int Submitted { get; set; }
        public int InProgress { get; set; }
        public int NeedsReview { get; set; }
        public int Flagged { get; set; }
        public decimal? CompletionRate { get; set; }
        public List<ExamReportRowDto> Rows { get; set; } = new();
    }

    /// <summary>
    /// Phase 7J: what mentors and institute admins see about exam attempts. Callers check the existing "Assessments"
    /// permission and that the assessment belongs to their institute (ITenantGuard) before calling; the report is
    /// filtered by the institute id as well.
    /// </summary>
    public class ExamMonitorService
    {
        private readonly ApplicationDbContext _db;
        private readonly ExamSecurityOptions _options;
        private readonly TimeProvider _clock;

        public ExamMonitorService(ApplicationDbContext db, IOptions<ExamSecurityOptions>? options = null, TimeProvider? clock = null)
        {
            _db = db;
            _options = options?.Value ?? new ExamSecurityOptions();
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        private async Task<List<ExamMonitorAttemptDto>> AttemptRowsAsync(IQueryable<StudentAssessment> query, Assessment assessment, CancellationToken ct)
        {
            var now = Now;
            var rows = await (from a in query
                              join s in _db.Students.AsNoTracking() on a.StudentId equals s.StudentId
                              select new { a, s.FirstName, s.LastName, s.Email }).ToListAsync(ct);
            var ids = rows.Select(r => r.a.StudentAssessmentId).ToList();
            var answered = await _db.StudentAssessmentAnswers.AsNoTracking().Where(x => ids.Contains(x.StudentAssessmentId) && x.SelectedOptionId != null)
                .GroupBy(x => x.StudentAssessmentId).Select(g => new { g.Key, n = g.Count() }).ToListAsync(ct);
            var counts = await _db.AssessmentAttemptEvents.AsNoTracking().Where(e => ids.Contains(e.StudentAssessmentId) && e.Suspicious)
                .GroupBy(e => new { e.StudentAssessmentId, e.Type }).Select(g => new { g.Key.StudentAssessmentId, g.Key.Type, n = g.Sum(x => x.Count) }).ToListAsync(ct);
            return rows.Select(r =>
            {
                var deadline = ExamAttemptService.DeadlineOf(r.a, assessment);
                var live = r.a.Status == ExamAttemptService.InProgress;
                return new ExamMonitorAttemptDto
                {
                    AttemptId = r.a.StudentAssessmentId, StudentId = r.a.StudentId, StudentName = $"{r.FirstName} {r.LastName}".Trim(), Email = r.Email,
                    AttemptNo = r.a.AttemptNo, Status = r.a.Status, StartedAt = r.a.StartedAt, Deadline = deadline,
                    RemainingSeconds = live ? Math.Max(0, (int)(deadline - now).TotalSeconds) : 0,
                    SubmittedAt = r.a.SubmittedAt, SubmittedBy = r.a.SubmittedBy, Score = r.a.Score, Percentage = r.a.Percentage, Result = r.a.Result,
                    Answered = answered.FirstOrDefault(x => x.Key == r.a.StudentAssessmentId)?.n ?? 0,
                    SuspiciousEvents = r.a.SuspiciousEvents, TotalEvents = r.a.TotalEvents,
                    EventCounts = counts.Where(c => c.StudentAssessmentId == r.a.StudentAssessmentId).ToDictionary(c => c.Type, c => c.n),
                    ReviewStatus = r.a.ReviewStatus, ReviewNote = r.a.ReviewNote, ReviewedBy = r.a.ReviewedBy, ReviewedAt = r.a.ReviewedAt,
                };
            }).ToList();
        }

        public async Task<ExamMonitorDto?> MonitorAsync(int assessmentId, CancellationToken ct = default)
        {
            var assessment = await _db.Assessments.AsNoTracking().Include(a => a.Batch).FirstOrDefaultAsync(a => a.AssessmentId == assessmentId, ct);
            if (assessment == null) return null;
            var attempts = await AttemptRowsAsync(_db.StudentAssessments.AsNoTracking().Where(a => a.AssessmentId == assessmentId), assessment, ct);
            attempts = attempts.OrderByDescending(a => a.Status == ExamAttemptService.InProgress)
                .ThenByDescending(a => a.ReviewStatus is "NeedsReview" or "Flagged").ThenByDescending(a => a.StartedAt).ToList();
            return new ExamMonitorDto
            {
                AssessmentId = assessment.AssessmentId, Title = assessment.Title, BatchName = assessment.Batch?.BatchName,
                DurationMinutes = assessment.DurationMinutes,
                TotalQuestions = await _db.AssessmentQuestions.CountAsync(q => q.AssessmentId == assessmentId, ct),
                SuspiciousThreshold = assessment.SuspiciousThreshold, AutoSubmitAfterViolations = assessment.AutoSubmitAfterViolations, MaxAttempts = assessment.MaxAttempts,
                InProgress = attempts.Count(a => a.Status == ExamAttemptService.InProgress),
                Submitted = attempts.Count(a => a.Status == ExamAttemptService.Submitted),
                NeedsReview = attempts.Count(a => a.ReviewStatus is "NeedsReview" or "Flagged"),
                ServerTime = Now,
                Attempts = attempts,
            };
        }

        /// <summary>The assessment an attempt belongs to (for the caller's tenant check).</summary>
        public Task<int?> AssessmentOfAttemptAsync(int attemptId, CancellationToken ct = default) =>
            _db.StudentAssessments.AsNoTracking().Where(a => a.StudentAssessmentId == attemptId).Select(a => (int?)a.AssessmentId).FirstOrDefaultAsync(ct);

        public async Task<ExamTimelineDto?> TimelineAsync(int attemptId, CancellationToken ct = default)
        {
            var attempt = await _db.StudentAssessments.AsNoTracking().FirstOrDefaultAsync(a => a.StudentAssessmentId == attemptId, ct);
            if (attempt == null) return null;
            var assessment = await _db.Assessments.AsNoTracking().FirstAsync(a => a.AssessmentId == attempt.AssessmentId, ct);
            var row = (await AttemptRowsAsync(_db.StudentAssessments.AsNoTracking().Where(a => a.StudentAssessmentId == attemptId), assessment, ct)).First();
            var events = await _db.AssessmentAttemptEvents.AsNoTracking().Where(e => e.StudentAssessmentId == attemptId)
                .OrderBy(e => e.OccurredAt).ThenBy(e => e.Id).Take(1000)
                .Select(e => new ExamEventDto { Id = e.Id, Type = e.Type, Count = e.Count, Suspicious = e.Suspicious, Detail = e.Detail, OccurredAt = e.OccurredAt })
                .ToListAsync(ct);
            return new ExamTimelineDto { Attempt = row, AssessmentTitle = assessment.Title, Events = events };
        }

        public async Task<ExamMonitorAttemptDto?> ReviewAsync(int attemptId, ExamReviewInput input, string reviewer, CancellationToken ct = default)
        {
            var action = (input?.Action ?? string.Empty).Trim().ToLowerInvariant();
            if (action is not ("flag" or "clear")) throw new ArgumentException("Choose Flag or Clear.");
            var note = (input?.Note ?? string.Empty).Trim();
            if (note.Length > 500) throw new ArgumentException("Keep the note to 500 characters.");
            if (action == "flag" && note.Length < 3) throw new ArgumentException("Add a short note saying why it is flagged.");
            var attempt = await _db.StudentAssessments.FirstOrDefaultAsync(a => a.StudentAssessmentId == attemptId, ct);
            if (attempt == null) return null;
            var assessment = await _db.Assessments.AsNoTracking().Include(a => a.Course).FirstAsync(a => a.AssessmentId == attempt.AssessmentId, ct);
            attempt.ReviewStatus = action == "flag" ? "Flagged" : "Cleared";
            attempt.ReviewNote = note.Length == 0 ? null : note;
            attempt.ReviewedBy = reviewer.Length > 60 ? reviewer[..60] : reviewer;
            attempt.ReviewedAt = Now;
            _db.AssessmentAttemptEvents.Add(new AssessmentAttemptEvent
            {
                StudentAssessmentId = attempt.StudentAssessmentId, AssessmentId = attempt.AssessmentId, StudentId = attempt.StudentId,
                OrganizationId = assessment.Course?.OrganizationId, Type = AssessmentEventTypes.Reviewed,
                Detail = $"{(action == "flag" ? "Flagged" : "Cleared")} by {attempt.ReviewedBy}{(note.Length > 0 ? ": " + (note.Length > 120 ? note[..120] : note) : "")}",
                OccurredAt = Now,
            });
            await _db.SaveChangesAsync(ct);
            return (await AttemptRowsAsync(_db.StudentAssessments.AsNoTracking().Where(a => a.StudentAssessmentId == attemptId), assessment, ct)).First();
        }

        /// <summary>The institute's exam report, by assessment. Only assessments of courses that belong to the institute.</summary>
        public async Task<ExamReportDto> ReportAsync(int organizationId, DateTime? fromDate, DateTime? toDate, CancellationToken ct = default)
        {
            var assessments = await (from a in _db.Assessments.AsNoTracking()
                                     join c in _db.Courses.AsNoTracking() on a.CourseId equals c.CourseId
                                     where c.OrganizationId == organizationId
                                           && (fromDate == null || a.EndDate >= fromDate) && (toDate == null || a.StartDate <= toDate)
                                     select new { a.AssessmentId, a.Title, a.EndDate, BatchName = a.Batch.BatchName })
                .OrderByDescending(a => a.EndDate).Take(200).ToListAsync(ct);
            var ids = assessments.Select(a => a.AssessmentId).ToList();
            var attempts = await _db.StudentAssessments.AsNoTracking().Where(a => ids.Contains(a.AssessmentId))
                .Select(a => new { a.AssessmentId, a.Status, a.SubmittedBy, a.ReviewStatus, a.Result, a.Percentage, a.SuspiciousEvents }).ToListAsync(ct);
            var report = new ExamReportDto { Assessments = assessments.Count };
            foreach (var a in assessments)
            {
                var list = attempts.Where(x => x.AssessmentId == a.AssessmentId).ToList();
                var done = list.Where(x => x.Status == ExamAttemptService.Submitted).ToList();
                report.Rows.Add(new ExamReportRowDto
                {
                    AssessmentId = a.AssessmentId, Title = a.Title, BatchName = a.BatchName, EndDate = a.EndDate,
                    Attempts = list.Count, InProgress = list.Count(x => x.Status == ExamAttemptService.InProgress), Submitted = done.Count,
                    TimerSubmitted = done.Count(x => x.SubmittedBy == "Timer"), ViolationSubmitted = done.Count(x => x.SubmittedBy == "Violations"),
                    NeedsReview = list.Count(x => x.ReviewStatus == "NeedsReview"), Flagged = list.Count(x => x.ReviewStatus == "Flagged"),
                    Passed = done.Count(x => x.Result == "Pass"),
                    AveragePercentage = done.Count == 0 ? null : Math.Round(done.Average(x => x.Percentage), 1),
                    SuspiciousEvents = list.Sum(x => x.SuspiciousEvents),
                });
            }
            report.Attempts = attempts.Count;
            report.Submitted = attempts.Count(x => x.Status == ExamAttemptService.Submitted);
            report.InProgress = attempts.Count(x => x.Status == ExamAttemptService.InProgress);
            report.NeedsReview = attempts.Count(x => x.ReviewStatus == "NeedsReview");
            report.Flagged = attempts.Count(x => x.ReviewStatus == "Flagged");
            report.CompletionRate = attempts.Count == 0 ? null : Math.Round(100m * report.Submitted / attempts.Count, 1);
            return report;
        }
    }
}
