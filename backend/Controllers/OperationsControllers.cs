using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Operations;
using P = TalentSphereAPI.Services.Access.PlatformPermissionCodes;

namespace TalentSphereAPI.Controllers
{
    // ---------------- Request bodies ----------------

    public class AssignTicketInputDto { public int? AssigneeId { get; set; } public string? Note { get; set; } }
    public class TicketStatusInputDto { public string? Status { get; set; } public string? Note { get; set; } }
    public class TicketPriorityInputDto { public string? Priority { get; set; } public string? Note { get; set; } }
    public class NoteInputDto { public string? Note { get; set; } public string? Reason { get; set; } }

    public class TicketReplyForm
    {
        public string? Body { get; set; }
        public bool RequestInfo { get; set; }
        public List<IFormFile>? Files { get; set; }
    }

    public class CreateTicketForm : CreateTicketDto
    {
        public List<IFormFile>? Files { get; set; }
    }

    public class SettingsSectionInputDto { public JsonElement Value { get; set; } public string? Stamp { get; set; } }

    public class PreferenceInputDto
    {
        public string NotificationType { get; set; } = string.Empty;
        public bool InApp { get; set; } = true;
        public bool Email { get; set; } = true;
    }

    /// <summary>Resolves who is calling, always from the validated token and the database.</summary>
    internal static class OperationsCaller
    {
        public static async Task<PlatformActor> PlatformAsync(ClaimsPrincipal user, HttpContext http, ApplicationDbContext db)
        {
            var id = BillingResults.SuperAdminId(user);
            var access = await http.RequestServices.GetRequiredService<IPlatformPermissionService>().GetAsync(id, http.RequestAborted);
            var me = await db.SuperAdmins.AsNoTracking().Where(s => s.SuperAdminId == id).Select(s => new { s.FullName, s.Email }).FirstOrDefaultAsync(http.RequestAborted);
            return new PlatformActor(id, me?.FullName ?? me?.Email ?? $"#{id}", me?.Email ?? string.Empty, access);
        }

        public static async Task<OrgAdminActor> OrganizationAsync(ClaimsPrincipal user, ApplicationDbContext db, CancellationToken ct)
        {
            var orgId = Caller.OrganizationId(user) ?? throw new BillingException(403, "NO_ORGANIZATION", "Your account isn't linked to an organization.");
            var org = await db.Organizations.AsNoTracking().Where(o => o.OrganizationId == orgId)
                .Select(o => new { o.OrganizationName, o.OwnerName, o.Email, o.Status }).FirstOrDefaultAsync(ct)
                ?? throw new BillingException(403, "NO_ORGANIZATION", "Your account isn't linked to an organization.");
            if (org.Status != OrganizationStatus.Active)
                throw new BillingException(403, "ORGANIZATION_NOT_ACTIVE", "Your organization isn't active.");
            return new OrgAdminActor(orgId, org.OwnerName ?? org.OrganizationName, user.FindFirstValue(ClaimTypes.Email) ?? org.Email);
        }

        public static FeedViewer? Viewer(ClaimsPrincipal user)
        {
            var role = Caller.Role(user);
            var audience = Audiences.ForRole(role);
            if (audience == null) return null;
            if (Caller.IsSuperAdmin(user)) return new FeedViewer("SuperAdmin", BillingResults.SuperAdminId(user), null, audience);
            var org = Caller.OrganizationId(user);
            if (org == null) return null;
            if (audience == Audiences.OrganizationAdmins) return new FeedViewer("OrganizationAdmin", org.Value, org, audience);
            if (audience == Audiences.Students && int.TryParse(user.FindFirstValue("StudentId"), out var sid) && sid > 0)
                return new FeedViewer("Student", sid, org, audience);
            var uid = Caller.UserId(user);
            return uid == null ? null : new FeedViewer("User", uid.Value, org, audience);
        }

        public static IActionResult Download(ControllerBase c, DownloadFile f)
        {
            c.Response.Headers["X-Content-Type-Options"] = "nosniff";
            return c.File(f.Content, f.ContentType, f.FileName);
        }
    }

    // =====================================================================
    // Super Admin: support tickets
    // =====================================================================

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/support-tickets")]
    public class SuperAdminSupportController : ControllerBase
    {
        private readonly SupportTicketService _tickets;
        private readonly ApplicationDbContext _db;
        public SuperAdminSupportController(SupportTicketService tickets, ApplicationDbContext db) { _tickets = tickets; _db = db; }
        private Task<PlatformActor> Me() => OperationsCaller.PlatformAsync(User, HttpContext, _db);

