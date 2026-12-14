using System.Net;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.Organization;
using TalentSphereAPI.Helpers;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Websites;

namespace TalentSphereAPI.Services
{
    // ---------------- DTOs ----------------

    public class OrganizationApplicationDto
    {
        public string OrganizationName { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Website { get; set; }
        public string? GstNumber { get; set; }
        public string? City { get; set; }
        public string? State { get; set; }
        public string? Address { get; set; }
        public string? Industry { get; set; }
        public string? Country { get; set; }

        // Phase 3 profile fields (all optional)
        public string? OrganizationCode { get; set; }
        public string? OrganizationType { get; set; }
        public string? Description { get; set; }
        public string? AlternatePhone { get; set; }
        public string? PinCode { get; set; }
        public string? TimeZone { get; set; }
        public string? Currency { get; set; }

        /// <summary>Super Admin create only: "Active" (default, sends the activation email) or "PendingApproval". Ignored on public registration.</summary>
        public string? InitialStatus { get; set; }

        /// <summary>
        /// Website template the server has already checked against the chosen plan. Set only by server code,
        /// never read from a request body, so a caller can't pick a template their plan doesn't include.
        /// When set, the institute's website row (Draft) is saved together with the institute.
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore]
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        public string? ResolvedWebsiteTemplate { get; set; }

        /// <summary>
        /// Phase 6D (decision D3): the website address the institute asks for, e.g. "abc-academy" for /institute/abc-academy.
        /// Checked on the server (format, reserved words, not used by another institute). Optional for Super Admin create.
        /// </summary>
        public string? WebsiteAddress { get; set; }

        /// <summary>Set by public registration endpoints only: the address is required there. Never read from a request.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        public bool RequireWebsiteAddress { get; set; }
    }

    /// <summary>Super Admin edit. Same fields as the application; status changes use their own actions.</summary>
    public class OrganizationUpdateDto : OrganizationApplicationDto
    {
    }

    /// <summary>Filters for the organization list and the CSV export.</summary>
    public class OrganizationListQuery
    {
        public string? Status { get; set; }
        public string? Search { get; set; }
        public string? Type { get; set; }
        public string? City { get; set; }
        public string? State { get; set; }
        public string? Plan { get; set; }
        public DateTime? CreatedFrom { get; set; }
        public DateTime? CreatedTo { get; set; }

