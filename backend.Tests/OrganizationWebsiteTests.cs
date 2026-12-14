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
    /// Phase 6C: an Institute Admin's website settings. The institute is the signed-in one (tenant), plan
    /// features decide designs, banner and SEO; edits change the draft only until Publish.
    /// Seeded (TestHarness): org 1 with public course 10 and open batch 100; org 2 with public course 20.
    /// </summary>
    public class OrganizationWebsiteTests
    {
        private sealed class Tenant : ITenantContext { public int OrganizationId { get; init; } }

        /// <summary>Entitlements as a plain set of feature codes (the real evaluator is tested elsewhere).</summary>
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

        private const string Modern = WebsiteTemplateCatalog.FeaturePrefix + "modern-academy";
        private const string Tech = WebsiteTemplateCatalog.FeaturePrefix + "tech-academy";
        private static readonly Features BasicPlan = new(Modern);
        private static readonly Features ProPlan = new(Modern, Tech, WebsiteTemplateCatalog.CustomizationAdvanced);
        private static readonly Features FullPlan = new(Modern, Tech, WebsiteTemplateCatalog.CustomizationAdvanced, WebsiteTemplateCatalog.CustomizationFull);

        private static OrganizationWebsiteService Website(TestHarness h, int orgId = 1, Features? features = null) =>
            new(h.FreshContext(), new Tenant { OrganizationId = orgId }, features ?? BasicPlan, new FakeEnvironment(h.Root));

        private static InstituteSiteService Sites(TestHarness h) => new(h.FreshContext());

        private static WebsiteContentInput Input(string template = "modern-academy", string? tagline = "Learn React properly", string? about = "Small batches in Mysuru.") =>
            new() { Template = template, Tagline = tagline, About = about };

        [Fact]
        public async Task Edits_stay_in_the_draft_until_published()
        {
            using var h = new TestHarness();
            await Website(h).SaveDraftAsync(Input());
            await Website(h).SetAddressAsync("kini-academy", userId: 7);
            Assert.Equal(PublicSiteOutcome.NotFound, (await Sites(h).GetPublicSiteAsync("kini-academy")).Outcome);   // not published

            var published = await Website(h).PublishAsync(userId: 7);
            Assert.True(published.Live);
            var site = (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!;
            Assert.Equal("Learn React properly", site.Tagline);

            var edited = await Website(h).SaveDraftAsync(Input(tagline: "New tagline"));
            Assert.True(edited.HasUnpublishedChanges);
            Assert.Equal("Learn React properly", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Tagline);   // visitors still see the old one
            Assert.Equal("New tagline", (await Sites(h).GetDraftPreviewAsync(1)).Tagline);                              // the admin's preview shows the draft

            await Website(h).PublishAsync(userId: 7);
            Assert.Equal("New tagline", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Tagline);
            var row = await h.FreshContext().OrganizationWebsites.SingleAsync(w => w.OrganizationId == 1);
            Assert.Equal(7, row.PublishedBy);
        }

        [Fact]
        public async Task Publishing_needs_an_address_and_a_site_taken_offline_stays_offline()
        {
            using var h = new TestHarness();
            await Website(h).SaveDraftAsync(Input());
            var noAddress = await Assert.ThrowsAsync<BillingException>(() => Website(h).PublishAsync(1));
            Assert.Equal("NO_ADDRESS", noAddress.Code);

            await Website(h).SetAddressAsync("kini-academy", 1);
            await Website(h).PublishAsync(1);
            await Sites(h).SetOfflineAsync(1, true, "Reported", superAdminId: 1);
            var offline = await Assert.ThrowsAsync<BillingException>(() => Website(h).PublishAsync(1));
            Assert.Equal("OFFLINE", offline.Code);
        }

        [Fact]
        public async Task Unpublishing_hides_the_site()
        {
            using var h = new TestHarness();
            await Website(h).SetAddressAsync("kini-academy", 1);
            await Website(h).SaveDraftAsync(Input());
            await Website(h).PublishAsync(1);
            await Website(h).UnpublishAsync(1);
            Assert.Equal(PublicSiteOutcome.NotFound, (await Sites(h).GetPublicSiteAsync("kini-academy")).Outcome);
        }

        [Fact]
        public async Task A_design_the_plan_does_not_include_is_refused()
        {
            using var h = new TestHarness();
            var e = await Assert.ThrowsAsync<BillingException>(() => Website(h, features: BasicPlan).SaveDraftAsync(Input("tech-academy")));
            Assert.True(e.Errors!.ContainsKey("template"));

            var saved = await Website(h, features: ProPlan).SaveDraftAsync(Input("tech-academy"));
            Assert.Equal("tech-academy", saved.Draft.Template);
            Assert.Contains(saved.Templates, t => t.Id == "tech-academy" && t.Available);
            Assert.Contains(saved.Templates, t => t.Id == "premium-education" && !t.Available);
        }

        [Fact]
        public async Task Search_settings_need_full_customization()
        {
            using var h = new TestHarness();
            var input = Input();
            input.SeoTitle = "React courses in Mysuru";
            var e = await Assert.ThrowsAsync<BillingException>(() => Website(h, features: ProPlan).SaveDraftAsync(input));
            Assert.True(e.Errors!.ContainsKey("seoTitle"));

            var saved = await Website(h, features: FullPlan).SaveDraftAsync(input);
            Assert.Equal("React courses in Mysuru", saved.Draft.SeoTitle);
        }

        [Fact]
        public async Task A_banner_needs_advanced_customization_and_a_real_image()
        {
            using var h = new TestHarness();
            var denied = await Assert.ThrowsAsync<BillingException>(() => Website(h, features: BasicPlan).SaveBannerAsync(TestHarness.Png()));
            Assert.Equal(403, denied.StatusCode);

            var fake = await Assert.ThrowsAsync<BillingException>(() => Website(h, features: ProPlan).SaveBannerAsync(TestHarness.TextAsPng()));
            Assert.True(fake.Errors!.ContainsKey("banner"));

            var saved = await Website(h, features: ProPlan).SaveBannerAsync(TestHarness.Png());
            Assert.StartsWith("/uploads/website-banners/1_", saved.Draft.BannerUrl);
            Assert.True(File.Exists(Path.Combine(h.Root, "wwwroot", "uploads", "website-banners", Path.GetFileName(saved.Draft.BannerUrl!))));
        }

        [Fact]
        public async Task The_address_is_set_once_and_must_be_free_and_valid()
        {
            using var h = new TestHarness();
            await Website(h, orgId: 2).SetAddressAsync("other-academy", 1);
            var taken = await Assert.ThrowsAsync<BillingException>(() => Website(h).SetAddressAsync("other-academy", 1));
            Assert.Equal("SLUG_TAKEN", taken.Code);
            var reserved = await Assert.ThrowsAsync<BillingException>(() => Website(h).SetAddressAsync("admin", 1));
            Assert.Equal(400, reserved.StatusCode);

            await Website(h).SetAddressAsync("kini-academy", 1);
            var again = await Assert.ThrowsAsync<BillingException>(() => Website(h).SetAddressAsync("kini-new", 1));
            Assert.Equal("ADDRESS_SET", again.Code);   // later changes go through Kini EduHub (decision D3)
        }

        [Fact]
        public async Task Hidden_contact_details_and_batches_are_not_sent_to_visitors()
        {
            using var h = new TestHarness();
            await Website(h).SetAddressAsync("kini-academy", 1);
            var input = Input();
            input.ShowPhone = false;
            input.ShowEmail = false;
            input.ShowBatches = false;
            await Website(h).SaveDraftAsync(input);
            await Website(h).PublishAsync(1);

            var site = (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!;
            Assert.Null(site.Phone);
            Assert.Null(site.Email);
            Assert.Empty(site.Batches);
            Assert.Equal(new[] { 10 }, site.Courses.Select(c => c.Id).ToArray());
        }

        [Fact]
        public async Task Each_institute_edits_and_previews_only_its_own_website()
        {
            using var h = new TestHarness();
            await Website(h, orgId: 2).SaveDraftAsync(Input(tagline: "Other's tagline"));
            Assert.False(await h.FreshContext().OrganizationWebsites.AnyAsync(w => w.OrganizationId == 1));
            var preview = await Sites(h).GetDraftPreviewAsync(2);
            Assert.Equal("Other's tagline", preview.Tagline);
            Assert.Equal(new[] { 20 }, preview.Courses.Select(c => c.Id).ToArray());
        }

        [Fact]
        public async Task A_stale_edit_is_refused()
        {
            using var h = new TestHarness();
            var first = await Website(h).SaveDraftAsync(Input());
            await Website(h).SaveDraftAsync(new WebsiteContentInput { Template = "modern-academy", Tagline = "Second", ConcurrencyStamp = first.ConcurrencyStamp });
            var stale = await Assert.ThrowsAsync<BillingException>(() =>
                Website(h).SaveDraftAsync(new WebsiteContentInput { Template = "modern-academy", Tagline = "Third", ConcurrencyStamp = first.ConcurrencyStamp }));
            Assert.Equal(409, stale.StatusCode);
        }

        [Fact]
        public async Task Text_longer_than_allowed_is_refused()
        {
            using var h = new TestHarness();
            var e = await Assert.ThrowsAsync<BillingException>(() => Website(h).SaveDraftAsync(Input(tagline: new string('x', 121))));
            Assert.True(e.Errors!.ContainsKey("tagline"));
        }
    }
}
