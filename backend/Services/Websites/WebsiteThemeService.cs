using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Tenancy;

namespace TalentSphereAPI.Services.Websites
{
    public class WebsiteThemeInput
    {
        public WebsiteTheme? Theme { get; set; }
        /// <summary>The version read with the settings; a stale one is refused (two people editing).</summary>
        public string? Version { get; set; }
    }

    public class WebsiteThemeRegistryDto
    {
        public IReadOnlyList<ThemeFont> HeadingFonts { get; set; } = ThemeRegistry.HeadingFonts;
        public IReadOnlyList<ThemeFont> BodyFonts { get; set; } = ThemeRegistry.BodyFonts;
        public IReadOnlyList<ThemeFontCombo> Combos { get; set; } = ThemeRegistry.Combos;
        /// <summary>Empty unless the plan includes presets.</summary>
        public IReadOnlyList<ThemePreset> Presets { get; set; } = Array.Empty<ThemePreset>();
        public IReadOnlyList<double> Scales { get; set; } = ThemeRegistry.Scales;
        public IReadOnlyList<string> Tokens { get; set; } = ThemeTokens.All;
    }

    public class WebsiteThemeSettingsDto
    {
        /// <summary>The theme being edited (or the published one when there is no draft); NULL = template look.</summary>
        public WebsiteTheme? Draft { get; set; }
        public WebsiteTheme? Published { get; set; }
        public bool HasUnpublishedChanges { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? PublishedAt { get; set; }
        public string Version { get; set; } = "0";
        public string Template { get; set; } = WebsiteTemplateCatalog.Default.Id;
        public string? LogoUrl { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string WebsiteStatus { get; set; } = "Draft";
        public string? Slug { get; set; }
        public string Tier { get; set; } = "basic";
        public bool CanEditPalette { get; set; }
        public bool CanEditTypography { get; set; }
        public bool CanUsePresets { get; set; }
        public bool CanUseExtendedControls { get; set; }
        public WebsiteThemeRegistryDto Registry { get; set; } = new();
    }

    /// <summary>
    /// Branding &amp; Theme for the signed-in Institute Admin. The institute always comes from the token (tenant
    /// context), never from the request, so one institute can never read or change another's theme. Saving
    /// changes only the theme draft; "Publish Theme" makes it what visitors see.
    /// </summary>
    public class WebsiteThemeService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly IEntitlementService _entitlements;
        private readonly IPlatformAuditLogger? _audit;
        private readonly TimeProvider _clock;

        public WebsiteThemeService(ApplicationDbContext db, ITenantContext tenant, IEntitlementService entitlements,
            IPlatformAuditLogger? audit = null, TimeProvider? clock = null)
        {
            _db = db;
            _tenant = tenant;
            _entitlements = entitlements;
            _audit = audit;
            _clock = clock ?? TimeProvider.System;
        }

        private int OrgId => _tenant.OrganizationId;
        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        public async Task<ThemeCapabilities> CapabilitiesAsync(CancellationToken ct = default) => ThemeCapabilities.From(
            await _entitlements.IsEnabledAsync(OrgId, WebsiteTemplateCatalog.CustomizationAdvanced, ct),
            await _entitlements.IsEnabledAsync(OrgId, WebsiteTemplateCatalog.CustomizationFull, ct));

        private async Task<OrganizationWebsite> RowAsync(CancellationToken ct)
        {
            if (OrgId <= 0) throw new BillingException(403, "FORBIDDEN", "Sign in as an institute admin.");
            var row = await _db.OrganizationWebsites.FirstOrDefaultAsync(w => w.OrganizationId == OrgId, ct);
            if (row != null) return row;
            row = new OrganizationWebsite
            {
                OrganizationId = OrgId,
                TemplateCode = WebsiteTemplateCatalog.Default.Id,
                Status = Models.WebsiteStatus.Draft,
                CreatedAt = Now,
                UpdatedAt = Now,
            };
            _db.OrganizationWebsites.Add(row);
            return row;
        }

        private static string VersionOf(OrganizationWebsite? row) => row?.ThemeUpdatedAt?.Ticks.ToString() ?? "0";

        public async Task<WebsiteThemeSettingsDto> GetAsync(CancellationToken ct = default)
        {
            if (OrgId <= 0) throw new BillingException(403, "FORBIDDEN", "Sign in as an institute admin.");
            var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.OrganizationId == OrgId, ct)
                ?? throw BillingException.NotFound("Organization");
            var row = await _db.OrganizationWebsites.AsNoTracking().FirstOrDefaultAsync(w => w.OrganizationId == OrgId, ct);
            var caps = await CapabilitiesAsync(ct);
            var published = WebsiteTheme.Parse(row?.ThemePublishedJson);
            var draft = WebsiteTheme.Parse(row?.ThemeDraftJson) ?? published;
            var content = WebsiteContent.Parse(row?.DraftJson ?? row?.PublishedJson);
            return new WebsiteThemeSettingsDto
            {
                Draft = draft,
                Published = published,
                HasUnpublishedChanges = row?.ThemeDraftJson != null && row.ThemeDraftJson != row.ThemePublishedJson,
                UpdatedAt = row?.ThemeUpdatedAt,
                PublishedAt = row?.ThemePublishedAt,
                Version = VersionOf(row),
                Template = content.Template ?? row?.TemplateCode ?? WebsiteTemplateCatalog.Default.Id,
                LogoUrl = org.LogoUrl,
                OrganizationName = org.OrganizationName,
                WebsiteStatus = (row?.Status ?? Models.WebsiteStatus.Draft).ToString(),
                Slug = org.Slug,
                Tier = caps.Tier,
                CanEditPalette = caps.AdvancedPalette,
                CanEditTypography = caps.FullTypography,
                CanUsePresets = caps.Presets,
                CanUseExtendedControls = caps.ExtendedControls,
                Registry = new WebsiteThemeRegistryDto { Presets = caps.Presets ? ThemeRegistry.Presets : Array.Empty<ThemePreset>() },
            };
        }

