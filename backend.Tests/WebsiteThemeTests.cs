using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Tenancy;
using TalentSphereAPI.Services.Websites;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Branding &amp; Theme: logo-based palette, WCAG AA contrast, font registry, plan limits, draft vs published,
    /// and per-institute isolation (three institutes, each with its own theme; KINI's own site is untouched).
    /// </summary>
    public class WebsiteThemeTests
    {
        private sealed class Tenant : ITenantContext { public int OrganizationId { get; init; } }

        private sealed class Features : IEntitlementService
        {
            private readonly HashSet<string> _on;
            public Features(params string[] on) => _on = new HashSet<string>(on);
            public Task<bool> IsEnabledAsync(int organizationId, string featureCode, CancellationToken ct = default) => Task.FromResult(_on.Contains(featureCode));
            public Task<OrganizationEntitlements> GetAsync(int organizationId, CancellationToken ct = default) => throw new NotSupportedException();
            public Task<IReadOnlyList<LimitState>> LimitsAsync(int organizationId, bool withUsage, CancellationToken ct = default) => throw new NotSupportedException();
            public void Invalidate(int organizationId) { }
            public void InvalidateAll() { }
        }

        private static readonly Features Basic = new();
        private static readonly Features Pro = new(WebsiteTemplateCatalog.CustomizationAdvanced);
        private static readonly Features Enterprise = new(WebsiteTemplateCatalog.CustomizationAdvanced, WebsiteTemplateCatalog.CustomizationFull);

        private static WebsiteThemeService Themes(TestHarness h, int orgId, Features plan) => new(h.FreshContext(), new Tenant { OrganizationId = orgId }, plan);
        private static InstituteSiteService Sites(TestHarness h) => new(h.FreshContext());

        private static WebsiteTheme Logo(string primary, string secondary, string accent, string? combo = "poppins-inter") => new()
        {
            Source = "logo",
            Seeds = new ThemeSeeds { Primary = primary, Secondary = secondary, Accent = accent },
            LogoPalette = new() { primary, secondary, accent },
            Typography = combo == null ? null : new WebsiteTypography { Combo = combo },
        };

        /// <summary>Gives org <paramref name="orgId"/> a live website at <paramref name="slug"/>.</summary>
        private static async Task PublishSiteAsync(TestHarness h, int orgId, string slug)
        {
            var db = h.FreshContext();
            if (!await db.Organizations.AnyAsync(o => o.OrganizationId == orgId))
                db.Organizations.Add(new Organization { OrganizationId = orgId, OrganizationName = $"Institute {orgId}", Email = $"o{orgId}@test", Phone = "3", Industry = "Edu", Country = "IN", Website = "z" });
            await db.SaveChangesAsync();
            (await db.Organizations.SingleAsync(o => o.OrganizationId == orgId)).Slug = slug;
            var row = await db.OrganizationWebsites.FirstOrDefaultAsync(w => w.OrganizationId == orgId);
            if (row == null)
            {
                row = new OrganizationWebsite { OrganizationId = orgId, TemplateCode = "modern-academy", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
                db.OrganizationWebsites.Add(row);
            }
            row.Status = WebsiteStatus.Published;
            row.PublishedJson = "{}";
            await db.SaveChangesAsync();
        }

        // ---------------- Colour engine ----------------

        [Theory]
        [InlineData("#FACC15", "#22C55E", "#0EA5E9")]   // light yellow logo
        [InlineData("#0B1F4D", "#F59E0B", "#FFFFFF")]   // navy + white
        [InlineData("#E11D48", "#E11D48", "#E11D48")]   // single colour
        [InlineData("#FFFFFF", "#F1F5F9", "#E2E8F0")]   // almost white logo
        [InlineData("#000000", "#111111", "#222222")]   // black logo
        public void Derived_palettes_always_meet_WCAG_AA(string p, string s, string a)
        {
            var colors = ThemeColors.Derive(p, s, a);
            Assert.Equal(ThemeTokens.All.Length, colors.Count);
            Assert.All(colors.Values, v => Assert.Matches("^#[0-9A-F]{6}$", v));
            Assert.Empty(ThemeColors.CheckContrast(colors));
        }

        [Fact]
        public void Contrast_matches_the_WCAG_formula_and_hex_is_validated()
        {
            Assert.Equal(21, ThemeColors.Contrast("#000000", "#FFFFFF"), 1);
            Assert.Equal(1, ThemeColors.Contrast("#777777", "#777777"), 3);
            Assert.Equal("#AABBCC", ThemeColors.Normalize("abc"));
            Assert.Null(ThemeColors.Normalize("red"));
            Assert.Null(ThemeColors.Normalize("#12345"));
            Assert.Null(ThemeColors.Normalize("url(javascript:x)"));
        }

        // ---------------- Plan limits ----------------

        [Fact]
        public async Task Basic_gets_the_derived_palette_and_a_standard_font_combination_only()
        {
            using var h = new TestHarness();
            var input = Logo("#1D4ED8", "#0F766E", "#F97316");
            input.Colors = new() { [ThemeTokens.Primary] = "#FF00FF" };                       // ignored on Basic
            input.Typography = new WebsiteTypography { Combo = "manrope-open-sans", BaseSize = 18, HeadingWeight = 800 };
            var saved = await Themes(h, 1, Basic).SaveDraftAsync(new WebsiteThemeInput { Theme = input });

            Assert.Equal("basic", saved.Tier);
            Assert.False(saved.CanEditPalette);
            Assert.Equal(ThemeColors.Derive("#1D4ED8", "#0F766E", "#F97316"), saved.Draft!.Colors);
            Assert.Equal("manrope", saved.Draft.Typography!.HeadingFont);
            Assert.Equal(16, saved.Draft.Typography.BaseSize);                                // sizes stay at the defaults
            Assert.Equal(700, saved.Draft.Typography.HeadingWeight);
            Assert.Empty(saved.Registry.Presets);

            var badCombo = Logo("#1D4ED8", "#0F766E", "#F97316");
            badCombo.Typography = new WebsiteTypography { HeadingFont = "montserrat", BodyFont = "lato" };
            var e = await Assert.ThrowsAsync<BillingException>(() => Themes(h, 1, Basic).SaveDraftAsync(new WebsiteThemeInput { Theme = badCombo }));
            Assert.Contains("typography.combo", e.Errors!.Keys);

            var notFromLogo = Logo("#1D4ED8", "#0F766E", "#F97316");
            notFromLogo.Seeds.Accent = "#123456";
            e = await Assert.ThrowsAsync<BillingException>(() => Themes(h, 1, Basic).SaveDraftAsync(new WebsiteThemeInput { Theme = notFromLogo }));
            Assert.Contains("seeds.accent", e.Errors!.Keys);
        }

        [Fact]
        public async Task Professional_edits_every_token_and_typography_but_contrast_is_enforced()
        {
            using var h = new TestHarness();
            var input = Logo("#1D4ED8", "#0F766E", "#F97316");
            input.Source = "manual";
            input.Colors = new() { [ThemeTokens.ButtonBackground] = "#7C3AED", [ThemeTokens.ButtonText] = "#FFFFFF", [ThemeTokens.ButtonHover] = "#6D28D9" };
            input.Typography = new WebsiteTypography { HeadingFont = "plus-jakarta-sans", BodyFont = "lato", HeadingWeight = 800, BodyWeight = 300, BaseSize = 17, Scale = 1.2, LineHeight = 1.7, LetterSpacing = -0.01 };
            var saved = await Themes(h, 1, Pro).SaveDraftAsync(new WebsiteThemeInput { Theme = input });
            Assert.Equal("professional", saved.Tier);
            Assert.Equal("#7C3AED", saved.Draft!.Colors[ThemeTokens.ButtonBackground]);
            Assert.Equal("plus-jakarta-sans", saved.Draft.Typography!.HeadingFont);
            Assert.Equal(17, saved.Draft.Typography.BaseSize);

            var unreadable = Logo("#1D4ED8", "#0F766E", "#F97316");
            unreadable.Colors = new() { [ThemeTokens.ButtonBackground] = "#FDE68A", [ThemeTokens.ButtonText] = "#FFFFFF" };
            var e = await Assert.ThrowsAsync<BillingException>(() => Themes(h, 1, Pro).SaveDraftAsync(new WebsiteThemeInput { Theme = unreadable }));
            Assert.Contains("colors.buttonText", e.Errors!.Keys);

            var badFont = Logo("#1D4ED8", "#0F766E", "#F97316");
            badFont.Typography = new WebsiteTypography { HeadingFont = "comic-sans", BodyFont = "inter" };
            e = await Assert.ThrowsAsync<BillingException>(() => Themes(h, 1, Pro).SaveDraftAsync(new WebsiteThemeInput { Theme = badFont }));
            Assert.Contains("typography.headingFont", e.Errors!.Keys);

            var badHex = Logo("#1D4ED8", "#0F766E", "#F97316");
            badHex.Colors = new() { [ThemeTokens.Border] = "blue;}" };
            e = await Assert.ThrowsAsync<BillingException>(() => Themes(h, 1, Pro).SaveDraftAsync(new WebsiteThemeInput { Theme = badHex }));
            Assert.Contains("colors.border", e.Errors!.Keys);

            var preset = Logo("#1D4ED8", "#0F766E", "#F97316");
            preset.Preset = "ocean";
            e = await Assert.ThrowsAsync<BillingException>(() => Themes(h, 1, Pro).SaveDraftAsync(new WebsiteThemeInput { Theme = preset }));
            Assert.Contains("preset", e.Errors!.Keys);
        }

        [Fact]
        public async Task Enterprise_can_use_presets_and_corner_radius()
        {
            using var h = new TestHarness();
            var p = ThemeRegistry.Preset("forest")!;
            var input = Logo(p.Primary, p.Secondary, p.Accent);
            input.Source = "preset";
            input.Preset = "forest";
            input.Radius = 4;
            var saved = await Themes(h, 1, Enterprise).SaveDraftAsync(new WebsiteThemeInput { Theme = input });
            Assert.Equal("enterprise", saved.Tier);
            Assert.Equal("forest", saved.Draft!.Preset);
            Assert.Equal(4, saved.Draft.Radius);
            Assert.NotEmpty(saved.Registry.Presets);

            input.Radius = 40;
            await Assert.ThrowsAsync<BillingException>(() => Themes(h, 1, Enterprise).SaveDraftAsync(new WebsiteThemeInput { Theme = input }));
        }

        [Fact]
        public async Task A_downgraded_plan_publishes_only_what_it_allows()
        {
            using var h = new TestHarness();
            var input = Logo("#1D4ED8", "#0F766E", "#F97316");
            input.Colors = new() { [ThemeTokens.ButtonBackground] = "#7C3AED", [ThemeTokens.ButtonText] = "#FFFFFF", [ThemeTokens.ButtonHover] = "#6D28D9" };
            input.Typography = new WebsiteTypography { Combo = "dm-sans-inter", HeadingFont = "dm-sans", BodyFont = "inter", BaseSize = 18 };
            await Themes(h, 1, Pro).SaveDraftAsync(new WebsiteThemeInput { Theme = input });

            var published = await Themes(h, 1, Basic).PublishAsync(9, null);
            Assert.Equal(ThemeColors.Derive("#1D4ED8", "#0F766E", "#F97316"), published.Published!.Colors);
            Assert.Equal(16, published.Published.Typography!.BaseSize);
        }

        // ---------------- Draft vs published, isolation ----------------

        [Fact]
        public async Task Three_institutes_keep_separate_themes_and_drafts_never_reach_visitors()
        {
            using var h = new TestHarness();
            await PublishSiteAsync(h, 2, "alpha-institute");
            await PublishSiteAsync(h, 3, "beta-institute");
            await PublishSiteAsync(h, 4, "gamma-institute");

            await Themes(h, 2, Basic).SaveDraftAsync(new WebsiteThemeInput { Theme = Logo("#1D4ED8", "#0F766E", "#F97316") });
            await Themes(h, 3, Pro).SaveDraftAsync(new WebsiteThemeInput { Theme = Logo("#B91C1C", "#7F1D1D", "#FBBF24", "manrope-open-sans") });
            await Themes(h, 4, Enterprise).SaveDraftAsync(new WebsiteThemeInput { Theme = Logo("#15803D", "#14532D", "#A3E635", "dm-sans-inter") });

            // Saved but not published: visitors still see each template's own look.
            foreach (var slug in new[] { "alpha-institute", "beta-institute", "gamma-institute" })
                Assert.Null((await Sites(h).GetPublicSiteAsync(slug)).Site!.Theme);
            Assert.NotNull((await Sites(h).GetDraftPreviewAsync(2)).Theme);                    // the admin's preview shows the draft

            await Themes(h, 2, Basic).PublishAsync(1, null);
            await Themes(h, 3, Pro).PublishAsync(1, null);
            var alpha = (await Sites(h).GetPublicSiteAsync("alpha-institute")).Site!.Theme!;
            var beta = (await Sites(h).GetPublicSiteAsync("beta-institute")).Site!.Theme!;
            Assert.Equal(ThemeColors.Derive("#1D4ED8", "#0F766E", "#F97316")[ThemeTokens.Primary], alpha.Colors[ThemeTokens.Primary]);
            Assert.NotEqual(alpha.Colors[ThemeTokens.Primary], beta.Colors[ThemeTokens.Primary]);
            Assert.Equal("manrope", beta.Typography!.HeadingFont);
            Assert.Null((await Sites(h).GetPublicSiteAsync("gamma-institute")).Site!.Theme);   // gamma never published

            // A new draft for alpha leaves its published theme alone.
            await Themes(h, 2, Basic).SaveDraftAsync(new WebsiteThemeInput { Theme = Logo("#9333EA", "#581C87", "#F472B6") });
            Assert.Equal(alpha.Colors[ThemeTokens.Primary], (await Sites(h).GetPublicSiteAsync("alpha-institute")).Site!.Theme!.Colors[ThemeTokens.Primary]);
            var settings = await Themes(h, 2, Basic).GetAsync();
            Assert.True(settings.HasUnpublishedChanges);

            // Each tenant reads only its own theme.
            Assert.Equal("manrope", (await Themes(h, 3, Pro).GetAsync()).Published!.Typography!.HeadingFont);
            Assert.Null((await Themes(h, 4, Enterprise).GetAsync()).Published);

            // KINI (org 1, its own site at "/") has no theme row at all.
            Assert.Null((await h.FreshContext().OrganizationWebsites.AsNoTracking().FirstOrDefaultAsync(w => w.OrganizationId == 1))?.ThemePublishedJson);
        }

        [Fact]
        public async Task Restore_default_then_publish_returns_the_site_to_its_template_look()
        {
            using var h = new TestHarness();
            await PublishSiteAsync(h, 2, "alpha-institute");
            await Themes(h, 2, Basic).SaveDraftAsync(new WebsiteThemeInput { Theme = Logo("#1D4ED8", "#0F766E", "#F97316") });
            await Themes(h, 2, Basic).PublishAsync(1, null);
            Assert.NotNull((await Sites(h).GetPublicSiteAsync("alpha-institute")).Site!.Theme);

            var restored = await Themes(h, 2, Basic).RestoreDefaultAsync(null);
            Assert.True(restored.Draft!.IsDefault);
            Assert.NotNull((await Sites(h).GetPublicSiteAsync("alpha-institute")).Site!.Theme);   // still published until Publish
            await Themes(h, 2, Basic).PublishAsync(1, null);
            Assert.Null((await Sites(h).GetPublicSiteAsync("alpha-institute")).Site!.Theme);
        }

        [Fact]
        public async Task A_stale_version_is_refused_and_publishing_needs_a_draft()
        {
            using var h = new TestHarness();
            var none = await Assert.ThrowsAsync<BillingException>(() => Themes(h, 2, Basic).PublishAsync(1, null));
            Assert.Equal("NOTHING_TO_PUBLISH", none.Code);

            var first = await Themes(h, 2, Basic).SaveDraftAsync(new WebsiteThemeInput { Theme = Logo("#1D4ED8", "#0F766E", "#F97316") });
            await Themes(h, 2, Basic).SaveDraftAsync(new WebsiteThemeInput { Theme = Logo("#B91C1C", "#7F1D1D", "#FBBF24"), Version = first.Version });
            var stale = await Assert.ThrowsAsync<BillingException>(() =>
                Themes(h, 2, Basic).SaveDraftAsync(new WebsiteThemeInput { Theme = Logo("#15803D", "#14532D", "#A3E635"), Version = first.Version }));
            Assert.Equal(409, stale.StatusCode);
        }

        [Fact]
        public async Task Without_an_institute_in_the_token_nothing_is_read_or_written()
        {
            using var h = new TestHarness();
            await Assert.ThrowsAsync<BillingException>(() => Themes(h, 0, Pro).GetAsync());
            await Assert.ThrowsAsync<BillingException>(() => Themes(h, 0, Pro).SaveDraftAsync(new WebsiteThemeInput { Theme = Logo("#1D4ED8", "#0F766E", "#F97316") }));
        }
    }
}
