using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;
using P = TalentSphereAPI.Services.Access.PlatformPermissionCodes;

namespace TalentSphereAPI.Services.Operations
{
    public class AnnouncementInputDto
    {
        public string? Title { get; set; }
        public string? Body { get; set; }
        public string? Type { get; set; }
        public string? Priority { get; set; }
        public string? TargetScope { get; set; }
        public List<int>? OrganizationIds { get; set; }
        public List<int>? PlanIds { get; set; }
        public List<string>? Audience { get; set; }
        public DateTime? PublishAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public string? ConcurrencyStamp { get; set; }
    }

    public class AnnouncementQuery
    {
        public string? Status { get; set; }   // Draft, Scheduled, Published, Expired, Unpublished, Archived
        public string? Type { get; set; }
        public string? Search { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class AnnouncementTargetDto
    {
        public string TargetType { get; set; } = string.Empty;
        public int TargetId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class AnnouncementDto
    {
        public int AnnouncementId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Priority { get; set; } = string.Empty;
        public string TargetScope { get; set; } = string.Empty;
        public List<string> Audience { get; set; } = new();
        public List<AnnouncementTargetDto> Targets { get; set; } = new();
        public string Status { get; set; } = string.Empty;           // stored status
        public string DisplayStatus { get; set; } = string.Empty;    // Expired when published and past expiry
        public DateTime? PublishAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public DateTime? PublishedAt { get; set; }
        public DateTime? NotifiedAt { get; set; }
        public string? AttachmentName { get; set; }
        public string? AttachmentType { get; set; }
        public int ReadCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = string.Empty;
    }

    public class AnnouncementStatsDto
    {
        public int Total { get; set; }
        public int Published { get; set; }
        public int Scheduled { get; set; }
        public int Draft { get; set; }
        public int Expired { get; set; }
        public int Unpublished { get; set; }
        public int Archived { get; set; }
    }

    public class AnnouncementHistoryDto
    {
        public string Action { get; set; } = string.Empty;
        public string? Actor { get; set; }
        public string? Details { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class FeedItemDto
    {
        public int AnnouncementId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Priority { get; set; } = string.Empty;
        public DateTime? PublishedAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public bool HasAttachment { get; set; }
        public string? AttachmentName { get; set; }
        public bool IsRead { get; set; }
    }

    /// <summary>
    /// Platform announcements. Audience and organization targeting are enforced on the server when the
    /// feed is read; bodies are plain text (HTML-encoded by the client, never rendered as HTML).
    /// </summary>
    public class AnnouncementService
    {
        public static readonly string[] Types = { "GeneralInformation", "Maintenance", "PlatformUpdate", "NewFeature", "SecurityNotice",
            "SubscriptionReminder", "PaymentReminder", "ImportantNotice" };
        public static readonly string[] Priorities = { "Low", "Normal", "High", "Critical" };

        private readonly ApplicationDbContext _db;
        private readonly IPlatformNotifier _notifier;
        private readonly IPrivateFileStorage? _files;
        private readonly IPlatformAuditLogger? _audit;
        private readonly TimeProvider _clock;

        public AnnouncementService(ApplicationDbContext db, IPlatformNotifier notifier, IPrivateFileStorage? files = null,
            IPlatformAuditLogger? audit = null, TimeProvider? clock = null)
        {
            _db = db;
            _notifier = notifier;
            _files = files;
            _audit = audit;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        // ---------------- Super Admin ----------------

        public async Task<PagedDto<AnnouncementDto>> ListAsync(AnnouncementQuery q, CancellationToken ct = default)
        {
            var page = Math.Max(1, q.Page);
            var size = Math.Clamp(q.PageSize, 1, 100);
            var now = Now;
            var query = _db.PlatformAnnouncements.AsNoTracking().Include(a => a.Targets).AsQueryable();
            switch (q.Status)
            {
                case "Expired": query = query.Where(a => a.Status == AnnouncementStatus.Published && a.ExpiresAt != null && a.ExpiresAt <= now); break;
                case "Published": query = query.Where(a => a.Status == AnnouncementStatus.Published && (a.ExpiresAt == null || a.ExpiresAt > now)); break;
                default:
                    if (Enum.TryParse<AnnouncementStatus>(q.Status, true, out var st)) query = query.Where(a => a.Status == st);
                    break;
            }
            if (!string.IsNullOrWhiteSpace(q.Type)) query = query.Where(a => a.Type == q.Type);
            if (!string.IsNullOrWhiteSpace(q.Search)) query = query.Where(a => a.Title.Contains(q.Search.Trim()));
            var total = await query.CountAsync(ct);
            var rows = await query.OrderByDescending(a => a.UpdatedAt).Skip((page - 1) * size).Take(size).ToListAsync(ct);
            return new PagedDto<AnnouncementDto> { Page = page, PageSize = size, TotalRecords = total, Data = await ToDtosAsync(rows, ct) };
        }

        public async Task<AnnouncementStatsDto> StatsAsync(CancellationToken ct = default)
        {
            var now = Now;
            var rows = await _db.PlatformAnnouncements.AsNoTracking().Select(a => new { a.Status, a.ExpiresAt }).ToListAsync(ct);
            bool Expired(AnnouncementStatus s, DateTime? e) => s == AnnouncementStatus.Published && e != null && e <= now;
            return new AnnouncementStatsDto
            {
                Total = rows.Count,
                Published = rows.Count(r => r.Status == AnnouncementStatus.Published && !Expired(r.Status, r.ExpiresAt)),
                Scheduled = rows.Count(r => r.Status == AnnouncementStatus.Scheduled),
                Draft = rows.Count(r => r.Status == AnnouncementStatus.Draft),
                Expired = rows.Count(r => Expired(r.Status, r.ExpiresAt)),
                Unpublished = rows.Count(r => r.Status == AnnouncementStatus.Unpublished),
                Archived = rows.Count(r => r.Status == AnnouncementStatus.Archived),
            };
        }

        public async Task<AnnouncementDto> GetAsync(int id, CancellationToken ct = default) =>
            (await ToDtosAsync(new List<PlatformAnnouncement> { await LoadAsync(id, tracked: false, ct) }, ct))[0];

        public async Task<List<AnnouncementHistoryDto>> HistoryAsync(int id, CancellationToken ct = default)
        {
            await LoadAsync(id, tracked: false, ct);
            var key = id.ToString();
            return await _db.PlatformAuditLogs.AsNoTracking().Where(l => l.TargetType == "Announcement" && l.TargetId == key)
                .OrderByDescending(l => l.CreatedAt).Take(100)
                .Select(l => new AnnouncementHistoryDto { Action = l.Action, Actor = l.ActorEmail, Details = l.Details, CreatedAt = l.CreatedAt })
                .ToListAsync(ct);
        }

        public async Task<AnnouncementDto> CreateAsync(AnnouncementInputDto dto, PlatformActor actor, CancellationToken ct = default)
        {
            var a = new PlatformAnnouncement { Status = AnnouncementStatus.Draft, CreatedBy = actor.SuperAdminId, CreatedAt = Now };
            await ApplyAsync(a, dto, ct);
            a.UpdatedBy = actor.SuperAdminId;
            a.UpdatedAt = Now;
            _db.PlatformAnnouncements.Add(a);
            await _db.SaveChangesAsync(ct);
            Audit("Announcement.Created", actor, a, $"Draft: {a.Title}");
            await _db.SaveChangesAsync(ct);
            return await GetAsync(a.AnnouncementId, ct);
        }

        public async Task<AnnouncementDto> UpdateAsync(int id, AnnouncementInputDto dto, PlatformActor actor, CancellationToken ct = default)
        {
            var a = await LoadAsync(id, tracked: true, ct);
            if (a.Status == AnnouncementStatus.Archived) throw new BillingException(409, "ARCHIVED", "Archived announcements can't be edited.");
            CheckStamp(a, dto.ConcurrencyStamp);
            await ApplyAsync(a, dto, ct);
            if (a.Status == AnnouncementStatus.Scheduled && (a.PublishAt == null || a.PublishAt <= Now))
                throw BillingException.Invalid("publishAt", "A scheduled announcement needs a publish time in the future. Unpublish it first or pick a later time.");
            Touch(a, actor);
            Audit("Announcement.Updated", actor, a, a.Title);
            await SaveAsync(ct);
            return await GetAsync(id, ct);
        }

        /// <summary>Publishes now, or schedules when PublishAt is in the future.</summary>
        public async Task<AnnouncementDto> PublishAsync(int id, PlatformActor actor, CancellationToken ct = default)
        {
            var a = await LoadAsync(id, tracked: true, ct);
            if (a.Status is AnnouncementStatus.Archived) throw new BillingException(409, "ARCHIVED", "Archived announcements can't be published.");
            if (a.Status is AnnouncementStatus.Published) return await GetAsync(id, ct);
            Validate(a);
            var now = Now;
            if (a.ExpiresAt != null && a.ExpiresAt <= now) throw BillingException.Invalid("expiresAt", "The expiry time has already passed.");
            if (a.PublishAt != null && a.PublishAt > now)
            {
                a.Status = AnnouncementStatus.Scheduled;
                Audit("Announcement.Scheduled", actor, a, $"For {a.PublishAt:yyyy-MM-dd HH:mm} UTC");
            }
            else
            {
                a.Status = AnnouncementStatus.Published;
                a.PublishedAt = now;
                Audit("Announcement.Published", actor, a, a.Title);
                await NotifyAsync(a, ct);
            }
            Touch(a, actor);
            await SaveAsync(ct);
            return await GetAsync(id, ct);
        }

        public async Task<AnnouncementDto> UnpublishAsync(int id, PlatformActor actor, CancellationToken ct = default)
        {
            var a = await LoadAsync(id, tracked: true, ct);
            if (a.Status is not (AnnouncementStatus.Published or AnnouncementStatus.Scheduled))
                throw new BillingException(409, "INVALID_STATUS", "Only published or scheduled announcements can be unpublished.");
            a.Status = AnnouncementStatus.Unpublished;
            Touch(a, actor);
            Audit("Announcement.Unpublished", actor, a, a.Title);
            await SaveAsync(ct);
            return await GetAsync(id, ct);
        }

        public async Task<AnnouncementDto> ArchiveAsync(int id, PlatformActor actor, CancellationToken ct = default)
        {
            var a = await LoadAsync(id, tracked: true, ct);
            if (a.Status == AnnouncementStatus.Archived) return await GetAsync(id, ct);
            a.Status = AnnouncementStatus.Archived;
            Touch(a, actor);
            Audit("Announcement.Archived", actor, a, a.Title);
            await SaveAsync(ct);
            return await GetAsync(id, ct);
        }

        public async Task<AnnouncementDto> SetAttachmentAsync(int id, IFormFile? file, PlatformActor actor, CancellationToken ct = default)
        {
            var a = await LoadAsync(id, tracked: true, ct);
            if (a.Status == AnnouncementStatus.Archived) throw new BillingException(409, "ARCHIVED", "Archived announcements can't be edited.");
            if (_files == null) throw new BillingException(503, "STORAGE_UNAVAILABLE", "Attachments can't be stored right now.");
            var previous = a.AttachmentPath;
            if (file == null)
            {
                a.AttachmentPath = a.AttachmentName = a.AttachmentType = null;
            }
            else
            {
                var name = OperationsText.SafeFileName(file.FileName, "attachment");
                if (!OperationsText.AllowedUploadExtensions.Contains(Path.GetExtension(name)))
                    throw BillingException.Invalid("attachment", "Only PDF, PNG, JPG or JPEG files are allowed.");
                var (stored, error) = await _files.SaveDocumentAsync(file, "announcements", 0, 10L * 1024 * 1024, ct);
                if (stored == null) throw BillingException.Invalid("attachment", error ?? "The file could not be saved.");
                if (!OperationsText.ExtensionMatches(name, stored.ContentType))
                {
                    _files.TryDelete(stored.StoragePath);
                    throw BillingException.Invalid("attachment", "The file content doesn't match its extension.");
                }
                a.AttachmentPath = stored.StoragePath;
                a.AttachmentName = name;
                a.AttachmentType = stored.ContentType;
            }
            Touch(a, actor);
            Audit(file == null ? "Announcement.AttachmentRemoved" : "Announcement.AttachmentAdded", actor, a, a.AttachmentName);
            await SaveAsync(ct);
            if (previous != null && previous != a.AttachmentPath) _files.TryDelete(previous);
            return await GetAsync(id, ct);
        }

        public async Task<DownloadFile> OpenAttachmentAsync(int id, FeedViewer? viewer, CancellationToken ct = default)
        {
            var a = await LoadAsync(id, tracked: false, ct);
            if (viewer != null && !await VisibleToAsync(a, viewer, ct)) throw BillingException.NotFound("Announcement");
            if (a.AttachmentPath == null || _files == null) throw BillingException.NotFound("Attachment");
            var stream = _files.OpenRead(a.AttachmentPath) ?? throw BillingException.NotFound("Attachment");
            return new DownloadFile(stream, a.AttachmentType ?? "application/octet-stream", a.AttachmentName ?? "attachment");
        }

        // ---------------- Readers (every signed-in user) ----------------

        public async Task<List<FeedItemDto>> FeedAsync(FeedViewer viewer, bool unreadOnly, CancellationToken ct = default)
        {
            var now = Now;
            var candidates = await _db.PlatformAnnouncements.AsNoTracking().Include(a => a.Targets)
                .Where(a => a.Status == AnnouncementStatus.Published && a.PublishedAt <= now && (a.ExpiresAt == null || a.ExpiresAt > now))
                .OrderByDescending(a => a.PublishedAt).Take(200).ToListAsync(ct);
            var planId = await PlanOfAsync(viewer.OrganizationId, ct);
            var visible = candidates.Where(a => Matches(a, viewer, planId)).Take(50).ToList();
            var ids = visible.Select(a => a.AnnouncementId).ToList();
            var read = await _db.PlatformAnnouncementReads.AsNoTracking()
                .Where(r => ids.Contains(r.AnnouncementId) && r.ReaderType == viewer.ReaderType && r.ReaderId == viewer.ReaderId)
                .Select(r => r.AnnouncementId).ToListAsync(ct);
            return visible.Select(a => new FeedItemDto
            {
                AnnouncementId = a.AnnouncementId, Title = a.Title, Body = a.Body, Type = a.Type, Priority = a.Priority,
                PublishedAt = a.PublishedAt, ExpiresAt = a.ExpiresAt, HasAttachment = a.AttachmentPath != null, AttachmentName = a.AttachmentName,
                IsRead = read.Contains(a.AnnouncementId),
            }).Where(f => !unreadOnly || !f.IsRead).ToList();
        }

        public async Task MarkReadAsync(FeedViewer viewer, int id, CancellationToken ct = default)
        {
            var a = await LoadAsync(id, tracked: false, ct);
            if (!await VisibleToAsync(a, viewer, ct)) throw BillingException.NotFound("Announcement");
            var exists = await _db.PlatformAnnouncementReads.AnyAsync(r => r.AnnouncementId == id && r.ReaderType == viewer.ReaderType && r.ReaderId == viewer.ReaderId, ct);
            if (exists) return;
            _db.PlatformAnnouncementReads.Add(new PlatformAnnouncementRead { AnnouncementId = id, ReaderType = viewer.ReaderType, ReaderId = viewer.ReaderId, ReadAt = Now });
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { /* a concurrent request already recorded it */ }
        }

        // ---------------- Background job ----------------

        /// <summary>Publishes due scheduled announcements and sends notifications that are still pending (exactly once).</summary>
        public async Task<int> ProcessDueAsync(CancellationToken ct = default)
        {
            var now = Now;
            var due = await _db.PlatformAnnouncements.Include(a => a.Targets)
                .Where(a => (a.Status == AnnouncementStatus.Scheduled && a.PublishAt != null && a.PublishAt <= now)
                            || (a.Status == AnnouncementStatus.Published && a.NotifiedAt == null))
                .Take(20).ToListAsync(ct);
            foreach (var a in due)
            {
                if (a.Status == AnnouncementStatus.Scheduled)
                {
                    if (a.ExpiresAt != null && a.ExpiresAt <= now) { a.Status = AnnouncementStatus.Unpublished; continue; }
                    a.Status = AnnouncementStatus.Published;
                    a.PublishedAt = now;
                    _audit?.Add("Announcement.Published", null, null, $"Scheduled publish: {a.Title}", "Announcement", a.AnnouncementId.ToString(), actorType: "System");
                }
                if (a.ExpiresAt == null || a.ExpiresAt > now) await NotifyAsync(a, ct);
                else a.NotifiedAt = now;
                a.UpdatedAt = now;
                a.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            }
            if (due.Count > 0)
            {
                try { await _db.SaveChangesAsync(ct); }
                catch (DbUpdateConcurrencyException) { return 0; }   // edited meanwhile; next run retries
            }
            return due.Count;
        }

        // ---------------- Internals ----------------

        private async Task NotifyAsync(PlatformAnnouncement a, CancellationToken ct)
        {
            if (a.NotifiedAt != null) return;
            var audience = AudienceOf(a);
            var e = new PlatformEvent(a.Type == "Maintenance" ? NotificationType.PlatformMaintenance : NotificationType.PlatformAnnouncement,
                a.Title, a.Body.Length > 300 ? a.Body[..300] + "…" : a.Body, null, ReferenceType.Announcement, a.AnnouncementId, $"announcement:{a.AnnouncementId}");
            if (audience.Contains(Audiences.OrganizationAdmins))
                foreach (var orgId in await TargetOrganizationsAsync(a, ct))
                    await _notifier.NotifyOrganizationAsync(orgId, e with { Link = "/organization/dashboard" }, null, ct);
            if (audience.Contains(Audiences.PlatformStaff))
                await _notifier.NotifyStaffAsync(e with { Link = "/super-admin/notifications" }, P.NotificationsView, null, ct);
            a.NotifiedAt = Now;
        }

        private async Task<List<int>> TargetOrganizationsAsync(PlatformAnnouncement a, CancellationToken ct)
        {
            var active = _db.Organizations.AsNoTracking().Where(o => o.Status == OrganizationStatus.Active);
            switch (a.TargetScope)
            {
                case AnnouncementScope.Organizations:
                    var ids = a.Targets.Where(t => t.TargetType == "Organization").Select(t => t.TargetId).ToList();
                    return await active.Where(o => ids.Contains(o.OrganizationId)).Select(o => o.OrganizationId).ToListAsync(ct);
                case AnnouncementScope.Plans:
                    var plans = a.Targets.Where(t => t.TargetType == "Plan").Select(t => t.TargetId).ToList();
                    return await _db.Subscriptions.AsNoTracking()
                        .Where(s => s.PlanId != null && plans.Contains(s.PlanId.Value) && LiveStatuses.Contains(s.Status) && s.Organization!.Status == OrganizationStatus.Active)
                        .Select(s => s.OrganizationId).Distinct().ToListAsync(ct);
                default:
                    return await active.Select(o => o.OrganizationId).ToListAsync(ct);
            }
        }

        private static readonly SubscriptionStatus[] LiveStatuses = { SubscriptionStatus.Active, SubscriptionStatus.Trial, SubscriptionStatus.GracePeriod };

        private async Task<int?> PlanOfAsync(int? organizationId, CancellationToken ct)
        {
            if (organizationId == null) return null;
            return await _db.Subscriptions.AsNoTracking()
                .Where(s => s.OrganizationId == organizationId && LiveStatuses.Contains(s.Status))
                .OrderByDescending(s => s.ExpiryDate).Select(s => s.PlanId).FirstOrDefaultAsync(ct);
        }

        private async Task<bool> VisibleToAsync(PlatformAnnouncement a, FeedViewer viewer, CancellationToken ct)
        {
            var now = Now;
            if (a.Status != AnnouncementStatus.Published || a.PublishedAt > now || (a.ExpiresAt != null && a.ExpiresAt <= now)) return false;
            if (a.Targets.Count == 0 && a.TargetScope != AnnouncementScope.All)
                a.Targets = await _db.PlatformAnnouncementTargets.AsNoTracking().Where(t => t.AnnouncementId == a.AnnouncementId).ToListAsync(ct);
            return Matches(a, viewer, await PlanOfAsync(viewer.OrganizationId, ct));
        }

        /// <summary>Server-side audience rule: role in audience, and organization or plan targeted (or All).</summary>
        public static bool Matches(PlatformAnnouncement a, FeedViewer viewer, int? planId)
        {
            if (!AudienceOf(a).Contains(viewer.Audience)) return false;
            if (viewer.Audience == Audiences.PlatformStaff) return true;   // staff see platform-wide staff notices
            if (viewer.OrganizationId == null) return false;
            return a.TargetScope switch
            {
                AnnouncementScope.All => true,
                AnnouncementScope.Organizations => a.Targets.Any(t => t.TargetType == "Organization" && t.TargetId == viewer.OrganizationId),
                AnnouncementScope.Plans => planId != null && a.Targets.Any(t => t.TargetType == "Plan" && t.TargetId == planId),
                _ => false,
            };
        }

        public static List<string> AudienceOf(PlatformAnnouncement a)
        {
            try { return JsonSerializer.Deserialize<List<string>>(a.AudienceJson) ?? new(); }
            catch (JsonException) { return new(); }
        }

        private async Task ApplyAsync(PlatformAnnouncement a, AnnouncementInputDto dto, CancellationToken ct)
        {
            var errors = new Dictionary<string, string>();
            var title = OperationsText.Clean(dto.Title, 200);
            var body = OperationsText.Clean(dto.Body, 5000);
            if (title.Length < 3) errors["title"] = "Write a title of at least 3 characters.";
            if (body.Length < 3) errors["body"] = "Write the message.";
            var type = Types.FirstOrDefault(t => t.Equals(dto.Type, StringComparison.OrdinalIgnoreCase));
            if (type == null) errors["type"] = "Choose an announcement type.";
            var priority = Priorities.FirstOrDefault(p => p.Equals(dto.Priority ?? "Normal", StringComparison.OrdinalIgnoreCase));
            if (priority == null) errors["priority"] = "Choose Low, Normal, High or Critical.";
            if (!Enum.TryParse<AnnouncementScope>(dto.TargetScope ?? "All", true, out var scope) || !Enum.IsDefined(scope))
                errors["targetScope"] = "Choose All organizations, selected organizations or selected plans.";
            var audience = (dto.Audience ?? new()).Select(x => Audiences.All.FirstOrDefault(v => v.Equals(x, StringComparison.OrdinalIgnoreCase)))
                .Where(x => x != null).Select(x => x!).Distinct().ToList();
            if (audience.Count == 0) errors["audience"] = "Choose at least one audience.";
            if (scope != AnnouncementScope.All && audience.SequenceEqual(new[] { Audiences.PlatformStaff }))
                errors["targetScope"] = "Platform staff announcements go to all staff; use All.";

            var targets = new List<PlatformAnnouncementTarget>();
            if (scope == AnnouncementScope.Organizations)
            {
                var ids = (dto.OrganizationIds ?? new()).Distinct().Take(500).ToList();
                var found = await _db.Organizations.AsNoTracking().Where(o => ids.Contains(o.OrganizationId)).Select(o => o.OrganizationId).ToListAsync(ct);
                if (found.Count == 0) errors["organizationIds"] = "Choose at least one organization.";
                else if (found.Count != ids.Count) errors["organizationIds"] = "Some selected organizations don't exist.";
                targets.AddRange(found.Select(id => new PlatformAnnouncementTarget { TargetType = "Organization", TargetId = id }));
            }
            else if (scope == AnnouncementScope.Plans)
            {
                var ids = (dto.PlanIds ?? new()).Distinct().Take(50).ToList();
                var found = await _db.SubscriptionPlans.AsNoTracking().Where(p => ids.Contains(p.PlanId)).Select(p => p.PlanId).ToListAsync(ct);
                if (found.Count == 0) errors["planIds"] = "Choose at least one plan.";
                else if (found.Count != ids.Count) errors["planIds"] = "Some selected plans don't exist.";
                targets.AddRange(found.Select(id => new PlatformAnnouncementTarget { TargetType = "Plan", TargetId = id }));
            }
            var publishAt = dto.PublishAt == null ? (DateTime?)null : DateTime.SpecifyKind(dto.PublishAt.Value.ToUniversalTime(), DateTimeKind.Utc);
            var expiresAt = dto.ExpiresAt == null ? (DateTime?)null : DateTime.SpecifyKind(dto.ExpiresAt.Value.ToUniversalTime(), DateTimeKind.Utc);
            if (expiresAt != null && expiresAt <= (publishAt ?? Now)) errors["expiresAt"] = "The expiry must be after the publish time.";
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            a.Title = title;
            a.Body = body;
            a.Type = type!;
            a.Priority = priority!;
            a.TargetScope = scope;
            a.AudienceJson = JsonSerializer.Serialize(audience);
            a.PublishAt = publishAt;
            a.ExpiresAt = expiresAt;
            if (a.AnnouncementId != 0)
                _db.PlatformAnnouncementTargets.RemoveRange(await _db.PlatformAnnouncementTargets.Where(t => t.AnnouncementId == a.AnnouncementId).ToListAsync(ct));
            a.Targets = targets;
        }

        private static void Validate(PlatformAnnouncement a)
        {
            if (a.Title.Length < 3 || a.Body.Length < 3 || AudienceOf(a).Count == 0)
                throw new BillingException(400, "INCOMPLETE", "Complete the title, message and audience before publishing.");
        }

        private async Task<List<AnnouncementDto>> ToDtosAsync(List<PlatformAnnouncement> rows, CancellationToken ct)
        {
            var now = Now;
            var ids = rows.Select(r => r.AnnouncementId).ToList();
            var reads = await _db.PlatformAnnouncementReads.AsNoTracking().Where(r => ids.Contains(r.AnnouncementId))
                .GroupBy(r => r.AnnouncementId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
            var orgIds = rows.SelectMany(r => r.Targets).Where(t => t.TargetType == "Organization").Select(t => t.TargetId).Distinct().ToList();
            var planIds = rows.SelectMany(r => r.Targets).Where(t => t.TargetType == "Plan").Select(t => t.TargetId).Distinct().ToList();
            var orgNames = await _db.Organizations.AsNoTracking().Where(o => orgIds.Contains(o.OrganizationId)).ToDictionaryAsync(o => o.OrganizationId, o => o.OrganizationName, ct);
            var planNames = await _db.SubscriptionPlans.AsNoTracking().Where(p => planIds.Contains(p.PlanId)).ToDictionaryAsync(p => p.PlanId, p => p.Name, ct);
            return rows.Select(a => new AnnouncementDto
            {
                AnnouncementId = a.AnnouncementId, Title = a.Title, Body = a.Body, Type = a.Type, Priority = a.Priority,
                TargetScope = a.TargetScope.ToString(), Audience = AudienceOf(a),
                Targets = a.Targets.Select(t => new AnnouncementTargetDto
                {
                    TargetType = t.TargetType, TargetId = t.TargetId,
                    Name = t.TargetType == "Plan" ? planNames.GetValueOrDefault(t.TargetId, $"Plan #{t.TargetId}") : orgNames.GetValueOrDefault(t.TargetId, $"#{t.TargetId}"),
                }).ToList(),
                Status = a.Status.ToString(),
                DisplayStatus = a.Status == AnnouncementStatus.Published && a.ExpiresAt != null && a.ExpiresAt <= now ? "Expired" : a.Status.ToString(),
                PublishAt = a.PublishAt, ExpiresAt = a.ExpiresAt, PublishedAt = a.PublishedAt, NotifiedAt = a.NotifiedAt,
                AttachmentName = a.AttachmentName, AttachmentType = a.AttachmentType,
                ReadCount = reads.FirstOrDefault(r => r.Key == a.AnnouncementId)?.Count ?? 0,
                CreatedAt = a.CreatedAt, UpdatedAt = a.UpdatedAt, ConcurrencyStamp = a.ConcurrencyStamp,
            }).ToList();
        }

        private async Task<PlatformAnnouncement> LoadAsync(int id, bool tracked, CancellationToken ct)
        {
            var q = _db.PlatformAnnouncements.Include(a => a.Targets).AsQueryable();
            if (!tracked) q = q.AsNoTracking();
            return await q.FirstOrDefaultAsync(a => a.AnnouncementId == id, ct) ?? throw BillingException.NotFound("Announcement");
        }

        private static void CheckStamp(PlatformAnnouncement a, string? stamp)
        {
            if (!string.IsNullOrEmpty(stamp) && stamp != a.ConcurrencyStamp)
                throw new BillingException(409, "CONCURRENCY_CONFLICT", "This announcement was changed by someone else. Reload and try again.");
        }

        private void Touch(PlatformAnnouncement a, PlatformActor actor)
        {
            a.UpdatedBy = actor.SuperAdminId;
            a.UpdatedAt = Now;
            a.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        }

        private void Audit(string action, PlatformActor actor, PlatformAnnouncement a, string? details) =>
            _audit?.Add(action, actor.SuperAdminId, actor.Email, details, "Announcement", a.AnnouncementId.ToString());

        private async Task SaveAsync(CancellationToken ct)
        {
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException)
            {
                throw new BillingException(409, "CONCURRENCY_CONFLICT", "This announcement was changed by someone else. Reload and try again.");
            }
        }
    }
}