        private void CheckVersion(OrganizationWebsite row, string? version)
        {
            if (row.Id != 0 && version != null && version != VersionOf(row))
                throw new BillingException(409, "CONCURRENCY_CONFLICT", "Someone else changed the theme. Reload to see the latest version.");
        }

        /// <summary>Saves the theme draft (validated and reduced to what the plan allows). Visitors see no change.</summary>
        public async Task<WebsiteThemeSettingsDto> SaveDraftAsync(WebsiteThemeInput input, CancellationToken ct = default)
        {
            var theme = ThemeRules.Normalize(input?.Theme, await CapabilitiesAsync(ct));
            var row = await RowAsync(ct);
            CheckVersion(row, input?.Version);
            row.ThemeDraftJson = theme.ToJson();
            row.ThemeUpdatedAt = Now;
            await _db.SaveChangesAsync(ct);
            return await GetAsync(ct);
        }

        /// <summary>"Restore Default Theme": the draft goes back to the template's own look (publish to apply).</summary>
        public Task<WebsiteThemeSettingsDto> RestoreDefaultAsync(string? version, CancellationToken ct = default) =>
            SaveDraftAsync(new WebsiteThemeInput { Theme = WebsiteTheme.Default(), Version = version }, ct);

        /// <summary>Copies the theme draft to the published theme, checked again against the current plan.</summary>
        public async Task<WebsiteThemeSettingsDto> PublishAsync(int userId, string? version, CancellationToken ct = default)
        {
            var row = await RowAsync(ct);
            CheckVersion(row, version);
            var draft = WebsiteTheme.Parse(row.ThemeDraftJson);
            if (draft == null) throw new BillingException(400, "NOTHING_TO_PUBLISH", "Save a theme draft first.");
            var theme = ThemeRules.Normalize(draft, await CapabilitiesAsync(ct));   // a downgraded plan publishes only what it allows
            var json = theme.ToJson();
            row.ThemeDraftJson = json;
            row.ThemePublishedJson = json;
            row.ThemePublishedAt = Now;
            row.ThemePublishedBy = userId;
            row.ThemeUpdatedAt = Now;
            _audit?.Add("Organization.WebsiteThemePublished", null, null, $"{(theme.IsDefault ? "default" : theme.Source)} theme (user {userId})", "Organization", OrgId.ToString(), actorType: "Organization");
            await _db.SaveChangesAsync(ct);
            return await GetAsync(ct);
        }
    }
}
