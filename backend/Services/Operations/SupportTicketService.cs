using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;
using P = TalentSphereAPI.Services.Access.PlatformPermissionCodes;

namespace TalentSphereAPI.Services.Operations
{
    // ---------------- DTOs ----------------

    public class CreateTicketDto
    {
        public string? Subject { get; set; }
        public string? Category { get; set; }
        public string? Description { get; set; }
        public string? Priority { get; set; }
        public string? RelatedModule { get; set; }
        public string? ContactEmail { get; set; }
    }

    public class TicketQuery
    {
        public string? Search { get; set; }
        public string? Status { get; set; }       // a status, or "open" (all not closed/resolved)
        public string? Priority { get; set; }
        public string? Category { get; set; }
        public int? OrganizationId { get; set; }
        public string? Assignee { get; set; }     // "me", "unassigned", or a SuperAdminId
        public string? Sla { get; set; }          // "overdue", "atRisk", "breached"
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public string? Sort { get; set; }         // newest, oldest, updated, priority, due
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class SlaInfoDto
    {
        public string FirstResponse { get; set; } = "Pending";   // Pending, Paused, AtRisk, Overdue, Met, Breached
        public string Resolution { get; set; } = "Pending";
        public string Overall { get; set; } = "OnTrack";         // OnTrack, AtRisk, Overdue, Paused, Met, Breached, Closed
        public DateTime? FirstResponseDueAt { get; set; }
        public DateTime? ResolutionDueAt { get; set; }
        public double? FirstResponseMinutes { get; set; }       // wall-clock minutes from creation to first public reply
        public double? ResolutionMinutes { get; set; }          // wall-clock minutes from creation to resolution
        public bool Paused { get; set; }
    }

