using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Tenancy;

namespace TalentSphereAPI.Services.Websites
{
    /// <summary>What an institute writes on its website (stored as JSON in DraftJson / PublishedJson).</summary>
    public class WebsiteContent
    {
        public string? Template { get; set; }
        public string? Tagline { get; set; }
        public string? About { get; set; }
        public bool ShowBatches { get; set; } = true;
        public bool ShowHowToJoin { get; set; } = true;
        public bool ShowPhone { get; set; } = true;
        public bool ShowEmail { get; set; } = true;
        public bool ShowAddress { get; set; } = true;
        /// <summary>Set by the server when a banner is uploaded ("website.customization.advanced").</summary>
        public string? BannerUrl { get; set; }
        /// <summary>"website.customization.full" only.</summary>
        public string? SeoTitle { get; set; }
        public string? SeoDescription { get; set; }

        // ---- Get in Touch call-to-action (off until the institute turns it on and publishes) ----
        public bool GetInTouchEnabled { get; set; }
        public string? GetInTouchHeading { get; set; }
        public string? GetInTouchDescription { get; set; }
        public string? GetInTouchMessage { get; set; }
        public string? GetInTouchButtonText { get; set; }
        /// <summary>"contact" (scroll to Contact Us), "phone", "whatsapp" or "email".</summary>
        public string? GetInTouchButtonAction { get; set; }

        // ---- Contact Us (website-only contact details; empty ones fall back to the institute profile) ----
        public bool ContactEnabled { get; set; }
        public string? ContactHeading { get; set; }
        public string? ContactDescription { get; set; }
        public string? ContactPerson { get; set; }
        public string? ContactPhone { get; set; }
        public string? ContactEmail { get; set; }
        public string? ContactAddress { get; set; }
        public string? ContactCity { get; set; }
        public string? ContactState { get; set; }
        public string? ContactCountry { get; set; }
        public string? ContactMapsUrl { get; set; }
        /// <summary>Digits with the country code, e.g. 919876543210.</summary>
        public string? ContactWhatsApp { get; set; }
        public bool ContactFormEnabled { get; set; } = true;
        public bool ContactFormPhone { get; set; } = true;
        public bool ContactFormSubject { get; set; } = true;
        public string? ContactFormSubmitText { get; set; }

        internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        public static WebsiteContent Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new WebsiteContent();
            try { return JsonSerializer.Deserialize<WebsiteContent>(json, Json) ?? new WebsiteContent(); }
            catch (JsonException) { return new WebsiteContent(); }
        }
        public string ToJson() => JsonSerializer.Serialize(this, Json);
    }

    public class WebsiteContentInput
    {
        public string? Template { get; set; }
        public string? Tagline { get; set; }
        public string? About { get; set; }
        public bool ShowBatches { get; set; } = true;
        public bool ShowHowToJoin { get; set; } = true;
        public bool ShowPhone { get; set; } = true;
        public bool ShowEmail { get; set; } = true;
        public bool ShowAddress { get; set; } = true;
        public string? SeoTitle { get; set; }
        public string? SeoDescription { get; set; }

        // ---- Get in Touch call-to-action (off until the institute turns it on and publishes) ----
        public bool GetInTouchEnabled { get; set; }
        public string? GetInTouchHeading { get; set; }
        public string? GetInTouchDescription { get; set; }
        public string? GetInTouchMessage { get; set; }
        public string? GetInTouchButtonText { get; set; }
        /// <summary>"contact" (scroll to Contact Us), "phone", "whatsapp" or "email".</summary>
        public string? GetInTouchButtonAction { get; set; }

        // ---- Contact Us (website-only contact details; empty ones fall back to the institute profile) ----
        public bool ContactEnabled { get; set; }
        public string? ContactHeading { get; set; }
        public string? ContactDescription { get; set; }
        public string? ContactPerson { get; set; }
        public string? ContactPhone { get; set; }
        public string? ContactEmail { get; set; }
        public string? ContactAddress { get; set; }
        public string? ContactCity { get; set; }
        public string? ContactState { get; set; }
        public string? ContactCountry { get; set; }
        public string? ContactMapsUrl { get; set; }
        /// <summary>Digits with the country code, e.g. 919876543210.</summary>
        public string? ContactWhatsApp { get; set; }
        public bool ContactFormEnabled { get; set; } = true;
        public bool ContactFormPhone { get; set; } = true;
        public bool ContactFormSubject { get; set; } = true;
        public string? ContactFormSubmitText { get; set; }
        /// <summary>The ConcurrencyStamp read with the settings; a stale one is refused (two people editing).</summary>
        public string? ConcurrencyStamp { get; set; }
    }

    public class WebsiteTemplateChoiceDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string PreviewImage { get; set; } = string.Empty;
        public bool Available { get; set; }
    }

    public class OrganizationWebsiteSettingsDto
    {
        public string? Slug { get; set; }
        public string Status { get; set; } = nameof(WebsiteStatus.Draft);
        public DateTime? PublishedAt { get; set; }
        public bool Live { get; set; }
        public string? NotLiveReason { get; set; }
        public bool HasUnpublishedChanges { get; set; }
        public bool CanUseBanner { get; set; }
        public bool CanUseSeo { get; set; }
        public WebsiteContent Draft { get; set; } = new();
        public List<WebsiteTemplateChoiceDto> Templates { get; set; } = new();
        public string? ConcurrencyStamp { get; set; }
    }

    public class WebsiteEnquiryDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public string Status { get; set; } = EnquiryStatuses.New;
        public DateTime? StatusUpdatedAt { get; set; }
        // Phase 7D
        public int? AssignedEmployeeId { get; set; }
        public string? AssignedToName { get; set; }
        public DateTime? AssignedAt { get; set; }
        public DateTime? NextFollowUpAt { get; set; }
        public bool FollowUpOverdue { get; set; }
        public int PendingFollowUps { get; set; }
        // Phase 7G
        public int? ConversionCourseId { get; set; }
        public string? ConversionCourseName { get; set; }
        public DateTime? ConversionStartedAt { get; set; }
        public DateTime? ConvertedAt { get; set; }
        public EnquiryAdmissionDto? Admission { get; set; }
    }

    public class EnquiryStatusInput { public string? Status { get; set; } }

    public class WebsiteEnquiryPageDto
    {
        public List<WebsiteEnquiryDto> Items { get; set; } = new();
        public int Total { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        /// <summary>How many of this institute's enquiries are in each status (ignores the search and status filter).</summary>
        public Dictionary<string, int> Counts { get; set; } = new();
        /// <summary>Phase 7D: enquiries with a pending follow-up that is "upcoming" or "overdue".</summary>
        public Dictionary<string, int> FollowUpCounts { get; set; } = new();
        /// <summary>Phase 7G: "converted" (application approved) and "started" (admission under way).</summary>
        public Dictionary<string, int> ConversionCounts { get; set; } = new();
    }

    /// <summary>
    /// Phase 6C: the Institute Admin's own website settings. The institute is always the signed-in one
    /// (ITenantContext); plan features decide the design choices, the banner and SEO fields. Editing changes
    /// only the draft; Publish copies the draft to what visitors see.
    /// </summary>
    public class OrganizationWebsiteService
    {
        public const long BannerMaxBytes = 3 * 1024 * 1024;
        private const string BannerUrlPrefix = "/uploads/website-banners/";

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly IEntitlementService _entitlements;
        private readonly IWebHostEnvironment _environment;
        private readonly IPlatformAuditLogger? _audit;
        private readonly TimeProvider _clock;

        public OrganizationWebsiteService(ApplicationDbContext db, ITenantContext tenant, IEntitlementService entitlements,
            IWebHostEnvironment environment, IPlatformAuditLogger? audit = null, TimeProvider? clock = null)
        {
            _db = db;
            _tenant = tenant;
            _entitlements = entitlements;
            _environment = environment;
            _audit = audit;
            _clock = clock ?? TimeProvider.System;
        }

        private int OrgId => _tenant.OrganizationId;
        private DateTime Now => _clock.GetUtcNow().UtcDateTime;
        private string BannerFolder => Path.Combine(_environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot"), "uploads", "website-banners");

        private Task<bool> Can(string feature, CancellationToken ct) => _entitlements.IsEnabledAsync(OrgId, feature, ct);

        private async Task<Organization> OrganizationAsync(CancellationToken ct) =>
            await _db.Organizations.FirstOrDefaultAsync(o => o.OrganizationId == OrgId, ct) ?? throw BillingException.NotFound("Organization");

        private async Task<List<WebsiteTemplateChoiceDto>> TemplatesAsync(CancellationToken ct)
        {
            var list = new List<WebsiteTemplateChoiceDto>();
            foreach (var t in WebsiteTemplateCatalog.All)
                list.Add(new WebsiteTemplateChoiceDto { Id = t.Id, Name = t.Name, Description = t.Description, PreviewImage = t.PreviewImage, Available = await Can(t.FeatureCode, ct) });
            return list;
        }

        /// <summary>The website row, created as a Draft (with the first design the plan includes) when missing.</summary>
        private async Task<OrganizationWebsite> RowAsync(bool create, CancellationToken ct)
        {
            var row = await _db.OrganizationWebsites.FirstOrDefaultAsync(w => w.OrganizationId == OrgId, ct);
            if (row != null || !create) return row!;
            var templates = await TemplatesAsync(ct);
            row = new OrganizationWebsite
            {
                OrganizationId = OrgId,
                TemplateCode = templates.FirstOrDefault(t => t.Available)?.Id ?? WebsiteTemplateCatalog.Default.Id,
                Status = WebsiteStatus.Draft,
                CreatedAt = Now,
                UpdatedAt = Now,
            };
            _db.OrganizationWebsites.Add(row);
            return row;
        }

        private static WebsiteContent DraftOf(OrganizationWebsite row)
        {
            var draft = WebsiteContent.Parse(row.DraftJson ?? row.PublishedJson);
            draft.Template ??= row.TemplateCode;
            return draft;
        }

        public async Task<OrganizationWebsiteSettingsDto> GetAsync(CancellationToken ct = default)
        {
            var org = await OrganizationAsync(ct);
            var row = await _db.OrganizationWebsites.AsNoTracking().FirstOrDefaultAsync(w => w.OrganizationId == OrgId, ct);
            var templates = await TemplatesAsync(ct);
            var draft = row != null ? DraftOf(row) : new WebsiteContent { Template = templates.FirstOrDefault(t => t.Available)?.Id ?? WebsiteTemplateCatalog.Default.Id };

            string? reason = null;
            if (row == null || row.Status == WebsiteStatus.Draft) reason = "Not published yet.";
            else if (row.Status == WebsiteStatus.Offline) reason = "Taken offline by Kini EduHub. Contact support.";
            else if (string.IsNullOrEmpty(org.Slug)) reason = "No website address yet.";

            return new OrganizationWebsiteSettingsDto
            {
                Slug = org.Slug,
                Status = (row?.Status ?? WebsiteStatus.Draft).ToString(),
                PublishedAt = row?.PublishedAt,
                Live = reason == null,
                NotLiveReason = reason,
                HasUnpublishedChanges = row != null && row.Status == WebsiteStatus.Published
                    && (row.DraftJson ?? string.Empty) != (row.PublishedJson ?? string.Empty) && row.DraftJson != null,
                CanUseBanner = await Can(WebsiteTemplateCatalog.CustomizationAdvanced, ct),
                CanUseSeo = await Can(WebsiteTemplateCatalog.CustomizationFull, ct),
                Draft = draft,
                Templates = templates,
                ConcurrencyStamp = row?.ConcurrencyStamp,
            };
        }

        private static string? Clean(string? value, int max, string field, Dictionary<string, string> errors)
        {
            var v = (value ?? string.Empty).Trim();
            if (v.Length > max) { errors[field] = $"Use {max} characters or fewer."; return null; }
            return v.Length == 0 ? null : v;
        }

        /// <summary>"Get in Touch" and "Contact Us": checked here, shown on the site only after Publish.</summary>
        private static void ApplyContactSections(WebsiteContent draft, WebsiteContentInput input, Dictionary<string, string> errors)
        {
            draft.GetInTouchEnabled = input.GetInTouchEnabled;
            draft.GetInTouchHeading = Clean(input.GetInTouchHeading, 80, "getInTouchHeading", errors);
            draft.GetInTouchDescription = Clean(input.GetInTouchDescription, 300, "getInTouchDescription", errors);
            draft.GetInTouchMessage = Clean(input.GetInTouchMessage, 300, "getInTouchMessage", errors);
            draft.GetInTouchButtonText = Clean(input.GetInTouchButtonText, 40, "getInTouchButtonText", errors);
            var action = (input.GetInTouchButtonAction ?? "contact").Trim().ToLowerInvariant();
            if (!WebsiteContact.ButtonActions.Contains(action)) { errors["getInTouchButtonAction"] = "Choose where the button goes."; action = "contact"; }
            draft.GetInTouchButtonAction = action;

            draft.ContactEnabled = input.ContactEnabled;
            draft.ContactHeading = Clean(input.ContactHeading, 80, "contactHeading", errors);
            draft.ContactDescription = Clean(input.ContactDescription, 300, "contactDescription", errors);
            draft.ContactPerson = Clean(input.ContactPerson, 100, "contactPerson", errors);

            var phone = Clean(input.ContactPhone, 30, "contactPhone", errors);
            if (phone != null && WebsiteContact.Phone(phone) == null) errors["contactPhone"] = "Enter a valid phone number (7–15 digits; a country code like +91 is allowed).";
            draft.ContactPhone = phone;

            var email = Clean(input.ContactEmail, WebsiteContact.EmailMax, "contactEmail", errors);
            if (email != null && !WebsiteContact.IsEmail(email)) errors["contactEmail"] = "Enter a valid email address.";
            draft.ContactEmail = email;

            draft.ContactAddress = Clean(input.ContactAddress, 300, "contactAddress", errors);
            draft.ContactCity = Clean(input.ContactCity, 80, "contactCity", errors);
            draft.ContactState = Clean(input.ContactState, 80, "contactState", errors);
            draft.ContactCountry = Clean(input.ContactCountry, 80, "contactCountry", errors);

            var maps = Clean(input.ContactMapsUrl, 500, "contactMapsUrl", errors);
            if (maps != null && !WebsiteContact.IsMapsUrl(maps)) errors["contactMapsUrl"] = "Paste a Google Maps link that starts with https://.";
            draft.ContactMapsUrl = maps;

            var whatsApp = Clean(input.ContactWhatsApp, 30, "contactWhatsApp", errors);
            string? whatsAppDigits = null;
            if (whatsApp != null && (whatsAppDigits = WebsiteContact.WhatsApp(whatsApp)) == null) errors["contactWhatsApp"] = "Enter the WhatsApp number with its country code, e.g. +91 98765 43210.";
            draft.ContactWhatsApp = whatsAppDigits;

            draft.ContactFormEnabled = input.ContactFormEnabled;
            draft.ContactFormPhone = input.ContactFormPhone;
            draft.ContactFormSubject = input.ContactFormSubject;
            draft.ContactFormSubmitText = Clean(input.ContactFormSubmitText, 40, "contactFormSubmitText", errors);

            // A button that calls, messages or emails needs that detail on this website (or the profile, checked when shown).
            if (draft.GetInTouchEnabled && action == "whatsapp" && draft.ContactWhatsApp == null && whatsApp == null)
                errors["getInTouchButtonAction"] = "Add a WhatsApp number in Contact Us first, or choose another action.";
        }

        /// <summary>Saves the draft. Nothing visitors see changes until Publish.</summary>
        public async Task<OrganizationWebsiteSettingsDto> SaveDraftAsync(WebsiteContentInput input, CancellationToken ct = default)
        {
            var row = await RowAsync(create: true, ct);
            if (row.Id != 0 && input.ConcurrencyStamp != null && input.ConcurrencyStamp != row.ConcurrencyStamp)
                throw new BillingException(409, "STALE", "Someone else changed the website settings. Reload and try again.");

            var errors = new Dictionary<string, string>();
            var template = WebsiteTemplateCatalog.Find(input.Template);
            if (template == null) errors["template"] = "Choose one of the website designs shown.";
            else if (!await Can(template.FeatureCode, ct)) errors["template"] = $"{template.Name} isn't included in your plan.";

            var draft = DraftOf(row);
            draft.Template = template?.Id ?? draft.Template;
            draft.Tagline = Clean(input.Tagline, 120, "tagline", errors);
            draft.About = Clean(input.About, 1500, "about", errors);
            draft.ShowBatches = input.ShowBatches;
            draft.ShowHowToJoin = input.ShowHowToJoin;
            draft.ShowPhone = input.ShowPhone;
            draft.ShowEmail = input.ShowEmail;
            draft.ShowAddress = input.ShowAddress;
            ApplyContactSections(draft, input, errors);

            var seoTitle = Clean(input.SeoTitle, 70, "seoTitle", errors);
            var seoDescription = Clean(input.SeoDescription, 160, "seoDescription", errors);
            if (await Can(WebsiteTemplateCatalog.CustomizationFull, ct))
            {
                draft.SeoTitle = seoTitle;
                draft.SeoDescription = seoDescription;
            }
            else if (seoTitle != null || seoDescription != null)
            {
                errors["seoTitle"] = "Search settings are included in plans with full website customization.";
            }

            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            row.DraftJson = draft.ToJson();
            row.UpdatedAt = Now;
            row.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            await _db.SaveChangesAsync(ct);
            return await GetAsync(ct);
        }

        /// <summary>The institute sets its address once (decision D3); after that only Kini EduHub can change it.</summary>
        public async Task<OrganizationWebsiteSettingsDto> SetAddressAsync(string? rawSlug, int userId, CancellationToken ct = default)
        {
            var org = await OrganizationAsync(ct);
            if (!string.IsNullOrEmpty(org.Slug))
                throw new BillingException(409, "ADDRESS_SET", "Your website address is already set. Ask Kini EduHub support to change it.");
            var slug = SlugRules.Normalize(rawSlug);
            var problem = SlugRules.Problem(slug);
            if (problem != null) throw BillingException.Invalid("slug", problem);
            if (await SlugRules.IsTakenAsync(_db, slug, null, ct))
                throw new BillingException(409, "SLUG_TAKEN", SlugRules.TakenMessage, new() { ["slug"] = SlugRules.TakenMessage });
            org.Slug = slug;
            _audit?.Add("Organization.WebsiteAddressSet", null, null, $"{org.OrganizationName}: {slug} (user {userId})", "Organization", OrgId.ToString(), actorType: "Organization");
            await _db.SaveChangesAsync(ct);
            return await GetAsync(ct);
        }

        public async Task<OrganizationWebsiteSettingsDto> SaveBannerAsync(IFormFile? file, CancellationToken ct = default)
        {
            if (!await Can(WebsiteTemplateCatalog.CustomizationAdvanced, ct))
                throw new BillingException(403, "FEATURE_NOT_IN_PLAN", "A website banner is included in plans with advanced website customization.");
            if (file == null || file.Length == 0) throw BillingException.Invalid("banner", "Choose a banner image.");
            if (file.Length > BannerMaxBytes) throw BillingException.Invalid("banner", "The banner must be 3 MB or smaller.");

            byte[] bytes;
            await using (var input = file.OpenReadStream())
            using (var buffer = new MemoryStream((int)file.Length))
            {
                await input.CopyToAsync(buffer, ct);
                bytes = buffer.ToArray();
            }
            // Real content decides the type (no SVG: it can carry script).
            var type = PrivateFileStorage.DetectImageType(bytes) ?? throw BillingException.Invalid("banner", "Only PNG, JPG or WebP images are allowed.");

            var row = await RowAsync(create: true, ct);
            Directory.CreateDirectory(BannerFolder);
            var fileName = $"{OrgId}_{Guid.NewGuid():N}{type.Extension}";
            await File.WriteAllBytesAsync(Path.Combine(BannerFolder, fileName), bytes, ct);

            var draft = DraftOf(row);
            draft.BannerUrl = BannerUrlPrefix + fileName;   // the old file stays: the live site may still use it until Publish
            row.DraftJson = draft.ToJson();
            row.UpdatedAt = Now;
            row.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            await _db.SaveChangesAsync(ct);
            return await GetAsync(ct);
        }

        public async Task<OrganizationWebsiteSettingsDto> RemoveBannerAsync(CancellationToken ct = default)
        {
            var row = await RowAsync(create: false, ct) ?? throw BillingException.NotFound("Website");
            var draft = DraftOf(row);
            draft.BannerUrl = null;
            row.DraftJson = draft.ToJson();
            row.UpdatedAt = Now;
            row.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            await _db.SaveChangesAsync(ct);
            return await GetAsync(ct);
        }

        /// <summary>Copies the draft to what visitors see. Needs an address; a site Kini EduHub took offline stays offline.</summary>
        public async Task<OrganizationWebsiteSettingsDto> PublishAsync(int userId, CancellationToken ct = default)
        {
            var org = await OrganizationAsync(ct);
            if (string.IsNullOrEmpty(org.Slug)) throw new BillingException(409, "NO_ADDRESS", "Choose your website address before publishing.");
            var row = await RowAsync(create: true, ct);
            if (row.Status == WebsiteStatus.Offline) throw new BillingException(409, "OFFLINE", "Kini EduHub took this website offline. Contact support to restore it.");

            var draft = DraftOf(row);
            var template = WebsiteTemplateCatalog.Find(draft.Template) ?? WebsiteTemplateCatalog.Default;
            if (!await Can(template.FeatureCode, ct))
                throw new BillingException(409, "TEMPLATE_NOT_IN_PLAN", $"{template.Name} isn't included in your plan. Choose another design.");
            if (!await Can(WebsiteTemplateCatalog.CustomizationAdvanced, ct)) draft.BannerUrl = null;
            if (!await Can(WebsiteTemplateCatalog.CustomizationFull, ct)) { draft.SeoTitle = null; draft.SeoDescription = null; }

            row.TemplateCode = template.Id;
            row.DraftJson = draft.ToJson();
            row.PublishedJson = row.DraftJson;
            row.Status = WebsiteStatus.Published;
            row.PublishedAt = Now;
            row.PublishedBy = userId;
            row.UpdatedAt = Now;
            row.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            _audit?.Add("Organization.WebsitePublished", null, null, $"{org.OrganizationName} (user {userId})", "Organization", OrgId.ToString(), actorType: "Organization");
            await _db.SaveChangesAsync(ct);
            return await GetAsync(ct);
        }

        public async Task<OrganizationWebsiteSettingsDto> UnpublishAsync(int userId, CancellationToken ct = default)
        {
            var row = await RowAsync(create: false, ct) ?? throw BillingException.NotFound("Website");
            if (row.Status != WebsiteStatus.Published) throw new BillingException(409, "NOT_PUBLISHED", "Your website isn't published.");
            row.Status = WebsiteStatus.Draft;
            row.UpdatedAt = Now;
            row.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            _audit?.Add("Organization.WebsiteUnpublished", null, null, $"user {userId}", "Organization", OrgId.ToString(), actorType: "Organization");
            await _db.SaveChangesAsync(ct);
            return await GetAsync(ct);
        }
    }
}
