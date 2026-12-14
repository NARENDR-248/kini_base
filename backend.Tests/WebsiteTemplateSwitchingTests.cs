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
    /// Switching the website design: the design the Website editor lets an institute choose and save is the
    /// one its draft preview and its public site render. Entitlement for both comes from the same evaluator
    /// (Legacy institutes, Super Admin overrides and plan features). Seeded: org 1 "KINI", org 2 "Other".
    /// </summary>
    public class WebsiteTemplateSwitchingTests
    {
        private const int Basic = 801, Enterprise = 803;
        private sealed class Tenant : ITenantContext { public int OrganizationId { get; init; } }

        /// <summary>The editor's entitlements, read with the real evaluator from the same database.</summary>
        private sealed class RealEntitlements : IEntitlementService
        {
            private readonly TestHarness _h;
            public RealEntitlements(TestHarness h) => _h = h;
            public async Task<bool> IsEnabledAsync(int organizationId, string featureCode, CancellationToken ct = default) =>
                (await EntitlementService.EvaluateAsync(_h.FreshContext(), organizationId, DateTime.UtcNow, ct)).IsEnabled(featureCode);
            public Task<OrganizationEntitlements> GetAsync(int organizationId, CancellationToken ct = default) =>
                EntitlementService.EvaluateAsync(_h.FreshContext(), organizationId, DateTime.UtcNow, ct);
            public Task<IReadOnlyList<LimitState>> LimitsAsync(int organizationId, bool withUsage, CancellationToken ct = default) => throw new NotSupportedException();
            public void Invalidate(int organizationId) { }
            public void InvalidateAll() { }
        }

        private static OrganizationWebsiteService Editor(TestHarness h, int orgId) =>
            new(h.FreshContext(), new Tenant { OrganizationId = orgId }, new RealEntitlements(h), new FakeEnvironment(h.Root));

        private static InstituteSiteService Sites(TestHarness h) => new(h.FreshContext());

        private static WebsiteContentInput Input(string template) => new() { Template = template, Tagline = "Job-ready skills", About = "Small batches." };

        /// <summary>Basic includes only Modern Academy; Enterprise includes all four designs.</summary>
        private static void SeedPlans(TestHarness h)
        {
            using var db = h.FreshContext();
            var now = DateTime.UtcNow;
            db.SubscriptionPlans.AddRange(
                new SubscriptionPlan { PlanId = Basic, Code = "B", Name = "Basic", GraceDays = 7, SortOrder = 1, Status = SubscriptionPlanStatus.Active, CreatedAt = now, UpdatedAt = now },
                new SubscriptionPlan { PlanId = Enterprise, Code = "E", Name = "Enterprise", GraceDays = 7, SortOrder = 3, Status = SubscriptionPlanStatus.Active, CreatedAt = now, UpdatedAt = now });
            var features = WebsiteTemplateCatalog.All.Select((t, i) => new PlatformFeature
            {
                FeatureId = 8001 + i, Code = t.FeatureCode, Name = t.Name, Category = FeatureCategory.Website, IsActive = true, CreatedAt = now, UpdatedAt = now,
            }).ToList();
            db.PlatformFeatures.AddRange(features);
            db.PlanFeatures.Add(new PlanFeature { PlanId = Basic, FeatureId = features[0].FeatureId, CreatedAt = now });
            db.PlanFeatures.AddRange(features.Select(f => new PlanFeature { PlanId = Enterprise, FeatureId = f.FeatureId, CreatedAt = now }));
            db.SaveChanges();
        }

        private static void Subscribe(TestHarness h, int orgId, int planId)
        {
            using var db = h.FreshContext();
            db.Subscriptions.Add(new Subscription
            {
                OrganizationId = orgId, PlanId = planId, PlanName = "x", Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow.AddMonths(-1), ExpiryDate = DateTime.UtcNow.AddMonths(1), IsActive = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }

        private static void SetPolicy(TestHarness h, int orgId, OrganizationSubscriptionPolicy policy)
        {
            using var db = h.FreshContext();
            db.Organizations.Single(o => o.OrganizationId == orgId).SubscriptionPolicy = policy;
            db.SaveChanges();
        }

        /// <summary>KINI's real setup: a Legacy institute whose latest subscription row is on Basic.</summary>
        private static async Task<TestHarness> KiniOnLegacyWithBasicRow()
        {
            var h = new TestHarness();
            SeedPlans(h);
            SetPolicy(h, 1, OrganizationSubscriptionPolicy.Legacy);
            Subscribe(h, 1, Basic);
            await Editor(h, 1).SetAddressAsync("kini-academy", userId: 7);
            return h;
        }

        [Fact]
        public async Task Switching_design_saves_previews_and_publishes_the_new_design()
        {
            using var h = await KiniOnLegacyWithBasicRow();

            // 1. Modern Academy, published.
            await Editor(h, 1).SaveDraftAsync(Input("modern-academy"));
            await Editor(h, 1).PublishAsync(7);
            Assert.Equal("modern-academy", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);

            // 2-5. Switch to Tech Academy and save: reopening the page still shows Tech Academy.
            var saved = await Editor(h, 1).SaveDraftAsync(Input("tech-academy"));
            Assert.Equal("tech-academy", saved.Draft.Template);
            Assert.True(saved.HasUnpublishedChanges);
            Assert.Equal("tech-academy", (await Editor(h, 1).GetAsync()).Draft.Template);

            // 6. The draft preview renders Tech Academy; visitors still see the published Modern Academy.
            Assert.Equal("tech-academy", (await Sites(h).GetDraftPreviewAsync(1)).Template);
            Assert.Equal("modern-academy", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);

            // 7-8. Publish: Tech Academy is live.
            var published = await Editor(h, 1).PublishAsync(7);
            Assert.False(published.HasUnpublishedChanges);
            Assert.Equal("tech-academy", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);

            // 9. Premium Education, same steps.
            await Editor(h, 1).SaveDraftAsync(Input("premium-education"));
            Assert.Equal("premium-education", (await Editor(h, 1).GetAsync()).Draft.Template);
            Assert.Equal("premium-education", (await Sites(h).GetDraftPreviewAsync(1)).Template);
            Assert.Equal("tech-academy", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);
            await Editor(h, 1).PublishAsync(7);
            Assert.Equal("premium-education", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);

            var row = await h.FreshContext().OrganizationWebsites.SingleAsync(w => w.OrganizationId == 1);
            Assert.Equal("premium-education", row.TemplateCode);
        }

        [Fact]
        public async Task Another_institutes_website_is_unaffected()
        {
            using var h = await KiniOnLegacyWithBasicRow();
            Subscribe(h, 2, Enterprise);
            await Editor(h, 2).SetAddressAsync("other-academy", userId: 8);
            await Editor(h, 2).SaveDraftAsync(Input("professional-institute"));
            await Editor(h, 2).PublishAsync(8);

            await Editor(h, 1).SaveDraftAsync(Input("tech-academy"));
            await Editor(h, 1).PublishAsync(7);
            await Editor(h, 1).SaveDraftAsync(Input("premium-education"));

            var other = (await Sites(h).GetPublicSiteAsync("other-academy")).Site!;
            Assert.Equal(2, other.OrganizationId);
            Assert.Equal("professional-institute", other.Template);
            Assert.Equal("professional-institute", (await Sites(h).GetDraftPreviewAsync(2)).Template);
            Assert.Equal("professional-institute", (await Editor(h, 2).GetAsync()).Draft.Template);
            Assert.Equal("tech-academy", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);
        }

        [Fact]
        public async Task A_super_admin_override_that_enables_a_design_is_rendered()
        {
            using var h = new TestHarness();
            SeedPlans(h);
            Subscribe(h, 1, Basic);   // Enforced institute on Basic: Modern Academy only
            using (var db = h.FreshContext())
            {
                db.OrganizationFeatureOverrides.Add(new OrganizationFeatureOverride
                {
                    OrganizationId = 1, FeatureId = 8003, Mode = FeatureOverrideMode.Enable, Reason = "Trial", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
                });   // 8003 = tech-academy
                db.SaveChanges();
            }
            await Editor(h, 1).SetAddressAsync("kini-academy", 7);
            await Editor(h, 1).SaveDraftAsync(Input("tech-academy"));
            Assert.Equal("tech-academy", (await Sites(h).GetDraftPreviewAsync(1)).Template);
            await Editor(h, 1).PublishAsync(7);
            Assert.Equal("tech-academy", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);
        }

        [Fact]
        public async Task An_enforced_institute_that_loses_a_design_falls_back_but_keeps_its_choice()
        {
            using var h = new TestHarness();
            SeedPlans(h);
            Subscribe(h, 1, Enterprise);
            await Editor(h, 1).SetAddressAsync("kini-academy", 7);
            await Editor(h, 1).SaveDraftAsync(Input("premium-education"));
            await Editor(h, 1).PublishAsync(7);
            Assert.Equal("premium-education", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);

            Subscribe(h, 1, Basic);   // downgraded
            Assert.Equal("modern-academy", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);
            var admin = await Sites(h).GetAdminAsync(1);
            Assert.Equal("premium-education", admin.TemplateCode);
            Assert.Equal("modern-academy", admin.EffectiveTemplate);

            Subscribe(h, 1, Enterprise);   // upgraded again: the kept choice returns
            Assert.Equal("premium-education", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);
        }

        [Fact]
        public async Task A_failed_publish_keeps_the_previous_published_version()
        {
            using var h = new TestHarness();
            SeedPlans(h);
            Subscribe(h, 1, Enterprise);
            await Editor(h, 1).SetAddressAsync("kini-academy", 7);
            await Editor(h, 1).SaveDraftAsync(Input("tech-academy"));
            await Editor(h, 1).PublishAsync(7);
            await Editor(h, 1).SaveDraftAsync(Input("premium-education"));

            Subscribe(h, 1, Basic);   // premium-education is no longer included
            var refused = await Assert.ThrowsAsync<BillingException>(() => Editor(h, 1).PublishAsync(7));
            Assert.Equal("TEMPLATE_NOT_IN_PLAN", refused.Code);

            var row = await h.FreshContext().OrganizationWebsites.SingleAsync(w => w.OrganizationId == 1);
            Assert.Equal("tech-academy", row.TemplateCode);
            Assert.Contains("\"template\":\"tech-academy\"", row.PublishedJson);
        }
    }
}
