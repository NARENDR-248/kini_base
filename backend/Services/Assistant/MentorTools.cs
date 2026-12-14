using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services.Interview;
using TalentSphereAPI.Services.Interview.Ai;

namespace TalentSphereAPI.Services.Assistant
{
    /// <summary>
    /// Mentor tools. A studentId from the planner or the page is only a request: every tool checks it against the
    /// mentor's assigned students (the Interview Coach's assignment rule) before reading anything. Students who are
    /// not assigned, or belong to another institute, get the same answer, so their existence is not revealed.
    /// </summary>
    public static class MentorData
    {
        public static async Task<int> AssignedStudentAsync(IInterviewAccessGuard guard, AssistantCaller caller, int? studentId, CancellationToken ct)
        {
            if (studentId is not > 0) throw new AssistantToolException("INVALID_ARGUMENT", "Tell me which student you mean (open their page or pick them from your student list).");
            if (!await guard.IsAssignedAsync(caller.AsMentor(), studentId.Value, ct))
                throw new AssistantToolException("STUDENT_NOT_ASSIGNED", "That student is not assigned to you, so I can't show their data.");
            return studentId.Value;
        }

        public sealed record AssessmentStats(int StudentId, int Taken, int Passed, int Failed, decimal? Average);

        /// <summary>Submitted assessment results of the given students, on the institute's own assessments.</summary>
        public static async Task<Dictionary<int, AssessmentStats>> AssessmentStatsAsync(ApplicationDbContext db, int organizationId, IReadOnlyCollection<int> studentIds, CancellationToken ct)
        {
            var rows = await db.StudentAssessments.AsNoTracking()
                .Where(a => studentIds.Contains(a.StudentId) && a.SubmittedAt != null && a.Assessment.Course.OrganizationId == organizationId)
                .GroupBy(a => a.StudentId)
                .Select(g => new
                {
                    StudentId = g.Key,
                    Taken = g.Count(),
                    Passed = g.Count(a => a.Result == "Pass"),
                    Failed = g.Count(a => a.Result == "Fail"),
                    Average = (decimal?)g.Average(a => a.Percentage),
                })
                .ToListAsync(ct);
            return rows.ToDictionary(r => r.StudentId, r => new AssessmentStats(r.StudentId, r.Taken, r.Passed, r.Failed, r.Average == null ? null : Math.Round(r.Average.Value, 1)));
        }
    }

    public class MentorOverviewTool : AssistantToolBase
    {
        private readonly IInterviewSessionService _interviews;
        private readonly IMentorDashboardService _dashboard;
        public MentorOverviewTool(IInterviewSessionService interviews, IMentorDashboardService dashboard) { _interviews = interviews; _dashboard = dashboard; }

