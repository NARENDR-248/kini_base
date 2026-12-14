using TalentSphereAPI.Enums;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Websites
{
    public class EnquiryAdmissionDto
    {
        public int CourseEnrollmentId { get; set; }
        public string EnrollmentNumber { get; set; } = string.Empty;
        public string? CourseName { get; set; }
        /// <summary>PendingPayment, PendingApproval, Approved, Rejected or Cancelled (the application's own status).</summary>
        public string Status { get; set; } = string.Empty;
        public string PaymentStatus { get; set; } = string.Empty;
        public DateTime AppliedAt { get; set; }
        public bool HasStudentAccount { get; set; }
    }

    public class EnquiryCourseDto
    {
        public int CourseId { get; set; }
        public string Title { get; set; } = string.Empty;
        public decimal Fee { get; set; }
    }

    public class EnquiryApplicationDto
    {
        public int CourseEnrollmentId { get; set; }
        public string EnrollmentNumber { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? CourseName { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime AppliedAt { get; set; }
        /// <summary>True when the address matches the enquirer's (the likely one).</summary>
        public bool SameEmail { get; set; }
    }

    public class EnquiryAdmissionInput { public int? CourseId { get; set; } }
    public class EnquiryLinkInput { public int? CourseEnrollmentId { get; set; } }

    public static class EnquiryConversionActivityTypes
    {
        public const string AdmissionStarted = "AdmissionStarted";
        public const string ApplicationLinked = "ApplicationLinked";
        public const string ApplicationUnlinked = "ApplicationUnlinked";
        public const string Converted = "Converted";
    }

    /// <summary>
    /// Phase 7G: enquiry → admission. Nothing here creates students or touches enrollment, payment or approval: the
    /// enquirer applies through the existing guest enrollment, the institute verifies payment and approves as usual
    /// (approval reuses an existing student by email). This only links the enquiry to that application (same institute,
    /// same email, applied on or after the enquiry; or picked by staff) and records the conversion when it is approved.
    /// </summary>
    public partial class WebsiteEnquiryWorkService
    {
        private static EnquiryActor SystemActor(int orgId) => new(orgId, "System", "Automatic", true, null);

        /// <summary>Links new applications to this institute's enquiries by email and records approved ones as converted.</summary>
        public async Task<int> SyncConversionsAsync(int organizationId, CancellationToken ct = default)
        {
            var changes = 0;
            var system = SystemActor(organizationId);

            var open = await _db.GetInTouches.Where(e => e.OrganizationId == organizationId && e.CourseEnrollmentId == null && e.ConvertedAt == null)
                .OrderBy(e => e.CreatedDate).ThenBy(e => e.Id).ToListAsync(ct);
            if (open.Count > 0)
            {
                var emails = open.Select(e => e.Email.Trim().ToLower()).Distinct().ToList();
                var taken = await _db.GetInTouches.Where(e => e.CourseEnrollmentId != null).Select(e => e.CourseEnrollmentId!.Value).ToListAsync(ct);
                var apps = await _db.CourseEnrollments.AsNoTracking()
                    .Where(a => a.OrganizationId == organizationId && emails.Contains(a.Email.ToLower()) && !taken.Contains(a.CourseEnrollmentId))
                    .Select(a => new { a.CourseEnrollmentId, a.EnrollmentNumber, Email = a.Email.ToLower(), a.CourseId, a.CreatedAt })
                    .ToListAsync(ct);
                var used = new HashSet<int>();
                foreach (var e in open)
                {
                    var email = e.Email.Trim().ToLower();
                    var match = apps.Where(a => a.Email == email && a.CreatedAt >= e.CreatedDate && !used.Contains(a.CourseEnrollmentId))
                        .OrderBy(a => a.CourseId == e.ConversionCourseId ? 0 : 1).ThenByDescending(a => a.CreatedAt).FirstOrDefault();
                    if (match == null) continue;
                    used.Add(match.CourseEnrollmentId);
                    e.CourseEnrollmentId = match.CourseEnrollmentId;
                    Log(e, system, EnquiryConversionActivityTypes.ApplicationLinked, null, match.EnrollmentNumber, "Matched by email");
                    changes++;
                }
            }

            var linked = await (from e in _db.GetInTouches
                                join a in _db.CourseEnrollments on e.CourseEnrollmentId equals a.CourseEnrollmentId
                                where e.OrganizationId == organizationId && e.ConvertedAt == null && a.EnrollmentStatus == EnrollmentApplicationStatus.Approved
                                select new { e, a.EnrollmentNumber, a.ReviewedAt }).ToListAsync(ct);
            foreach (var x in linked)
            {
                x.e.ConvertedAt = x.ReviewedAt ?? Now;
                Log(x.e, system, EnquiryConversionActivityTypes.Converted, null, x.EnrollmentNumber, "Application approved: the enquirer is now a student");
                if (x.e.Status != EnquiryStatuses.Resolved)
                {
                    Log(x.e, system, WebsiteEnquiryActivityTypes.StatusChanged, StatusLabel(x.e.Status), StatusLabel(EnquiryStatuses.Resolved));
                    x.e.Status = EnquiryStatuses.Resolved;
                    x.e.StatusUpdatedAt = Now;
                    x.e.StatusUpdatedBy = null;
                }
                changes++;
            }

            if (changes > 0)
            {
                try { await _db.SaveChangesAsync(ct); }
                catch (DbUpdateException) { _db.ChangeTracker.Clear(); return 0; }   // another request linked the same application first
            }
            return changes;
        }

        /// <summary>Adds conversion details (course offered, linked application and its progress) to enquiry rows.</summary>
        private async Task DecorateConversionAsync(IReadOnlyList<WebsiteEnquiryDto> dtos, IReadOnlyList<GetInTouch> rows, CancellationToken ct)
        {
            var courseIds = rows.Where(r => r.ConversionCourseId != null).Select(r => r.ConversionCourseId!.Value).Distinct().ToList();
            var appIds = rows.Where(r => r.CourseEnrollmentId != null).Select(r => r.CourseEnrollmentId!.Value).ToList();
            var courses = courseIds.Count == 0 ? new() : await _db.Courses.AsNoTracking().Where(c => courseIds.Contains(c.CourseId)).ToDictionaryAsync(c => c.CourseId, c => c.CourseName, ct);
            var apps = appIds.Count == 0 ? new() : await _db.CourseEnrollments.AsNoTracking().Where(a => appIds.Contains(a.CourseEnrollmentId))
                .Select(a => new EnquiryAdmissionDto
                {
                    CourseEnrollmentId = a.CourseEnrollmentId, EnrollmentNumber = a.EnrollmentNumber, CourseName = a.Course.CourseName,
                    Status = a.EnrollmentStatus.ToString(), PaymentStatus = a.PaymentStatus.ToString(), AppliedAt = a.CreatedAt, HasStudentAccount = a.StudentId != null,
                }).ToDictionaryAsync(a => a.CourseEnrollmentId, ct);
            for (var i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                dtos[i].ConversionCourseId = r.ConversionCourseId;
                dtos[i].ConversionCourseName = r.ConversionCourseId is int cid && courses.TryGetValue(cid, out var cn) ? cn : null;
                dtos[i].ConversionStartedAt = r.ConversionStartedAt;
                dtos[i].ConvertedAt = r.ConvertedAt;
                dtos[i].Admission = r.CourseEnrollmentId is int aid && apps.TryGetValue(aid, out var app) ? app : null;
            }
        }

        public Task<List<EnquiryCourseDto>> AdmissionCoursesAsync(int organizationId, CancellationToken ct = default) =>
            _db.Courses.AsNoTracking().Where(c => c.OrganizationId == organizationId && c.Status && c.IsPublic && !c.IsArchived)
                .OrderBy(c => c.CourseName).Select(c => new EnquiryCourseDto { CourseId = c.CourseId, Title = c.CourseName, Fee = c.Price }).ToListAsync(ct);

        /// <summary>Records which course was offered; staff then share the normal enrollment link for it.</summary>
        public async Task<EnquiryDetailDto> StartAdmissionAsync(EnquiryActor actor, int id, int? courseId, CancellationToken ct = default)
        {
            var e = await EnquiryAsync(actor, id, ct);
            if (e.ConvertedAt != null) throw new BillingException(409, "ALREADY_CONVERTED", "This enquiry has already become an admission.");
            var course = courseId is int cid
                ? await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.CourseId == cid && c.OrganizationId == actor.OrganizationId && c.Status && c.IsPublic && !c.IsArchived, ct)
                : null;
            if (course == null) throw BillingException.Invalid("courseId", "Choose one of your published courses.");
            e.ConversionCourseId = course.CourseId;
            e.ConversionStartedAt = Now;
            e.ConversionStartedBy = actor.Actor;
            Log(e, actor, EnquiryConversionActivityTypes.AdmissionStarted, null, course.CourseName, "Enrollment link shared with the enquirer");
            if (e.Status == EnquiryStatuses.New)
            {
                Log(e, actor, WebsiteEnquiryActivityTypes.StatusChanged, StatusLabel(e.Status), StatusLabel(EnquiryStatuses.InProgress));
                e.Status = EnquiryStatuses.InProgress;
                e.StatusUpdatedAt = Now;
                e.StatusUpdatedBy = EnquiryActorFactory.UserIdOf(actor);
            }
            await _db.SaveChangesAsync(ct);
            return await DetailAsync(actor, id, ct);
        }

        /// <summary>This institute's applications staff can link (not linked to another enquiry), likely ones first.</summary>
        public async Task<List<EnquiryApplicationDto>> LinkableApplicationsAsync(EnquiryActor actor, int id, string? search, CancellationToken ct = default)
        {
            var e = await EnquiryAsync(actor, id, ct);
            var email = e.Email.Trim().ToLower();
            var taken = await _db.GetInTouches.Where(x => x.CourseEnrollmentId != null && x.Id != e.Id).Select(x => x.CourseEnrollmentId!.Value).ToListAsync(ct);
            var q = _db.CourseEnrollments.AsNoTracking().Where(a => a.OrganizationId == actor.OrganizationId && !taken.Contains(a.CourseEnrollmentId));
            var term = (search ?? string.Empty).Trim();
            q = term.Length > 0
                ? q.Where(a => a.FullName.Contains(term) || a.Email.Contains(term) || a.Phone.Contains(term) || a.EnrollmentNumber.Contains(term))
                : q.Where(a => a.Email.ToLower() == email);
            return await q.OrderByDescending(a => a.Email.ToLower() == email).ThenByDescending(a => a.CreatedAt).Take(20)
                .Select(a => new EnquiryApplicationDto
                {
                    CourseEnrollmentId = a.CourseEnrollmentId, EnrollmentNumber = a.EnrollmentNumber, FullName = a.FullName, Email = a.Email, Phone = a.Phone,
                    CourseName = a.Course.CourseName, Status = a.EnrollmentStatus.ToString(), AppliedAt = a.CreatedAt, SameEmail = a.Email.ToLower() == email,
                }).ToListAsync(ct);
        }

        /// <summary>Links (or with null, unlinks) an application of this institute. One enquiry per application.</summary>
        public async Task<EnquiryDetailDto> LinkApplicationAsync(EnquiryActor actor, int id, int? courseEnrollmentId, CancellationToken ct = default)
        {
            var e = await EnquiryAsync(actor, id, ct);
            if (courseEnrollmentId == e.CourseEnrollmentId) return await DetailAsync(actor, id, ct);
            if (courseEnrollmentId is int appId)
            {
                var app = await _db.CourseEnrollments.AsNoTracking().FirstOrDefaultAsync(a => a.CourseEnrollmentId == appId && a.OrganizationId == actor.OrganizationId, ct)
                    ?? throw BillingException.Invalid("courseEnrollmentId", "Choose one of your institute's applications.");
                if (await _db.GetInTouches.AnyAsync(x => x.CourseEnrollmentId == appId && x.Id != e.Id, ct))
                    throw new BillingException(409, "ALREADY_LINKED", "That application is already linked to another enquiry.");
                if (e.CourseEnrollmentId != null) Log(e, actor, EnquiryConversionActivityTypes.ApplicationUnlinked, await NumberOfAsync(e.CourseEnrollmentId.Value, ct), null);
                e.CourseEnrollmentId = appId;
                e.ConvertedAt = null;
                Log(e, actor, EnquiryConversionActivityTypes.ApplicationLinked, null, app.EnrollmentNumber, "Linked by staff");
            }
            else
            {
                Log(e, actor, EnquiryConversionActivityTypes.ApplicationUnlinked, await NumberOfAsync(e.CourseEnrollmentId!.Value, ct), null, e.ConvertedAt != null ? "Conversion removed" : null);
                e.CourseEnrollmentId = null;
                e.ConvertedAt = null;
            }
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { throw new BillingException(409, "ALREADY_LINKED", "That application is already linked to another enquiry."); }
            await SyncConversionsAsync(actor.OrganizationId, ct);   // converts straight away if it is already approved
            return await DetailAsync(actor, id, ct);
        }

        private async Task<string?> NumberOfAsync(int appId, CancellationToken ct) =>
            await _db.CourseEnrollments.AsNoTracking().Where(a => a.CourseEnrollmentId == appId).Select(a => a.EnrollmentNumber).FirstOrDefaultAsync(ct);

        /// <summary>Background: every institute with enquiries not yet converted.</summary>
        public async Task<int> SyncAllConversionsAsync(CancellationToken ct = default)
        {
            var orgs = await _db.GetInTouches.Where(e => e.OrganizationId != null && e.ConvertedAt == null).Select(e => e.OrganizationId!.Value).Distinct().ToListAsync(ct);
            var total = 0;
            foreach (var org in orgs)
            {
                _db.ChangeTracker.Clear();
                total += await SyncConversionsAsync(org, ct);
            }
            return total;
        }
    }

    /// <summary>Phase 7G: every 15 minutes, links new applications to enquiries and records approved ones as converted.</summary>
    public class EnquiryConversionBackgroundService : BackgroundService
    {
        private static readonly TimeSpan Every = TimeSpan.FromMinutes(15);
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<EnquiryConversionBackgroundService> _logger;

        public EnquiryConversionBackgroundService(IServiceScopeFactory scopes, ILogger<EnquiryConversionBackgroundService> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); } catch (OperationCanceledException) { return; }
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var n = await scope.ServiceProvider.GetRequiredService<WebsiteEnquiryWorkService>().SyncAllConversionsAsync(stoppingToken);
                    if (n > 0) _logger.LogInformation("Enquiry conversion sync: {Count} change(s).", n);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception ex) { _logger.LogError(ex, "Enquiry conversion sync failed."); }
                try { await Task.Delay(Every, stoppingToken); } catch (OperationCanceledException) { break; }
            }
        }
    }
}
