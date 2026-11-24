using Microsoft.AspNetCore.Http;
using Moq;
using TalentSphereAPI.DTOs.HR;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Announcement status from dates: live, scheduled (future), expired; UTC dates.</summary>
    public class HrAnnouncementStatusTests
    {
        private static HrAnnouncementService Service(TestHarness h)
        {
            var tenant = new Mock<ITenantContext>();
            tenant.SetupGet(t => t.OrganizationId).Returns(1);
            return new HrAnnouncementService(h.FreshContext(), tenant.Object, new HttpContextAccessor());
        }

        private static void Seed(TestHarness h)
        {
            var now = DateTime.UtcNow;
            h.Db.HrAnnouncements.AddRange(
                new HrAnnouncement { AnnouncementId = 1, OrganizationId = 1, Title = "Live", Content = "x", Audience = "Mentor", Status = "PUBLISHED", PublishDate = now.AddHours(-1), ExpiryDate = now.AddDays(1), CreatedBy = "HR" },
                new HrAnnouncement { AnnouncementId = 2, OrganizationId = 1, Title = "Tomorrow", Content = "x", Audience = "Mentor", Status = "PUBLISHED", PublishDate = now.AddDays(1), ExpiryDate = now.AddDays(1).AddMinutes(7), CreatedBy = "HR" },
                new HrAnnouncement { AnnouncementId = 3, OrganizationId = 1, Title = "Old", Content = "x", Audience = "Mentor", Status = "PUBLISHED", PublishDate = now.AddDays(-5), ExpiryDate = now.AddDays(-4), CreatedBy = "HR" },
                new HrAnnouncement { AnnouncementId = 4, OrganizationId = 2, Title = "Other org", Content = "x", Audience = "Mentor", Status = "PUBLISHED", PublishDate = now.AddHours(-1), CreatedBy = "HR" });
            h.Db.SaveChanges();
        }

        [Fact]
        public async Task List_shows_scheduled_live_and_expired_with_utc_dates()
        {
            using var h = new TestHarness();
            Seed(h);

            var page = await Service(h).GetAnnouncementsAsync(new HrAnnouncementFilterDto { Page = 1, Limit = 10 });
            var status = page.Items.ToDictionary(i => i.Title, i => i.Status);

            Assert.Equal("PUBLISHED", status["Live"]);
            Assert.Equal("SCHEDULED", status["Tomorrow"]);
            Assert.Equal("EXPIRED", status["Old"]);
            Assert.DoesNotContain("Other org", status.Keys);
            Assert.All(page.Items, i => Assert.Equal(DateTimeKind.Utc, i.PublishDate.Kind));
        }

        [Fact]
        public async Task Published_filter_returns_only_announcements_live_now()
        {
            using var h = new TestHarness();
            Seed(h);

            var published = await Service(h).GetAnnouncementsAsync(new HrAnnouncementFilterDto { Status = "Published", Page = 1, Limit = 10 });
            Assert.Equal(new[] { "Live" }, published.Items.Select(i => i.Title));

            var scheduled = await Service(h).GetAnnouncementsAsync(new HrAnnouncementFilterDto { Status = "Scheduled", Page = 1, Limit = 10 });
            Assert.Equal(new[] { "Tomorrow" }, scheduled.Items.Select(i => i.Title));

            var expired = await Service(h).GetAnnouncementsAsync(new HrAnnouncementFilterDto { Status = "Expired", Page = 1, Limit = 10 });
            Assert.Equal(new[] { "Old" }, expired.Items.Select(i => i.Title));
        }

        [Fact]
        public async Task Summary_counts_live_scheduled_and_expired_separately()
        {
            using var h = new TestHarness();
            Seed(h);

            var summary = await Service(h).GetSummaryAsync();
            Assert.Equal(3, summary.TotalAnnouncements);
            Assert.Equal(1, summary.Published);
            Assert.Equal(1, summary.Scheduled);
            Assert.Equal(1, summary.Expired);
            Assert.Equal(2, summary.RecentlyPublished);   // published within 30 days (Live + Old); the future one is not counted
        }
    }
}