        public override string Name => "mentor_overview";
        public override string Description => "The mentor's dashboard: number of assigned students, interviews waiting for review, today's and upcoming classes. No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => MentorOnly;
        public override string? Permission => "Dashboard:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var m = caller.AsMentor();
            var students = await _interviews.GetAssignedStudentsAsync(m, ct);
            var today = await _dashboard.GetTodayClassesAsync(m.MentorId);
            var upcoming = await _dashboard.GetUpcomingClassesAsync(m.MentorId);
            var awaiting = students.Sum(s => s.AwaitingReview);
            var r = new ToolResult
            {
                Data = new { assignedStudents = students.Count, interviewsAwaitingReview = awaiting, classesToday = today.Count, upcomingClasses = upcoming.Count, nextClass = upcoming.Select(c => new { c.ClassTitle, c.BatchName, date = c.ScheduledDate.ToString("yyyy-MM-dd") }).FirstOrDefault() },
                Summary = $"{students.Count} assigned student(s), {awaiting} interview(s) awaiting your review, {today.Count} class(es) today.",
            };
            r.Blocks.Add(AssistantBlock.StatsBlock("Your mentoring",
                Stat.Of("Assigned students", students.Count),
                Stat.Of("Interviews to review", awaiting),
                Stat.Of("Classes today", today.Count),
                Stat.Of("Upcoming classes", upcoming.Count)));
            r.Links.Add(new() { Label = "Mentor dashboard", Path = "/mentor/dashboard" });
            return r;
        }
    }

    public class AssignedStudentsTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IInterviewSessionService _interviews;
        public AssignedStudentsTool(ApplicationDbContext db, IInterviewSessionService interviews) { _db = db; _interviews = interviews; }

        public override string Name => "assigned_students";
        public override string Description => "The mentor's assigned students with studentId, batch, assessment average and pass/fail counts, interview average, latest score, change and reviews pending. Use it to list or compare students. No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => MentorOnly;
        public override string? Permission => "Students:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var m = caller.AsMentor();
            var students = await _interviews.GetAssignedStudentsAsync(m, ct);
            var stats = await MentorData.AssessmentStatsAsync(_db, m.OrganizationId, students.Select(s => s.StudentId).ToList(), ct);
            var rows = students.Select(s => new
            {
                s.StudentId, s.Name, batch = s.BatchName,
                assessmentAverage = stats.GetValueOrDefault(s.StudentId)?.Average,
                assessmentsTaken = stats.GetValueOrDefault(s.StudentId)?.Taken ?? 0,
                failed = stats.GetValueOrDefault(s.StudentId)?.Failed ?? 0,
                interviewsCompleted = s.Completed, interviewAverage = s.AverageScore, latestInterview = s.LatestScore, interviewChange = s.ScoreChange, s.AwaitingReview,
            }).ToList();
            var r = new ToolResult
            {
                Data = new { count = rows.Count, students = rows },
                Summary = rows.Count == 0 ? "No students are assigned to you." : $"You have {rows.Count} assigned student(s).",
            };
            r.Blocks.Add(rows.Count == 0
                ? AssistantBlock.NoticeBlock("No students are assigned to you yet.")
                : AssistantBlock.TableBlock("Your students", new[] { "Student", "Batch", "Assessment avg", "Failed", "Interview avg", "Latest", "To review" },
                    rows.Select(x => new[] { x.Name, x.batch ?? "—", Stat.Pct(x.assessmentAverage), x.failed.ToString(), x.interviewAverage == null ? "—" : Stat.Fmt(x.interviewAverage.Value), x.latestInterview == null ? "—" : Stat.Fmt(x.latestInterview.Value), x.AwaitingReview.ToString() })));
            r.Links.Add(new() { Label = "Interview Coach students", Path = "/mentor/interview-coach" });
            return r;
        }
    }

    public class StudentPerformanceTool : AssistantToolBase
    {
        private readonly IInterviewAccessGuard _guard;
        private readonly IStudentAssessmentService _assessments;
        private readonly IInterviewSessionService _interviews;
        private readonly ApplicationDbContext _db;
        public StudentPerformanceTool(IInterviewAccessGuard guard, IStudentAssessmentService assessments, IInterviewSessionService interviews, ApplicationDbContext db)
        { _guard = guard; _assessments = assessments; _interviews = interviews; _db = db; }

        public override string Name => "student_performance";
        public override string Description => "One assigned student's performance: assessment results, interview scores over time, weak topic areas, missed concepts. Argument studentId (required).";
        public override IReadOnlyCollection<CopilotRole> Roles => MentorOnly;
        public override string? Permission => "Assessments:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var studentId = await MentorData.AssignedStudentAsync(_guard, caller, args.StudentId, ct);
            var name = await _db.Students.AsNoTracking().Where(s => s.StudentId == studentId).Select(s => s.FirstName + " " + s.LastName).FirstAsync(ct);
            var perf = await _assessments.GetStudentAssessmentPerformanceAsync(studentId);
            var p = await _interviews.GetProgressAsync(studentId, caller.OrganizationId, 10, ct);
            var results = perf?.Results.Where(x => x.SubmittedAt != null).OrderByDescending(x => x.SubmittedAt).Take(10).ToList() ?? new();
            var r = new ToolResult
            {
                Data = new
                {
                    studentId, name,
                    assessments = new { taken = perf?.AssessmentsTaken ?? 0, passed = perf?.PassedAssessments ?? 0, failed = perf?.FailedAssessments ?? 0, averagePercent = perf?.AveragePercentage, recent = results.Select(x => new { x.AssessmentTitle, x.Percentage, x.Result }) },
                    interviews = new { p.TotalCompleted, trend = p.Sessions.OrderBy(x => x.CompletedAt).Select(x => new { completed = x.CompletedAt.ToString("yyyy-MM-dd"), x.Mode, x.OverallScore }), areas = p.Areas.OrderBy(a => a.Score).Select(a => new { a.Area, a.Score }), missedConcepts = p.RecurringMissingConcepts.Take(8).Select(c => new { c.Concept, c.Times }) },
                },
                Summary = $"{name}: {perf?.AssessmentsTaken ?? 0} assessment(s) taken (average {Stat.Pct(perf?.AssessmentsTaken > 0 ? perf.AveragePercentage : null)}), {p.TotalCompleted} interview(s) completed.",
            };
            r.Blocks.Add(AssistantBlock.StatsBlock(name,
                Stat.Of("Assessment average", Stat.Pct(perf?.AssessmentsTaken > 0 ? perf.AveragePercentage : null)),
                Stat.Of("Passed / failed", $"{perf?.PassedAssessments ?? 0} / {perf?.FailedAssessments ?? 0}"),
                Stat.Of("Interviews", p.TotalCompleted),
                Stat.Of("Latest interview", p.Sessions.OrderByDescending(x => x.CompletedAt).Select(x => Stat.Fmt(x.OverallScore)).FirstOrDefault() ?? "—")));
            if (p.Areas.Count > 0) r.Blocks.Add(AssistantBlock.BarsBlock("Interview score by topic", p.Areas.OrderBy(a => a.Score).Take(8).Select(a => new AssistantBar { Label = a.Area, Value = a.Score })));
            if (results.Count > 0) r.Blocks.Add(AssistantBlock.TableBlock("Recent assessments", new[] { "Assessment", "Score", "Result" }, results.Select(x => new[] { x.AssessmentTitle, Stat.Pct(x.Percentage), x.Result })));
            r.Links.Add(new() { Label = "Student's interviews", Path = $"/mentor/interview-coach/students/{studentId}" });
            r.Links.Add(new() { Label = "Message students", Path = "/mentor/messages" });
            return r;
        }
    }

    public class StudentsNeedingHelpTool : AssistantToolBase
    {
        private const int MaxStudents = 60;
        private readonly ApplicationDbContext _db;
        private readonly IInterviewSessionService _interviews;
        public StudentsNeedingHelpTool(ApplicationDbContext db, IInterviewSessionService interviews) { _db = db; _interviews = interviews; }

        public override string Name => "students_needing_help";
        public override string Description => "Assigned students who may need extra support, with the evidence (low or failed assessments, low interview scores, weak areas). Optional argument topic (for example 'JavaScript') to find students weak in that topic.";
        public override IReadOnlyCollection<CopilotRole> Roles => MentorOnly;
        public override string? Permission => "Assessments:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var m = caller.AsMentor();
            var topic = CleanTopic(args.Topic);
            var students = (await _interviews.GetAssignedStudentsAsync(m, ct)).Take(MaxStudents).ToList();
            var stats = await MentorData.AssessmentStatsAsync(_db, m.OrganizationId, students.Select(s => s.StudentId).ToList(), ct);
            var flagged = new List<(int Id, string Name, List<string> Reasons, decimal Severity)>();
            foreach (var s in students)
            {
                var reasons = new List<string>();
                decimal severity = 0;
                var a = stats.GetValueOrDefault(s.StudentId);
                if (topic == null)
                {
                    if (a?.Failed > 0) { reasons.Add($"{a.Failed} failed assessment(s)"); severity += 30 * a.Failed; }
                    if (a?.Average < 50) { reasons.Add($"assessment average {Stat.Pct(a.Average)}"); severity += 50 - a.Average.Value; }
                    if (s.AverageScore < 60) { reasons.Add($"interview average {Stat.Fmt(s.AverageScore.Value)}"); severity += 60 - s.AverageScore.Value; }
                    if (s.ScoreChange < -5) { reasons.Add($"latest interview down {Stat.Fmt(-s.ScoreChange.Value)} points"); severity += -s.ScoreChange.Value; }
                }
                else
                {
                    // Topic search: interview areas and missed concepts that mention the topic.
                    var p = await _interviews.GetProgressAsync(s.StudentId, m.OrganizationId, 10, ct);
                    foreach (var area in p.Areas.Where(x => x.Area.Contains(topic, StringComparison.OrdinalIgnoreCase) && x.Score < 60))
                    { reasons.Add($"{area.Area} interview score {Stat.Fmt(area.Score)}"); severity += 60 - area.Score; }
                    foreach (var c in p.RecurringMissingConcepts.Where(x => x.Concept.Contains(topic, StringComparison.OrdinalIgnoreCase)).Take(3))
                    { reasons.Add($"missed \"{c.Concept}\" {c.Times}×"); severity += 5 * c.Times; }
                }
                if (reasons.Count > 0) flagged.Add((s.StudentId, s.Name, reasons, severity));
            }
            flagged = flagged.OrderByDescending(f => f.Severity).ToList();
            var withData = students.Count(s => s.Completed > 0 || stats.ContainsKey(s.StudentId));
            var r = new ToolResult
            {
                Data = new { topic, studentsChecked = students.Count, studentsWithResults = withData, needingHelp = flagged.Select(f => new { studentId = f.Id, name = f.Name, evidence = f.Reasons }) },
                Summary = flagged.Count == 0
                    ? $"None of your {students.Count} student(s) show a problem{(topic == null ? "" : $" with {topic}")} in their results ({withData} have results)."
                    : $"{flagged.Count} student(s) may need help{(topic == null ? "" : $" with {topic}")}: {string.Join(", ", flagged.Take(6).Select(f => f.Name))}.",
            };
            r.Blocks.Add(flagged.Count == 0
                ? AssistantBlock.NoticeBlock($"No student shows a problem{(topic == null ? "" : $" with {topic}")} in their assessment or interview results. {students.Count - withData} of {students.Count} have no results yet.")
                : AssistantBlock.TableBlock(topic == null ? "Students who may need help" : $"Students weak in {topic}", new[] { "Student", "Evidence" },
                    flagged.Select(f => new[] { f.Name, string.Join("; ", f.Reasons) }),
                    "Based on assessment and interview practice results only."));
            return r;
        }
    }

    public class StudentInterviewsTool : AssistantToolBase
    {
        private readonly IInterviewAccessGuard _guard;
        private readonly IInterviewMentorService _mentoring;
        public StudentInterviewsTool(IInterviewAccessGuard guard, IInterviewMentorService mentoring) { _guard = guard; _mentoring = mentoring; }

        public override string Name => "student_interviews";
        public override string Description => "An assigned student's practice interviews (date, type, score, whether you reviewed them). Argument studentId (required).";
        public override IReadOnlyCollection<CopilotRole> Roles => MentorOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var studentId = await MentorData.AssignedStudentAsync(_guard, caller, args.StudentId, ct);
            var page = await _mentoring.GetStudentSessionsAsync(caller.AsMentor(), studentId, 1, 10, ct);
            var done = page.Items.Where(i => i.Status == "Completed").ToList();
            var r = new ToolResult
            {
                Data = new { studentId, total = page.Total, interviews = page.Items.Select(i => new { sessionId = i.Id, i.Status, i.Mode, i.JobRole, started = i.StartedAt.ToString("yyyy-MM-dd"), i.OverallScore, reviewedByYou = i.ReviewedByMe }) },
                Summary = $"{page.Total} interview(s); {done.Count(i => !i.ReviewedByMe)} completed one(s) not yet reviewed by you.",
            };
            r.Blocks.Add(page.Items.Count == 0
                ? AssistantBlock.NoticeBlock("This student has not practised an interview yet.")
                : AssistantBlock.TableBlock("Practice interviews", new[] { "Date", "Type", "Status", "Score", "Reviewed" },
                    page.Items.Select(i => new[] { Stat.Date(i.StartedAt), i.Mode, i.Status, i.OverallScore == null ? "—" : Stat.Fmt(i.OverallScore.Value), i.ReviewedByMe ? "Yes" : "No" })));
            r.Links.Add(new() { Label = "Open student's interviews", Path = $"/mentor/interview-coach/students/{studentId}" });
            return r;
        }
    }

    public class InterviewReviewTool : AssistantToolBase
    {
        private readonly IInterviewAccessGuard _guard;
        private readonly IInterviewSessionService _interviews;
        public InterviewReviewTool(IInterviewAccessGuard guard, IInterviewSessionService interviews) { _guard = guard; _interviews = interviews; }

        public override string Name => "interview_review";
        public override string Description => "The full report of one interview by an assigned student (scores, weak areas, missed concepts per question). Argument sessionId (required).";
        public override IReadOnlyCollection<CopilotRole> Roles => MentorOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var sessionId = RequireId(args.SessionId, "interview");
            var owner = await _interviews.SessionOwnerAsync(caller.OrganizationId, sessionId, ct);
            if (owner == null || !await _guard.IsAssignedAsync(caller.AsMentor(), owner.Value, ct))
                throw new AssistantToolException("STUDENT_NOT_ASSIGNED", "That interview is not from one of your students.");
            var rep = await _interviews.GetReportAsync(owner.Value, caller.OrganizationId, sessionId, ct);
            return MyInterviewReportTool.ReportResult(rep, $"/mentor/interview-coach/sessions/{sessionId}");
        }
    }

    public class PendingActivitiesTool : AssistantToolBase
    {
        private readonly IInterviewSessionService _interviews;
        private readonly IMentorDashboardService _dashboard;
        public PendingActivitiesTool(IInterviewSessionService interviews, IMentorDashboardService dashboard) { _interviews = interviews; _dashboard = dashboard; }

        public override string Name => "pending_activities";
        public override string Description => "What the mentor has to do: completed interviews waiting for review (by student) and today's and upcoming classes. No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => MentorOnly;
        public override string? Permission => "Dashboard:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var m = caller.AsMentor();
            var students = await _interviews.GetAssignedStudentsAsync(m, ct);
            var toReview = students.Where(s => s.AwaitingReview > 0).OrderByDescending(s => s.AwaitingReview).ToList();
            var today = await _dashboard.GetTodayClassesAsync(m.MentorId);
            var upcoming = (await _dashboard.GetUpcomingClassesAsync(m.MentorId)).Take(5).ToList();
            var r = new ToolResult
            {
                Data = new
                {
                    interviewsToReview = toReview.Select(s => new { s.StudentId, s.Name, count = s.AwaitingReview }),
                    classesToday = today.Select(c => new { c.ClassTitle, c.BatchName, start = c.StartTime.ToString(@"hh\:mm"), c.Status }),
                    upcomingClasses = upcoming.Select(c => new { c.ClassTitle, c.BatchName, date = c.ScheduledDate.ToString("yyyy-MM-dd"), start = c.StartTime.ToString(@"hh\:mm") }),
                },
                Summary = $"{toReview.Sum(s => s.AwaitingReview)} interview(s) to review, {today.Count} class(es) today, {upcoming.Count} upcoming.",
            };
            if (toReview.Count > 0) r.Blocks.Add(AssistantBlock.TableBlock("Interviews to review", new[] { "Student", "Waiting" }, toReview.Select(s => new[] { s.Name, s.AwaitingReview.ToString() })));
            if (today.Count > 0) r.Blocks.Add(AssistantBlock.TableBlock("Classes today", new[] { "Class", "Batch", "Starts", "Status" }, today.Select(c => new[] { c.ClassTitle, c.BatchName, c.StartTime.ToString(@"hh\:mm"), c.Status })));
            if (upcoming.Count > 0) r.Blocks.Add(AssistantBlock.TableBlock("Upcoming classes", new[] { "Class", "Batch", "Date", "Starts" }, upcoming.Select(c => new[] { c.ClassTitle, c.BatchName, Stat.Date(c.ScheduledDate), c.StartTime.ToString(@"hh\:mm") })));
            if (r.Blocks.Count == 0) r.Blocks.Add(AssistantBlock.NoticeBlock("Nothing pending: no interviews waiting for review and no classes scheduled."));
            r.Links.Add(new() { Label = "Interview Coach", Path = "/mentor/interview-coach" });
            r.Links.Add(new() { Label = "Live classes", Path = "/mentor/live-classes" });
            return r;
        }
    }

    public class DraftFeedbackTool : AssistantToolBase
    {
        private readonly StudentPerformanceTool _performance;
        public DraftFeedbackTool(StudentPerformanceTool performance) => _performance = performance;

        public override string Name => "draft_feedback";
        public override string Description => "Material for a feedback draft to an assigned student, from their real results. Argument studentId (required). Nothing is sent or saved.";
        public override IReadOnlyCollection<CopilotRole> Roles => MentorOnly;
        public override string? Permission => "Assessments:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var perf = await _performance.RunAsync(caller, args, ct);
            var r = new ToolResult
            {
                Data = perf.Data,
                Summary = perf.Summary,
                AnswerHint = "Write a DRAFT feedback message from the mentor to this student (120–200 words): one specific strength, the two most important areas to improve with concrete next steps, and encouragement. Use only the results in the data. Start with the heading 'Draft feedback (not sent)'.",
                NeedsAi = true,
            };
            r.Blocks.AddRange(perf.Blocks);
            r.Links.AddRange(perf.Links);
            return r;
        }
    }

    public class DraftAssessmentQuestionsTool : AssistantToolBase
    {
        private readonly IAssessmentAiService _assessmentAi;
        private readonly IAssistantModelSettings _model;
        public DraftAssessmentQuestionsTool(IAssessmentAiService assessmentAi, IAssistantModelSettings model) { _assessmentAi = assessmentAi; _model = model; }

        public override string Name => "draft_assessment_questions";
        public override string Description => "Drafts multiple-choice assessment questions (4 options, 1 correct) for review. Arguments topic (required), difficulty, count (1–10). Nothing is saved or published.";
        public override IReadOnlyCollection<CopilotRole> Roles => MentorAndOrganization;
        public override string? Permission => "Assessments:add";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var topic = CleanTopic(args.Topic) ?? throw new AssistantToolException("INVALID_ARGUMENT", "Tell me the topic for the questions.");
            var difficulty = Difficulty(args.Difficulty);
            var count = Count(args.Count, 5, 10);
            if (!_model.AiAvailable) throw new AssistantToolException("AI_UNAVAILABLE", "Question drafts need the AI service, which is not available right now.");
            var draft = await _assessmentAi.DraftQuestionsAsync(new AssessmentQuestionDraftRequest(topic, difficulty, count, _model.Model!, _model.AnswerTimeout), ct);
            if (!draft.Success) throw new AssistantToolException("AI_UNAVAILABLE", "I couldn't draft questions right now: " + draft.Error);

            var text = string.Join("\n\n", draft.Questions.Select((q, i) =>
                $"**{i + 1}. {q.QuestionText}** ({q.Marks} mark{(q.Marks == 1 ? "" : "s")})\n" +
                string.Join("\n", q.Options.Select((o, j) => $"- {(char)('A' + j)}. {o.OptionText}{(o.IsCorrect ? " ✓" : "")}")) +
                (string.IsNullOrWhiteSpace(q.Explanation) ? "" : $"\n\n_Why:_ {q.Explanation}")));
            var r = new ToolResult
            {
                Data = new { topic, difficulty, drafted = draft.Questions.Count, note = "The questions are already shown to the user in a draft block; do not repeat them. Briefly say what they cover and that they must be reviewed before use." },
                Summary = $"Drafted {draft.Questions.Count} {difficulty} question(s) on {topic}.",
                Usage = new ToolUsage(draft.Model, draft.PromptTokens, draft.CompletionTokens, draft.CostUsd),
            };
            r.Blocks.Add(AssistantBlock.DraftBlock($"Draft questions · {topic}", text, "AI draft: check every answer before adding these to an assessment. Nothing has been saved."));
            r.Links.Add(new() { Label = "Create an assessment", Path = caller.Role == CopilotRole.Mentor ? "/mentor/assessments" : "/organization/assessments" });
            return r;
        }
    }

    public class DraftInterviewQuestionsTool : AssistantToolBase
    {
        private readonly IInterviewAccessGuard _guard;
        private readonly IInterviewSessionService _interviews;
        public DraftInterviewQuestionsTool(IInterviewAccessGuard guard, IInterviewSessionService interviews) { _guard = guard; _interviews = interviews; }

        public override string Name => "draft_interview_questions";
        public override string Description => "Material for technical interview questions. Arguments topic, difficulty, count (1–10), optional studentId to aim at that assigned student's weak areas.";
        public override IReadOnlyCollection<CopilotRole> Roles => MentorOnly;

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var topic = CleanTopic(args.Topic);
            var difficulty = Difficulty(args.Difficulty);
            var count = Count(args.Count, 5, 10);
            List<string> weak = new();
            if (args.StudentId != null)
            {
                var id = await MentorData.AssignedStudentAsync(_guard, caller, args.StudentId, ct);
                weak = StudentData.WeakTopics(await _interviews.GetProgressAsync(id, caller.OrganizationId, 10, ct)).Take(8).ToList();
            }
            if (topic == null && weak.Count == 0) throw new AssistantToolException("INVALID_ARGUMENT", "Tell me the topic, or the student whose weak areas the questions should target.");
            return new ToolResult
            {
                Data = new { topic, difficulty, count, studentWeakAreas = weak },
                Summary = weak.Count > 0 ? $"Student's weak areas: {string.Join(", ", weak)}." : $"Topic: {topic}.",
                AnswerHint = $"Write {count} {difficulty} technical interview questions{(topic != null ? $" on {topic}" : " targeting studentWeakAreas")}, each with the key points a strong answer covers and one follow-up question. Label them as a draft.",
                NeedsAi = true,
            };
        }
    }
}
