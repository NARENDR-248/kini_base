using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Tenancy;
using TalentSphereAPI.Services.Websites;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Phase 6B: the website design chosen at registration. Which plan may use which design comes only from
    /// PlanFeatures (seeded like migration M2: Basic = Modern Academy; Professional adds Professional
    /// Institute and Tech Academy; Enterprise has all four). The server refuses anything else.
    /// </summary>
    public class WebsiteTemplateTests
    {
        private const int Basic = 901, Professional = 902, Enterprise = 903;

        private static void SeedPlansAndTemplates(TestHarness h)
        {
            using var db = h.FreshContext();
            var now = DateTime.UtcNow;
            db.SubscriptionPlans.AddRange(
                new SubscriptionPlan { PlanId = Basic, Code = "BASIC-T", Name = "Basic", MonthlyPrice = 1999, AnnualPrice = 19990, SortOrder = 1, Status = SubscriptionPlanStatus.Active, CreatedAt = now, UpdatedAt = now },
                new SubscriptionPlan { PlanId = Professional, Code = "PRO-T", Name = "Professional", MonthlyPrice = 4999, AnnualPrice = 49990, SortOrder = 2, Status = SubscriptionPlanStatus.Active, CreatedAt = now, UpdatedAt = now },
                new SubscriptionPlan { PlanId = Enterprise, Code = "ENT-T", Name = "Enterprise", MonthlyPrice = 9999, AnnualPrice = 99990, SortOrder = 3, Status = SubscriptionPlanStatus.Active, CreatedAt = now, UpdatedAt = now });
            var features = WebsiteTemplateCatalog.All.Select((t, i) => new PlatformFeature
            {
                FeatureId = 9001 + i, Code = t.FeatureCode, Name = t.Name, Category = FeatureCategory.Website, IsActive = true, SortOrder = 46 + i, CreatedAt = now, UpdatedAt = now,
            }).ToList();
            db.PlatformFeatures.AddRange(features);
            void Tick(int planId, params string[] ids) =>
                db.PlanFeatures.AddRange(ids.Select(id => new PlanFeature { PlanId = planId, FeatureId = features.Single(f => f.Code == WebsiteTemplateCatalog.FeaturePrefix + id).FeatureId, CreatedAt = now }));
            Tick(Basic, "modern-academy");
            Tick(Professional, "modern-academy", "professional-institute", "tech-academy");
            Tick(Enterprise, "modern-academy", "professional-institute", "tech-academy", "premium-education");
            db.SaveChanges();
        }

        private static WebsiteTemplateService Templates(TestHarness h) => new(h.FreshContext());

        private static OrganizationLifecycleService Lifecycle(TestHarness h)
        {
            var services = new ServiceCollection();
            services.AddScoped(_ => h.FreshContext());
            var guard = new OrganizationAccessGuard(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
                new MemoryCache(new MemoryCacheOptions()));
            var email = new Mock<IEmailService>();
            email.Setup(e => e.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).Returns(Task.CompletedTask);
            var db = h.FreshContext();
            return new OrganizationLifecycleService(db, email.Object, new PlatformAuditLogger(db, new HttpContextAccessor()), guard,
                Microsoft.Extensions.Options.Options.Create(new PublicEnrollmentOptions { FrontendBaseUrl = "https://app.test" }),
                NullLogger<OrganizationLifecycleService>.Instance);
        }

        private static PublicCheckoutDto Application(string email = "owner@website.test") => new()
        {
            OrganizationName = "Website Test Academy", OwnerName = "Asha Rao", Email = email, Phone = "9876543210", City = "Mysuru",
        };

        [Fact]
        public async Task Basic_offers_only_the_default_design_and_says_which_plan_unlocks_the_rest()
        {
            using var h = new TestHarness();
            SeedPlansAndTemplates(h);

            var list = await Templates(h).ListForPlanAsync(Basic);
            Assert.Equal("modern-academy", list.DefaultTemplate);
            Assert.Equal(new[] { "modern-academy" }, list.Templates.Where(t => t.Available).Select(t => t.Id).ToArray());
            Assert.Equal("Professional", list.Templates.Single(t => t.Id == "tech-academy").AvailableOn);
            Assert.Equal("Enterprise", list.Templates.Single(t => t.Id == "premium-education").AvailableOn);

            var enterprise = await Templates(h).ListForPlanAsync(Enterprise);
            Assert.All(enterprise.Templates, t => Assert.True(t.Available));
        }

        [Fact]
        public async Task Super_Admin_tick_changes_and_switched_off_features_take_effect()
        {
            using var h = new TestHarness();
            SeedPlansAndTemplates(h);
            using (var db = h.FreshContext())
            {
                // Super Admin gives Basic the Premium design ...
                var premium = await db.PlatformFeatures.SingleAsync(f => f.Code == WebsiteTemplateCatalog.FeaturePrefix + "premium-education");
                db.PlanFeatures.Add(new PlanFeature { PlanId = Basic, FeatureId = premium.FeatureId, CreatedAt = DateTime.UtcNow });
                // ... and switches Tech Academy off for everyone.
                (await db.PlatformFeatures.SingleAsync(f => f.Code == WebsiteTemplateCatalog.FeaturePrefix + "tech-academy")).IsActive = false;
                await db.SaveChangesAsync();
            }

            var basic = await Templates(h).ListForPlanAsync(Basic);
            Assert.True(basic.Templates.Single(t => t.Id == "premium-education").Available);
            var pro = await Templates(h).ListForPlanAsync(Professional);
            Assert.False(pro.Templates.Single(t => t.Id == "tech-academy").Available);
            Assert.Null(pro.Templates.Single(t => t.Id == "tech-academy").AvailableOn);   // no plan has it now
            await Assert.ThrowsAsync<BillingException>(() => Templates(h).ResolveForPlanAsync(Professional, "tech-academy"));
        }

        [Theory]
        [InlineData(Basic, "premium-education")]   // not in the plan
        [InlineData(Basic, "tech-academy")]
        [InlineData(Professional, "premium-education")]
        [InlineData(Basic, "kini-homepage")]       // not a design that exists
        [InlineData(Basic, "")]                    // nothing chosen
        [InlineData(Basic, null)]
        public async Task A_design_the_plan_does_not_include_is_refused_on_the_server(int planId, string? template)
        {
            using var h = new TestHarness();
            SeedPlansAndTemplates(h);
            var e = await Assert.ThrowsAsync<BillingException>(() => Templates(h).ResolveForPlanAsync(planId, template));
            Assert.Equal(400, e.StatusCode);
            Assert.True(e.Errors!.ContainsKey("websiteTemplate"));
        }

        [Fact]
        public async Task Allowed_designs_resolve_to_their_id_and_an_inactive_plan_is_refused()
        {
            using var h = new TestHarness();
            SeedPlansAndTemplates(h);
            Assert.Equal("tech-academy", await Templates(h).ResolveForPlanAsync(Professional, " Tech-Academy "));
            Assert.Equal("premium-education", await Templates(h).ResolveForPlanAsync(Enterprise, "premium-education"));

            using (var db = h.FreshContext())
            {
                (await db.SubscriptionPlans.SingleAsync(p => p.PlanId == Professional)).Status = SubscriptionPlanStatus.Inactive;
                await db.SaveChangesAsync();
            }
            var e = await Assert.ThrowsAsync<BillingException>(() => Templates(h).ResolveForPlanAsync(Professional, "modern-academy"));
            Assert.True(e.Errors!.ContainsKey("planId"));
        }

        [Fact]
        public async Task Registration_saves_the_checked_design_as_a_Draft_website_with_the_institute()
        {
            using var h = new TestHarness();
            SeedPlansAndTemplates(h);
            var dto = Application();
            dto.ResolvedWebsiteTemplate = await Templates(h).ResolveForPlanAsync(Professional, "tech-academy");

            var created = await Lifecycle(h).ApplyAsync(dto);

            var site = await h.FreshContext().OrganizationWebsites.AsNoTracking().SingleAsync(w => w.OrganizationId == created.OrganizationId);
            Assert.Equal("tech-academy", site.TemplateCode);
            Assert.Equal(WebsiteStatus.Draft, site.Status);   // nothing public before approval and publishing
            Assert.Null(site.PublishedAt);

            var details = await Lifecycle(h).GetAsync(created.OrganizationId);
            Assert.Equal("tech-academy", details.WebsiteTemplate);
            Assert.Equal("Draft", details.WebsiteStatus);
        }

        [Fact]
        public async Task Institutes_created_without_a_checked_design_get_no_website_row()
        {
            using var h = new TestHarness();
            SeedPlansAndTemplates(h);
            var created = await Lifecycle(h).CreateAsync(Application("sa-created@website.test"), superAdminId: 1);
            Assert.False(await h.FreshContext().OrganizationWebsites.AnyAsync(w => w.OrganizationId == created.OrganizationId));
        }

        [Fact]
        public void The_checked_design_field_cannot_be_set_from_a_request_body()
        {
            var json = """{"organizationName":"X","planId":901,"websiteTemplate":"premium-education","resolvedWebsiteTemplate":"premium-education","ResolvedWebsiteTemplate":"premium-education"}""";
            var dto = JsonSerializer.Deserialize<PublicCheckoutDto>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            Assert.Equal("premium-education", dto.WebsiteTemplate);   // the request: still checked on the server
            Assert.Null(dto.ResolvedWebsiteTemplate);                   // the checked value: server only
        }

        // ---------------- Phase 6D: website address chosen at registration (D3) ----------------

        private static PublicCheckoutDto PublicApplication(string email, string? address)
        {
            var dto = Application(email);
            dto.WebsiteAddress = address;
            dto.RequireWebsiteAddress = true;   // as the public endpoints set it
            return dto;
        }

        [Fact]
        public async Task Public_registration_needs_a_website_address()
        {
            using var h = new TestHarness();
            var e = await Assert.ThrowsAsync<OrganizationLifecycleException>(() => Lifecycle(h).ApplyAsync(PublicApplication("no-address@website.test", "  ")));
            Assert.Equal(400, e.StatusCode);
            Assert.True(e.Errors!.ContainsKey("websiteAddress"));
            Assert.False(await h.FreshContext().Organizations.AnyAsync(o => o.Email == "no-address@website.test"));
        }

        [Fact]
        public async Task The_address_is_reserved_at_registration_but_nothing_is_public_yet()
        {
            using var h = new TestHarness();
            var dto = PublicApplication("abc@website.test", "  ABC-Academy ");
            dto.ResolvedWebsiteTemplate = WebsiteTemplateCatalog.Default.Id;
            var created = await Lifecycle(h).ApplyAsync(dto);

            var org = await h.FreshContext().Organizations.AsNoTracking().SingleAsync(o => o.OrganizationId == created.OrganizationId);
            Assert.Equal("abc-academy", org.Slug);
            Assert.Equal(OrganizationStatus.PendingApproval, org.Status);
            var site = await new InstituteSiteService(h.FreshContext()).GetPublicSiteAsync("abc-academy");
            Assert.Equal(PublicSiteOutcome.NotFound, site.Outcome);   // pending and unpublished: not visible
        }

        [Theory]
        [InlineData("ab", 400)]            // too short
        [InlineData("admin", 400)]         // reserved
        [InlineData("-abc", 400)]          // hyphen at the start
        [InlineData("taken-academy", 409)] // another institute's address
        [InlineData("old-academy", 409)]   // another institute's old address (still redirects)
        public async Task Bad_or_used_addresses_are_refused_and_nothing_is_created(string address, int status)
        {
            using var h = new TestHarness();
            using (var db = h.FreshContext())
            {
                db.Organizations.Single(o => o.OrganizationId == h.Org.OrganizationId).Slug = "taken-academy";
                db.OrganizationSlugRedirects.Add(new OrganizationSlugRedirect { OldSlug = "old-academy", OrganizationId = h.Org.OrganizationId, CreatedAt = DateTime.UtcNow });
                db.SaveChanges();
            }
            var e = await Assert.ThrowsAsync<OrganizationLifecycleException>(() => Lifecycle(h).ApplyAsync(PublicApplication("x@website.test", address)));
            Assert.Equal(status, e.StatusCode);
            Assert.True(e.Errors!.ContainsKey("websiteAddress"));
            Assert.False(await h.FreshContext().Organizations.AnyAsync(o => o.Email == "x@website.test"));
        }

        [Fact]
        public async Task Super_Admin_can_create_an_institute_without_an_address()
        {
            using var h = new TestHarness();
            var created = await Lifecycle(h).CreateAsync(Application("sa-no-address@website.test"), superAdminId: 1);
            Assert.Null((await h.FreshContext().Organizations.AsNoTracking().SingleAsync(o => o.OrganizationId == created.OrganizationId)).Slug);
        }

        [Fact]
        public async Task The_availability_check_explains_and_suggests_a_free_address()
        {
            using var h = new TestHarness();
            using (var db = h.FreshContext())
            {
                db.Organizations.Single(o => o.OrganizationId == h.Org.OrganizationId).Slug = "abc-academy";
                db.OrganizationSlugRedirects.Add(new OrganizationSlugRedirect { OldSlug = "abc-academy-2", OrganizationId = h.Org.OrganizationId, CreatedAt = DateTime.UtcNow });
                db.SaveChanges();
            }
            var sites = new InstituteSiteService(h.FreshContext());

            var free = await sites.CheckAddressAsync(" New-Academy ");
            Assert.True(free.Available);
            Assert.Equal("new-academy", free.Address);

            var taken = await sites.CheckAddressAsync("abc-academy");
            Assert.False(taken.Available);
            Assert.Equal(SlugRules.TakenMessage, taken.Message);
            Assert.Equal("abc-academy-3", taken.Suggestion);   // -2 is an old address, so skipped

            var reserved = await sites.CheckAddressAsync("admin");
            Assert.False(reserved.Available);
            Assert.Null(reserved.Suggestion);
        }

        [Fact]
        public void The_address_requirement_is_never_read_from_a_request_body()
        {
            var dto = JsonSerializer.Deserialize<PublicCheckoutDto>("""{"websiteAddress":"abc","requireWebsiteAddress":true,"RequireWebsiteAddress":true}""",
                new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            Assert.False(dto.RequireWebsiteAddress);   // ignored from the body; only server code sets it
            Assert.Equal("abc", dto.WebsiteAddress);
        }
    }
}