    public class TicketListItemDto
    {
        public int TicketId { get; set; }
        public string TicketNumber { get; set; } = string.Empty;
        public int OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string? OrganizationCode { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Priority { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int? AssignedToId { get; set; }
        public string? AssignedToName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public SlaInfoDto Sla { get; set; } = new();
    }

    public class TicketMessageDto
    {
        public long MessageId { get; set; }
        public string AuthorType { get; set; } = string.Empty;
        public string? AuthorName { get; set; }
        public string Body { get; set; } = string.Empty;
        public bool IsInternal { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<TicketAttachmentDto> Attachments { get; set; } = new();
    }

    public class TicketAttachmentDto
    {
        public long AttachmentId { get; set; }
        public long? MessageId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public bool IsInternal { get; set; }
        public string ScanStatus { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class TicketHistoryDto
    {
        public string Action { get; set; } = string.Empty;
        public string? FromValue { get; set; }
        public string? ToValue { get; set; }
        public string ActorType { get; set; } = string.Empty;
        public string? ActorName { get; set; }
        public string? Note { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class TicketDetailsDto : TicketListItemDto
    {
        public string Description { get; set; } = string.Empty;
        public string? RelatedModule { get; set; }
        public string ContactEmail { get; set; } = string.Empty;
        public string? CreatedByName { get; set; }
        public string? OrganizationEmail { get; set; }
        public string? OrganizationPhone { get; set; }
        public string? OrganizationStatus { get; set; }
        public DateTime? FirstResponseAt { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public int ReopenCount { get; set; }
        public bool CanReopen { get; set; }
        public string ConcurrencyStamp { get; set; } = string.Empty;
        public List<TicketMessageDto> Messages { get; set; } = new();
        public List<TicketAttachmentDto> Attachments { get; set; } = new();
        public List<TicketHistoryDto> History { get; set; } = new();
        public Dictionary<string, bool> Can { get; set; } = new();
    }

    public class TicketStatsDto
    {
        public int Total { get; set; }
        public int Open { get; set; }
        public int Assigned { get; set; }
        public int InProgress { get; set; }
        public int WaitingForOrganization { get; set; }
        public int Resolved { get; set; }
        public int Closed { get; set; }
        public int Reopened { get; set; }
        public int Critical { get; set; }
        public int Overdue { get; set; }
        public int Unassigned { get; set; }
        public int Mine { get; set; }

        /// <summary>Average wall-clock minutes to the first public reply, over tickets that have one. Null when none.</summary>
        public double? AverageFirstResponseMinutes { get; set; }

        /// <summary>Average wall-clock minutes from creation to resolution, over resolved tickets. Null when none.</summary>
        public double? AverageResolutionMinutes { get; set; }

        /// <summary>Share of responded tickets whose first response met its due time. Null when none responded.</summary>
        public double? FirstResponseSlaMetPercent { get; set; }

        public List<WorkloadDto> Workload { get; set; } = new();
    }

    public class WorkloadDto
    {
        public int SuperAdminId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Open { get; set; }
        public int Overdue { get; set; }
    }

    public class SupportAgentDto
    {
        public int SuperAdminId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
    }

    public sealed record DownloadFile(Stream Content, string ContentType, string FileName);

    /// <summary>
    /// Platform support tickets. Organization callers are identified only by the token's organization;
    /// they never see internal notes, internal attachments or staff names. Every state change writes a
    /// history row and a platform audit entry. Messages and history are never deleted.
    /// </summary>
    public class SupportTicketService
    {
        public const int MaxFilesPerMessage = 5;
        private const int MaxNewTicketsPerDay = 30;

        private static readonly HashSet<SupportTicketStatus> Active = new()
        {
            SupportTicketStatus.Open, SupportTicketStatus.Assigned, SupportTicketStatus.InProgress,
            SupportTicketStatus.WaitingForOrganization, SupportTicketStatus.Reopened,
        };

        private static readonly Dictionary<SupportTicketStatus, SupportTicketStatus[]> Transitions = new()
        {
            [SupportTicketStatus.Open] = new[] { SupportTicketStatus.Assigned, SupportTicketStatus.InProgress, SupportTicketStatus.WaitingForOrganization, SupportTicketStatus.Resolved, SupportTicketStatus.Closed },
            [SupportTicketStatus.Assigned] = new[] { SupportTicketStatus.InProgress, SupportTicketStatus.WaitingForOrganization, SupportTicketStatus.Resolved, SupportTicketStatus.Closed },
            [SupportTicketStatus.InProgress] = new[] { SupportTicketStatus.WaitingForOrganization, SupportTicketStatus.Resolved, SupportTicketStatus.Closed },
            [SupportTicketStatus.WaitingForOrganization] = new[] { SupportTicketStatus.InProgress, SupportTicketStatus.Resolved, SupportTicketStatus.Closed },
            [SupportTicketStatus.Resolved] = new[] { SupportTicketStatus.Closed, SupportTicketStatus.Reopened },
            [SupportTicketStatus.Closed] = new[] { SupportTicketStatus.Reopened },
            [SupportTicketStatus.Reopened] = new[] { SupportTicketStatus.Assigned, SupportTicketStatus.InProgress, SupportTicketStatus.WaitingForOrganization, SupportTicketStatus.Resolved, SupportTicketStatus.Closed },
        };

        private readonly ApplicationDbContext _db;
        private readonly PlatformSettingsService _settings;
        private readonly IPlatformNotifier _notifier;
        private readonly IPrivateFileStorage? _files;
        private readonly IPlatformAuditLogger? _audit;
        private readonly TimeProvider _clock;

        public SupportTicketService(ApplicationDbContext db, PlatformSettingsService settings, IPlatformNotifier notifier,
            IPrivateFileStorage? files = null, IPlatformAuditLogger? audit = null, TimeProvider? clock = null)
        {
            _db = db;
            _settings = settings;
            _notifier = notifier;
            _files = files;
            _audit = audit;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        // =====================================================================
        // Organization side
        // =====================================================================

        public async Task<TicketDetailsDto> CreateAsync(OrgAdminActor org, CreateTicketDto dto, IReadOnlyList<IFormFile>? files, CancellationToken ct = default)
        {
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            var subject = OperationsText.Clean(dto.Subject, 200);
            var description = OperationsText.Clean(dto.Description, 8000);
            var category = OperationsText.Clean(dto.Category, 60);
            var module = OperationsText.Clean(dto.RelatedModule, 60);
            var email = OperationsText.Clean(dto.ContactEmail, 150);
            var errors = new Dictionary<string, string>();
            if (subject.Length < 5) errors["subject"] = "Write a subject of at least 5 characters.";
            if (description.Length < 10) errors["description"] = "Describe the problem in at least 10 characters.";
            var known = support.Categories.Count > 0 ? support.Categories : new List<string> { "Other" };
            var matched = known.FirstOrDefault(c => c.Equals(category, StringComparison.OrdinalIgnoreCase));
            if (matched == null) errors["category"] = "Choose a category from the list.";
            if (!Enum.TryParse<SupportTicketPriority>(string.IsNullOrWhiteSpace(dto.Priority) ? support.DefaultPriority : dto.Priority, true, out var priority)
                || !Enum.IsDefined(priority)) errors["priority"] = "Choose Low, Medium, High or Critical.";
            if (module.Length == 0) errors["relatedModule"] = "Choose the related module.";
            if (!OperationsText.IsEmail(email)) errors["contactEmail"] = "Enter a valid contact email.";
            if ((files?.Count ?? 0) > MaxFilesPerMessage) errors["attachments"] = $"Attach at most {MaxFilesPerMessage} files.";
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            var organization = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.OrganizationId == org.OrganizationId, ct)
                ?? throw BillingException.NotFound("Organization");
            var since = Now.AddDays(-1);
            if (await _db.PlatformSupportTickets.CountAsync(t => t.OrganizationId == org.OrganizationId && t.CreatedAt >= since, ct) >= MaxNewTicketsPerDay)
                throw new BillingException(429, "TOO_MANY_TICKETS", "Too many tickets in the last 24 hours. Add to an existing ticket instead.");

            var now = Now;
            var ticket = new PlatformSupportTicket
            {
                OrganizationId = org.OrganizationId, CreatedByType = "OrganizationAdmin", CreatedById = org.OrganizationId,
                CreatedByName = OperationsText.Clean(org.Name, 150), ContactEmail = email,
                Subject = subject, Description = description, Category = matched!, RelatedModule = module, Priority = priority,
                Status = SupportTicketStatus.Open, LastActivityAt = now, CreatedAt = now, UpdatedAt = now,
            };

            var strategy = _db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;
                _db.PlatformSupportTickets.Add(ticket);
                await _db.SaveChangesAsync(ct);
                ticket.TicketNumber = $"SUP-{now:yyyy}-{ticket.TicketId:D6}";
                await ComputeDuesAsync(ticket, support, ct);
                History(ticket, "Created", null, SupportTicketStatus.Open.ToString(), SupportAuthorType.Organization, org.OrganizationId, organization.OrganizationName);
                await SaveFilesAsync(ticket, null, files, false, SupportAuthorType.Organization, org.OrganizationId, support, ct);
                _audit?.Add("Support.TicketCreated", null, org.Email, $"{ticket.TicketNumber}: {Short(subject)} ({priority})", "SupportTicket",
                    ticket.TicketId.ToString(), actorType: "OrganizationAdmin");
                await _notifier.NotifyStaffAsync(new PlatformEvent(NotificationType.SupportTicketCreated,
                    $"New {priority} ticket from {organization.OrganizationName}", $"{ticket.TicketNumber}: {subject}",
                    $"/super-admin/support/{ticket.TicketId}", ReferenceType.SupportTicket, ticket.TicketId, $"ticket:{ticket.TicketId}:created"),
                    P.SupportAssign, null, ct);
                await _db.SaveChangesAsync(ct);
                if (tx != null) await tx.CommitAsync(ct);
            });
            return await DetailsForOrganizationAsync(org.OrganizationId, ticket.TicketId, ct);
        }

        public async Task<PagedDto<TicketListItemDto>> ListForOrganizationAsync(int organizationId, TicketQuery q, CancellationToken ct = default)
        {
            q.OrganizationId = organizationId;
            q.Assignee = null;
            var page = await ListCoreAsync(q, null, ct);
            foreach (var t in page.Data) { t.AssignedToId = null; t.AssignedToName = t.AssignedToName == null ? null : "Kini EduHub Support"; }
            return page;
        }

        public async Task<TicketDetailsDto> DetailsForOrganizationAsync(int organizationId, int ticketId, CancellationToken ct = default)
        {
            var ticket = await LoadAsync(ticketId, ct);
            if (ticket.OrganizationId != organizationId) throw BillingException.NotFound("Ticket");   // never reveal other organizations' tickets
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            var dto = await DetailsAsync(ticket, includeInternal: false, support, ct);
            dto.AssignedToId = null;
            dto.AssignedToName = dto.AssignedToName == null ? null : "Kini EduHub Support";
            dto.CanReopen = OrganizationCanReopen(ticket, support);
            dto.Can = new()
            {
                ["reply"] = ticket.Status != SupportTicketStatus.Closed,
                ["reopen"] = dto.CanReopen,
                ["close"] = ticket.Status == SupportTicketStatus.Resolved,
            };
            return dto;
        }

        public async Task<TicketDetailsDto> ReplyAsOrganizationAsync(OrgAdminActor org, int ticketId, string? body, IReadOnlyList<IFormFile>? files, CancellationToken ct = default)
        {
            var ticket = await LoadTrackedAsync(ticketId, ct);
            if (ticket.OrganizationId != org.OrganizationId) throw BillingException.NotFound("Ticket");
            if (ticket.Status == SupportTicketStatus.Closed)
                throw new BillingException(409, "TICKET_CLOSED", "This ticket is closed. Reopen it or create a new ticket.");
            var text = OperationsText.Clean(body, 8000);
            if (text.Length < 1 && (files?.Count ?? 0) == 0) throw BillingException.Invalid("body", "Write a message or attach a file.");
            if ((files?.Count ?? 0) > MaxFilesPerMessage) throw BillingException.Invalid("attachments", $"Attach at most {MaxFilesPerMessage} files.");
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            var orgName = await OrgNameAsync(org.OrganizationId, ct);

            var message = AddMessage(ticket, SupportAuthorType.Organization, org.OrganizationId, orgName, text.Length > 0 ? text : "(attachment)", false);
            await _db.SaveChangesAsync(ct);
            await SaveFilesAsync(ticket, message, files, false, SupportAuthorType.Organization, org.OrganizationId, support, ct);
            if (ticket.Status == SupportTicketStatus.WaitingForOrganization)
                await SetStatusAsync(ticket, ticket.AssignedToSuperAdminId != null ? SupportTicketStatus.InProgress : SupportTicketStatus.Open,
                    SupportAuthorType.Organization, org.OrganizationId, orgName, "Organization replied", support, ct);
            else if (ticket.Status == SupportTicketStatus.Resolved)
                await ReopenCoreAsync(ticket, SupportAuthorType.Organization, org.OrganizationId, orgName, "Organization replied after resolution", support, ct);
            Touch(ticket);
            _audit?.Add("Support.OrganizationReplied", null, org.Email, ticket.TicketNumber, "SupportTicket", ticket.TicketId.ToString(), actorType: "OrganizationAdmin");
            await _notifier.NotifyStaffAsync(new PlatformEvent(NotificationType.SupportTicketReply, $"Reply on {ticket.TicketNumber}",
                $"{orgName} replied: {Short(text, 200)}", $"/super-admin/support/{ticket.TicketId}", ReferenceType.SupportTicket, ticket.TicketId,
                $"ticket:{ticket.TicketId}:msg:{message.MessageId}"),
                ticket.AssignedToSuperAdminId != null ? P.SupportView : P.SupportAssign,
                ticket.AssignedToSuperAdminId != null ? new[] { ticket.AssignedToSuperAdminId.Value } : null, ct);
            await SaveAsync(ct);
            return await DetailsForOrganizationAsync(org.OrganizationId, ticketId, ct);
        }

        public async Task<TicketDetailsDto> ReopenAsOrganizationAsync(OrgAdminActor org, int ticketId, string? reason, CancellationToken ct = default)
        {
            var ticket = await LoadTrackedAsync(ticketId, ct);
            if (ticket.OrganizationId != org.OrganizationId) throw BillingException.NotFound("Ticket");
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            if (!OrganizationCanReopen(ticket, support))
                throw new BillingException(409, "CANNOT_REOPEN", $"Only tickets resolved in the last {support.OrganizationReopenDays} days can be reopened. Create a new ticket instead.");
            var note = OperationsText.Clean(reason, 500);
            if (note.Length < 3) throw BillingException.Invalid("reason", "Tell us why the problem isn't solved.");
            var orgName = await OrgNameAsync(org.OrganizationId, ct);
            AddMessage(ticket, SupportAuthorType.Organization, org.OrganizationId, orgName, $"Reopened: {note}", false);
            await ReopenCoreAsync(ticket, SupportAuthorType.Organization, org.OrganizationId, orgName, note, support, ct);
            _audit?.Add("Support.TicketReopened", null, org.Email, $"{ticket.TicketNumber} by organization", "SupportTicket", ticket.TicketId.ToString(), actorType: "OrganizationAdmin");
            await _notifier.NotifyStaffAsync(new PlatformEvent(NotificationType.SupportTicketReply, $"{ticket.TicketNumber} reopened",
                $"{orgName} reopened the ticket: {Short(note, 200)}", $"/super-admin/support/{ticket.TicketId}", ReferenceType.SupportTicket, ticket.TicketId,
                $"ticket:{ticket.TicketId}:reopen:{ticket.ReopenCount}"), P.SupportAssign, null, ct);
            await SaveAsync(ct);
            return await DetailsForOrganizationAsync(org.OrganizationId, ticketId, ct);
        }

        public async Task<TicketDetailsDto> CloseAsOrganizationAsync(OrgAdminActor org, int ticketId, CancellationToken ct = default)
        {
            var ticket = await LoadTrackedAsync(ticketId, ct);
            if (ticket.OrganizationId != org.OrganizationId) throw BillingException.NotFound("Ticket");
            if (ticket.Status != SupportTicketStatus.Resolved)
                throw new BillingException(409, "INVALID_STATUS", "Only a resolved ticket can be confirmed as closed.");
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            var orgName = await OrgNameAsync(org.OrganizationId, ct);
            await SetStatusAsync(ticket, SupportTicketStatus.Closed, SupportAuthorType.Organization, org.OrganizationId, orgName, "Confirmed by organization", support, ct);
            _audit?.Add("Support.TicketClosed", null, org.Email, $"{ticket.TicketNumber} confirmed by organization", "SupportTicket", ticket.TicketId.ToString(), actorType: "OrganizationAdmin");
            await SaveAsync(ct);
            return await DetailsForOrganizationAsync(org.OrganizationId, ticketId, ct);
        }

        // =====================================================================
        // Platform side
        // =====================================================================

        public Task<PagedDto<TicketListItemDto>> ListAsync(PlatformActor actor, TicketQuery q, CancellationToken ct = default) => ListCoreAsync(q, actor.SuperAdminId, ct);

        public async Task<TicketDetailsDto> DetailsAsync(PlatformActor actor, int ticketId, CancellationToken ct = default)
        {
            var ticket = await LoadAsync(ticketId, ct);
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            var dto = await DetailsAsync(ticket, includeInternal: true, support, ct);
            var mineOrFree = ticket.AssignedToSuperAdminId == null || ticket.AssignedToSuperAdminId == actor.SuperAdminId;
            var manage = actor.Has(P.SupportManage);
            dto.Can = new()
            {
                ["reply"] = actor.Has(P.SupportReply) && (mineOrFree || manage) && ticket.Status != SupportTicketStatus.Closed,
                ["internalNote"] = actor.Has(P.SupportReply) && (mineOrFree || manage),
                ["assign"] = actor.Has(P.SupportAssign) && (ticket.AssignedToSuperAdminId == null || manage),
                ["assignSelf"] = actor.Has(P.SupportAssign) && actor.Has(P.SupportReply) && (ticket.AssignedToSuperAdminId == null || manage),
                ["status"] = actor.Has(P.SupportResolve) && (mineOrFree || manage),
                ["priority"] = (actor.Has(P.SupportResolve) && mineOrFree) || manage,
            };
            dto.CanReopen = dto.Can["status"] && ticket.Status is SupportTicketStatus.Resolved or SupportTicketStatus.Closed;
            return dto;
        }

        public async Task<TicketDetailsDto> AssignAsync(PlatformActor actor, int ticketId, int? assigneeId, string? note, CancellationToken ct = default)
        {
            Require(actor, P.SupportAssign);
            var ticket = await LoadTrackedAsync(ticketId, ct);
            if (ticket.AssignedToSuperAdminId != null && ticket.AssignedToSuperAdminId != actor.SuperAdminId && !actor.Has(P.SupportManage))
                throw Forbidden("This ticket is assigned to someone else. Reassigning it needs the support.manage permission.");
            if (ticket.Status == SupportTicketStatus.Closed)
                throw new BillingException(409, "TICKET_CLOSED", "Reopen the ticket before assigning it.");

            string? assigneeName = null;
            if (assigneeId != null)
            {
                var agent = await _db.SuperAdmins.AsNoTracking().FirstOrDefaultAsync(s => s.SuperAdminId == assigneeId && s.IsActive, ct)
                    ?? throw BillingException.Invalid("assigneeId", "Choose an active platform user.");
                var access = await PlatformPermissionService.LoadAsync(_db, agent.SuperAdminId, ct);
                if (!access.Has(P.SupportReply)) throw BillingException.Invalid("assigneeId", "This person can't reply to tickets (needs support.reply).");
                assigneeName = agent.FullName ?? agent.Email;
            }
            if (ticket.AssignedToSuperAdminId == assigneeId) return await DetailsAsync(actor, ticketId, ct);

            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            var previous = ticket.AssignedToSuperAdminId == null ? null : await NameOfAsync(ticket.AssignedToSuperAdminId.Value, ct);
            ticket.AssignedToSuperAdminId = assigneeId;
            History(ticket, assigneeId == null ? "Unassigned" : (previous == null ? "Assigned" : "Reassigned"), previous, assigneeName,
                SupportAuthorType.Platform, actor.SuperAdminId, actor.Name, OperationsText.Clean(note, 500));
            if (assigneeId != null && ticket.Status is SupportTicketStatus.Open or SupportTicketStatus.Reopened)
                await SetStatusAsync(ticket, SupportTicketStatus.Assigned, SupportAuthorType.Platform, actor.SuperAdminId, actor.Name, null, support, ct);
            Touch(ticket);
            _audit?.Add(previous == null ? "Support.TicketAssigned" : "Support.TicketReassigned", actor.SuperAdminId, actor.Email,
                $"{ticket.TicketNumber}: {previous ?? "unassigned"} → {assigneeName ?? "unassigned"}", "SupportTicket", ticket.TicketId.ToString());
            if (assigneeId != null && assigneeId != actor.SuperAdminId)
                await _notifier.NotifyStaffAsync(new PlatformEvent(NotificationType.SupportTicketAssigned, $"{ticket.TicketNumber} assigned to you",
                    $"{ticket.Priority} · {ticket.Subject}", $"/super-admin/support/{ticket.TicketId}", ReferenceType.SupportTicket, ticket.TicketId,
                    $"ticket:{ticket.TicketId}:assign:{assigneeId}:{Now.Ticks}"), P.SupportReply, new[] { assigneeId.Value }, ct);
            await SaveAsync(ct);
            return await DetailsAsync(actor, ticketId, ct);
        }

        /// <summary>Public reply (optionally asking the organization for information) or internal note.</summary>
        public async Task<TicketDetailsDto> ReplyAsync(PlatformActor actor, int ticketId, string? body, bool isInternal, bool requestInfo,
            IReadOnlyList<IFormFile>? files, CancellationToken ct = default)
        {
            Require(actor, P.SupportReply);
            var ticket = await LoadTrackedAsync(ticketId, ct);
            RequireCanAct(actor, ticket);
            if (!isInternal && ticket.Status == SupportTicketStatus.Closed)
                throw new BillingException(409, "TICKET_CLOSED", "This ticket is closed. Reopen it to reply.");
            var text = OperationsText.Clean(body, 8000);
            if (text.Length < 2) throw BillingException.Invalid("body", "Write a message.");
            if ((files?.Count ?? 0) > MaxFilesPerMessage) throw BillingException.Invalid("attachments", $"Attach at most {MaxFilesPerMessage} files.");
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);

            var message = AddMessage(ticket, SupportAuthorType.Platform, actor.SuperAdminId, actor.Name, text, isInternal);
            await _db.SaveChangesAsync(ct);
            await SaveFilesAsync(ticket, message, files, isInternal, SupportAuthorType.Platform, actor.SuperAdminId, support, ct);

            if (isInternal)
            {
                History(ticket, "InternalNote", null, null, SupportAuthorType.Platform, actor.SuperAdminId, actor.Name);
            }
            else
            {
                if (ticket.AssignedToSuperAdminId == null)
                {
                    ticket.AssignedToSuperAdminId = actor.SuperAdminId;
                    History(ticket, "Assigned", null, actor.Name, SupportAuthorType.Platform, actor.SuperAdminId, actor.Name, "Assigned on first reply");
                }
                if (ticket.FirstResponseAt == null) ticket.FirstResponseAt = Now;
                History(ticket, requestInfo ? "InformationRequested" : "PublicReply", null, null, SupportAuthorType.Platform, actor.SuperAdminId, actor.Name);
                var target = requestInfo ? SupportTicketStatus.WaitingForOrganization
                    : ticket.Status is SupportTicketStatus.Open or SupportTicketStatus.Assigned or SupportTicketStatus.Reopened or SupportTicketStatus.WaitingForOrganization
                        ? SupportTicketStatus.InProgress : ticket.Status;
                if (target != ticket.Status) await SetStatusAsync(ticket, target, SupportAuthorType.Platform, actor.SuperAdminId, actor.Name, null, support, ct);
                var settings = await _settings.GetSectionAsync<NotificationSettings>("notifications", ct);
                await _notifier.NotifyOrganizationAsync(ticket.OrganizationId, new PlatformEvent(NotificationType.SupportTicketReply,
                    requestInfo ? $"More information needed on {ticket.TicketNumber}" : $"New reply on {ticket.TicketNumber}",
                    Short(text, 400), $"/organization/support/{ticket.TicketId}", ReferenceType.SupportTicket, ticket.TicketId,
                    $"ticket:{ticket.TicketId}:msg:{message.MessageId}"),
                    settings.SupportEmailToOrganization ? ticket.ContactEmail : null, ct);
            }
            Touch(ticket);
            _audit?.Add(isInternal ? "Support.InternalNoteAdded" : (requestInfo ? "Support.InformationRequested" : "Support.Replied"),
                actor.SuperAdminId, actor.Email, ticket.TicketNumber, "SupportTicket", ticket.TicketId.ToString());
            await SaveAsync(ct);
            return await DetailsAsync(actor, ticketId, ct);
        }

        public async Task<TicketDetailsDto> ChangeStatusAsync(PlatformActor actor, int ticketId, string? status, string? note, CancellationToken ct = default)
        {
            Require(actor, P.SupportResolve);
            if (!Enum.TryParse<SupportTicketStatus>(status, true, out var target) || !Enum.IsDefined(target))
                throw BillingException.Invalid("status", "Unknown status.");
            var ticket = await LoadTrackedAsync(ticketId, ct);
            RequireCanAct(actor, ticket);
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            var text = OperationsText.Clean(note, 500);

            if (target == SupportTicketStatus.Reopened)
            {
                if (ticket.Status is not (SupportTicketStatus.Resolved or SupportTicketStatus.Closed))
                    throw new BillingException(409, "INVALID_STATUS", "Only resolved or closed tickets can be reopened.");
                await ReopenCoreAsync(ticket, SupportAuthorType.Platform, actor.SuperAdminId, actor.Name, text, support, ct);
                _audit?.Add("Support.TicketReopened", actor.SuperAdminId, actor.Email, ticket.TicketNumber, "SupportTicket", ticket.TicketId.ToString());
            }
            else
            {
                if (target == SupportTicketStatus.Assigned && ticket.AssignedToSuperAdminId == null)
                    throw BillingException.Invalid("status", "Assign the ticket to someone first.");
                if (target == SupportTicketStatus.Resolved && text.Length < 3)
                    throw BillingException.Invalid("note", "Write a short resolution summary for the organization.");
                await SetStatusAsync(ticket, target, SupportAuthorType.Platform, actor.SuperAdminId, actor.Name, text.Length > 0 ? text : null, support, ct);
                if (target == SupportTicketStatus.Resolved)
                {
                    AddMessage(ticket, SupportAuthorType.Platform, actor.SuperAdminId, actor.Name, $"Resolved: {text}", false);
                    if (ticket.FirstResponseAt == null) ticket.FirstResponseAt = Now;
                    var settings = await _settings.GetSectionAsync<NotificationSettings>("notifications", ct);
                    await _notifier.NotifyOrganizationAsync(ticket.OrganizationId, new PlatformEvent(NotificationType.SupportTicketResolved,
                        $"{ticket.TicketNumber} resolved", Short(text, 400), $"/organization/support/{ticket.TicketId}", ReferenceType.SupportTicket,
                        ticket.TicketId, $"ticket:{ticket.TicketId}:resolved:{ticket.ReopenCount}"),
                        settings.SupportEmailToOrganization ? ticket.ContactEmail : null, ct);
                }
                _audit?.Add(target switch
                {
                    SupportTicketStatus.Resolved => "Support.TicketResolved",
                    SupportTicketStatus.Closed => "Support.TicketClosed",
                    _ => "Support.StatusChanged",
                }, actor.SuperAdminId, actor.Email, $"{ticket.TicketNumber}: {target}", "SupportTicket", ticket.TicketId.ToString());
            }
            Touch(ticket);
            await SaveAsync(ct);
            return await DetailsAsync(actor, ticketId, ct);
        }

        public async Task<TicketDetailsDto> ChangePriorityAsync(PlatformActor actor, int ticketId, string? priority, string? note, CancellationToken ct = default)
        {
            if (!Enum.TryParse<SupportTicketPriority>(priority, true, out var target) || !Enum.IsDefined(target))
                throw BillingException.Invalid("priority", "Choose Low, Medium, High or Critical.");
            var ticket = await LoadTrackedAsync(ticketId, ct);
            var mineOrFree = ticket.AssignedToSuperAdminId == null || ticket.AssignedToSuperAdminId == actor.SuperAdminId;
            if (!actor.Has(P.SupportManage) && !(actor.Has(P.SupportResolve) && mineOrFree))
                throw Forbidden("Changing the priority needs support.resolve on your own or unassigned tickets, or support.manage.");
            if (ticket.Priority == target) return await DetailsAsync(actor, ticketId, ct);
            if (ticket.Status == SupportTicketStatus.Closed) throw new BillingException(409, "TICKET_CLOSED", "Reopen the ticket to change its priority.");
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            var from = ticket.Priority;
            ticket.Priority = target;
            History(ticket, "PriorityChanged", from.ToString(), target.ToString(), SupportAuthorType.Platform, actor.SuperAdminId, actor.Name, OperationsText.Clean(note, 500));
            await ComputeDuesAsync(ticket, support, ct);
            Touch(ticket);
            _audit?.Add("Support.PriorityChanged", actor.SuperAdminId, actor.Email, $"{ticket.TicketNumber}: {from} → {target}", "SupportTicket", ticket.TicketId.ToString());
            await SaveAsync(ct);
            return await DetailsAsync(actor, ticketId, ct);
        }

        public async Task<TicketStatsDto> StatsAsync(PlatformActor actor, CancellationToken ct = default)
        {
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            var rows = await _db.PlatformSupportTickets.AsNoTracking()
                .Select(t => new PlatformSupportTicket
                {
                    Status = t.Status, Priority = t.Priority, AssignedToSuperAdminId = t.AssignedToSuperAdminId, CreatedAt = t.CreatedAt,
                    FirstResponseAt = t.FirstResponseAt, FirstResponseDueAt = t.FirstResponseDueAt,
                    ResolvedAt = t.ResolvedAt, ResolutionDueAt = t.ResolutionDueAt, SlaPausedAt = t.SlaPausedAt,
                }).ToListAsync(ct);
            var now = Now;
            bool Overdue(PlatformSupportTicket t) => IsOverdue(t, now);

            var responded = rows.Where(t => t.FirstResponseAt != null).ToList();
            var resolved = rows.Where(t => t.ResolvedAt != null).ToList();
            var names = await _db.SuperAdmins.AsNoTracking().Select(s => new { s.SuperAdminId, Name = s.FullName ?? s.Email }).ToListAsync(ct);
            return new TicketStatsDto
            {
                Total = rows.Count,
                Open = rows.Count(t => t.Status == SupportTicketStatus.Open),
                Assigned = rows.Count(t => t.Status == SupportTicketStatus.Assigned),
                InProgress = rows.Count(t => t.Status == SupportTicketStatus.InProgress),
                WaitingForOrganization = rows.Count(t => t.Status == SupportTicketStatus.WaitingForOrganization),
                Resolved = rows.Count(t => t.Status == SupportTicketStatus.Resolved),
                Closed = rows.Count(t => t.Status == SupportTicketStatus.Closed),
                Reopened = rows.Count(t => t.Status == SupportTicketStatus.Reopened),
                Critical = rows.Count(t => t.Priority == SupportTicketPriority.Critical && Active.Contains(t.Status)),
                Overdue = rows.Count(t => Overdue(t)),
                Unassigned = rows.Count(t => t.AssignedToSuperAdminId == null && Active.Contains(t.Status)),
                Mine = rows.Count(t => t.AssignedToSuperAdminId == actor.SuperAdminId && Active.Contains(t.Status)),
                AverageFirstResponseMinutes = responded.Count == 0 ? null : Math.Round(responded.Average(t => (t.FirstResponseAt!.Value - t.CreatedAt).TotalMinutes), 1),
                AverageResolutionMinutes = resolved.Count == 0 ? null : Math.Round(resolved.Average(t => (t.ResolvedAt!.Value - t.CreatedAt).TotalMinutes), 1),
                FirstResponseSlaMetPercent = responded.Count(t => t.FirstResponseDueAt != null) == 0 ? null
                    : Math.Round(100.0 * responded.Count(t => t.FirstResponseDueAt != null && t.FirstResponseAt <= t.FirstResponseDueAt)
                                 / responded.Count(t => t.FirstResponseDueAt != null), 1),
                Workload = rows.Where(t => t.AssignedToSuperAdminId != null && Active.Contains(t.Status))
                    .GroupBy(t => t.AssignedToSuperAdminId!.Value)
                    .Select(g => new WorkloadDto
                    {
                        SuperAdminId = g.Key, Name = names.FirstOrDefault(n => n.SuperAdminId == g.Key)?.Name ?? $"#{g.Key}",
                        Open = g.Count(), Overdue = g.Count(t => Overdue(t)),
                    }).OrderByDescending(w => w.Open).ToList(),
            };
        }

        /// <summary>Platform users who can be assigned tickets (active, with support.reply).</summary>
        public async Task<List<SupportAgentDto>> AgentsAsync(CancellationToken ct = default)
        {
            var admins = await _db.SuperAdmins.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.FullName ?? s.Email).ToListAsync(ct);
            var result = new List<SupportAgentDto>();
            foreach (var a in admins)
                if ((await PlatformPermissionService.LoadAsync(_db, a.SuperAdminId, ct)).Has(P.SupportReply))
                    result.Add(new SupportAgentDto { SuperAdminId = a.SuperAdminId, Name = a.FullName ?? a.Email, Email = a.Email });
            return result;
        }

        // =====================================================================
        // Attachments
        // =====================================================================

        /// <summary>Organization download: own organization and not internal, else 404.</summary>
        public Task<DownloadFile> OpenAttachmentForOrganizationAsync(int organizationId, int ticketId, long attachmentId, CancellationToken ct = default) =>
            OpenAttachmentAsync(ticketId, attachmentId, a => a.Ticket!.OrganizationId == organizationId && !a.IsInternal, ct);

        /// <summary>Platform download (caller already holds support.view).</summary>
        public Task<DownloadFile> OpenAttachmentForPlatformAsync(int ticketId, long attachmentId, CancellationToken ct = default) =>
            OpenAttachmentAsync(ticketId, attachmentId, _ => true, ct);

        private async Task<DownloadFile> OpenAttachmentAsync(int ticketId, long attachmentId, Func<PlatformSupportAttachment, bool> allowed, CancellationToken ct)
        {
            var a = await _db.PlatformSupportAttachments.AsNoTracking().Include(x => x.Ticket)
                .FirstOrDefaultAsync(x => x.AttachmentId == attachmentId && x.TicketId == ticketId, ct);
            if (a == null || !allowed(a) || _files == null) throw BillingException.NotFound("Attachment");
            var stream = _files.OpenRead(a.StoragePath) ?? throw BillingException.NotFound("Attachment");
            return new DownloadFile(stream, a.ContentType, a.OriginalFileName);
        }

        private async Task SaveFilesAsync(PlatformSupportTicket ticket, PlatformSupportMessage? message, IReadOnlyList<IFormFile>? files, bool isInternal,
            SupportAuthorType by, int byId, SupportSettings support, CancellationToken ct)
        {
            if (files == null || files.Count == 0) return;
            if (_files == null) throw new BillingException(503, "STORAGE_UNAVAILABLE", "Attachments can't be stored right now.");
            var max = Math.Clamp(support.MaxAttachmentMb, 1, 20) * 1024L * 1024L;
            var saved = new List<string>();
            try
            {
                foreach (var file in files)
                {
                    var name = OperationsText.SafeFileName(file.FileName, "attachment");
                    if (!OperationsText.AllowedUploadExtensions.Contains(Path.GetExtension(name)))
                        throw BillingException.Invalid("attachments", $"{name}: only PDF, PNG, JPG or JPEG files are allowed.");
                    var (stored, error) = await _files.SaveDocumentAsync(file, "support", ticket.OrganizationId, max, ct);
                    if (stored == null) throw BillingException.Invalid("attachments", $"{name}: {error}");
                    saved.Add(stored.StoragePath);
                    if (!OperationsText.ExtensionMatches(name, stored.ContentType))
                        throw BillingException.Invalid("attachments", $"{name}: the file content doesn't match its extension.");
                    _db.PlatformSupportAttachments.Add(new PlatformSupportAttachment
                    {
                        TicketId = ticket.TicketId, MessageId = message?.MessageId, IsInternal = isInternal, StoragePath = stored.StoragePath,
                        OriginalFileName = name, ContentType = stored.ContentType, SizeBytes = stored.SizeBytes, Sha256 = stored.Sha256,
                        UploadedByType = by, UploadedById = byId, ScanStatus = "NotScanned", CreatedAt = Now,
                    });
                }
            }
            catch
            {
                foreach (var path in saved) _files.TryDelete(path);
                throw;
            }
        }

        // =====================================================================
        // Internals
        // =====================================================================

        private async Task<PagedDto<TicketListItemDto>> ListCoreAsync(TicketQuery q, int? meId, CancellationToken ct)
        {
            var page = Math.Max(1, q.Page);
            var size = Math.Clamp(q.PageSize, 1, 100);
            var query = _db.PlatformSupportTickets.AsNoTracking().AsQueryable();
            if (q.OrganizationId != null) query = query.Where(t => t.OrganizationId == q.OrganizationId);
            if (!string.IsNullOrWhiteSpace(q.Status))
            {
                if (q.Status.Equals("open", StringComparison.OrdinalIgnoreCase)) query = query.Where(t => Active.Contains(t.Status));
                else if (Enum.TryParse<SupportTicketStatus>(q.Status, true, out var st)) query = query.Where(t => t.Status == st);
            }
            if (Enum.TryParse<SupportTicketPriority>(q.Priority, true, out var pr)) query = query.Where(t => t.Priority == pr);
            if (!string.IsNullOrWhiteSpace(q.Category)) query = query.Where(t => t.Category == q.Category);
            if (q.Assignee == "unassigned") query = query.Where(t => t.AssignedToSuperAdminId == null);
            else if (q.Assignee == "me" && meId != null) query = query.Where(t => t.AssignedToSuperAdminId == meId);
            else if (int.TryParse(q.Assignee, out var aid)) query = query.Where(t => t.AssignedToSuperAdminId == aid);
            if (q.From != null) query = query.Where(t => t.CreatedAt >= q.From);
            if (q.To != null) { var to = q.To.Value.Date.AddDays(1); query = query.Where(t => t.CreatedAt < to); }
            if (!string.IsNullOrWhiteSpace(q.Search))
            {
                var s = q.Search.Trim();
                query = query.Where(t => t.Subject.Contains(s) || (t.TicketNumber != null && t.TicketNumber.Contains(s))
                                         || t.Organization!.OrganizationName.Contains(s) || (t.Organization.OrganizationCode != null && t.Organization.OrganizationCode.Contains(s)));
            }
            var now = Now;
            if (q.Sla == "overdue")
                query = query.Where(t => Active.Contains(t.Status) && t.SlaPausedAt == null
                                         && ((t.FirstResponseAt == null && t.FirstResponseDueAt < now) || (t.ResolvedAt == null && t.ResolutionDueAt < now)));
            else if (q.Sla == "breached")
                query = query.Where(t => (t.FirstResponseAt != null && t.FirstResponseAt > t.FirstResponseDueAt) || (t.ResolvedAt != null && t.ResolvedAt > t.ResolutionDueAt));

            query = (q.Sort ?? "newest").ToLowerInvariant() switch
            {
                "oldest" => query.OrderBy(t => t.CreatedAt),
                "updated" => query.OrderByDescending(t => t.UpdatedAt),
                "priority" => query.OrderByDescending(t => t.Priority == SupportTicketPriority.Critical).ThenByDescending(t => t.Priority == SupportTicketPriority.High)
                    .ThenByDescending(t => t.Priority == SupportTicketPriority.Medium).ThenByDescending(t => t.CreatedAt),
                "due" => query.OrderBy(t => t.FirstResponseAt == null ? t.FirstResponseDueAt : t.ResolutionDueAt),
                _ => query.OrderByDescending(t => t.CreatedAt),
            };

            var total = await query.CountAsync(ct);
            var rows = await query.Skip((page - 1) * size).Take(size).Select(t => new
            {
                Ticket = t, t.Organization!.OrganizationName, t.Organization.OrganizationCode,
                Assignee = t.AssignedTo == null ? null : (t.AssignedTo.FullName ?? t.AssignedTo.Email),
            }).ToListAsync(ct);
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            return new PagedDto<TicketListItemDto>
            {
                Page = page, PageSize = size, TotalRecords = total,
                Data = rows.Select(r => Fill(new TicketListItemDto(), r.Ticket, r.OrganizationName, r.OrganizationCode, r.Assignee, support)).ToList(),
            };
        }

        private T Fill<T>(T dto, PlatformSupportTicket t, string orgName, string? orgCode, string? assignee, SupportSettings support) where T : TicketListItemDto
        {
            dto.TicketId = t.TicketId;
            dto.TicketNumber = t.TicketNumber ?? $"#{t.TicketId}";
            dto.OrganizationId = t.OrganizationId;
            dto.OrganizationName = orgName;
            dto.OrganizationCode = orgCode;
            dto.Subject = t.Subject;
            dto.Category = t.Category;
            dto.Priority = t.Priority.ToString();
            dto.Status = t.Status.ToString();
            dto.AssignedToId = t.AssignedToSuperAdminId;
            dto.AssignedToName = assignee;
            dto.CreatedAt = t.CreatedAt;
            dto.UpdatedAt = t.UpdatedAt;
            dto.Sla = Sla(t, Now, support.Escalation.WarnBeforeDueMinutes);
            return dto;
        }

        public static bool IsOverdue(PlatformSupportTicket t, DateTime now) =>
            Active.Contains(t.Status) && t.SlaPausedAt == null
            && ((t.FirstResponseAt == null && t.FirstResponseDueAt != null && t.FirstResponseDueAt < now)
                || (t.ResolvedAt == null && t.ResolutionDueAt != null && t.ResolutionDueAt < now));

        public static bool IsActive(SupportTicketStatus s) => Active.Contains(s);

        /// <summary>SLA state computed only from stored timestamps.</summary>
        public static SlaInfoDto Sla(PlatformSupportTicket t, DateTime now, int warnMinutes)
        {
            var paused = t.SlaPausedAt != null;
            string State(DateTime? done, DateTime? due)
            {
                if (done != null) return due == null ? "Met" : (done <= due ? "Met" : "Breached");
                if (due == null) return "Pending";
                if (paused) return "Paused";
                if (now > due) return "Overdue";
                return now > due.Value.AddMinutes(-warnMinutes) ? "AtRisk" : "Pending";
            }
            var first = State(t.FirstResponseAt, t.FirstResponseDueAt);
            var resolution = State(t.ResolvedAt, t.ResolutionDueAt);
            string overall;
            if (t.Status == SupportTicketStatus.Closed && t.ResolvedAt == null) overall = "Closed";
            else if (first == "Overdue" || resolution == "Overdue") overall = "Overdue";
            else if (paused && t.ResolvedAt == null) overall = "Paused";
            else if (first == "AtRisk" || resolution == "AtRisk") overall = "AtRisk";
            else if (t.ResolvedAt != null) overall = first == "Breached" || resolution == "Breached" ? "Breached" : "Met";
            else overall = first == "Breached" ? "Breached" : "OnTrack";
            return new SlaInfoDto
            {
                FirstResponse = first, Resolution = resolution, Overall = overall, Paused = paused,
                FirstResponseDueAt = t.FirstResponseDueAt, ResolutionDueAt = t.ResolutionDueAt,
                FirstResponseMinutes = t.FirstResponseAt == null ? null : Math.Round((t.FirstResponseAt.Value - t.CreatedAt).TotalMinutes, 1),
                ResolutionMinutes = t.ResolvedAt == null ? null : Math.Round((t.ResolvedAt.Value - t.CreatedAt).TotalMinutes, 1),
            };
        }

        private async Task<TicketDetailsDto> DetailsAsync(PlatformSupportTicket t, bool includeInternal, SupportSettings support, CancellationToken ct)
        {
            var org = await _db.Organizations.AsNoTracking().Where(o => o.OrganizationId == t.OrganizationId)
                .Select(o => new { o.OrganizationName, o.OrganizationCode, o.Email, o.Phone, o.Status }).FirstAsync(ct);
            var assignee = t.AssignedToSuperAdminId == null ? null : await NameOfAsync(t.AssignedToSuperAdminId.Value, ct);
            var dto = Fill(new TicketDetailsDto(), t, org.OrganizationName, org.OrganizationCode, assignee, support);
            dto.Description = t.Description;
            dto.RelatedModule = t.RelatedModule;
            dto.ContactEmail = t.ContactEmail;
            dto.CreatedByName = t.CreatedByName;
            dto.OrganizationEmail = org.Email;
            dto.OrganizationPhone = org.Phone;
            dto.OrganizationStatus = org.Status.ToString();
            dto.FirstResponseAt = t.FirstResponseAt;
            dto.ResolvedAt = t.ResolvedAt;
            dto.ClosedAt = t.ClosedAt;
            dto.ReopenCount = t.ReopenCount;
            dto.ConcurrencyStamp = t.ConcurrencyStamp;

            var attachments = await _db.PlatformSupportAttachments.AsNoTracking().Where(a => a.TicketId == t.TicketId && (includeInternal || !a.IsInternal))
                .OrderBy(a => a.CreatedAt).ToListAsync(ct);
            var attachmentDtos = attachments.Select(a => new TicketAttachmentDto
            {
                AttachmentId = a.AttachmentId, MessageId = a.MessageId, FileName = a.OriginalFileName, ContentType = a.ContentType,
                SizeBytes = a.SizeBytes, IsInternal = a.IsInternal, ScanStatus = a.ScanStatus, CreatedAt = a.CreatedAt,
            }).ToList();
            dto.Attachments = attachmentDtos;
            dto.Messages = (await _db.PlatformSupportMessages.AsNoTracking().Where(m => m.TicketId == t.TicketId && (includeInternal || !m.IsInternal))
                    .OrderBy(m => m.CreatedAt).ThenBy(m => m.MessageId).ToListAsync(ct))
                .Select(m => new TicketMessageDto
                {
                    MessageId = m.MessageId, AuthorType = m.AuthorType.ToString(), IsInternal = m.IsInternal, Body = m.Body, CreatedAt = m.CreatedAt,
                    AuthorName = includeInternal || m.AuthorType != SupportAuthorType.Platform ? m.AuthorName : "Kini EduHub Support",
                    Attachments = attachmentDtos.Where(a => a.MessageId == m.MessageId).ToList(),
                }).ToList();

            var hidden = new HashSet<string> { "InternalNote" };
            dto.History = (await _db.PlatformSupportTicketHistory.AsNoTracking().Where(h => h.TicketId == t.TicketId)
                    .OrderBy(h => h.CreatedAt).ThenBy(h => h.HistoryId).ToListAsync(ct))
                .Where(h => includeInternal || !hidden.Contains(h.Action))
                .Select(h => new TicketHistoryDto
                {
                    Action = h.Action, CreatedAt = h.CreatedAt, ActorType = h.ActorType.ToString(),
                    FromValue = includeInternal || !h.Action.Contains("ssign") ? h.FromValue : null,
                    ToValue = includeInternal || !h.Action.Contains("ssign") ? h.ToValue : null,
                    ActorName = includeInternal || h.ActorType != SupportAuthorType.Platform ? h.ActorName : "Kini EduHub Support",
                    Note = includeInternal || h.Action is not ("Assigned" or "Reassigned" or "Unassigned") ? h.Note : null,
                }).ToList();
            return dto;
        }

        private PlatformSupportMessage AddMessage(PlatformSupportTicket t, SupportAuthorType type, int? id, string? name, string body, bool isInternal)
        {
            var m = new PlatformSupportMessage
            {
                TicketId = t.TicketId, AuthorType = type, AuthorId = id, AuthorName = name == null ? null : OperationsText.Clean(name, 150),
                Body = body, IsInternal = isInternal, CreatedAt = Now,
            };
            _db.PlatformSupportMessages.Add(m);
            return m;
        }

        private void History(PlatformSupportTicket t, string action, string? from, string? to, SupportAuthorType type, int? id, string? name, string? note = null) =>
            _db.PlatformSupportTicketHistory.Add(new PlatformSupportTicketHistory
            {
                TicketId = t.TicketId, Action = action, FromValue = from, ToValue = to, ActorType = type, ActorId = id,
                ActorName = name == null ? null : OperationsText.Clean(name, 150), Note = string.IsNullOrWhiteSpace(note) ? null : note, CreatedAt = Now,
            });

        private async Task SetStatusAsync(PlatformSupportTicket t, SupportTicketStatus target, SupportAuthorType type, int? id, string? name, string? note,
            SupportSettings support, CancellationToken ct)
        {
            if (t.Status == target) return;
            if (!Transitions.TryGetValue(t.Status, out var allowed) || !allowed.Contains(target))
                throw new BillingException(409, "INVALID_STATUS", $"A ticket that is {Label(t.Status)} can't be moved to {Label(target)}.");
            var from = t.Status;
            var now = Now;
            // Pause / resume the SLA clock around "waiting for organization".
            if (target == SupportTicketStatus.WaitingForOrganization) t.SlaPausedAt = now;
            else if (from == SupportTicketStatus.WaitingForOrganization && t.SlaPausedAt != null)
            {
                t.SlaPausedSeconds += (long)(now - t.SlaPausedAt.Value).TotalSeconds;
                t.SlaPausedAt = null;
            }
            if (target == SupportTicketStatus.Resolved) t.ResolvedAt = now;
            if (target == SupportTicketStatus.Closed) t.ClosedAt = now;
            t.Status = target;
            History(t, "StatusChanged", from.ToString(), target.ToString(), type, id, name, note);
            if (from == SupportTicketStatus.WaitingForOrganization) await ComputeDuesAsync(t, support, ct);
        }

        private async Task ReopenCoreAsync(PlatformSupportTicket t, SupportAuthorType type, int? id, string? name, string? note, SupportSettings support, CancellationToken ct)
        {
            var from = t.Status;
            t.Status = SupportTicketStatus.Reopened;
            t.ResolvedAt = null;
            t.ClosedAt = null;
            t.SlaPausedAt = null;
            t.ReopenCount++;
            History(t, "Reopened", from.ToString(), SupportTicketStatus.Reopened.ToString(), type, id, name, note);
            await ComputeDuesAsync(t, support, ct, reopenedAt: Now);
        }

        /// <summary>
        /// Due times = SLA start + target working minutes + working minutes spent waiting for the
        /// organization (from history). The first-response clock starts at creation; the resolution
        /// clock restarts at the latest reopen.
        /// </summary>
        private async Task ComputeDuesAsync(PlatformSupportTicket t, SupportSettings support, CancellationToken ct, DateTime? reopenedAt = null)
        {
            var policy = await _settings.SlaForAsync(t.Priority, ct);
            var bh = support.BusinessHours;
            var history = t.TicketId == 0 ? new List<PlatformSupportTicketHistory>()
                : await _db.PlatformSupportTicketHistory.AsNoTracking().Where(h => h.TicketId == t.TicketId).OrderBy(h => h.CreatedAt).ThenBy(h => h.HistoryId).ToListAsync(ct);
            // Entries added in this request but not saved yet (e.g. the status change that ends a pause).
            history.AddRange(_db.ChangeTracker.Entries<PlatformSupportTicketHistory>()
                .Where(e => e.State == EntityState.Added && e.Entity.TicketId == t.TicketId).Select(e => e.Entity));

            var resolutionStart = reopenedAt ?? history.Where(h => h.Action == "Reopened").Select(h => (DateTime?)h.CreatedAt).LastOrDefault() ?? t.CreatedAt;
            double PausedSince(DateTime since, DateTime? until)
            {
                double total = 0;
                DateTime? pausedAt = null;
                foreach (var h in history.Where(h => h.Action == "StatusChanged").OrderBy(h => h.CreatedAt))
                {
                    if (h.ToValue == nameof(SupportTicketStatus.WaitingForOrganization)) pausedAt = h.CreatedAt;
                    else if (h.FromValue == nameof(SupportTicketStatus.WaitingForOrganization) && pausedAt != null)
                    {
                        var s = pausedAt.Value < since ? since : pausedAt.Value;
                        var e = until != null && h.CreatedAt > until ? until.Value : h.CreatedAt;
                        total += SupportSla.MinutesBetween(s, e, bh, policy.RoundTheClock);
                        pausedAt = null;
                    }
                }
                return total;
            }

            if (t.FirstResponseAt == null)
                t.FirstResponseDueAt = SupportSla.AddMinutes(t.CreatedAt, policy.FirstResponseMinutes + (int)Math.Round(PausedSince(t.CreatedAt, null)), bh, policy.RoundTheClock);
            else if (t.FirstResponseDueAt == null)
                t.FirstResponseDueAt = SupportSla.AddMinutes(t.CreatedAt, policy.FirstResponseMinutes, bh, policy.RoundTheClock);
            t.ResolutionDueAt = SupportSla.AddMinutes(resolutionStart, policy.ResolutionMinutes + (int)Math.Round(PausedSince(resolutionStart, null)), bh, policy.RoundTheClock);
        }

        private bool OrganizationCanReopen(PlatformSupportTicket t, SupportSettings support) =>
            t.Status is SupportTicketStatus.Resolved or SupportTicketStatus.Closed
            && (t.ResolvedAt ?? t.ClosedAt) is { } at && at >= Now.AddDays(-Math.Max(0, support.OrganizationReopenDays));

        private void Touch(PlatformSupportTicket t)
        {
            t.UpdatedAt = Now;
            t.LastActivityAt = Now;
            t.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        }

        private async Task SaveAsync(CancellationToken ct)
        {
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException)
            {
                throw new BillingException(409, "CONCURRENCY_CONFLICT", "Someone else changed this ticket at the same time. Reload and try again.");
            }
        }

        private async Task<PlatformSupportTicket> LoadAsync(int id, CancellationToken ct) =>
            await _db.PlatformSupportTickets.AsNoTracking().FirstOrDefaultAsync(t => t.TicketId == id, ct) ?? throw BillingException.NotFound("Ticket");

        private async Task<PlatformSupportTicket> LoadTrackedAsync(int id, CancellationToken ct) =>
            await _db.PlatformSupportTickets.FirstOrDefaultAsync(t => t.TicketId == id, ct) ?? throw BillingException.NotFound("Ticket");

        private async Task<string> OrgNameAsync(int organizationId, CancellationToken ct) =>
            await _db.Organizations.AsNoTracking().Where(o => o.OrganizationId == organizationId).Select(o => o.OrganizationName).FirstOrDefaultAsync(ct) ?? "Organization";

        private async Task<string> NameOfAsync(int superAdminId, CancellationToken ct) =>
            await _db.SuperAdmins.AsNoTracking().Where(s => s.SuperAdminId == superAdminId).Select(s => s.FullName ?? s.Email).FirstOrDefaultAsync(ct) ?? $"#{superAdminId}";

        private static void Require(PlatformActor actor, string permission)
        {
            if (!actor.Has(permission)) throw Forbidden($"You need the {permission} permission.");
        }

        /// <summary>D10: acting on a ticket needs it to be yours or unassigned, unless you hold support.manage.</summary>
        private static void RequireCanAct(PlatformActor actor, PlatformSupportTicket t)
        {
            if (t.AssignedToSuperAdminId != null && t.AssignedToSuperAdminId != actor.SuperAdminId && !actor.Has(P.SupportManage))
                throw Forbidden("This ticket is assigned to someone else. Ask them, or someone with support.manage, to reassign it.");
        }

        private static BillingException Forbidden(string message) => new(403, "PERMISSION_DENIED", message);

        private static string Label(SupportTicketStatus s) => s switch
        {
            SupportTicketStatus.InProgress => "in progress",
            SupportTicketStatus.WaitingForOrganization => "waiting for the organization",
            _ => s.ToString().ToLowerInvariant(),
        };

        private static string Short(string s, int max = 80) => s.Length > max ? s[..max] + "…" : s;
    }
}