        [HttpGet, PlatformPermission(P.SupportView)]
        public Task<IActionResult> List([FromQuery] TicketQuery q, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.ListAsync(await Me(), q, ct)));

        [HttpGet("stats"), PlatformPermission(P.SupportView)]
        public Task<IActionResult> Stats(CancellationToken ct) => BillingResults.Run(async () => Ok(await _tickets.StatsAsync(await Me(), ct)));

        [HttpGet("agents"), PlatformPermission(P.SupportView)]
        public Task<IActionResult> Agents(CancellationToken ct) => BillingResults.Run(async () => Ok(await _tickets.AgentsAsync(ct)));

        [HttpGet("{id:int}"), PlatformPermission(P.SupportView)]
        public Task<IActionResult> Get(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _tickets.DetailsAsync(await Me(), id, ct)));

        [HttpPost("{id:int}/assign"), PlatformPermission(P.SupportAssign)]
        public Task<IActionResult> Assign(int id, [FromBody] AssignTicketInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.AssignAsync(await Me(), id, dto.AssigneeId, dto.Note, ct)));

        [HttpPost("{id:int}/reply"), PlatformPermission(P.SupportReply), RequestSizeLimit(60 * 1024 * 1024)]
        public Task<IActionResult> Reply(int id, [FromForm] TicketReplyForm form, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.ReplyAsync(await Me(), id, form.Body, false, form.RequestInfo, form.Files, ct)));

        [HttpPost("{id:int}/internal-note"), PlatformPermission(P.SupportReply), RequestSizeLimit(60 * 1024 * 1024)]
        public Task<IActionResult> InternalNote(int id, [FromForm] TicketReplyForm form, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.ReplyAsync(await Me(), id, form.Body, true, false, form.Files, ct)));

        [HttpPut("{id:int}/status"), PlatformPermission(P.SupportResolve)]
        public Task<IActionResult> Status(int id, [FromBody] TicketStatusInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.ChangeStatusAsync(await Me(), id, dto.Status, dto.Note, ct)));

        [HttpPut("{id:int}/priority"), PlatformPermission(P.SupportView)]
        public Task<IActionResult> Priority(int id, [FromBody] TicketPriorityInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.ChangePriorityAsync(await Me(), id, dto.Priority, dto.Note, ct)));

        [HttpPost("{id:int}/resolve"), PlatformPermission(P.SupportResolve)]
        public Task<IActionResult> Resolve(int id, [FromBody] NoteInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.ChangeStatusAsync(await Me(), id, nameof(SupportTicketStatus.Resolved), dto.Note, ct)));

        [HttpPost("{id:int}/close"), PlatformPermission(P.SupportResolve)]
        public Task<IActionResult> Close(int id, [FromBody] NoteInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.ChangeStatusAsync(await Me(), id, nameof(SupportTicketStatus.Closed), dto.Note, ct)));

        [HttpPost("{id:int}/reopen"), PlatformPermission(P.SupportResolve)]
        public Task<IActionResult> Reopen(int id, [FromBody] NoteInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.ChangeStatusAsync(await Me(), id, nameof(SupportTicketStatus.Reopened), dto.Note, ct)));

        [HttpGet("{id:int}/attachments/{attachmentId:long}"), PlatformPermission(P.SupportView)]
        public Task<IActionResult> Attachment(int id, long attachmentId, CancellationToken ct) =>
            BillingResults.Run(async () => OperationsCaller.Download(this, await _tickets.OpenAttachmentForPlatformAsync(id, attachmentId, ct)));
    }

    // =====================================================================
    // Organization admin: own support tickets (allowed even when the subscription has lapsed)
    // =====================================================================

    [ApiController]
    [Authorize(Roles = "OrganizationAdmin,Organization")]
    [Route("api/v1/organization/support-tickets")]
    public class OrganizationSupportController : ControllerBase
    {
        private readonly SupportTicketService _tickets;
        private readonly PlatformSettingsService _settings;
        private readonly ApplicationDbContext _db;

        public OrganizationSupportController(SupportTicketService tickets, PlatformSettingsService settings, ApplicationDbContext db)
        {
            _tickets = tickets;
            _settings = settings;
            _db = db;
        }

        private Task<OrgAdminActor> Me(CancellationToken ct) => OperationsCaller.OrganizationAsync(User, _db, ct);

        [HttpGet("options")]
        public Task<IActionResult> Options(CancellationToken ct) => BillingResults.Run(async () =>
        {
            var s = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            return Ok(new
            {
                categories = s.Categories, defaultPriority = s.DefaultPriority, priorities = Enum.GetNames<SupportTicketPriority>(),
                maxAttachmentMb = s.MaxAttachmentMb, maxFiles = SupportTicketService.MaxFilesPerMessage, reopenDays = s.OrganizationReopenDays,
            });
        });

        [HttpGet]
        public Task<IActionResult> List([FromQuery] TicketQuery q, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.ListForOrganizationAsync((await Me(ct)).OrganizationId, q, ct)));

        [HttpPost, RequestSizeLimit(60 * 1024 * 1024)]
        public Task<IActionResult> Create([FromForm] CreateTicketForm form, CancellationToken ct) =>
            BillingResults.Run(async () => StatusCode(201, await _tickets.CreateAsync(await Me(ct), form, form.Files, ct)));

        [HttpGet("{id:int}")]
        public Task<IActionResult> Get(int id, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.DetailsForOrganizationAsync((await Me(ct)).OrganizationId, id, ct)));

        [HttpPost("{id:int}/reply"), RequestSizeLimit(60 * 1024 * 1024)]
        public Task<IActionResult> Reply(int id, [FromForm] TicketReplyForm form, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.ReplyAsOrganizationAsync(await Me(ct), id, form.Body, form.Files, ct)));

        [HttpPost("{id:int}/reopen")]
        public Task<IActionResult> Reopen(int id, [FromBody] NoteInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.ReopenAsOrganizationAsync(await Me(ct), id, dto.Reason ?? dto.Note, ct)));

        [HttpPost("{id:int}/close")]
        public Task<IActionResult> Close(int id, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _tickets.CloseAsOrganizationAsync(await Me(ct), id, ct)));

        [HttpGet("{id:int}/attachments/{attachmentId:long}")]
        public Task<IActionResult> Attachment(int id, long attachmentId, CancellationToken ct) =>
            BillingResults.Run(async () => OperationsCaller.Download(this,
                await _tickets.OpenAttachmentForOrganizationAsync((await Me(ct)).OrganizationId, id, attachmentId, ct)));
    }

    // =====================================================================
    // Super Admin: announcements
    // =====================================================================

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/announcements")]
    public class SuperAdminAnnouncementsController : ControllerBase
    {
        private readonly AnnouncementService _announcements;
        private readonly ApplicationDbContext _db;
        public SuperAdminAnnouncementsController(AnnouncementService announcements, ApplicationDbContext db) { _announcements = announcements; _db = db; }
        private Task<PlatformActor> Me() => OperationsCaller.PlatformAsync(User, HttpContext, _db);

        [HttpGet, PlatformPermission(P.AnnouncementsView)]
        public Task<IActionResult> List([FromQuery] AnnouncementQuery q, CancellationToken ct) => BillingResults.Run(async () => Ok(await _announcements.ListAsync(q, ct)));

        [HttpGet("stats"), PlatformPermission(P.AnnouncementsView)]
        public Task<IActionResult> Stats(CancellationToken ct) => BillingResults.Run(async () => Ok(await _announcements.StatsAsync(ct)));

        [HttpGet("options"), PlatformPermission(P.AnnouncementsView)]
        public Task<IActionResult> Options(CancellationToken ct) => BillingResults.Run(async () => Ok(new
        {
            types = AnnouncementService.Types, priorities = AnnouncementService.Priorities, audiences = Audiences.All,
            organizations = await _db.Organizations.AsNoTracking().Where(o => o.Status == OrganizationStatus.Active).OrderBy(o => o.OrganizationName)
                .Select(o => new { id = o.OrganizationId, name = o.OrganizationName, code = o.OrganizationCode }).ToListAsync(ct),
            plans = await _db.SubscriptionPlans.AsNoTracking().OrderBy(p => p.SortOrder).Select(p => new { id = p.PlanId, name = p.Name, status = p.Status.ToString() }).ToListAsync(ct),
        }));

        [HttpGet("{id:int}"), PlatformPermission(P.AnnouncementsView)]
        public Task<IActionResult> Get(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _announcements.GetAsync(id, ct)));

        [HttpGet("{id:int}/history"), PlatformPermission(P.AnnouncementsView)]
        public Task<IActionResult> History(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _announcements.HistoryAsync(id, ct)));

        [HttpPost, PlatformPermission(P.AnnouncementsCreate)]
        public Task<IActionResult> Create([FromBody] AnnouncementInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => StatusCode(201, await _announcements.CreateAsync(dto, await Me(), ct)));

        [HttpPut("{id:int}"), PlatformPermission(P.AnnouncementsEdit)]
        public Task<IActionResult> Update(int id, [FromBody] AnnouncementInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _announcements.UpdateAsync(id, dto, await Me(), ct)));

        [HttpPost("{id:int}/publish"), PlatformPermission(P.AnnouncementsPublish)]
        public Task<IActionResult> Publish(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _announcements.PublishAsync(id, await Me(), ct)));

        [HttpPost("{id:int}/unpublish"), PlatformPermission(P.AnnouncementsPublish)]
        public Task<IActionResult> Unpublish(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _announcements.UnpublishAsync(id, await Me(), ct)));

        [HttpPost("{id:int}/archive"), PlatformPermission(P.AnnouncementsArchive)]
        public Task<IActionResult> Archive(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _announcements.ArchiveAsync(id, await Me(), ct)));

        [HttpPost("{id:int}/attachment"), PlatformPermission(P.AnnouncementsEdit), RequestSizeLimit(12 * 1024 * 1024)]
        public Task<IActionResult> Attach(int id, IFormFile file, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _announcements.SetAttachmentAsync(id, file, await Me(), ct)));

        [HttpDelete("{id:int}/attachment"), PlatformPermission(P.AnnouncementsEdit)]
        public Task<IActionResult> Detach(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _announcements.SetAttachmentAsync(id, null, await Me(), ct)));

        [HttpGet("{id:int}/attachment"), PlatformPermission(P.AnnouncementsView)]
        public Task<IActionResult> Attachment(int id, CancellationToken ct) =>
            BillingResults.Run(async () => OperationsCaller.Download(this, await _announcements.OpenAttachmentAsync(id, null, ct)));
    }

    // =====================================================================
    // Everyone signed in: announcement feed (audience enforced on the server)
    // =====================================================================

    [ApiController]
    [Authorize]
    [Route("api/v1/announcements")]
    public class AnnouncementFeedController : ControllerBase
    {
        private readonly AnnouncementService _announcements;
        public AnnouncementFeedController(AnnouncementService announcements) => _announcements = announcements;

        [HttpGet("feed")]
        [HttpGet("/api/v1/organization/announcements")]
        public Task<IActionResult> Feed([FromQuery] bool unreadOnly = false, CancellationToken ct = default) => BillingResults.Run(async () =>
        {
            var viewer = OperationsCaller.Viewer(User);
            return Ok(viewer == null ? new List<FeedItemDto>() : await _announcements.FeedAsync(viewer, unreadOnly, ct));
        });

        [HttpPost("{id:int}/read")]
        public Task<IActionResult> Read(int id, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var viewer = OperationsCaller.Viewer(User) ?? throw BillingException.NotFound("Announcement");
            await _announcements.MarkReadAsync(viewer, id, ct);
            return Ok(new { success = true });
        });

        [HttpGet("{id:int}/attachment")]
        public Task<IActionResult> Attachment(int id, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var viewer = OperationsCaller.Viewer(User) ?? throw BillingException.NotFound("Announcement");
            return OperationsCaller.Download(this, await _announcements.OpenAttachmentAsync(id, viewer, ct));
        });
    }

    // =====================================================================
    // Signed-in Super Admin staff and organization admins: my notifications
    // =====================================================================

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole + ",OrganizationAdmin,Organization")]
    [Route("api/v1/notifications/me")]
    public class MyNotificationsController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        public MyNotificationsController(ApplicationDbContext db) => _db = db;

        private (string Type, int Id) Recipient()
        {
            if (Caller.IsSuperAdmin(User)) return ("SuperAdmin", BillingResults.SuperAdminId(User));
            var org = Caller.OrganizationId(User) ?? throw new BillingException(403, "NO_ORGANIZATION", "Your account isn't linked to an organization.");
            return ("OrganizationAdmin", org);
        }

        private IQueryable<Notification> Mine()
        {
            var (type, id) = Recipient();
            return type == "SuperAdmin"
                ? _db.Notifications.Where(n => n.SuperAdminId == id)
                : _db.Notifications.Where(n => n.OrganizationId == id && n.SuperAdminId == null);
        }

        [HttpGet, PlatformPermission(P.NotificationsView)]
        public Task<IActionResult> List([FromQuery] bool unreadOnly = false, [FromQuery] string? type = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
            CancellationToken ct = default) => BillingResults.Run(async () =>
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var q = Mine().AsNoTracking();
            if (unreadOnly) q = q.Where(n => !n.IsRead);
            if (Enum.TryParse<TalentSphereAPI.Enums.NotificationType>(type, true, out var nt)) q = q.Where(n => n.NotificationType == nt);
            var total = await q.CountAsync(ct);
            var data = await q.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.NotificationId).Skip((page - 1) * pageSize).Take(pageSize)
                .Select(n => new
                {
                    id = n.NotificationId, title = n.Title, message = n.Message, type = n.NotificationType.ToString(), referenceType = n.ReferenceType.ToString(),
                    referenceId = n.ReferenceId, link = n.Link, isRead = n.IsRead, createdAt = n.CreatedAt, readAt = n.ReadAt,
                }).ToListAsync(ct);
            return Ok(new { data, totalRecords = total, page, pageSize });
        });

        [HttpGet("unread-count"), PlatformPermission(P.NotificationsView)]
        public Task<IActionResult> UnreadCount(CancellationToken ct) => BillingResults.Run(async () => Ok(new { count = await Mine().CountAsync(n => !n.IsRead, ct) }));

        [HttpPut("{id:int}/read"), PlatformPermission(P.NotificationsView)]
        public Task<IActionResult> MarkRead(int id, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var n = await Mine().FirstOrDefaultAsync(x => x.NotificationId == id, ct) ?? throw BillingException.NotFound("Notification");
            if (!n.IsRead) { n.IsRead = true; n.ReadAt = DateTime.UtcNow; await _db.SaveChangesAsync(ct); }
            return Ok(new { success = true });
        });

        [HttpPut("read-all"), PlatformPermission(P.NotificationsView)]
        public Task<IActionResult> MarkAllRead(CancellationToken ct) => BillingResults.Run(async () =>
        {
            var now = DateTime.UtcNow;
            var unread = await Mine().Where(n => !n.IsRead).ToListAsync(ct);
            foreach (var n in unread) { n.IsRead = true; n.ReadAt = now; }
            await _db.SaveChangesAsync(ct);
            return Ok(new { updated = unread.Count });
        });

        [HttpGet("preferences"), PlatformPermission(P.NotificationsView)]
        public Task<IActionResult> Preferences(CancellationToken ct) => BillingResults.Run(async () =>
        {
            var (type, id) = Recipient();
            var saved = await _db.PlatformNotificationPreferences.AsNoTracking().Where(p => p.RecipientType == type && p.RecipientId == id).ToListAsync(ct);
            var types = type == "SuperAdmin" ? StaffTypes : OrganizationTypes;
            return Ok(types.Select(t =>
            {
                var p = saved.FirstOrDefault(x => x.NotificationType == t);
                return new { notificationType = t, inApp = p?.InApp ?? true, email = p?.Email ?? true };
            }));
        });

        [HttpPut("preferences"), PlatformPermission(P.NotificationsView)]
        public Task<IActionResult> SavePreferences([FromBody] List<PreferenceInputDto> input, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var (type, id) = Recipient();
            var allowed = type == "SuperAdmin" ? StaffTypes : OrganizationTypes;
            foreach (var dto in input ?? new())
            {
                if (!allowed.Contains(dto.NotificationType)) throw BillingException.Invalid("notificationType", "Unknown notification type.");
                var row = await _db.PlatformNotificationPreferences.FirstOrDefaultAsync(p => p.RecipientType == type && p.RecipientId == id && p.NotificationType == dto.NotificationType, ct);
                if (row == null) { row = new PlatformNotificationPreference { RecipientType = type, RecipientId = id, NotificationType = dto.NotificationType }; _db.PlatformNotificationPreferences.Add(row); }
                row.InApp = dto.InApp;
                row.Email = dto.Email;
                row.UpdatedAt = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(ct);
            return await Preferences(ct);
        });

        private static readonly string[] StaffTypes =
        {
            "OrganizationRegistered", "OrganizationPendingApproval", "OrganizationApproved", "OrganizationRejected", "SubscriptionPaymentSubmitted",
            "SubscriptionPaymentVerified", "SubscriptionPaymentRejected", "SubscriptionExpiring", "SubscriptionExpired", "SubscriptionRenewed",
            "UsageLimitReached", "SupportTicketCreated", "SupportTicketAssigned", "SupportTicketReply", "PlatformAnnouncement", "PlatformMaintenance",
        };

        private static readonly string[] OrganizationTypes =
        {
            "SubscriptionPaymentVerified", "SubscriptionPaymentRejected", "SubscriptionExpiring", "SubscriptionExpired", "SubscriptionRenewed",
            "SupportTicketReply", "SupportTicketResolved", "PlatformAnnouncement", "PlatformMaintenance",
        };
    }

    // =====================================================================
    // Super Admin: reports, analytics and exports
    // =====================================================================

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/reports")]
    public class SuperAdminReportsController : ControllerBase
    {
        private readonly PlatformReportsService _reports;
        private readonly ApplicationDbContext _db;
        private readonly IPlatformAuditLogger _audit;

        public SuperAdminReportsController(PlatformReportsService reports, ApplicationDbContext db, IPlatformAuditLogger audit)
        {
            _reports = reports;
            _db = db;
            _audit = audit;
        }

        [HttpGet("options")]
        public Task<IActionResult> Options(CancellationToken ct) => BillingResults.Run(async () =>
        {
            var me = await OperationsCaller.PlatformAsync(User, HttpContext, _db);
            return Ok(new
            {
                sections = PlatformReportsService.Sections.Where(s => { try { PlatformReportsService.RequireView(me, s); return true; } catch (BillingException) { return false; } }),
                exports = PlatformReportsService.ExportTypes.Keys.Where(t => { try { PlatformReportsService.RequireExport(me, PlatformReportsService.ExportTypes[t]); return true; } catch (BillingException) { return false; } }),
                organizations = await _db.Organizations.AsNoTracking().OrderBy(o => o.OrganizationName)
                    .Select(o => new { id = o.OrganizationId, name = o.OrganizationName, code = o.OrganizationCode }).ToListAsync(ct),
                plans = await _db.SubscriptionPlans.AsNoTracking().OrderBy(p => p.SortOrder).Select(p => new { id = p.PlanId, name = p.Name }).ToListAsync(ct),
                organizationStatuses = Enum.GetNames<OrganizationStatus>(),
                subscriptionStatuses = Enum.GetNames<SubscriptionStatus>(),
                paymentStatuses = Enum.GetNames<PlatformPaymentStatus>(),
            });
        });

        [HttpGet("export")]
        public async Task Export([FromQuery] string type, [FromQuery] string format, [FromQuery] ReportFilters filters, CancellationToken ct)
        {
            var result = await BillingResults.Run(async () =>
            {
                var me = await OperationsCaller.PlatformAsync(User, HttpContext, _db);
                type = (type ?? string.Empty).Trim().ToLowerInvariant();
                format = (format ?? "csv").Trim().ToLowerInvariant();
                if (!PlatformReportsService.ExportTypes.TryGetValue(type, out var section)) throw BillingException.Invalid("type", "Unknown report type.");
                if (format is not ("csv" or "xlsx" or "pdf")) throw BillingException.Invalid("format", "Choose CSV, Excel or PDF.");
                PlatformReportsService.RequireExport(me, section);
                var def = await _reports.ExportAsync(type, filters, ct);
                var file = $"kini-{type}-report-{def.GeneratedAt:yyyyMMdd-HHmm}.{format}";
                byte[]? bytes = format switch
                {
                    "xlsx" => await PlatformReportsService.ExcelAsync(def, ct),
                    "pdf" => await PlatformReportsService.PdfAsync(def, ct),
                    _ => null,
                };
                _audit.Add("Report.Exported", me.SuperAdminId, me.Email,
                    $"{def.Title} ({format.ToUpperInvariant()}); {string.Join("; ", def.Filters.Select(kv => $"{kv.Key}: {kv.Value}"))}", "Report", type);
                await _db.SaveChangesAsync(ct);

                Response.Headers["X-Content-Type-Options"] = "nosniff";
                Response.Headers.ContentDisposition = $"attachment; filename=\"{file}\"";
                if (bytes != null)
                {
                    Response.ContentType = format == "pdf" ? "application/pdf" : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                    Response.ContentLength = bytes.Length;
                    await Response.Body.WriteAsync(bytes, ct);
                }
                else
                {
                    Response.ContentType = "text/csv; charset=utf-8";
                    await PlatformReportsService.WriteCsvAsync(def, Response.Body, ct);
                }
                return (IActionResult)new EmptyResult();
            });
            if (result is ObjectResult error && !Response.HasStarted)
            {
                Response.StatusCode = error.StatusCode ?? 400;
                await Response.WriteAsJsonAsync(error.Value, ct);
            }
        }

        [HttpGet("{section}")]
        public Task<IActionResult> Get(string section, [FromQuery] ReportFilters filters, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var me = await OperationsCaller.PlatformAsync(User, HttpContext, _db);
            section = section.Trim().ToLowerInvariant();
            PlatformReportsService.RequireView(me, section);
            return Ok(PlatformReportsService.ForViewer(me, await _reports.GetAsync(section, filters, ct)));
        });
    }

    // =====================================================================
    // Platform settings (general, support/SLA, notifications, branding, maintenance notice)
    // =====================================================================

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/platform-settings")]
    public class SuperAdminPlatformSettingsController : ControllerBase
    {
        private readonly PlatformSettingsService _settings;
        private readonly IPrivateFileStorage _files;
        public SuperAdminPlatformSettingsController(PlatformSettingsService settings, IPrivateFileStorage files) { _settings = settings; _files = files; }
        private int Me => BillingResults.SuperAdminId(User);

        [HttpGet, PlatformPermission(P.SettingsView)]
        public Task<IActionResult> Get(CancellationToken ct) => BillingResults.Run(async () => Ok(await _settings.GetAllAsync(ct)));

        [HttpPut("sla"), PlatformPermission(P.SettingsManage)]
        public Task<IActionResult> Sla([FromBody] List<SlaPolicyDto> input, CancellationToken ct) => BillingResults.Run(async () => Ok(await _settings.UpdateSlaAsync(input, Me, ct)));

        [HttpPut("{section}"), PlatformPermission(P.SettingsManage)]
        public Task<IActionResult> Update(string section, [FromBody] SettingsSectionInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _settings.UpdateSectionAsync(section, dto.Value, dto.Stamp, Me, ct)));

        [HttpPost("logo"), PlatformPermission(P.SettingsManage), RequestSizeLimit(3 * 1024 * 1024)]
        public Task<IActionResult> Logo(IFormFile file, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var (stored, error) = await _files.SaveImageAsync(file, "platform", 0, 2 * 1024 * 1024, ct);
            if (stored == null) throw BillingException.Invalid("logo", error ?? "The image could not be saved.");
            var previous = await _settings.SetLogoAsync(stored.StoragePath, Me, ct);
            if (previous != null) _files.TryDelete(previous);
            return Ok(await _settings.GetAllAsync(ct));
        });

        [HttpDelete("logo"), PlatformPermission(P.SettingsManage)]
        public Task<IActionResult> RemoveLogo(CancellationToken ct) => BillingResults.Run(async () =>
        {
            var previous = await _settings.SetLogoAsync(null, Me, ct);
            if (previous != null) _files.TryDelete(previous);
            return Ok(await _settings.GetAllAsync(ct));
        });
    }

    /// <summary>Platform name, support contacts, branding and an active maintenance notice for every page.</summary>
    [ApiController]
    [Route("api/v1/platform")]
    public class PlatformInfoController : ControllerBase
    {
        private readonly PlatformSettingsService _settings;
        private readonly IPrivateFileStorage _files;
        public PlatformInfoController(PlatformSettingsService settings, IPrivateFileStorage files) { _settings = settings; _files = files; }

        [HttpGet("info"), AllowAnonymous]
        public Task<IActionResult> Info(CancellationToken ct) => BillingResults.Run(async () => Ok(await _settings.PublicInfoAsync(ct)));

        [HttpGet("logo"), AllowAnonymous]
        public Task<IActionResult> Logo(CancellationToken ct) => BillingResults.Run(async () =>
        {
            var branding = await _settings.GetSectionAsync<BrandingSettings>("branding", ct);
            var stream = branding.LogoPath == null ? null : _files.OpenRead(branding.LogoPath);
            if (stream == null) return NotFound();
            var ext = Path.GetExtension(branding.LogoPath)!.ToLowerInvariant();
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers.CacheControl = "public, max-age=300";
            return File(stream, ext == ".png" ? "image/png" : ext == ".webp" ? "image/webp" : "image/jpeg");
        });
    }
}
