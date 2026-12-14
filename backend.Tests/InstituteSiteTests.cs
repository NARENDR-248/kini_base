using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Websites;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Phase 6B.4: an institute's public website at /institute/{slug}. Seeded (TestHarness): org 1 "KINI" with
    /// public course 10 (open batch 100) and private course 11; org 2 "Other" with public course 20.
    /// A site shows only when the institute is Active, the website is Published and the subscription isn't past
    /// grace; courses are always that institute's own.
    /// </summary>
    public class InstituteSiteTests
    {
        private const int Basic = 801, Enterprise = 803;

        private static InstituteSiteService Sites(TestHarness h) => new(h.FreshContext());

        private static void Publish(TestHarness h, int orgId, string slug, string template = "modern-academy", WebsiteStatus status = WebsiteStatus.Published)
        {
            using var db = h.FreshContext();
            db.Organizations.Single(o => o.OrganizationId == orgId).Slug = slug;
            db.OrganizationWebsites.Add(new OrganizationWebsite
            {
                OrganizationId = orgId, TemplateCode = template, Status = status, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
                PublishedAt = status == WebsiteStatus.Draft ? null : DateTime.UtcNow,
            });
            db.SaveChanges();
        }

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

        private static void Subscribe(TestHarness h, int orgId, int planId, SubscriptionStatus status, DateTime expiry)
        {
            using var db = h.FreshContext();
            db.Subscriptions.Add(new Subscription
            {
                OrganizationId = orgId, PlanId = planId, PlanName = "x", Status = status, StartDate = expiry.AddMonths(-1), ExpiryDate = expiry,
                IsActive = true, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }

        [Fact]
        public async Task A_published_site_shows_only_its_own_public_courses_and_open_batches()
        {
            using var h = new TestHarness();
            Publish(h, 1, "kini-academy");
            Publish(h, 2, "other-academy");

            var kini = await Sites(h).GetPublicSiteAsync("KINI-Academy ");   // case and spaces don't matter
            Assert.Equal(PublicSiteOutcome.Online, kini.Outcome);
            Assert.Equal(new[] { 10 }, kini.Site!.Courses.Select(c => c.Id).ToArray());   // not private 11, not org 2's 20
            Assert.Equal(new[] { 100 }, kini.Site.Batches.Select(b => b.Id).ToArray());
            Assert.Equal(25, kini.Site.Batches[0].SeatsLeft);

            var other = await Sites(h).GetPublicSiteAsync("other-academy");
            Assert.Equal(new[] { 20 }, other.Site!.Courses.Select(c => c.Id).ToArray());
            Assert.Equal(2, other.Site.OrganizationId);
        }

        [Theory]
        [InlineData(WebsiteStatus.Draft)]
        [InlineData(WebsiteStatus.Offline)]
        public async Task An_unpublished_or_offline_site_is_not_found(WebsiteStatus status)
        {
            using var h = new TestHarness();
            Publish(h, 1, "kini-academy", status: status);
            Assert.Equal(PublicSiteOutcome.NotFound, (await Sites(h).GetPublicSiteAsync("kini-academy")).Outcome);
        }

        [Theory]
        [InlineData(OrganizationStatus.Suspended)]
        [InlineData(OrganizationStatus.PendingApproval)]
        [InlineData(OrganizationStatus.Archived)]
        public async Task A_site_is_not_found_unless_the_institute_is_active(OrganizationStatus status)
        {
            using var h = new TestHarness();
            Publish(h, 1, "kini-academy");
            using (var db = h.FreshContext()) { db.Organizations.Single(o => o.OrganizationId == 1).Status = status; db.SaveChanges(); }
            Assert.Equal(PublicSiteOutcome.NotFound, (await Sites(h).GetPublicSiteAsync("kini-academy")).Outcome);
        }

        [Fact]
        public async Task Past_grace_the_site_shows_a_renewal_notice_and_no_content_in_grace_it_stays_online()
        {
            using var h = new TestHarness();
            SeedPlans(h);
            Publish(h, 1, "kini-academy");

            Subscribe(h, 1, Basic, SubscriptionStatus.Active, DateTime.UtcNow.AddDays(-3));    // 3 days into a 7-day grace
            Assert.Equal(PublicSiteOutcome.Online, (await Sites(h).GetPublicSiteAsync("kini-academy")).Outcome);

            Subscribe(h, 1, Basic, SubscriptionStatus.Active, DateTime.UtcNow.AddDays(-10));   // newer row: past grace
            var expired = await Sites(h).GetPublicSiteAsync("kini-academy");
            Assert.Equal(PublicSiteOutcome.Unavailable, expired.Outcome);
            Assert.Null(expired.Site);                         // no courses, no contact details
            Assert.Equal("KINI", expired.Name);

            using (var db = h.FreshContext()) { db.Organizations.Single(o => o.OrganizationId == 1).SubscriptionPolicy = OrganizationSubscriptionPolicy.Legacy; db.SaveChanges(); }
            Assert.Equal(PublicSiteOutcome.Online, (await Sites(h).GetPublicSiteAsync("kini-academy")).Outcome);
        }

        [Fact]
        public async Task A_design_the_current_plan_does_not_include_falls_back_to_the_plans_default()
        {
            using var h = new TestHarness();
            SeedPlans(h);
            Publish(h, 1, "kini-academy", template: "premium-education");

            Subscribe(h, 1, Enterprise, SubscriptionStatus.Active, DateTime.UtcNow.AddMonths(1));
            Assert.Equal("premium-education", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);

            Subscribe(h, 1, Basic, SubscriptionStatus.Active, DateTime.UtcNow.AddMonths(1));      // moved to Basic
            Assert.Equal("modern-academy", (await Sites(h).GetPublicSiteAsync("kini-academy")).Site!.Template);
            var stored = await h.FreshContext().OrganizationWebsites.SingleAsync(w => w.OrganizationId == 1);
            Assert.Equal("premium-education", stored.TemplateCode);   // the choice is kept for an upgrade
        }

        [Fact]
        public async Task Changing_the_address_keeps_the_old_one_as_a_redirect()
        {
            using var h = new TestHarness();
            Publish(h, 1, "kini-academy");
            await Sites(h).SetSlugAsync(1, "kini-learning", superAdminId: 1);

            var old = await Sites(h).GetPublicSiteAsync("kini-academy");
            Assert.Equal(PublicSiteOutcome.Redirect, old.Outcome);
            Assert.Equal("kini-learning", old.RedirectTo);
            Assert.Equal(PublicSiteOutcome.Online, (await Sites(h).GetPublicSiteAsync("kini-learning")).Outcome);

            // Going back to the old address removes it from the redirects.
            var back = await Sites(h).SetSlugAsync(1, "kini-academy", superAdminId: 1);
            Assert.Equal(new[] { "kini-learning" }, back.PreviousSlugs.ToArray());
            Assert.Equal(PublicSiteOutcome.Redirect, (await Sites(h).GetPublicSiteAsync("kini-learning")).Outcome);
        }

        [Fact]
        public async Task An_address_used_by_another_institute_or_its_redirect_is_refused()
        {
            using var h = new TestHarness();
            Publish(h, 1, "kini-academy");
            await Sites(h).SetSlugAsync(1, "kini-learning", superAdminId: 1);   // "kini-academy" is now org 1's redirect

            var taken = await Assert.ThrowsAsync<BillingException>(() => Sites(h).SetSlugAsync(2, "kini-learning", 1));
            Assert.Equal(409, taken.StatusCode);
            var redirectTaken = await Assert.ThrowsAsync<BillingException>(() => Sites(h).SetSlugAsync(2, "kini-academy", 1));
            Assert.Equal(409, redirectTaken.StatusCode);
        }

        [Theory]
        [InlineData("ab")]             // too short
        [InlineData("-kini")]          // hyphen at the start
        [InlineData("kini--academy")]  // double hyphen
        [InlineData("kini academy")]
        [InlineData("kiní")]
        [InlineData("admin")]          // reserved
        [InlineData("platform")]
        [InlineData("super-admin")]
        public async Task Invalid_or_reserved_addresses_are_refused(string slug)
        {
            using var h = new TestHarness();
            var e = await Assert.ThrowsAsync<BillingException>(() => Sites(h).SetSlugAsync(1, slug, 1));
            Assert.Equal(400, e.StatusCode);
            Assert.True(e.Errors!.ContainsKey("slug"));
        }

        [Fact]
        public async Task Unknown_and_malformed_addresses_are_not_found()
        {
            using var h = new TestHarness();
            Publish(h, 1, "kini-academy");
            Assert.Equal(PublicSiteOutcome.NotFound, (await Sites(h).GetPublicSiteAsync("nobody-here")).Outcome);
            Assert.Equal(PublicSiteOutcome.NotFound, (await Sites(h).GetPublicSiteAsync("../kini-academy")).Outcome);
            Assert.Equal(PublicSiteOutcome.NotFound, (await Sites(h).GetPublicSiteAsync(null)).Outcome);
        }

        [Fact]
        public async Task Super_Admin_can_take_a_site_offline_with_a_reason_and_restore_it()
        {
            using var h = new TestHarness();
            Publish(h, 1, "kini-academy");
            await Assert.ThrowsAsync<BillingException>(() => Sites(h).SetOfflineAsync(1, true, " ", 1));   // reason required

            var off = await Sites(h).SetOfflineAsync(1, true, "Reported content", 1);
            Assert.Equal("Offline", off.Status);
            Assert.False(off.Live);
            Assert.Equal(PublicSiteOutcome.NotFound, (await Sites(h).GetPublicSiteAsync("kini-academy")).Outcome);

            var back = await Sites(h).SetOfflineAsync(1, false, null, 1);
            Assert.Equal("Published", back.Status);
            Assert.True(back.Live);
        }

        [Fact]
        public async Task A_draft_cannot_be_taken_offline_and_the_admin_view_says_why_it_is_not_live()
        {
            using var h = new TestHarness();
            Publish(h, 1, "kini-academy", status: WebsiteStatus.Draft);
            var e = await Assert.ThrowsAsync<BillingException>(() => Sites(h).SetOfflineAsync(1, true, "x", 1));
            Assert.Equal(409, e.StatusCode);
            var view = await Sites(h).GetAdminAsync(1);
            Assert.False(view.Live);
            Assert.Equal("Not published by the institute yet.", view.NotLiveReason);
        }
    }
}
