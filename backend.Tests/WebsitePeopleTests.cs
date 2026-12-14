using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Tenancy;
using TalentSphereAPI.Services.Websites;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Phase 6C.2: testimonials (D5: shown only when published) and opt-in mentor profiles on institute websites.
    /// Each institute manages only its own; visitors never see a mentor's email or phone.
    /// </summary>
    public class WebsitePeopleTests
    {
        private sealed class Tenant : ITenantContext { public int OrganizationId { get; init; } }

        private static WebsitePeopleService People(TestHarness h, int orgId = 1) => new(h.FreshContext(), new Tenant { OrganizationId = orgId });

        private static void PublishSites(TestHarness h)
        {
            using var db = h.FreshContext();
            foreach (var (id, slug) in new[] { (1, "kini-academy"), (2, "other-academy") })
            {
                db.Organizations.Single(o => o.OrganizationId == id).Slug = slug;
                db.OrganizationWebsites.Add(new OrganizationWebsite { OrganizationId = id, TemplateCode = "modern-academy", Status = WebsiteStatus.Published, PublishedAt = DateTime.UtcNow, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
            }
            db.SaveChanges();
        }

        private static void SeedMentors(TestHarness h)
        {
            using var db = h.FreshContext();
            db.Mentors.AddRange(
                new Mentor { MentorId = 501, OrganizationId = 1, EmployeeId = 1, FirstName = "Ravi", LastName = "Shankar", Email = "ravi@kini.test", Phone = "9000000101", Status = true, CreatedDate = DateTime.UtcNow },
                new Mentor { MentorId = 502, OrganizationId = 1, EmployeeId = 2, FirstName = "Old", LastName = "Mentor", Email = "old@kini.test", Phone = "9000000102", Status = false, CreatedDate = DateTime.UtcNow },
                new Mentor { MentorId = 601, OrganizationId = 2, EmployeeId = 3, FirstName = "Other", LastName = "Mentor", Email = "o@other.test", Phone = "9000000201", Status = true, CreatedDate = DateTime.UtcNow });
            db.SaveChanges();
        }

        private static TestimonialInput Quote(string name = "Asha", bool published = true, int order = 0) =>
            new() { AuthorName = name, AuthorDetail = "React, 2025 batch", Quote = "Got my first developer job after this course.", IsPublished = published, SortOrder = order };

        [Fact]
        public async Task Only_published_testimonials_appear_in_order()
        {
            using var h = new TestHarness();
            PublishSites(h);
            await People(h).CreateTestimonialAsync(Quote("Second", order: 2), userId: 1);
            await People(h).CreateTestimonialAsync(Quote("Hidden", published: false), userId: 1);
            await People(h).CreateTestimonialAsync(Quote("First", order: 1), userId: 1);

            var site = (await new InstituteSiteService(h.FreshContext()).GetPublicSiteAsync("kini-academy")).Site!;
            Assert.Equal(new[] { "First", "Second" }, site.Testimonials.Select(t => t.Name).ToArray());
            Assert.Equal(3, (await People(h).ListTestimonialsAsync()).Count);   // the admin sees all three
        }

        [Fact]
        public async Task An_institute_cannot_see_or_change_another_institutes_testimonials()
        {
            using var h = new TestHarness();
            var mine = await People(h, orgId: 2).CreateTestimonialAsync(Quote("Theirs"), userId: 9);
            Assert.Empty(await People(h, orgId: 1).ListTestimonialsAsync());
            var e = await Assert.ThrowsAsync<BillingException>(() => People(h, orgId: 1).UpdateTestimonialAsync(mine.Id, Quote("Hijacked")));
            Assert.Equal(404, e.StatusCode);
            await Assert.ThrowsAsync<BillingException>(() => People(h, orgId: 1).DeleteTestimonialAsync(mine.Id));
            Assert.Equal("Theirs", (await h.FreshContext().OrganizationTestimonials.SingleAsync()).AuthorName);
        }

        [Fact]
        public async Task Testimonials_need_a_name_and_a_quote_within_limits()
        {
            using var h = new TestHarness();
            var e = await Assert.ThrowsAsync<BillingException>(() => People(h).CreateTestimonialAsync(new TestimonialInput { AuthorName = " ", Quote = new string('x', 601) }, 1));
            Assert.Equal(new[] { "authorName", "quote" }, e.Errors!.Keys.OrderBy(k => k).ToArray());
        }

        [Fact]
        public async Task A_stale_testimonial_edit_is_refused_and_deleting_removes_it()
        {
            using var h = new TestHarness();
            var t = await People(h).CreateTestimonialAsync(Quote(), 1);
            var updated = await People(h).UpdateTestimonialAsync(t.Id, new TestimonialInput { AuthorName = "Asha R", Quote = "Changed", IsPublished = true, ConcurrencyStamp = t.ConcurrencyStamp });
            var stale = await Assert.ThrowsAsync<BillingException>(() => People(h).UpdateTestimonialAsync(t.Id, new TestimonialInput { AuthorName = "x", Quote = "y", ConcurrencyStamp = t.ConcurrencyStamp }));
            Assert.Equal(409, stale.StatusCode);
            await People(h).DeleteTestimonialAsync(updated.Id);
            Assert.Empty(await People(h).ListTestimonialsAsync());
        }

        [Fact]
        public async Task Only_active_opted_in_mentors_appear_and_never_with_contact_details()
        {
            using var h = new TestHarness();
            PublishSites(h);
            SeedMentors(h);
            var site = (await new InstituteSiteService(h.FreshContext()).GetPublicSiteAsync("kini-academy")).Site!;
            Assert.Empty(site.Mentors);   // nobody is shown until the institute opts them in

            await People(h).UpdateMentorAsync(501, new MentorWebsiteProfileInput { ShowOnWebsite = true, PublicTitle = ".NET & Azure", PublicBio = "11 years building banking systems." });
            await People(h).UpdateMentorAsync(502, new MentorWebsiteProfileInput { ShowOnWebsite = true, PublicTitle = "Retired" });   // inactive mentor

            site = (await new InstituteSiteService(h.FreshContext()).GetPublicSiteAsync("kini-academy")).Site!;
            var m = Assert.Single(site.Mentors);
            Assert.Equal("Ravi Shankar", m.Name);
            Assert.Equal(".NET & Azure", m.Title);
            Assert.DoesNotContain(typeof(PublicSiteMentorDto).GetProperties(), p => p.Name is "Email" or "Phone");
        }

        [Fact]
        public async Task An_institute_cannot_change_another_institutes_mentor_and_showing_one_needs_a_title()
        {
            using var h = new TestHarness();
            SeedMentors(h);
            var e = await Assert.ThrowsAsync<BillingException>(() => People(h, orgId: 1).UpdateMentorAsync(601, new MentorWebsiteProfileInput { ShowOnWebsite = true, PublicTitle = "x" }));
            Assert.Equal(404, e.StatusCode);
            Assert.Equal(new[] { 501, 502 }, (await People(h, orgId: 1).ListMentorsAsync()).Select(x => x.MentorId).OrderBy(x => x).ToArray());

            var noTitle = await Assert.ThrowsAsync<BillingException>(() => People(h).UpdateMentorAsync(501, new MentorWebsiteProfileInput { ShowOnWebsite = true }));
            Assert.True(noTitle.Errors!.ContainsKey("publicTitle"));
        }
    }
}
