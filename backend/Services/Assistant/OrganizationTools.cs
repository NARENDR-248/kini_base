using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.Interview;

namespace TalentSphereAPI.Services.Assistant
{
    /// <summary>
    /// Organization admin tools. Every query is filtered on the OrganizationId resolved from the admin's token and
    /// the database; there is no organizationId argument. Read-only: nothing here approves, verifies or changes anything.
    /// </summary>
    public class OrgOverviewTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        public OrgOverviewTool(ApplicationDbContext db) => _db = db;

        public override string Name => "org_overview";
        public override string Description => "The institute's dashboard: students (active/inactive), mentors, active courses and batches, enrollments waiting for approval, payments waiting for verification, interviews this month. No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => OrganizationOnly;
        public override string? Permission => "Dashboard:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var org = caller.OrganizationId;
            var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var students = await _db.Students.AsNoTracking().Where(s => s.OrganizationId == org && !s.IsDeleted)
                .GroupBy(s => s.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
            var active = students.Where(s => string.Equals(s.Status, "Active", StringComparison.OrdinalIgnoreCase)).Sum(s => s.Count);
            var total = students.Sum(s => s.Count);
            var mentors = await _db.Mentors.AsNoTracking().CountAsync(m => m.OrganizationId == org && !m.IsDeleted, ct);
            var courses = await _db.Courses.AsNoTracking().CountAsync(c => c.OrganizationId == org && c.Status && !c.IsArchived, ct);
            var batches = await _db.Batches.AsNoTracking().CountAsync(b => b.OrganizationId == org && b.Status == BatchStatus.Active, ct);
            var awaitingApproval = await _db.CourseEnrollments.AsNoTracking().CountAsync(e => e.OrganizationId == org && e.EnrollmentStatus == EnrollmentApplicationStatus.PendingApproval, ct);
            var awaitingVerification = await _db.CoursePayments.AsNoTracking().CountAsync(p => p.CourseEnrollment.OrganizationId == org && p.Status == EnrollmentPaymentStatus.PendingVerification, ct);
            var interviews = await _db.InterviewSessions.AsNoTracking().CountAsync(s => s.OrganizationId == org && s.Status == InterviewSessionStatuses.Completed && s.CompletedAt >= monthStart, ct);

            var r = new ToolResult
            {
                Data = new { studentsTotal = total, studentsActive = active, studentsInactive = total - active, mentors, activeCourses = courses, activeBatches = batches, enrollmentsAwaitingApproval = awaitingApproval, paymentsAwaitingVerification = awaitingVerification, interviewsCompletedThisMonth = interviews },
                Summary = $"{total} students ({active} active), {mentors} mentors, {courses} active courses, {awaitingApproval} enrollment(s) awaiting approval, {awaitingVerification} payment(s) awaiting verification.",
            };
            r.Blocks.Add(AssistantBlock.StatsBlock("Your institute",
                Stat.Of("Students", total, $"{active} active · {total - active} inactive"),
                Stat.Of("Mentors", mentors),
                Stat.Of("Active courses", courses, $"{batches} active batches"),
                Stat.Of("Awaiting approval", awaitingApproval, "enrollments"),
                Stat.Of("Awaiting verification", awaitingVerification, "payments"),
                Stat.Of("Interviews this month", interviews)));
            r.Links.Add(new() { Label = "Dashboard", Path = "/organization/dashboard" });
            return r;
        }
    }

    public class EnrollmentAnalyticsTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        public EnrollmentAnalyticsTool(ApplicationDbContext db) => _db = db;

        public override string Name => "enrollment_analytics";
        public override string Description => "Enrollments in a period: new applications by status, new course enrollments by course, and active vs inactive students. Optional arguments from, to (YYYY-MM-DD; default this month).";
        public override IReadOnlyCollection<CopilotRole> Roles => OrganizationOnly;
        public override string? Permission => "Students:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var org = caller.OrganizationId;
            var (from, to, label) = Period(args, DateTime.UtcNow);
            var applications = await _db.CourseEnrollments.AsNoTracking()
                .Where(e => e.OrganizationId == org && e.CreatedAt >= from && e.CreatedAt < to)
                .GroupBy(e => e.EnrollmentStatus).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
            var byCourse = await _db.StudentEnrollments.AsNoTracking()
                .Where(e => e.OrganizationId == org && e.EnrolledAt >= from && e.EnrolledAt < to)
                .GroupBy(e => e.Course.CourseName).Select(g => new { Course = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).Take(10).ToListAsync(ct);
            var students = await _db.Students.AsNoTracking().Where(s => s.OrganizationId == org && !s.IsDeleted)
                .GroupBy(s => s.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
            var active = students.Where(s => string.Equals(s.Status, "Active", StringComparison.OrdinalIgnoreCase)).Sum(s => s.Count);
            var newEnrollments = byCourse.Sum(x => x.Count);

            var r = new ToolResult
            {
                Data = new
                {
                    period = label,
                    applications = applications.Select(a => new { status = a.Status.ToString(), a.Count }),
                    newCourseEnrollments = newEnrollments,
                    byCourse,
                    studentsActive = active,
                    studentsInactive = students.Sum(s => s.Count) - active,
                },
                Summary = $"{label}: {applications.Sum(a => a.Count)} enrollment application(s), {newEnrollments} new course enrollment(s); {active} active students.",
            };
            r.Blocks.Add(AssistantBlock.StatsBlock($"Enrollments · {label}",
                Stat.Of("Applications", applications.Sum(a => a.Count)),
                Stat.Of("Approved", applications.Where(a => a.Status == EnrollmentApplicationStatus.Approved).Sum(a => a.Count)),
                Stat.Of("New course enrollments", newEnrollments),
                Stat.Of("Active students", active, $"{students.Sum(s => s.Count) - active} inactive")));
            if (byCourse.Count > 0) r.Blocks.Add(AssistantBlock.TableBlock("New enrollments by course", new[] { "Course", "Enrollments" }, byCourse.Select(x => new[] { x.Course, x.Count.ToString() })));
            r.Links.Add(new() { Label = "Students", Path = "/organization/students" });
            return r;
        }
    }

    public class PendingApprovalsTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        public PendingApprovalsTool(ApplicationDbContext db) => _db = db;

        public override string Name => "pending_approvals";
        public override string Description => "Enrollment applications waiting for approval and payment proofs waiting for verification (counts, amounts, oldest first). No arguments. Read-only: it never approves or verifies.";
        public override IReadOnlyCollection<CopilotRole> Roles => OrganizationOnly;
        public override string? Permission => "Payment Verification:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var org = caller.OrganizationId;
            var now = DateTime.UtcNow;
            var approvals = await _db.CourseEnrollments.AsNoTracking()
                .Where(e => e.OrganizationId == org && e.EnrollmentStatus == EnrollmentApplicationStatus.PendingApproval)
                .OrderBy(e => e.CreatedAt).Take(10)
                .Select(e => new { e.EnrollmentNumber, e.FullName, e.Course.CourseName, e.FeeAmount, e.CreatedAt }).ToListAsync(ct);
            var approvalCount = await _db.CourseEnrollments.AsNoTracking().CountAsync(e => e.OrganizationId == org && e.EnrollmentStatus == EnrollmentApplicationStatus.PendingApproval, ct);
            var payments = await _db.CoursePayments.AsNoTracking()
                .Where(p => p.CourseEnrollment.OrganizationId == org && p.Status == EnrollmentPaymentStatus.PendingVerification)
                .OrderBy(p => p.SubmittedAt).Take(10)
                .Select(p => new { p.CourseEnrollment.EnrollmentNumber, p.CourseEnrollment.FullName, p.CourseEnrollment.Course.CourseName, p.Amount, p.SubmittedAt }).ToListAsync(ct);
            var paymentTotals = await _db.CoursePayments.AsNoTracking()
                .Where(p => p.CourseEnrollment.OrganizationId == org && p.Status == EnrollmentPaymentStatus.PendingVerification)
                .GroupBy(p => 1).Select(g => new { Count = g.Count(), Amount = g.Sum(p => p.Amount) }).FirstOrDefaultAsync(ct);

            var r = new ToolResult
            {
                // Applicant names go to the screen only; the model gets courses, amounts and waiting days.
                Data = new
                {
                    enrollmentsAwaitingApproval = approvalCount,
                    oldestApprovals = approvals.Select(a => new { course = a.CourseName, fee = a.FeeAmount, waitingDays = (int)(now - a.CreatedAt).TotalDays }),
                    paymentsAwaitingVerification = paymentTotals?.Count ?? 0,
                    amountAwaitingVerification = paymentTotals?.Amount ?? 0,
                    oldestPayments = payments.Select(p => new { course = p.CourseName, p.Amount, waitingDays = (int)(now - p.SubmittedAt).TotalDays }),
                    note = "Pending payments are not revenue until verified. Approving and verifying are done by a person on the Approvals and Finance pages.",
                },
                Summary = $"{approvalCount} enrollment(s) awaiting approval; {paymentTotals?.Count ?? 0} payment(s) awaiting verification ({Stat.Money(paymentTotals?.Amount ?? 0)}).",
            };
            r.Blocks.Add(AssistantBlock.StatsBlock("Waiting for you",
                Stat.Of("Enrollments to approve", approvalCount),
                Stat.Of("Payments to verify", paymentTotals?.Count ?? 0, Stat.Money(paymentTotals?.Amount ?? 0) + " not yet revenue")));
            if (payments.Count > 0)
                r.Blocks.Add(AssistantBlock.TableBlock("Payments to verify (oldest first)", new[] { "Enrollment", "Applicant", "Course", "Amount", "Submitted" },
                    payments.Select(p => new[] { p.EnrollmentNumber, p.FullName, p.CourseName, Stat.Money(p.Amount), Stat.Date(p.SubmittedAt) })));
            if (approvals.Count > 0)
                r.Blocks.Add(AssistantBlock.TableBlock("Enrollments to approve (oldest first)", new[] { "Enrollment", "Applicant", "Course", "Fee", "Applied" },
                    approvals.Select(a => new[] { a.EnrollmentNumber, a.FullName, a.CourseName, Stat.Money(a.FeeAmount), Stat.Date(a.CreatedAt) })));
            r.Links.Add(new() { Label = "Approvals", Path = "/organization/approvals" });
            r.Links.Add(new() { Label = "Finance", Path = "/organization/finance" });
            return r;
        }
    }

    public class RevenueSummaryTool : AssistantToolBase
    {
        private readonly IFinanceOverviewService _finance;
        public RevenueSummaryTool(IFinanceOverviewService finance) => _finance = finance;

        public override string Name => "revenue_summary";
        public override string Description => "Revenue from the finance records: collected (verified) money in a period, pending verification shown separately, rejected count, plus all-time totals and overdue invoices. Optional arguments from, to (YYYY-MM-DD; default this month).";
        public override IReadOnlyCollection<CopilotRole> Roles => OrganizationOnly;
        public override string? Permission => "Payment Verification:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var (from, to, label) = Period(args, DateTime.UtcNow);
            var period = await _finance.GetPeriodAsync(caller.OrganizationId, from, to, ct);
            var all = await _finance.GetSummaryAsync(caller.OrganizationId, ct);
            var r = new ToolResult
            {
                Data = new
                {
                    period = label,
                    collectedInPeriod = period.Collected, upiVerifiedInPeriod = period.UpiCollected, verifiedPaymentsInPeriod = period.VerifiedPayments,
                    invoicePaymentsInPeriod = period.InvoiceCollected,
                    pendingVerificationSubmittedInPeriod = period.PendingVerificationAmount, pendingVerificationCountInPeriod = period.PendingVerificationPayments,
                    rejectedInPeriod = period.RejectedPayments,
                    allTime = new { collected = all.TotalCollected, pending = all.PendingAmount, overdue = all.OverdueAmount, overdueInvoices = all.OverdueInvoices.Count },
                    currency = period.Currency,
                    rules = "Collected = verified UPI payments (by verification date) + manual invoice payments (by payment date). Pending verification is NOT revenue. Rejected payments are never counted.",
                },
                Summary = $"{label}: collected {Stat.Money(period.Collected)} ({period.VerifiedPayments} verified UPI payment(s)); {Stat.Money(period.PendingVerificationAmount)} pending verification, not counted.",
            };
            r.Blocks.Add(AssistantBlock.StatsBlock($"Revenue · {label}",
                Stat.Of("Collected (verified)", Stat.Money(period.Collected), $"{period.VerifiedPayments} UPI · {period.InvoicesPaid} invoice"),
                Stat.Of("Pending verification", Stat.Money(period.PendingVerificationAmount), $"{period.PendingVerificationPayments} payment(s), not revenue"),
                Stat.Of("Rejected", period.RejectedPayments),
                Stat.Of("All-time collected", Stat.Money(all.TotalCollected), all.OverdueAmount > 0 ? $"{Stat.Money(all.OverdueAmount)} overdue" : null)));
            r.Links.Add(new() { Label = "Finance", Path = "/organization/finance" });
            return r;
        }
    }

    public class CourseAnalyticsTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        public CourseAnalyticsTool(ApplicationDbContext db) => _db = db;

        public override string Name => "course_analytics";
        public override string Description => "Performance per course: active enrollments, active batches, assessment attempts, average score and pass rate. No arguments.";
        public override IReadOnlyCollection<CopilotRole> Roles => OrganizationOnly;
        public override string? Permission => "Courses:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var org = caller.OrganizationId;
            var courses = await _db.Courses.AsNoTracking().Where(c => c.OrganizationId == org && !c.IsArchived)
                .Select(c => new { c.CourseId, c.CourseName, c.Status }).ToListAsync(ct);
            var enrolments = await _db.StudentEnrollments.AsNoTracking().Where(e => e.OrganizationId == org && e.IsActive)
                .GroupBy(e => e.CourseId).Select(g => new { CourseId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.CourseId, x => x.Count, ct);
            var batches = await _db.Batches.AsNoTracking().Where(b => b.OrganizationId == org && b.Status == BatchStatus.Active)
                .GroupBy(b => b.CourseId).Select(g => new { CourseId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.CourseId, x => x.Count, ct);
            var results = await _db.StudentAssessments.AsNoTracking().Where(a => a.SubmittedAt != null && a.Assessment.Course.OrganizationId == org)
                .GroupBy(a => a.Assessment.CourseId)
                .Select(g => new { CourseId = g.Key, Attempts = g.Count(), Passed = g.Count(a => a.Result == "Pass"), Average = (decimal?)g.Average(a => a.Percentage) })
                .ToDictionaryAsync(x => x.CourseId, ct);
            var rows = courses.Select(c =>
            {
                var res = results.GetValueOrDefault(c.CourseId);
                return new
                {
                    course = c.CourseName, active = c.Status,
                    enrolled = enrolments.GetValueOrDefault(c.CourseId), activeBatches = batches.GetValueOrDefault(c.CourseId),
                    attempts = res?.Attempts ?? 0,
                    averagePercent = res?.Average == null ? (decimal?)null : Math.Round(res.Average.Value, 1),
                    passRatePercent = res == null || res.Attempts == 0 ? (decimal?)null : Math.Round(100m * res.Passed / res.Attempts, 1),
                };
            }).OrderByDescending(x => x.enrolled).ToList();
            var r = new ToolResult
            {
                Data = new { courses = rows, note = "Course completion (lesson progress) is not recorded on the server; assessment results are the performance measure." },
                Summary = $"{rows.Count} course(s); {rows.Sum(x => x.enrolled)} active enrollment(s).",
            };
            r.Blocks.Add(rows.Count == 0
                ? AssistantBlock.NoticeBlock("No courses yet.")
                : AssistantBlock.TableBlock("Course performance", new[] { "Course", "Enrolled", "Batches", "Attempts", "Average", "Pass rate" },
                    rows.Select(x => new[] { x.course + (x.active ? "" : " (inactive)"), x.enrolled.ToString(), x.activeBatches.ToString(), x.attempts.ToString(), Stat.Pct(x.averagePercent), Stat.Pct(x.passRatePercent) }),
                    "Lesson completion is not tracked on the server, so completion rates are not shown."));
            r.Links.Add(new() { Label = "Courses", Path = "/organization/courses" });
            return r;
        }
    }

    public class MentorAnalyticsTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        public MentorAnalyticsTool(ApplicationDbContext db) => _db = db;

        public override string Name => "mentor_analytics";
        public override string Description => "Facts per mentor: assigned students, active batches, classes held and interview reviews written in a period, and the average assessment score of their students. No productivity score is invented. Optional arguments from, to.";
        public override IReadOnlyCollection<CopilotRole> Roles => OrganizationOnly;
        public override string? Permission => "Employees:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var org = caller.OrganizationId;
            var (from, to, label) = Period(args, DateTime.UtcNow);
            var mentors = await _db.Mentors.AsNoTracking().Where(m => m.OrganizationId == org && !m.IsDeleted)
                .Select(m => new { m.MentorId, Name = m.FirstName + " " + m.LastName }).ToListAsync(ct);
            var ids = mentors.Select(m => m.MentorId).ToList();
            // Same assignment rule as the Interview Coach: personal mentor or batch mentor.
            var assigned = await _db.Students.AsNoTracking().Where(s => s.OrganizationId == org && !s.IsDeleted)
                .Select(s => new { s.StudentId, s.MentorId, BatchMentor = (int?)s.Batch.MentorId }).ToListAsync(ct);
            var batches = await _db.Batches.AsNoTracking().Where(b => b.OrganizationId == org && b.Status == BatchStatus.Active && ids.Contains(b.MentorId))
                .GroupBy(b => b.MentorId).Select(g => new { MentorId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.MentorId, x => x.Count, ct);
            var classes = await _db.LiveClasses.AsNoTracking().Where(c => ids.Contains(c.MentorId) && c.ScheduledDate >= from && c.ScheduledDate < to)
                .GroupBy(c => c.MentorId).Select(g => new { MentorId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.MentorId, x => x.Count, ct);
            var reviews = await _db.InterviewMentorReviews.AsNoTracking().Where(v => ids.Contains(v.MentorId) && v.UpdatedAt >= from && v.UpdatedAt < to && v.Session!.OrganizationId == org)
                .GroupBy(v => v.MentorId).Select(g => new { MentorId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.MentorId, x => x.Count, ct);
            var scores = await _db.StudentAssessments.AsNoTracking().Where(a => a.SubmittedAt != null && a.Assessment.Course.OrganizationId == org)
                .GroupBy(a => a.StudentId).Select(g => new { StudentId = g.Key, Average = g.Average(a => a.Percentage) }).ToDictionaryAsync(x => x.StudentId, x => x.Average, ct);

            var rows = mentors.Select(m =>
            {
                var mine = assigned.Where(s => s.MentorId == m.MentorId || s.BatchMentor == m.MentorId).Select(s => s.StudentId).Distinct().ToList();
                var withScores = mine.Where(scores.ContainsKey).Select(id => scores[id]).ToList();
                return new
                {
                    mentor = m.Name.Trim(), students = mine.Count, activeBatches = batches.GetValueOrDefault(m.MentorId),
                    classesInPeriod = classes.GetValueOrDefault(m.MentorId), interviewReviewsInPeriod = reviews.GetValueOrDefault(m.MentorId),
                    studentAssessmentAverage = withScores.Count == 0 ? (decimal?)null : Math.Round(withScores.Average(), 1),
                };
            }).OrderByDescending(x => x.students).ToList();
            var r = new ToolResult
            {
                Data = new { period = label, mentors = rows, note = "These are activity facts, not a productivity rating. Class counts are scheduled classes in the period." },
                Summary = $"{rows.Count} mentor(s); {label}: {rows.Sum(x => x.classesInPeriod)} class(es) scheduled, {rows.Sum(x => x.interviewReviewsInPeriod)} interview review(s) written.",
            };
            r.Blocks.Add(rows.Count == 0
                ? AssistantBlock.NoticeBlock("No mentors yet.")
                : AssistantBlock.TableBlock($"Mentors · {label}", new[] { "Mentor", "Students", "Active batches", "Classes", "Interview reviews", "Students' avg" },
                    rows.Select(x => new[] { x.mentor, x.students.ToString(), x.activeBatches.ToString(), x.classesInPeriod.ToString(), x.interviewReviewsInPeriod.ToString(), Stat.Pct(x.studentAssessmentAverage) })));
            r.Links.Add(new() { Label = "Mentors", Path = "/organization/mentors" });
            return r;
        }
    }

    public class AssessmentAnalyticsTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        public AssessmentAnalyticsTool(ApplicationDbContext db) => _db = db;

        public override string Name => "assessment_analytics";
        public override string Description => "Assessment results in a period: attempts submitted, pass rate, average score, students taking part, assessment certificates earned (passes), and the lowest-scoring assessments. Optional arguments from, to.";
        public override IReadOnlyCollection<CopilotRole> Roles => OrganizationOnly;
        public override string? Permission => "Assessments:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var org = caller.OrganizationId;
            var (from, to, label) = Period(args, DateTime.UtcNow);
            var q = _db.StudentAssessments.AsNoTracking().Where(a => a.SubmittedAt >= from && a.SubmittedAt < to && a.Assessment.Course.OrganizationId == org);
            var totals = await q.GroupBy(a => 1).Select(g => new { Attempts = g.Count(), Passed = g.Count(a => a.Result == "Pass"), Students = g.Select(a => a.StudentId).Distinct().Count(), Average = (decimal?)g.Average(a => a.Percentage) }).FirstOrDefaultAsync(ct);
            var lowest = await q.GroupBy(a => a.Assessment.Title).Select(g => new { Title = g.Key, Attempts = g.Count(), Average = g.Average(a => a.Percentage) })
                .OrderBy(x => x.Average).Take(5).ToListAsync(ct);
            var attempts = totals?.Attempts ?? 0;
            var passRate = attempts == 0 ? (decimal?)null : Math.Round(100m * totals!.Passed / attempts, 1);
            var r = new ToolResult
            {
                Data = new { period = label, attempts, passed = totals?.Passed ?? 0, passRatePercent = passRate, averagePercent = totals?.Average == null ? null : (decimal?)Math.Round(totals.Average.Value, 1), studentsTakingPart = totals?.Students ?? 0, certificatesEarned = totals?.Passed ?? 0, lowestScoring = lowest.Select(x => new { x.Title, x.Attempts, average = Math.Round(x.Average, 1) }) },
                Summary = $"{label}: {attempts} assessment attempt(s), pass rate {Stat.Pct(passRate)}.",
            };
            r.Blocks.Add(AssistantBlock.StatsBlock($"Assessments · {label}",
                Stat.Of("Attempts", attempts), Stat.Of("Pass rate", Stat.Pct(passRate)),
                Stat.Of("Average score", Stat.Pct(totals?.Average)), Stat.Of("Certificates earned", totals?.Passed ?? 0, "one per pass")));
            if (lowest.Count > 0) r.Blocks.Add(AssistantBlock.TableBlock("Lowest-scoring assessments", new[] { "Assessment", "Attempts", "Average" }, lowest.Select(x => new[] { x.Title, x.Attempts.ToString(), Stat.Pct(x.Average) })));
            r.Links.Add(new() { Label = "Assessments", Path = "/organization/assessments" });
            return r;
        }
    }

    public class InterviewAnalyticsTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        public InterviewAnalyticsTool(ApplicationDbContext db) => _db = db;

        public override string Name => "interview_analytics";
        public override string Description => "AI Interview Coach use in a period: interviews completed, students practising, average overall score, by interview type. Aggregates only (no answers). Optional arguments from, to.";
        public override IReadOnlyCollection<CopilotRole> Roles => OrganizationOnly;
        public override string? Permission => "Reports:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var org = caller.OrganizationId;
            var (from, to, label) = Period(args, DateTime.UtcNow);
            var sessions = await _db.InterviewSessions.AsNoTracking()
                .Where(s => s.OrganizationId == org && s.Status == InterviewSessionStatuses.Completed && s.CompletedAt >= from && s.CompletedAt < to)
                .Select(s => new { s.StudentId, s.Mode, Score = s.Report == null ? (decimal?)null : s.Report.OverallScore }).ToListAsync(ct);
            var byMode = sessions.GroupBy(s => s.Mode).Select(g => new { mode = g.Key, interviews = g.Count(), average = g.Any(x => x.Score != null) ? Math.Round(g.Where(x => x.Score != null).Average(x => x.Score!.Value), 1) : (decimal?)null }).ToList();
            var avg = sessions.Any(s => s.Score != null) ? Math.Round(sessions.Where(s => s.Score != null).Average(s => s.Score!.Value), 1) : (decimal?)null;
            var r = new ToolResult
            {
                Data = new { period = label, completed = sessions.Count, students = sessions.Select(s => s.StudentId).Distinct().Count(), averageOverallScore = avg, byMode, note = "Practice scores, not a validated measure of employability." },
                Summary = $"{label}: {sessions.Count} practice interview(s) by {sessions.Select(s => s.StudentId).Distinct().Count()} student(s).",
            };
            r.Blocks.Add(AssistantBlock.StatsBlock($"Interview practice · {label}",
                Stat.Of("Interviews completed", sessions.Count), Stat.Of("Students practising", sessions.Select(s => s.StudentId).Distinct().Count()),
                Stat.Of("Average score", avg == null ? "—" : Stat.Fmt(avg.Value) + "/100")));
            if (byMode.Count > 0) r.Blocks.Add(AssistantBlock.TableBlock("By interview type", new[] { "Type", "Interviews", "Average" }, byMode.Select(x => new[] { x.mode, x.interviews.ToString(), x.average == null ? "—" : Stat.Fmt(x.average.Value) })));
            return r;
        }
    }

    public class AiUsageTool : AssistantToolBase
    {
        private readonly ApplicationDbContext _db;
        public AiUsageTool(ApplicationDbContext db) => _db = db;

        public override string Name => "ai_usage";
        public override string Description => "AI use in a period: Copilot answers and tokens by role with provider-reported cost, and interview answers scored by AI vs rubric only. Optional arguments from, to.";
        public override IReadOnlyCollection<CopilotRole> Roles => OrganizationOnly;
        public override string? Permission => "Reports:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var org = caller.OrganizationId;
            var (from, to, label) = Period(args, DateTime.UtcNow);
            var copilot = await _db.AssistantMessages.AsNoTracking()
                .Where(m => m.Sender == "assistant" && m.CreatedAt >= from && m.CreatedAt < to && m.Conversation.OrganizationId == org)
                .GroupBy(m => m.Conversation.Role)
                .Select(g => new { Role = g.Key, Answers = g.Count(), WithAi = g.Count(m => m.Model != null), Prompt = g.Sum(m => m.PromptTokens ?? 0), Completion = g.Sum(m => m.CompletionTokens ?? 0), Cost = g.Sum(m => m.CostUsd ?? 0), CostKnown = g.Count(m => m.CostUsd != null) })
                .ToListAsync(ct);
            var evaluations = await _db.InterviewEvaluations.AsNoTracking()
                .Where(e => e.CreatedAt >= from && e.CreatedAt < to && e.Answer!.Question!.Session!.OrganizationId == org)
                .GroupBy(e => e.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
            var tokens = copilot.Sum(c => c.Prompt + c.Completion);
            var cost = copilot.Sum(c => c.Cost);
            var costKnown = copilot.Sum(c => c.CostKnown) > 0;
            var r = new ToolResult
            {
                Data = new
                {
                    period = label,
                    copilot = copilot.Select(c => new { role = c.Role, c.Answers, aiAnswers = c.WithAi, promptTokens = c.Prompt, completionTokens = c.Completion, costUsd = c.CostKnown > 0 ? c.Cost : (decimal?)null }),
                    interviewEvaluations = evaluations.Select(e => new { status = e.Status, count = e.Count }),
                    note = "Copilot cost is the amount OpenRouter reported per answer (null when it reported none). Interview evaluations do not record tokens, so they are counted only. Copilot usage is recorded from the Copilot's launch.",
                },
                Summary = $"{label}: {copilot.Sum(c => c.Answers)} Copilot answer(s), {tokens:#,0} tokens{(costKnown ? $", ${cost:0.####} reported cost" : "")}; {evaluations.Where(e => e.Status == InterviewEvaluationStatuses.Scored).Sum(e => e.Count)} interview answer(s) scored by AI.",
            };
            r.Blocks.Add(AssistantBlock.StatsBlock($"AI usage · {label}",
                Stat.Of("Copilot answers", copilot.Sum(c => c.Answers)),
                Stat.Of("Copilot tokens", tokens.ToString("#,0")),
                Stat.Of("Reported cost", costKnown ? $"${cost:0.####}" : "—", "as reported by OpenRouter"),
                Stat.Of("Interview answers scored by AI", evaluations.Where(e => e.Status == InterviewEvaluationStatuses.Scored).Sum(e => e.Count), $"{evaluations.Where(e => e.Status != InterviewEvaluationStatuses.Scored).Sum(e => e.Count)} rubric only / skipped")));
            if (copilot.Count > 0) r.Blocks.Add(AssistantBlock.TableBlock("Copilot by role", new[] { "Role", "Answers", "With AI", "Tokens", "Cost" },
                copilot.Select(c => new[] { c.Role, c.Answers.ToString(), c.WithAi.ToString(), (c.Prompt + c.Completion).ToString("#,0"), c.CostKnown > 0 ? $"${c.Cost:0.####}" : "—" })));
            return r;
        }
    }

    public class MonthlyReportTool : AssistantToolBase
    {
        private readonly EnrollmentAnalyticsTool _enrollments;
        private readonly RevenueSummaryTool _revenue;
        private readonly AssessmentAnalyticsTool _assessments;
        private readonly InterviewAnalyticsTool _interviews;
        private readonly PendingApprovalsTool _pending;
        public MonthlyReportTool(EnrollmentAnalyticsTool enrollments, RevenueSummaryTool revenue, AssessmentAnalyticsTool assessments, InterviewAnalyticsTool interviews, PendingApprovalsTool pending)
        { _enrollments = enrollments; _revenue = revenue; _assessments = assessments; _interviews = interviews; _pending = pending; }

        public override string Name => "monthly_report";
        public override string Description => "Everything for an organization report over a period: enrollments, revenue (verified vs pending), assessments, interview practice and what is waiting for action. Optional arguments from, to (default this month).";
        public override IReadOnlyCollection<CopilotRole> Roles => OrganizationOnly;
        public override string? Permission => "Reports:view";

        public override async Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct)
        {
            var (_, _, label) = Period(args, DateTime.UtcNow);
            var parts = new[]
            {
                await _enrollments.RunAsync(caller, args, ct),
                await _revenue.RunAsync(caller, args, ct),
                await _assessments.RunAsync(caller, args, ct),
                await _interviews.RunAsync(caller, args, ct),
                await _pending.RunAsync(caller, args, ct),
            };
            var r = new ToolResult
            {
                Data = new { period = label, enrollments = parts[0].Data, revenue = parts[1].Data, assessments = parts[2].Data, interviews = parts[3].Data, waiting = parts[4].Data },
                Summary = string.Join(" ", parts.Select(p => p.Summary)),
                AnswerHint = "Write a structured report with headings: Summary, Enrollments, Revenue (verified collected first, pending verification separately, never added together), Assessments, Interview practice, Needs attention, Recommendations. Use only figures from the data and state the period.",
            };
            foreach (var p in parts) r.Blocks.AddRange(p.Blocks.Where(b => b.Type is "stats"));
            r.Links.Add(new() { Label = "Reports", Path = "/organization/reports" });
            return r;
        }
    }
}
