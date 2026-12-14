using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.Interview;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services.Interview;

namespace TalentSphereAPI.Services.Assistant
{
    /// <summary>
    /// Student tools. Every query is keyed on the caller's StudentId and OrganizationId from the token; the model
    /// cannot point a student tool at another student (there is no studentId argument here at all).
    /// </summary>
    public static class StudentData
    {
        public sealed record CourseRow(int CourseId, string CourseName, string Level, string Duration, string BatchName, DateTime Start, DateTime End, string BatchStatus, string Mentor);

        public static async Task<List<CourseRow>> CoursesAsync(ApplicationDbContext db, int studentId, int organizationId, CancellationToken ct) =>
            (await db.StudentEnrollments.AsNoTracking()
                .Where(e => e.StudentId == studentId && e.OrganizationId == organizationId && e.IsActive
                            && e.Course.OrganizationId == organizationId && e.Batch.OrganizationId == organizationId && e.Batch.CourseId == e.CourseId)
                .OrderBy(e => e.EnrolledAt)
                .Select(e => new { e.CourseId, e.Course.CourseName, e.Course.Level, e.Course.Duration, e.Batch.BatchName, e.Batch.StartDate, e.Batch.EndDate, Status = e.Batch.Status.ToString(), e.Batch.Mentor.FirstName, e.Batch.Mentor.LastName })
                .ToListAsync(ct))
            .Select(e => new CourseRow(e.CourseId, e.CourseName, e.Level, e.Duration, e.BatchName, e.StartDate, e.EndDate, e.Status, $"{e.FirstName} {e.LastName}".Trim()))
            .ToList();

        /// <summary>Share of the batch's dates already passed (the server has no lesson-by-lesson progress).</summary>
        public static decimal? Timeline(DateTime start, DateTime end, DateTime now)
        {
            if (end <= start) return null;
            if (now <= start) return 0;
            if (now >= end) return 100;
            return Math.Round((decimal)((now - start).TotalDays / (end - start).TotalDays * 100), 0);
        }

        public static IEnumerable<string> WeakTopics(InterviewProgressReportDto progress) =>
            progress.Areas.Where(a => a.Score < 60).OrderBy(a => a.Score).Select(a => a.Area)
                .Concat(progress.RecurringMissingConcepts.OrderByDescending(c => c.Times).Select(c => c.Concept))
                .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    public class MyOverviewTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IStudentAssessmentService _assessments;
        private readonly IInterviewSessionService _interviews;
        public MyOverviewTool(ApplicationDbContext db, IStudentAssessmentService assessments, IInterviewSessionService interviews)
        { _db = db; _assessments = assessments; _interviews = interviews; }

        public override string Name => "my_overview";
        public override string Description => "Summary of the student's dashboard: active courses, assessments to take, assessment average, interview practice and mentor. No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => StudentOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var s = caller.AsStudent();
            var courses = await StudentData.CoursesAsync(_db, s.StudentId, s.OrganizationId, ct);
            var available = await _assessments.GetAvailableAssessmentsAsync(s.StudentId);
            var performance = await _assessments.GetStudentAssessmentPerformanceAsync(s.StudentId);
            var progress = await _interviews.GetProgressAsync(s.StudentId, s.OrganizationId, 10, ct);
            var toTake = available.Count(a => !a.AlreadySubmitted || a.CanRetake);
            var latest = progress.Sessions.OrderByDescending(p => p.CompletedAt).FirstOrDefault();