        /// <summary>name, code, createdDate, status, city, students, courses, planExpiresAt.</summary>
        public string? SortBy { get; set; }
        public string? SortDir { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class OrganizationStatusReasonDto
    {
        public string Reason { get; set; } = string.Empty;
    }

    public class OrganizationListItemDto : OrganizationProfileDto
    {
        public int Students { get; set; }
        public int Mentors { get; set; }
        public int Employees { get; set; }
        public int Courses { get; set; }
        public string? PlanName { get; set; }
        public DateTime? PlanExpiresAt { get; set; }
        public bool OwnerActivated { get; set; }
        public int Batches { get; set; }
        public int Branches { get; set; }

        /// <summary>Phase 6B, details only (not filled in lists): the website template chosen at registration and its state.</summary>
        public string? WebsiteTemplate { get; set; }
        public string? WebsiteStatus { get; set; }
        public string? Slug { get; set; }
    }

    public class OrganizationListDto
    {
        public List<OrganizationListItemDto> Data { get; set; } = new();
        public int TotalRecords { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        /// <summary>Count per status across all organizations (for the filter tabs).</summary>
        public Dictionary<string, int> StatusCounts { get; set; } = new();
    }

    public class OrganizationActivationInfoDto
    {
        public string OrganizationName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
    }

    public class OrganizationActivationCompleteDto
    {
        public string Token { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    /// <summary>Failure with an HTTP status and a stable code; messages are safe to show.</summary>
    public class OrganizationLifecycleException : Exception
    {
        public int StatusCode { get; }
        public string Code { get; }
        public Dictionary<string, string>? Errors { get; }

        public OrganizationLifecycleException(int statusCode, string code, string message, Dictionary<string, string>? errors = null)
            : base(message)
        {
            StatusCode = statusCode;
            Code = code;
            Errors = errors;
        }
    }

    public interface IOrganizationLifecycleService
    {
        Task<OrganizationListDto> ListAsync(OrganizationListQuery query, CancellationToken ct = default);
        Task<OrganizationListItemDto> GetAsync(int organizationId, CancellationToken ct = default);

        /// <summary>Public "Register your institute": a pending application with no password.</summary>
        Task<OrganizationProfileDto> ApplyAsync(OrganizationApplicationDto dto, CancellationToken ct = default);

        /// <summary>Super Admin "Add Organization": Active at once; owner gets an activation link.</summary>
        Task<OrganizationProfileDto> CreateAsync(OrganizationApplicationDto dto, int superAdminId, CancellationToken ct = default);

        Task<OrganizationProfileDto> ApproveAsync(int organizationId, int superAdminId, CancellationToken ct = default);
        Task<OrganizationProfileDto> RejectAsync(int organizationId, string reason, int superAdminId, CancellationToken ct = default);
        Task<OrganizationProfileDto> SuspendAsync(int organizationId, string reason, int superAdminId, CancellationToken ct = default);
        Task<OrganizationProfileDto> ReactivateAsync(int organizationId, int superAdminId, CancellationToken ct = default);

        // Phase 3: edit, archive, details tabs, export, logo (OrganizationLifecycleService.Management.cs)
        Task<OrganizationProfileDto> UpdateAsync(int organizationId, OrganizationUpdateDto dto, int superAdminId, CancellationToken ct = default);
        Task<OrganizationProfileDto> ArchiveAsync(int organizationId, string reason, int superAdminId, CancellationToken ct = default);
        Task<OrganizationStatisticsDto> GetStatisticsAsync(int organizationId, CancellationToken ct = default);
        Task<PagedResultDto<object>> GetTabAsync(int organizationId, string tab, string? search, int page, int pageSize, CancellationToken ct = default);
        Task<PagedResultDto<OrganizationActivityDto>> GetActivityAsync(int organizationId, int page, int pageSize, CancellationToken ct = default);
        Task<(string FileName, byte[] Content, int Rows)> ExportCsvAsync(OrganizationListQuery query, int superAdminId, CancellationToken ct = default);
        Task<string> SetLogoAsync(int organizationId, IFormFile? file, int superAdminId, CancellationToken ct = default);
        Task RemoveLogoAsync(int organizationId, int superAdminId, CancellationToken ct = default);
        Task ResendActivationAsync(int organizationId, int superAdminId, CancellationToken ct = default);

        Task<OrganizationActivationInfoDto> InspectActivationAsync(string token, CancellationToken ct = default);
        Task CompleteActivationAsync(OrganizationActivationCompleteDto dto, CancellationToken ct = default);
    }

    /// <summary>
    /// Institute registration, approval, rejection, suspension and reactivation.
    /// Suspension only blocks access (OrganizationAccessGuard); no data is deleted.
    /// </summary>
    public partial class OrganizationLifecycleService : IOrganizationLifecycleService
    {
        public static readonly TimeSpan ActivationLinkLifetime = TimeSpan.FromDays(7);

        private readonly ApplicationDbContext _context;
        private readonly IEmailService _email;
        private readonly IPlatformAuditLogger _audit;
        private readonly IOrganizationAccessGuard _guard;
        private readonly PublicEnrollmentOptions _options;
        private readonly ILogger<OrganizationLifecycleService> _logger;
        private readonly TimeProvider _clock;
        private readonly IWebHostEnvironment? _environment;
        private readonly TalentSphereAPI.Services.Billing.IOrganizationApprovalHook? _approvalHook;

        public OrganizationLifecycleService(
            ApplicationDbContext context,
            IEmailService email,
            IPlatformAuditLogger audit,
            IOrganizationAccessGuard guard,
            IOptions<PublicEnrollmentOptions> options,
            ILogger<OrganizationLifecycleService> logger,
            TimeProvider? clock = null,
            IWebHostEnvironment? environment = null,
            TalentSphereAPI.Services.Billing.IOrganizationApprovalHook? approvalHook = null,
            TalentSphereAPI.Services.Operations.IPlatformEventPublisher? events = null)
        {
            _events = events;
            _environment = environment;
            _approvalHook = approvalHook;
            _context = context;
            _email = email;
            _audit = audit;
            _guard = guard;
            _options = options.Value;
            _logger = logger;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

        private readonly TalentSphereAPI.Services.Operations.IPlatformEventPublisher? _events;

        private Task PublishStaffAsync(TalentSphereAPI.Enums.NotificationType type, string title, string message, string link, int organizationId,
            string key, string permission, CancellationToken ct) =>
            _events?.StaffAsync(new TalentSphereAPI.Services.Operations.PlatformEvent(type, title, message, link,
                TalentSphereAPI.Enums.ReferenceType.Organization, organizationId, key), permission, ct) ?? Task.CompletedTask;

        // ================= Listing =================

        public async Task<OrganizationListDto> ListAsync(OrganizationListQuery q, CancellationToken ct = default)
        {
            var page = Math.Max(1, q.Page);
            var pageSize = Math.Clamp(q.PageSize, 1, 100);

            var counts = await _context.Organizations.AsNoTracking()
                .GroupBy(o => o.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

            var query = Sort(Filter(_context.Organizations.AsNoTracking(), q), q);
            var total = await query.CountAsync(ct);
            var rows = await Project(query.Skip((page - 1) * pageSize).Take(pageSize)).ToListAsync(ct);

            return new OrganizationListDto
            {
                Data = rows,
                TotalRecords = total,
                Page = page,
                PageSize = pageSize,
                StatusCounts = Enum.GetValues<OrganizationStatus>()
                    .ToDictionary(s => s.ToString(), s => counts.FirstOrDefault(c => c.Key == s)?.Count ?? 0)
            };
        }

        public async Task<OrganizationListItemDto> GetAsync(int organizationId, CancellationToken ct = default)
        {
            var item = await Project(_context.Organizations.AsNoTracking().Where(o => o.OrganizationId == organizationId)).FirstOrDefaultAsync(ct)
                ?? throw NotFound();
            var website = await _context.OrganizationWebsites.AsNoTracking()
                .Where(w => w.OrganizationId == organizationId)
                .Select(w => new { w.TemplateCode, w.Status })
                .FirstOrDefaultAsync(ct);
            item.WebsiteTemplate = website?.TemplateCode;
            item.WebsiteStatus = website?.Status.ToString();
            item.Slug = await _context.Organizations.AsNoTracking().Where(o => o.OrganizationId == organizationId).Select(o => o.Slug).FirstOrDefaultAsync(ct);
            return item;
        }

        private static IQueryable<OrganizationListItemDto> Project(IQueryable<Organization> query) =>
            query.Select(o => new OrganizationListItemDto
            {
                OrganizationId = o.OrganizationId,
                OrganizationName = o.OrganizationName,
                Email = o.Email,
                Phone = o.Phone,
                Industry = o.Industry,
                Country = o.Country,
                Website = o.Website,
                CreatedDate = o.CreatedDate,
                LogoUrl = o.LogoUrl,
                Status = o.Status.ToString(),
                StatusReason = o.StatusReason,
                StatusChangedAt = o.StatusChangedAt,
                ApprovedAt = o.ApprovedAt,
                OwnerName = o.OwnerName,
                City = o.City,
                State = o.State,
                Address = o.Address,
                GstNumber = o.GstNumber,
                HasGoogleSignIn = o.GoogleSubjectId != null && o.GoogleSubjectId != "",
                OwnerActivated = o.PasswordHash != null && o.PasswordHash != "",
                OrganizationCode = o.OrganizationCode,
                OrganizationType = o.OrganizationType,
                Description = o.Description,
                AlternatePhone = o.AlternatePhone,
                PinCode = o.PinCode,
                TimeZone = o.TimeZone,
                Currency = o.Currency,
                ArchivedAt = o.ArchivedAt,
                SubscriptionPolicy = o.SubscriptionPolicy.ToString(),
                Batches = o.Batches.Count(),
                Branches = o.Branches!.Count(),
                Students = o.Students.Count(),
                Mentors = o.Mentors.Count(),
                Employees = o.Employees.Count(),
                Courses = o.Courses.Count(),
                PlanName = o.Subscriptions.OrderByDescending(s => s.ExpiryDate).Select(s => s.PlanName).FirstOrDefault(),
                PlanExpiresAt = o.Subscriptions.OrderByDescending(s => s.ExpiryDate).Select(s => (DateTime?)s.ExpiryDate).FirstOrDefault()
            });

        // ================= Registration =================

        public async Task<OrganizationProfileDto> ApplyAsync(OrganizationApplicationDto dto, CancellationToken ct = default)
        {
            // The platform assigns codes; an applicant can't claim one.
            dto.OrganizationCode = null;
            var organization = await NewOrganizationAsync(dto, OrganizationStatus.PendingApproval, ct);
            _audit.Add("Organization.Applied", null, organization.Email,
                $"{organization.OrganizationName} applied to join", "Organization", organization.OrganizationId.ToString(), actorType: "Anonymous");
            await _context.SaveChangesAsync(ct);
            await PublishStaffAsync(TalentSphereAPI.Enums.NotificationType.OrganizationPendingApproval, $"New institute waiting for approval: {organization.OrganizationName}",
                $"{organization.OrganizationName} ({organization.City ?? "city not given"}) registered and is waiting for approval.", "/super-admin/approvals",
                organization.OrganizationId, $"org:{organization.OrganizationId}:applied", TalentSphereAPI.Services.Access.PlatformPermissionCodes.OrganizationsApprove, ct);

            await SendAsync(organization.Email, "We received your Kini EduHub registration",
                $"<p>Hello {H(organization.OwnerName ?? organization.OrganizationName)},</p>" +
                $"<p>Thank you for registering <strong>{H(organization.OrganizationName)}</strong> on Kini EduHub. " +
                "Our team will review your application and email you once it is approved.</p>");
            return OrganizationProfileDto.From(organization);
        }

        public async Task<OrganizationProfileDto> CreateAsync(OrganizationApplicationDto dto, int superAdminId, CancellationToken ct = default)
        {
            var pending = string.Equals(dto.InitialStatus?.Trim(), nameof(OrganizationStatus.PendingApproval), StringComparison.OrdinalIgnoreCase);
            if (!pending && !string.IsNullOrWhiteSpace(dto.InitialStatus) &&
                !string.Equals(dto.InitialStatus.Trim(), nameof(OrganizationStatus.Active), StringComparison.OrdinalIgnoreCase))
                throw new OrganizationLifecycleException(400, "VALIDATION_ERROR", "Please check the highlighted fields.",
                    new() { ["initialStatus"] = "A new organization starts as Active or Pending approval." });

            var organization = await NewOrganizationAsync(dto, pending ? OrganizationStatus.PendingApproval : OrganizationStatus.Active, ct);
            if (pending)
            {
                _audit.Add("Organization.Created", superAdminId, null,
                    $"{organization.OrganizationName} added for review", "Organization", organization.OrganizationId.ToString());
                await _context.SaveChangesAsync(ct);
                return OrganizationProfileDto.From(organization);
            }

            organization.ApprovedAt = UtcNow;
            var token = IssueActivationToken(organization);
            _audit.Add("Organization.Created", superAdminId, null,
                $"{organization.OrganizationName} added and activated", "Organization", organization.OrganizationId.ToString());
            await _context.SaveChangesAsync(ct);

            await SendActivationEmailAsync(organization, token, "Your institute is ready on Kini EduHub");
            return OrganizationProfileDto.From(organization);
        }

        private async Task<Organization> NewOrganizationAsync(OrganizationApplicationDto dto, OrganizationStatus status, CancellationToken ct)
        {
            var profile = await ValidateProfileAsync(dto, null, ct);
            var slug = await ValidateWebsiteAddressAsync(dto, ct);

            var now = UtcNow;
            var organization = new Organization
            {
                PasswordHash = string.Empty,
                CreatedDate = now,
                Status = status,
                StatusChangedAt = now
            };
            profile.ApplyTo(organization);
            // Reserved now; nothing is public until the institute is approved and publishes its website.
            organization.Slug = slug;
            _context.Organizations.Add(organization);
            if (!string.IsNullOrEmpty(dto.ResolvedWebsiteTemplate))
            {
                // Saved in the same SaveChanges as the institute: both exist or neither does.
                // Draft: nothing is public until the institute is approved and an admin publishes it.
                _context.OrganizationWebsites.Add(new OrganizationWebsite
                {
                    Organization = organization,
                    TemplateCode = dto.ResolvedWebsiteTemplate,
                    Status = WebsiteStatus.Draft,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }
            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException) when (slug != null)
            {
                // Another registration took the same address a moment earlier (the unique index stopped it).
                if (await _context.Organizations.AsNoTracking().AnyAsync(o => o.Slug == slug && o.OrganizationId != organization.OrganizationId, ct))
                    throw new OrganizationLifecycleException(409, "WEBSITE_ADDRESS_TAKEN", SlugRules.TakenMessage, new() { ["websiteAddress"] = SlugRules.TakenMessage });
                throw;
            }

            if (organization.OrganizationCode == null)
            {
                organization.OrganizationCode = $"ORG-{organization.OrganizationId:D4}";
                await _context.SaveChangesAsync(ct);
            }
            return organization;
        }

        // ================= Status changes =================

        public async Task<OrganizationProfileDto> ApproveAsync(int organizationId, int superAdminId, CancellationToken ct = default)
        {
            var organization = await LoadAsync(organizationId, ct);
            Require(organization, "approve", OrganizationStatus.PendingApproval, OrganizationStatus.Rejected);

            SetStatus(organization, OrganizationStatus.Active, null);
            organization.ApprovedAt = UtcNow;
            var needsActivation = string.IsNullOrEmpty(organization.PasswordHash);
            var token = needsActivation ? IssueActivationToken(organization) : null;
            _audit.Add("Organization.Approved", superAdminId, null, organization.OrganizationName, "Organization", organizationId.ToString());
            await _context.SaveChangesAsync(ct);
            _guard.Invalidate(organizationId);

            // Phase 4: a verified subscription payment (or a requested trial) starts now.
            if (_approvalHook != null)
                await _approvalHook.OnOrganizationApprovedAsync(organizationId, superAdminId, ct);
            await PublishStaffAsync(TalentSphereAPI.Enums.NotificationType.OrganizationApproved, $"Institute approved: {organization.OrganizationName}",
                $"{organization.OrganizationName} ({organization.OrganizationCode}) was approved.", $"/super-admin/organizations/{organizationId}",
                organizationId, $"org:{organizationId}:approved:{UtcNow:yyyyMMddHHmm}", TalentSphereAPI.Services.Access.PlatformPermissionCodes.OrganizationsView, ct);

            if (token != null)
                await SendActivationEmailAsync(organization, token, "Your institute is approved on Kini EduHub");
            else
                await SendAsync(organization.Email, "Your institute is approved on Kini EduHub",
                    $"<p>Good news! <strong>{H(organization.OrganizationName)}</strong> is approved. " +
                    $"You can now sign in at <a href=\"{H(LoginUrl())}\">{H(LoginUrl())}</a>.</p>");

            return OrganizationProfileDto.From(organization);
        }

        public async Task<OrganizationProfileDto> RejectAsync(int organizationId, string reason, int superAdminId, CancellationToken ct = default)
        {
            var organization = await LoadAsync(organizationId, ct);
            Require(organization, "reject", OrganizationStatus.PendingApproval);
            var why = RequireReason(reason);

            SetStatus(organization, OrganizationStatus.Rejected, why);
            organization.ActivationTokenHash = null;
            organization.ActivationTokenExpiresAt = null;
            _audit.Add("Organization.Rejected", superAdminId, null, $"{organization.OrganizationName}: {why}", "Organization", organizationId.ToString());
            await _context.SaveChangesAsync(ct);
            _guard.Invalidate(organizationId);
            await PublishStaffAsync(TalentSphereAPI.Enums.NotificationType.OrganizationRejected, $"Institute rejected: {organization.OrganizationName}",
                $"{organization.OrganizationName} was not approved. Reason: {why}", $"/super-admin/organizations/{organizationId}",
                organizationId, $"org:{organizationId}:rejected:{UtcNow:yyyyMMddHHmm}", TalentSphereAPI.Services.Access.PlatformPermissionCodes.OrganizationsView, ct);

            await SendAsync(organization.Email, "Update on your Kini EduHub registration",
                $"<p>We're sorry, the registration of <strong>{H(organization.OrganizationName)}</strong> was not approved.</p>" +
                $"<p>Reason: {H(why)}</p><p>Reply to this email if you have questions.</p>");
            return OrganizationProfileDto.From(organization);
        }

        public async Task<OrganizationProfileDto> SuspendAsync(int organizationId, string reason, int superAdminId, CancellationToken ct = default)
        {
            var organization = await LoadAsync(organizationId, ct);
            Require(organization, "suspend", OrganizationStatus.Active);
            var why = RequireReason(reason);

            SetStatus(organization, OrganizationStatus.Suspended, why);
            _audit.Add("Organization.Suspended", superAdminId, null, $"{organization.OrganizationName}: {why}", "Organization", organizationId.ToString());
            await _context.SaveChangesAsync(ct);
            _guard.Invalidate(organizationId);

            await SendAsync(organization.Email, "Your Kini EduHub account is suspended",
                $"<p>Access to <strong>{H(organization.OrganizationName)}</strong> on Kini EduHub has been suspended.</p>" +
                $"<p>Reason: {H(why)}</p><p>Your data is kept safe. Contact Kini EduHub support to restore access.</p>");
            return OrganizationProfileDto.From(organization);
        }

        public async Task<OrganizationProfileDto> ReactivateAsync(int organizationId, int superAdminId, CancellationToken ct = default)
        {
            var organization = await LoadAsync(organizationId, ct);
            Require(organization, "reactivate", OrganizationStatus.Suspended, OrganizationStatus.Archived);

            var wasArchived = organization.Status == OrganizationStatus.Archived;
            SetStatus(organization, OrganizationStatus.Active, null);
            organization.ArchivedAt = null;
            organization.ApprovedAt ??= UtcNow;
            _audit.Add(wasArchived ? "Organization.Restored" : "Organization.Reactivated", superAdminId, null, organization.OrganizationName, "Organization", organizationId.ToString());
            await _context.SaveChangesAsync(ct);
            _guard.Invalidate(organizationId);

            await SendAsync(organization.Email, "Your Kini EduHub account is active again",
                $"<p>Access to <strong>{H(organization.OrganizationName)}</strong> is restored. " +
                $"You can sign in at <a href=\"{H(LoginUrl())}\">{H(LoginUrl())}</a>.</p>");
            return OrganizationProfileDto.From(organization);
        }

        public async Task ResendActivationAsync(int organizationId, int superAdminId, CancellationToken ct = default)
        {
            var organization = await LoadAsync(organizationId, ct);
            Require(organization, "send an activation link to", OrganizationStatus.Active);
            if (!string.IsNullOrEmpty(organization.PasswordHash))
                throw new OrganizationLifecycleException(409, "ALREADY_ACTIVATED", "The owner has already set a password.");

            var token = IssueActivationToken(organization);
            _audit.Add("Organization.ActivationResent", superAdminId, null, organization.OrganizationName, "Organization", organizationId.ToString());
            await _context.SaveChangesAsync(ct);
            await SendActivationEmailAsync(organization, token, "Your Kini EduHub activation link");
        }

        // ================= Owner activation =================

        public async Task<OrganizationActivationInfoDto> InspectActivationAsync(string token, CancellationToken ct = default)
        {
            var organization = await FindByActivationTokenAsync(token, ct);
            return new OrganizationActivationInfoDto { OrganizationName = organization.OrganizationName, Email = organization.Email };
        }

        public async Task CompleteActivationAsync(OrganizationActivationCompleteDto dto, CancellationToken ct = default)
        {
            var organization = await FindByActivationTokenAsync(dto.Token, ct);

            var password = dto.Password ?? string.Empty;
            if (password.Length < 8 || !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
                throw new OrganizationLifecycleException(400, "WEAK_PASSWORD", "Use at least 8 characters with letters and numbers.",
                    new() { ["password"] = "Use at least 8 characters with letters and numbers." });
            if (password != dto.ConfirmPassword)
                throw new OrganizationLifecycleException(400, "PASSWORD_MISMATCH", "The passwords don't match.",
                    new() { ["confirmPassword"] = "The passwords don't match." });

            organization.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
            organization.ActivationTokenHash = null;        // single use
            organization.ActivationTokenExpiresAt = null;
            _audit.Add("Organization.OwnerActivated", null, organization.Email, organization.OrganizationName,
                "Organization", organization.OrganizationId.ToString(), actorType: "OrganizationOwner");
            await _context.SaveChangesAsync(ct);
        }

        private async Task<Organization> FindByActivationTokenAsync(string? token, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(token))
                throw InvalidLink();

            var hash = SecureTokenHelper.Hash(token.Trim());
            var organization = await _context.Organizations.FirstOrDefaultAsync(o => o.ActivationTokenHash == hash, ct);

            if (organization == null || organization.ActivationTokenExpiresAt is not { } expires || expires <= UtcNow)
                throw InvalidLink();
            if (organization.Status != OrganizationStatus.Active)
                throw new OrganizationLifecycleException(403, "ORGANIZATION_NOT_ACTIVE", OrganizationAccessGuard.MessageFor(organization.Status));

            return organization;
        }

        // ================= Helpers =================

        private string IssueActivationToken(Organization organization)
        {
            var token = SecureTokenHelper.GenerateToken();
            organization.ActivationTokenHash = SecureTokenHelper.Hash(token);
            organization.ActivationTokenExpiresAt = UtcNow.Add(ActivationLinkLifetime);
            return token;
        }

        private async Task SendActivationEmailAsync(Organization organization, string token, string subject)
        {
            var link = $"{FrontendBase()}/activate-institute?token={Uri.EscapeDataString(token)}";
            await SendAsync(organization.Email, subject,
                $"<p>Hello {H(organization.OwnerName ?? organization.OrganizationName)},</p>" +
                $"<p><strong>{H(organization.OrganizationName)}</strong> is approved on Kini EduHub. " +
                "Set your password to sign in and start adding courses, batches and mentors:</p>" +
                $"<p><a href=\"{H(link)}\">Set your password</a></p>" +
                $"<p>This link works once and expires in {ActivationLinkLifetime.TotalDays:0} days.</p>" +
                WebsiteLine(organization));
        }

        /// <summary>Phase 6D: tells a newly approved institute where its website will be and how it goes live.</summary>
        private string WebsiteLine(Organization organization) => string.IsNullOrEmpty(organization.Slug) ? string.Empty :
            $"<p>Your website address is <strong>{H($"{FrontendBase()}/institute/{organization.Slug}")}</strong>. " +
            "It goes live when you publish it from <strong>Website</strong> in your dashboard.</p>";

        /// <summary>
        /// Phase 6D: the address asked for at registration. Required on public registration (D3), optional for Super Admin.
        /// Returns the normalized address, or NULL when none was given and none is required.
        /// </summary>
        private async Task<string?> ValidateWebsiteAddressAsync(OrganizationApplicationDto dto, CancellationToken ct)
        {
            var slug = SlugRules.Normalize(dto.WebsiteAddress);
            if (slug.Length == 0)
            {
                if (!dto.RequireWebsiteAddress) return null;
                throw new OrganizationLifecycleException(400, "VALIDATION_ERROR", "Please check the highlighted fields.",
                    new() { ["websiteAddress"] = "Choose a website address for your institute." });
            }
            var problem = SlugRules.Problem(slug);
            if (problem != null)
                throw new OrganizationLifecycleException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", new() { ["websiteAddress"] = problem });
            if (await SlugRules.IsTakenAsync(_context, slug, null, ct))
                throw new OrganizationLifecycleException(409, "WEBSITE_ADDRESS_TAKEN", SlugRules.TakenMessage, new() { ["websiteAddress"] = SlugRules.TakenMessage });
            return slug;
        }

        private async Task SendAsync(string to, string subject, string html)
        {
            try
            {
                await _email.SendEmailAsync(to, subject, html);
            }
            catch (Exception ex)
            {
                // The status change stands; the Super Admin can resend the activation link.
                _logger.LogWarning(ex, "Organization email '{Subject}' to {Email} failed", subject, to);
            }
        }

        private async Task<Organization> LoadAsync(int organizationId, CancellationToken ct) =>
            await _context.Organizations.FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct) ?? throw NotFound();

        private void SetStatus(Organization organization, OrganizationStatus status, string? reason)
        {
            organization.Status = status;
            organization.StatusReason = reason;
            organization.StatusChangedAt = UtcNow;
        }

        private static void Require(Organization organization, string action, params OrganizationStatus[] allowed)
        {
            if (!allowed.Contains(organization.Status))
                throw new OrganizationLifecycleException(409, "INVALID_STATUS_TRANSITION",
                    $"You can't {action} an organization that is {Describe(organization.Status)}.");
        }

        private static string RequireReason(string? reason)
        {
            var why = (reason ?? string.Empty).Trim();
            if (why.Length is < 5 or > 500)
                throw new OrganizationLifecycleException(400, "REASON_REQUIRED", "Give a reason of 5 to 500 characters.",
                    new() { ["reason"] = "Give a reason of 5 to 500 characters." });
            return why;
        }

        private static string Describe(OrganizationStatus s) => s switch
        {
            OrganizationStatus.PendingApproval => "pending approval",
            _ => s.ToString().ToLowerInvariant()
        };

        private static bool IsEmail(string email)
        {
            try { return email.Length <= 256 && new MailAddress(email).Address == email; }
            catch (FormatException) { return false; }
        }

        private string FrontendBase() => (_options.FrontendBaseUrl ?? string.Empty).TrimEnd('/');
        private string LoginUrl() => $"{FrontendBase()}/login";
        private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
        private static OrganizationLifecycleException NotFound() => new(404, "ORGANIZATION_NOT_FOUND", "Organization not found.");
        private static OrganizationLifecycleException InvalidLink() =>
            new(400, "INVALID_LINK", "This activation link is invalid or has expired. Ask Kini EduHub support for a new one.");
    }
}
