using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Websites
{
    /// <summary>
    /// Who is working on enquiries. Institute staff who see everything (Organization Admin, Organization-role accounts)
    /// have <see cref="SeesAll"/>; an employee with the "Website Enquiries" permission sees only what is assigned to them.
    /// </summary>
    public sealed record EnquiryActor(int OrganizationId, string Actor, string Name, bool SeesAll, int? EmployeeId);

    public class EnquiryAssigneeDto
    {
        public int EmployeeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Role { get; set; }
        public string? Email { get; set; }
    }

    public class EnquiryFollowUpDto
    {
        public int Id { get; set; }
        public DateTime DueAt { get; set; }
        public string Note { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";
        public string? Outcome { get; set; }
        public bool Overdue { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedByName { get; set; }
        public DateTime? ClosedAt { get; set; }
        public string? ClosedByName { get; set; }
    }

    public class EnquiryActivityDto
    {
        public long Id { get; set; }
        public string Type { get; set; } = string.Empty;
        public string? FromValue { get; set; }
        public string? ToValue { get; set; }
        public string? Note { get; set; }
        public string? ActorName { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class EnquiryDetailDto
    {
        public WebsiteEnquiryDto Enquiry { get; set; } = new();
        public List<EnquiryFollowUpDto> FollowUps { get; set; } = new();
        public List<EnquiryActivityDto> Activity { get; set; } = new();
    }

    public class EnquiryAssignInput { public int? EmployeeId { get; set; } }
    public class EnquiryFollowUpInput { public DateTime? DueAt { get; set; } public string? Note { get; set; } }
    public class EnquiryFollowUpCloseInput { public string? Action { get; set; } public string? Outcome { get; set; } }

    /// <summary>
    /// Phase 7D: website enquiry work: list (with assignment and follow-up filters), status, assignment, follow-ups and
    /// the history of every change. Every query is filtered by the caller's institute; an employee only ever reaches
    /// enquiries assigned to them (anything else is "not found").
    /// </summary>
    public partial class WebsiteEnquiryWorkService
    {
        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _clock;

        public WebsiteEnquiryWorkService(ApplicationDbContext db, TimeProvider? clock = null)
        {
            _db = db;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        private IQueryable<GetInTouch> Visible(EnquiryActor actor)
        {
            var q = _db.GetInTouches.Where(e => e.OrganizationId == actor.OrganizationId);
            return actor.SeesAll ? q : q.Where(e => e.AssignedEmployeeId != null && e.AssignedEmployeeId == actor.EmployeeId);
        }

        private async Task<GetInTouch> EnquiryAsync(EnquiryActor actor, int id, CancellationToken ct) =>
            await Visible(actor).FirstOrDefaultAsync(e => e.Id == id, ct) ?? throw BillingException.NotFound("Enquiry");

        private void Log(GetInTouch e, EnquiryActor actor, string type, string? from = null, string? to = null, string? note = null) =>
            _db.WebsiteEnquiryActivities.Add(new WebsiteEnquiryActivity
            {
                EnquiryId = e.Id,
                OrganizationId = actor.OrganizationId,
                Type = type,
                FromValue = Cut(from, 150),
                ToValue = Cut(to, 150),
                Note = Cut(note, 1000),
                Actor = actor.Actor,
                ActorName = Cut(actor.Name, 150),
                CreatedAt = Now,
            });

        private static string? Cut(string? s, int max) => s == null ? null : s.Length > max ? s[..max] : s;
        private static string StatusLabel(string s) => s == EnquiryStatuses.InProgress ? "In progress" : s;

        private async Task<Dictionary<int, string>> EmployeeNamesAsync(IEnumerable<int?> ids, CancellationToken ct)
        {
            var list = ids.Where(i => i != null).Select(i => i!.Value).Distinct().ToList();
            if (list.Count == 0) return new();
            return await _db.Employees.AsNoTracking().Where(e => list.Contains(e.EmployeeId))
                .ToDictionaryAsync(e => e.EmployeeId, e => (e.FirstName + " " + e.LastName).Trim(), ct);
        }

        private async Task RecomputeNextFollowUpAsync(GetInTouch e, CancellationToken ct)
        {
            e.NextFollowUpAt = await _db.WebsiteEnquiryFollowUps.Where(f => f.EnquiryId == e.Id && f.Status == "Pending")
                .OrderBy(f => f.DueAt).Select(f => (DateTime?)f.DueAt).FirstOrDefaultAsync(ct);
        }

        private WebsiteEnquiryDto ToDto(GetInTouch e, Dictionary<int, string> names, int pending, DateTime now) => new()
        {
            Id = e.Id, Name = e.Name, Email = e.Email, Phone = e.MobileNumber == "" ? null : e.MobileNumber,
            Subject = e.Subject, Message = e.Message, CreatedAt = e.CreatedDate, Status = e.Status, StatusUpdatedAt = e.StatusUpdatedAt,
            AssignedEmployeeId = e.AssignedEmployeeId,
            AssignedToName = e.AssignedEmployeeId is int id && names.TryGetValue(id, out var n) ? n : null,
            AssignedAt = e.AssignedAt,
            NextFollowUpAt = e.NextFollowUpAt,
            FollowUpOverdue = e.NextFollowUpAt is { } due && due < now,
            PendingFollowUps = pending,
        };

        // ---------------- List ----------------

        /// <summary>
        /// assignedTo: "me", "unassigned" or an employee id. followUp: "upcoming" (pending, not yet due), "overdue"
        /// (pending, past due) or "none" (no pending follow-up).
        /// </summary>
        public async Task<WebsiteEnquiryPageDto> ListAsync(EnquiryActor actor, int page, int pageSize, string? search, string? status,
            string? assignedTo, string? followUp, CancellationToken ct = default, string? conversion = null)
        {
            await SyncConversionsAsync(actor.OrganizationId, ct);   // Phase 7G: link new applications, record approvals
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 5, 100);
            var now = Now;
            var mine = Visible(actor).AsNoTracking();
            var counts = await mine.GroupBy(e => e.Status).Select(g => new { g.Key, n = g.Count() }).ToListAsync(ct);
            var overdue = await mine.CountAsync(e => e.NextFollowUpAt != null && e.NextFollowUpAt < now, ct);
            var upcoming = await mine.CountAsync(e => e.NextFollowUpAt != null && e.NextFollowUpAt >= now, ct);
            var converted = await mine.CountAsync(e => e.ConvertedAt != null, ct);
            var inAdmission = await mine.CountAsync(e => e.ConvertedAt == null && (e.ConversionStartedAt != null || e.CourseEnrollmentId != null), ct);

            var q = mine;
            if (EnquiryStatuses.All.Contains(status)) q = q.Where(e => e.Status == status);
            if (assignedTo == "unassigned") q = q.Where(e => e.AssignedEmployeeId == null);
            else if (assignedTo == "me" && actor.EmployeeId is int me) q = q.Where(e => e.AssignedEmployeeId == me);
            else if (int.TryParse(assignedTo, out var empId)) q = q.Where(e => e.AssignedEmployeeId == empId);
            q = followUp switch
            {
                "overdue" => q.Where(e => e.NextFollowUpAt != null && e.NextFollowUpAt < now),
                "upcoming" => q.Where(e => e.NextFollowUpAt != null && e.NextFollowUpAt >= now),
                "none" => q.Where(e => e.NextFollowUpAt == null),
                _ => q,
            };
            q = conversion switch
            {
                "converted" => q.Where(e => e.ConvertedAt != null),
                "started" => q.Where(e => e.ConvertedAt == null && (e.ConversionStartedAt != null || e.CourseEnrollmentId != null)),
                _ => q,
            };
            var term = (search ?? string.Empty).Trim();
            if (term.Length > 0)
                q = q.Where(e => e.Name.Contains(term) || e.Email.Contains(term) || e.MobileNumber.Contains(term) || e.Subject.Contains(term) || e.Message.Contains(term));

            var total = await q.CountAsync(ct);
            var rows = await (followUp is "overdue" or "upcoming" ? q.OrderBy(e => e.NextFollowUpAt) : q.OrderByDescending(e => e.CreatedDate))
                .ThenByDescending(e => e.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            var ids = rows.Select(r => r.Id).ToList();
            var pending = await _db.WebsiteEnquiryFollowUps.AsNoTracking().Where(f => ids.Contains(f.EnquiryId) && f.Status == "Pending")
                .GroupBy(f => f.EnquiryId).Select(g => new { g.Key, n = g.Count() }).ToListAsync(ct);
            var names = await EmployeeNamesAsync(rows.Select(r => r.AssignedEmployeeId), ct);
            var items = rows.Select(r => ToDto(r, names, pending.FirstOrDefault(p => p.Key == r.Id)?.n ?? 0, now)).ToList();
            await DecorateConversionAsync(items, rows, ct);
            return new WebsiteEnquiryPageDto
            {
                Items = items,
                Total = total, Page = page, PageSize = pageSize,
                Counts = EnquiryStatuses.All.ToDictionary(x => x, x => counts.FirstOrDefault(c => c.Key == x)?.n ?? 0),
                FollowUpCounts = new Dictionary<string, int> { ["upcoming"] = upcoming, ["overdue"] = overdue },
                ConversionCounts = new Dictionary<string, int> { ["converted"] = converted, ["started"] = inAdmission },
            };
        }

        public async Task<EnquiryDetailDto> DetailAsync(EnquiryActor actor, int id, CancellationToken ct = default)
        {
            await SyncConversionsAsync(actor.OrganizationId, ct);
            var e = await Visible(actor).AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw BillingException.NotFound("Enquiry");
            var now = Now;
            var followUps = await _db.WebsiteEnquiryFollowUps.AsNoTracking().Where(f => f.EnquiryId == id)
                .OrderBy(f => f.Status == "Pending" ? 0 : 1).ThenBy(f => f.DueAt).ToListAsync(ct);
            var activity = await _db.WebsiteEnquiryActivities.AsNoTracking().Where(a => a.EnquiryId == id)
                .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).Take(200).ToListAsync(ct);
            var names = await EmployeeNamesAsync(new[] { e.AssignedEmployeeId }, ct);
            var dto = ToDto(e, names, followUps.Count(f => f.Status == "Pending"), now);
            await DecorateConversionAsync(new[] { dto }, new[] { e }, ct);
            return new EnquiryDetailDto
            {
                Enquiry = dto,
                FollowUps = followUps.Select(f => new EnquiryFollowUpDto
                {
                    Id = f.Id, DueAt = f.DueAt, Note = f.Note, Status = f.Status, Outcome = f.Outcome,
                    Overdue = f.Status == "Pending" && f.DueAt < now, CreatedAt = f.CreatedAt, CreatedByName = f.CreatedByName,
                    ClosedAt = f.ClosedAt, ClosedByName = f.ClosedByName,
                }).ToList(),
                Activity = activity.Select(a => new EnquiryActivityDto
                {
                    Id = a.Id, Type = a.Type, FromValue = a.FromValue, ToValue = a.ToValue, Note = a.Note, ActorName = a.ActorName, CreatedAt = a.CreatedAt,
                }).ToList(),
            };
        }

        // ---------------- Assignees and assignment ----------------

        /// <summary>Active employees of the institute who can sign in (they need a login to see what is assigned).</summary>
        public Task<List<EnquiryAssigneeDto>> AssigneesAsync(int organizationId, CancellationToken ct = default) =>
            _db.Employees.AsNoTracking()
                .Where(e => e.OrganizationId == organizationId && !e.IsDeleted && e.Status == "Active" && e.UserId != null)
                .OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
                .Select(e => new EnquiryAssigneeDto { EmployeeId = e.EmployeeId, Name = (e.FirstName + " " + e.LastName).Trim(), Role = e.Role, Email = e.Email })
                .ToListAsync(ct);

        public async Task<EnquiryDetailDto> AssignAsync(EnquiryActor actor, int id, int? employeeId, CancellationToken ct = default)
        {
            if (!actor.SeesAll) throw new BillingException(403, "FORBIDDEN", "Only institute administrators can assign enquiries.");
            var e = await EnquiryAsync(actor, id, ct);
            if (e.AssignedEmployeeId == employeeId) return await DetailAsync(actor, id, ct);
            string? toName = null;
            if (employeeId is int empId)
            {
                var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.EmployeeId == empId, ct);
                if (emp == null || emp.OrganizationId != actor.OrganizationId || emp.IsDeleted)
                    throw BillingException.Invalid("employeeId", "Choose a member of your staff.");
                if (emp.Status != "Active" || emp.UserId == null)
                    throw BillingException.Invalid("employeeId", "This person can't sign in, so they can't work on enquiries. Choose an active staff member with a login.");
                toName = (emp.FirstName + " " + emp.LastName).Trim();
            }
            var fromName = (await EmployeeNamesAsync(new[] { e.AssignedEmployeeId }, ct)).Values.FirstOrDefault();
            e.AssignedEmployeeId = employeeId;
            e.AssignedAt = employeeId == null ? null : Now;
            e.AssignedBy = employeeId == null ? null : actor.Actor;
            Log(e, actor, employeeId == null ? WebsiteEnquiryActivityTypes.Unassigned : WebsiteEnquiryActivityTypes.Assigned, fromName, toName);
            await _db.SaveChangesAsync(ct);
            return await DetailAsync(actor, id, ct);
        }

        // ---------------- Status (replaces the Phase 7C version; now recorded in the history) ----------------

        public async Task<EnquiryDetailDto> SetStatusAsync(EnquiryActor actor, int id, string? status, int? userId, CancellationToken ct = default)
        {
            var value = EnquiryStatuses.All.FirstOrDefault(x => string.Equals(x, status?.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw BillingException.Invalid("status", "Choose New, In progress or Resolved.");
            var e = await EnquiryAsync(actor, id, ct);
            if (e.Status != value)
            {
                Log(e, actor, WebsiteEnquiryActivityTypes.StatusChanged, StatusLabel(e.Status), StatusLabel(value));
                e.Status = value;
                e.StatusUpdatedAt = Now;
                // Only a real user id (the owner login's token carries the institute id, which isn't a person).
                e.StatusUpdatedBy = userId;
                await _db.SaveChangesAsync(ct);
            }
            return await DetailAsync(actor, id, ct);
        }

        // ---------------- Follow-ups ----------------

        public async Task<EnquiryDetailDto> AddFollowUpAsync(EnquiryActor actor, int id, EnquiryFollowUpInput input, CancellationToken ct = default)
        {
            var errors = new Dictionary<string, string>();
            var note = (input?.Note ?? string.Empty).Trim();
            if (note.Length < 3) errors["note"] = "Say what to follow up on (at least 3 characters).";
            else if (note.Length > 1000) errors["note"] = "Use 1000 characters or fewer.";
            var now = Now;
            DateTime due = default;
            if (input?.DueAt is not { } raw) errors["dueAt"] = "Choose a date and time.";
            else
            {
                due = raw.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(raw, DateTimeKind.Utc) : raw.ToUniversalTime();
                if (due < now.AddMinutes(-5)) errors["dueAt"] = "Choose a time that hasn't passed.";
                else if (due > now.AddYears(1)) errors["dueAt"] = "Choose a date within the next year.";
            }
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            var e = await EnquiryAsync(actor, id, ct);
            _db.WebsiteEnquiryFollowUps.Add(new WebsiteEnquiryFollowUp
            {
                EnquiryId = e.Id, OrganizationId = actor.OrganizationId, DueAt = due, Note = note, Status = "Pending",
                CreatedAt = now, CreatedBy = actor.Actor, CreatedByName = Cut(actor.Name, 150),
            });
            await _db.SaveChangesAsync(ct);
            await RecomputeNextFollowUpAsync(e, ct);
            Log(e, actor, WebsiteEnquiryActivityTypes.FollowUpScheduled, null, due.ToString("o"), note);
            await _db.SaveChangesAsync(ct);
            return await DetailAsync(actor, id, ct);
        }

        public async Task<EnquiryDetailDto> CloseFollowUpAsync(EnquiryActor actor, int id, int followUpId, EnquiryFollowUpCloseInput input, CancellationToken ct = default)
        {
            var action = (input?.Action ?? string.Empty).Trim().ToLowerInvariant();
            if (action is not ("done" or "cancel")) throw BillingException.Invalid("action", "Choose Done or Cancel.");
            var outcome = (input?.Outcome ?? string.Empty).Trim();
            if (outcome.Length > 1000) throw BillingException.Invalid("outcome", "Use 1000 characters or fewer.");
            var e = await EnquiryAsync(actor, id, ct);
            var f = await _db.WebsiteEnquiryFollowUps.FirstOrDefaultAsync(x => x.Id == followUpId && x.EnquiryId == e.Id, ct)
                ?? throw BillingException.NotFound("Follow-up");
            if (f.Status != "Pending") throw new BillingException(409, "ALREADY_CLOSED", "This follow-up is already closed.");
            f.Status = action == "done" ? "Done" : "Cancelled";
            f.Outcome = outcome.Length == 0 ? null : outcome;
            f.ClosedAt = Now;
            f.ClosedBy = actor.Actor;
            f.ClosedByName = Cut(actor.Name, 150);
            await _db.SaveChangesAsync(ct);
            await RecomputeNextFollowUpAsync(e, ct);
            Log(e, actor, action == "done" ? WebsiteEnquiryActivityTypes.FollowUpDone : WebsiteEnquiryActivityTypes.FollowUpCancelled, null, f.DueAt.ToString("o"), outcome.Length == 0 ? f.Note : outcome);
            await _db.SaveChangesAsync(ct);
            return await DetailAsync(actor, id, ct);
        }
    }
}