            var r = new ToolResult
            {
                Data = new
                {
                    activeCourses = courses.Select(c => c.CourseName),
                    assessmentsToTake = toTake,
                    assessmentsTaken = performance?.AssessmentsTaken ?? 0,
                    assessmentAveragePercent = performance?.AveragePercentage,
                    passed = performance?.PassedAssessments ?? 0,
                    failed = performance?.FailedAssessments ?? 0,
                    interviewsCompleted = progress.TotalCompleted,
                    latestInterviewScore = latest?.OverallScore,
                    mentors = courses.Select(c => c.Mentor).Where(m => m.Length > 0).Distinct(),
                },
                Summary = $"You have {courses.Count} active course(s), {toTake} assessment(s) to take and {progress.TotalCompleted} completed practice interview(s).",
            };
            r.Blocks.Add(AssistantBlock.StatsBlock("Your dashboard",
                Stat.Of("Active courses", courses.Count),
                Stat.Of("Assessments to take", toTake),
                Stat.Of("Assessment average", Stat.Pct(performance?.AssessmentsTaken > 0 ? performance.AveragePercentage : null), $"{performance?.AssessmentsTaken ?? 0} taken"),
                Stat.Of("Practice interviews", progress.TotalCompleted, latest == null ? null : $"Latest {Stat.Fmt(latest.OverallScore)}/100")));
            r.Links.Add(new() { Label = "Open dashboard", Path = "/student/dashboard" });
            return r;
        }
    }

    public class MyCoursesTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        public MyCoursesTool(ApplicationDbContext db) => _db = db;

        public override string Name => "my_courses";
        public override string Description => "The student's enrolled courses with batch, dates, batch timeline and mentor. No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => StudentOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var s = caller.AsStudent();
            var now = DateTime.UtcNow;
            var courses = await StudentData.CoursesAsync(_db, s.StudentId, s.OrganizationId, ct);
            var r = new ToolResult
            {
                Data = new
                {
                    note = "Lesson-by-lesson progress is not tracked on the server; batchTimelinePercent is the share of the batch's dates that has passed.",
                    courses = courses.Select(c => new { c.CourseName, c.Level, c.Duration, batch = c.BatchName, start = c.Start.ToString("yyyy-MM-dd"), end = c.End.ToString("yyyy-MM-dd"), c.BatchStatus, batchTimelinePercent = StudentData.Timeline(c.Start, c.End, now), mentor = c.Mentor }),
                },
                Summary = courses.Count == 0 ? "You have no active course enrollments." : $"You are enrolled in {courses.Count} course(s): {string.Join(", ", courses.Select(c => c.CourseName))}.",
            };
            if (courses.Count > 0)
                r.Blocks.Add(AssistantBlock.TableBlock("Your courses", new[] { "Course", "Batch", "Dates", "Batch timeline", "Mentor" },
                    courses.Select(c => new[] { c.CourseName, c.BatchName, $"{Stat.Date(c.Start)} – {Stat.Date(c.End)}", Stat.Pct(StudentData.Timeline(c.Start, c.End, now)), c.Mentor.Length > 0 ? c.Mentor : "—" }),
                    "Batch timeline is how much of the batch's dates has passed, not lesson progress."));
            r.Links.Add(new() { Label = "My courses", Path = "/student/courses" });
            return r;
        }
    }

    public class MyAssessmentsTool : AssistantToolBase
    {
        private readonly IStudentAssessmentService _assessments;
        public MyAssessmentsTool(IStudentAssessmentService assessments) => _assessments = assessments;

        public override string Name => "my_assessments";
        public override string Description => "The student's assessments: ones open to take now and recent results with scores. No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => StudentOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var s = caller.AsStudent();
            var available = await _assessments.GetAvailableAssessmentsAsync(s.StudentId);
            var performance = await _assessments.GetStudentAssessmentPerformanceAsync(s.StudentId);
            var results = performance?.Results.Where(x => x.SubmittedAt != null).OrderByDescending(x => x.SubmittedAt).Take(10).ToList() ?? new();
            var open = available.Where(a => !a.AlreadySubmitted || a.CanRetake).ToList();

            var r = new ToolResult
            {
                Data = new
                {
                    openToTake = open.Select(a => new { a.Title, a.CourseName, closes = a.EndDate.ToString("yyyy-MM-dd"), a.DurationMinutes, retake = a.CanRetake }),
                    recentResults = results.Select(x => new { x.AssessmentTitle, x.Percentage, x.Result, submitted = x.SubmittedAt?.ToString("yyyy-MM-dd"), x.CorrectAnswers, x.TotalQuestions }),
                    averagePercent = performance?.AveragePercentage,
                    passed = performance?.PassedAssessments ?? 0,
                    failed = performance?.FailedAssessments ?? 0,
                },
                Summary = $"{open.Count} assessment(s) are open for you; {results.Count} recent result(s).",
            };
            if (open.Count > 0)
                r.Blocks.Add(AssistantBlock.TableBlock("Open to take", new[] { "Assessment", "Course", "Closes", "Time" },
                    open.Select(a => new[] { a.Title, a.CourseName, Stat.Date(a.EndDate), $"{a.DurationMinutes} min" + (a.CanRetake ? " · retake" : "") })));
            if (results.Count > 0)
                r.Blocks.Add(AssistantBlock.TableBlock("Recent results", new[] { "Assessment", "Score", "Result", "Submitted" },
                    results.Select(x => new[] { x.AssessmentTitle, Stat.Pct(x.Percentage), x.Result, Stat.Date(x.SubmittedAt) })));
            if (open.Count == 0 && results.Count == 0) r.Blocks.Add(AssistantBlock.NoticeBlock("No assessments are assigned to you yet."));
            r.Links.Add(new() { Label = "My assessments", Path = "/student/assessments" });
            return r;
        }
    }

    public class MyInterviewProgressTool : AssistantToolBase
    {
        private readonly IInterviewSessionService _interviews;
        private readonly IInterviewMentorService _mentoring;
        public MyInterviewProgressTool(IInterviewSessionService interviews, IInterviewMentorService mentoring) { _interviews = interviews; _mentoring = mentoring; }

        public override string Name => "my_interview_progress";
        public override string Description => "The student's AI Interview Coach practice over time: scores per interview, scores by topic area, concepts repeatedly missed, and mentor recommendations. No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => StudentOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var s = caller.AsStudent();
            var p = await _interviews.GetProgressAsync(s.StudentId, s.OrganizationId, 10, ct);
            var recs = await _mentoring.GetRecommendationsAsync(s, ct);
            var r = new ToolResult
            {
                Data = new
                {
                    p.TotalCompleted,
                    interviews = p.Sessions.OrderBy(x => x.CompletedAt).Select(x => new { x.SessionId, completed = x.CompletedAt.ToString("yyyy-MM-dd"), x.Mode, x.JobRole, x.Difficulty, x.OverallScore }),
                    areas = p.Areas.Select(a => new { a.Area, a.Score, a.Questions }),
                    recurringMissedConcepts = p.RecurringMissingConcepts.Take(10).Select(c => new { c.Concept, c.Times }),
                    mentorRecommendations = recs.Select(x => new { x.MentorName, x.RecommendedMode, x.RecommendedDifficulty, x.RecommendedTopic }),
                    disclaimer = p.Disclaimer,
                },
                Summary = p.TotalCompleted == 0 ? "You have not completed a practice interview yet." : $"You have completed {p.TotalCompleted} practice interview(s).",
            };
            if (p.TotalCompleted == 0)
                r.Blocks.Add(AssistantBlock.NoticeBlock("No completed practice interviews yet. Start one in the AI Interview Coach."));
            else
            {
                r.Blocks.Add(AssistantBlock.TableBlock("Your interviews", new[] { "Date", "Type", "Role", "Score" },
                    p.Sessions.OrderByDescending(x => x.CompletedAt).Take(8).Select(x => new[] { Stat.Date(x.CompletedAt), x.Mode, x.JobRole, Stat.Fmt(x.OverallScore) + "/100" })));
                if (p.Areas.Count > 0)
                    r.Blocks.Add(AssistantBlock.BarsBlock("Score by topic", p.Areas.OrderBy(a => a.Score).Take(8).Select(a => new AssistantBar { Label = a.Area, Value = a.Score }), "Practice scores, not a validated measure of employability."));
            }
            r.Links.Add(new() { Label = "Start a practice interview", Path = "/student/interview-coach/new" });
            r.Links.Add(new() { Label = "Interview history", Path = "/student/interview-coach/history" });
            return r;
        }
    }

    public class MyInterviewReportTool : AssistantToolBase
    {
        private readonly IInterviewSessionService _interviews;
        public MyInterviewReportTool(IInterviewSessionService interviews) => _interviews = interviews;

        public override string Name => "my_interview_report";
        public override string Description => "One of the student's interview reports: scores per question and area, strong and weak areas, missed concepts, mentor feedback. Argument sessionId (optional; latest completed interview when omitted).";
        public override IReadOnlyCollection<CopilotRole> Roles => StudentOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var s = caller.AsStudent();
            var sessionId = args.SessionId;
            if (sessionId == null)
            {
                var history = await _interviews.GetHistoryAsync(s.StudentId, s.OrganizationId, 1, 20, ct);
                sessionId = history.Items.Where(i => i.Status == "Completed").OrderByDescending(i => i.CompletedAt).FirstOrDefault()?.Id;
                if (sessionId == null) throw new AssistantToolException("NOT_FOUND", "You have no completed interview to explain yet.");
            }
            // GetReportAsync only returns the caller's own session (404 otherwise).
            var rep = await _interviews.GetReportAsync(s.StudentId, s.OrganizationId, sessionId.Value, ct);
            return ReportResult(rep, $"/student/interview-coach/session/{rep.SessionId}/report");
        }

        internal static ToolResult ReportResult(InterviewReportDto rep, string reportPath)
        {
            var r = new ToolResult
            {
                Data = new
                {
                    rep.SessionId, rep.Mode, rep.JobRole, rep.Difficulty,
                    completed = rep.CompletedAt?.ToString("yyyy-MM-dd"),
                    rep.OverallScore, rubricAverage = rep.RubricAverage, aiAverage = rep.AiAverage,
                    rep.QuestionsAnswered, rep.QuestionsSkipped, rep.CompletionStatus,
                    areas = rep.AreaScores.Select(a => new { a.Area, a.Score }),
                    rep.StrongAreas, rep.WeakAreas,
                    missedConcepts = rep.MissingConcepts.Take(12),
                    rep.RecommendedTopics,
                    questions = rep.Questions.Select(q => new
                    {
                        q.Question.Text, q.Question.Technology, q.IsSkipped,
                        score = q.Evaluation?.FinalScore,
                        missed = q.Evaluation?.MissingConcepts.Take(5),
                        feedback = q.Evaluation?.Feedback,
                    }),
                    mentorFeedback = rep.MentorFeedback.Select(m => new { m.MentorName, m.IsReviewed, m.RecommendedTopic }),
                    scoringNote = "Final score per answer = 40% rubric + 60% AI evaluation. " + rep.Disclaimer,
                },
                Summary = $"Interview {rep.SessionId} ({rep.Mode}, {rep.JobRole}): overall {Stat.Fmt(rep.OverallScore)}/100. Weak areas: {(rep.WeakAreas.Count > 0 ? string.Join(", ", rep.WeakAreas) : "none flagged")}.",
            };
            r.Blocks.Add(AssistantBlock.StatsBlock($"Interview {rep.SessionId} · {rep.Mode}",
                Stat.Of("Overall", Stat.Fmt(rep.OverallScore) + "/100"),
                Stat.Of("Rubric average", Stat.Fmt(rep.RubricAverage)),
                Stat.Of("AI average", rep.AiAverage == null ? "—" : Stat.Fmt(rep.AiAverage.Value)),
                Stat.Of("Answered", $"{rep.QuestionsAnswered}/{rep.QuestionsAsked}")));
            if (rep.AreaScores.Count > 0)
                r.Blocks.Add(AssistantBlock.BarsBlock("Score by area", rep.AreaScores.Select(a => new AssistantBar { Label = a.Area, Value = a.Score }), "Practice scores, not a validated measure of employability."));
            r.Links.Add(new() { Label = "Open the full report", Path = reportPath });
            return r;
        }
    }

    public class MySkillGapsTool : AssistantToolBase
    {
        private readonly IInterviewSessionService _interviews;
        private readonly IStudentAssessmentService _assessments;
        public MySkillGapsTool(IInterviewSessionService interviews, IStudentAssessmentService assessments) { _interviews = interviews; _assessments = assessments; }

        public override string Name => "my_skill_gaps";
        public override string Description => "The student's weak topics from interview practice (low-scoring areas, repeatedly missed concepts) and failed or low assessments. No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => StudentOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var s = caller.AsStudent();
            var p = await _interviews.GetProgressAsync(s.StudentId, s.OrganizationId, 10, ct);
            var perf = await _assessments.GetStudentAssessmentPerformanceAsync(s.StudentId);
            var weakAssessments = perf?.Results.Where(x => x.SubmittedAt != null && (x.Result == "Fail" || x.Percentage < 60))
                .OrderBy(x => x.Percentage).Take(6).ToList() ?? new();
            var weakTopics = StudentData.WeakTopics(p).Take(10).ToList();

            var r = new ToolResult
            {
                Data = new
                {
                    interviewAreas = p.Areas.OrderBy(a => a.Score).Select(a => new { a.Area, a.Score, a.Questions }),
                    weakTopics,
                    recurringMissedConcepts = p.RecurringMissingConcepts.Take(10).Select(c => new { c.Concept, c.Times }),
                    weakAssessments = weakAssessments.Select(x => new { x.AssessmentTitle, x.Percentage, x.Result }),
                    evidence = $"{p.TotalCompleted} completed interview(s), {perf?.AssessmentsTaken ?? 0} assessment(s) taken",
                },
                Summary = weakTopics.Count == 0 && weakAssessments.Count == 0
                    ? "There is not enough interview or assessment data yet to identify skill gaps."
                    : $"Topics to work on: {string.Join(", ", weakTopics.Concat(weakAssessments.Select(a => a.AssessmentTitle)).Take(8))}.",
            };
            if (p.Areas.Count > 0)
                r.Blocks.Add(AssistantBlock.BarsBlock("Interview score by topic", p.Areas.OrderBy(a => a.Score).Take(8).Select(a => new AssistantBar { Label = a.Area, Value = a.Score }), "Lowest first. Practice scores, not a validated measure."));
            if (weakAssessments.Count > 0)
                r.Blocks.Add(AssistantBlock.TableBlock("Assessments to revisit", new[] { "Assessment", "Score", "Result" }, weakAssessments.Select(x => new[] { x.AssessmentTitle, Stat.Pct(x.Percentage), x.Result })));
            if (r.Blocks.Count == 0) r.Blocks.Add(AssistantBlock.NoticeBlock("Complete a practice interview or an assessment so I can find your skill gaps from real results."));
            return r;
        }
    }

    public class MyMentorTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        public MyMentorTool(ApplicationDbContext db) => _db = db;

        public override string Name => "my_mentor";
        public override string Description => "The student's assigned mentor(s) (personal mentor and batch mentors) and how to contact them in Kini. No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => StudentOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var s = caller.AsStudent();
            var personal = await _db.Students.AsNoTracking()
                .Where(x => x.StudentId == s.StudentId && x.OrganizationId == s.OrganizationId && x.Mentor != null && !x.Mentor.IsDeleted && x.Mentor.OrganizationId == s.OrganizationId)
                .Select(x => new { x.Mentor!.FirstName, x.Mentor.LastName, x.Mentor.PublicTitle }).FirstOrDefaultAsync(ct);
            var batch = (await StudentData.CoursesAsync(_db, s.StudentId, s.OrganizationId, ct)).Where(c => c.Mentor.Length > 0).ToList();
            var rows = new List<(string Name, string Role)>();
            if (personal != null) rows.Add((Name2(personal.FirstName, personal.LastName), personal.PublicTitle ?? "Personal mentor"));
            foreach (var c in batch) if (!rows.Any(x => x.Name == c.Mentor)) rows.Add((c.Mentor, $"Mentor for {c.CourseName} ({c.BatchName})"));

            var r = new ToolResult
            {
                Data = new { mentors = rows.Select(x => new { name = x.Name, role = x.Role }) },
                Summary = rows.Count == 0 ? "No mentor is assigned to you yet." : $"Your mentor(s): {string.Join(", ", rows.Select(x => x.Name))}.",
            };
            r.Blocks.Add(rows.Count == 0
                ? AssistantBlock.NoticeBlock("No mentor is assigned to you yet. Your institute assigns mentors.")
                : AssistantBlock.TableBlock("Your mentors", new[] { "Mentor", "Role" }, rows.Select(x => new[] { x.Name, x.Role })));
            r.Links.Add(new() { Label = "Open mentor chat", Path = "/student/mentor-chat" });
            return r;
        }
    }

    public class MyPaymentsTool : AssistantToolBase
    {
        private readonly IStudentEnrollmentQueryService _enrollments;
        public MyPaymentsTool(IStudentEnrollmentQueryService enrollments) => _enrollments = enrollments;

        public override string Name => "my_payments";
        public override string Description => "The student's enrollment applications and payments with their status (pending, verified, rejected). No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => StudentOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            if (caller.UserId == null) throw new AssistantToolException("NOT_FOUND", "Your sign-in has no user account for payments.");
            var enrollments = (await _enrollments.GetEnrollmentsAsync(caller.UserId.Value, null, false, 1, 20, ct)).Data.ToList();
            var payments = await _enrollments.GetPaymentsAsync(caller.UserId.Value, ct);
            var r = new ToolResult
            {
                // Amounts and statuses only: UTR and transaction numbers stay out of the AI prompt.
                Data = new
                {
                    enrollments = enrollments.Select(e => new { e.CourseName, e.EnrollmentStatus, e.PaymentStatus, e.CourseFee, e.Currency, e.CourseAccess }),
                    payments = payments.Take(10).Select(p => new { p.CourseName, p.Amount, p.Status, submitted = p.SubmittedAt.ToString("yyyy-MM-dd"), verified = p.VerifiedAt?.ToString("yyyy-MM-dd") }),
                },
                Summary = $"{enrollments.Count} enrollment(s) and {payments.Count} payment(s) on record.",
            };
            if (enrollments.Count > 0)
                r.Blocks.Add(AssistantBlock.TableBlock("Your enrollments", new[] { "Course", "Enrollment", "Payment", "Fee" },
                    enrollments.Select(e => new[] { e.CourseName, e.EnrollmentStatus, e.PaymentStatus, Stat.Money(e.CourseFee, e.Currency) })));
            if (payments.Count > 0)
                r.Blocks.Add(AssistantBlock.TableBlock("Your payments", new[] { "Course", "Amount", "Status", "Submitted" },
                    payments.Take(10).Select(p => new[] { p.CourseName, Stat.Money(p.Amount), p.Status, Stat.Date(p.SubmittedAt) })));
            if (r.Blocks.Count == 0) r.Blocks.Add(AssistantBlock.NoticeBlock("No enrollment applications or payments are on record for your account."));
            r.Links.Add(new() { Label = "My payments", Path = "/student/payments" });
            return r;
        }
    }

    public class MyCertificatesTool : AssistantToolBase
    {
        private readonly IStudentAssessmentService _assessments;
        public MyCertificatesTool(IStudentAssessmentService assessments) => _assessments = assessments;

        public override string Name => "my_certificates";
        public override string Description => "The student's assessment certificates (one per passed assessment). No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => StudentOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var s = caller.AsStudent();
            var perf = await _assessments.GetStudentAssessmentPerformanceAsync(s.StudentId);
            var passed = perf?.Results.Where(x => x.Result == "Pass" && x.SubmittedAt != null)
                .GroupBy(x => x.AssessmentId).Select(g => g.OrderByDescending(x => x.Percentage).First()).ToList() ?? new();
            var r = new ToolResult
            {
                Data = new
                {
                    note = "Kini issues a certificate for each passed assessment. Course completion certificates are not recorded on the server.",
                    certificates = passed.Select(x => new { x.AssessmentTitle, x.CourseName, x.Percentage, passedOn = x.SubmittedAt?.ToString("yyyy-MM-dd") }),
                },
                Summary = passed.Count == 0 ? "You have no assessment certificates yet: pass an assessment to earn one." : $"You have {passed.Count} assessment certificate(s).",
            };
            r.Blocks.Add(passed.Count == 0
                ? AssistantBlock.NoticeBlock("No certificates yet. Each passed assessment gives you a certificate.")
                : AssistantBlock.TableBlock("Your assessment certificates", new[] { "Assessment", "Course", "Score", "Passed on" },
                    passed.Select(x => new[] { x.AssessmentTitle, x.CourseName, Stat.Pct(x.Percentage), Stat.Date(x.SubmittedAt) })));
            r.Links.Add(new() { Label = "My certificates", Path = "/student/certificates" });
            return r;
        }
    }

    /// <summary>The caller's own institute's active courses. Shared by students (recommendations) and mentors (resources).</summary>
    public class CourseCatalogTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        public CourseCatalogTool(ApplicationDbContext db) => _db = db;

        public override string Name => "course_catalog";
        public override string Description => "Active courses offered by the user's own institute (name, level, duration, description). Optional argument topic to filter by name or description.";
        public override IReadOnlyCollection<CopilotRole> Roles => new[] { CopilotRole.Student, CopilotRole.Mentor };
        public override string? Permission => "Courses:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var topic = CleanTopic(args.Topic);
            var q = _db.Courses.AsNoTracking().Where(c => c.OrganizationId == caller.OrganizationId && c.Status && !c.IsArchived);
            if (topic != null) q = q.Where(c => c.CourseName.Contains(topic) || (c.Description != null && c.Description.Contains(topic)));
            var courses = await q.OrderBy(c => c.CourseName).Take(15)
                .Select(c => new { c.CourseId, c.CourseName, c.Level, c.Duration, c.Description }).ToListAsync(ct);
            var r = new ToolResult
            {
                Data = new { topic, courses = courses.Select(c => new { c.CourseName, c.Level, c.Duration, description = c.Description == null ? null : c.Description.Length > 200 ? c.Description[..200] : c.Description }) },
                Summary = courses.Count == 0 ? "No matching courses are offered by your institute." : $"Courses offered: {string.Join(", ", courses.Select(c => c.CourseName))}.",
            };
            r.Blocks.Add(courses.Count == 0
                ? AssistantBlock.NoticeBlock(topic == null ? "Your institute has no active courses listed." : $"No active course matches \"{topic}\".")
                : AssistantBlock.TableBlock("Courses at your institute", new[] { "Course", "Level", "Duration" }, courses.Select(c => new[] { c.CourseName, c.Level, c.Duration })));
            return r;
        }
    }

    public class LearningRoadmapTool : AssistantToolBase
    {
        private readonly MySkillGapsTool _gaps;
        private readonly CourseCatalogTool _catalog;
        private readonly MyCoursesTool _courses;
        public LearningRoadmapTool(MySkillGapsTool gaps, CourseCatalogTool catalog, MyCoursesTool courses) { _gaps = gaps; _catalog = catalog; _courses = courses; }

        public override string Name => "build_learning_roadmap";
        public override string Description => "Material for a personal learning roadmap: the student's skill gaps, current courses and the institute's courses. Optional argument topic (a goal such as 'React developer').";
        public override IReadOnlyCollection<CopilotRole> Roles => StudentOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var goal = CleanTopic(args.Topic);
            var gaps = await _gaps.RunAsync(caller, args, ct);
            var mine = await _courses.RunAsync(caller, args, ct);
            var catalog = await _catalog.RunAsync(caller, new ToolArgs(), ct);
            var r = new ToolResult
            {
                Data = new { goal, skillGaps = gaps.Data, currentCourses = mine.Data, institutionCourses = catalog.Data },
                Summary = gaps.Summary,
                AnswerHint = "Write a week-by-week learning roadmap (4–8 weeks) that starts with the weakest topics in skillGaps, uses the student's current courses, and only recommends courses that appear in institutionCourses. Add one practice interview checkpoint every two weeks. Do not invent scores.",
                NeedsAi = true,
            };
            r.Blocks.AddRange(gaps.Blocks.Where(b => b.Type != "notice"));
            r.Links.Add(new() { Label = "Practice interview", Path = "/student/interview-coach/new" });
            return r;
        }
    }

    public class PracticeQuestionsTool : AssistantToolBase
    {
        private readonly IInterviewSessionService _interviews;
        public PracticeQuestionsTool(IInterviewSessionService interviews) => _interviews = interviews;

        public override string Name => "practice_questions";
        public override string Description => "Material for practice interview questions aimed at the student's weak topics. Optional arguments topic, difficulty (Beginner/Intermediate/Advanced), count (1–10), sessionId (focus on one interview's missed concepts).";
        public override IReadOnlyCollection<CopilotRole> Roles => StudentOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var s = caller.AsStudent();
            var topic = CleanTopic(args.Topic);
            var difficulty = Difficulty(args.Difficulty);
            var count = Count(args.Count, 5, 10);
            List<string> focus;
            if (args.SessionId != null)
            {
                var rep = await _interviews.GetReportAsync(s.StudentId, s.OrganizationId, args.SessionId.Value, ct);
                focus = rep.WeakAreas.Concat(rep.MissingConcepts).Distinct().Take(10).ToList();
            }
            else
            {
                focus = StudentData.WeakTopics(await _interviews.GetProgressAsync(s.StudentId, s.OrganizationId, 10, ct)).Take(10).ToList();
            }
            var r = new ToolResult
            {
                Data = new { topic, difficulty, count, weakTopicsFromInterviews = focus },
                Summary = focus.Count == 0 ? "No weak topics recorded yet." : $"Weak topics: {string.Join(", ", focus)}.",
                AnswerHint = $"Write {count} {difficulty} practice interview questions{(topic == null ? " covering weakTopicsFromInterviews" : $" about {topic}")}. For each, add one line on what a strong answer covers. Do not give scores.",
                NeedsAi = true,
            };
            r.Links.Add(new() { Label = "Practise in the Interview Coach", Path = "/student/interview-coach/new" });
            return r;
        }
    }
}
