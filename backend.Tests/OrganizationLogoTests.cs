using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Organization logo upload / replace / get / delete (own organization only, content-validated).</summary>
    public class OrganizationLogoTests
    {
        private static OrganizationLogoService Service(TestHarness h, int organizationId = 1)
        {
            var tenant = new Mock<ITenantContext>();
            tenant.SetupGet(t => t.OrganizationId).Returns(organizationId);
            return new OrganizationLogoService(h.FreshContext(), tenant.Object, new FakeEnvironment(h.Root), NullLogger<OrganizationLogoService>.Instance);
        }

        private static string FileFor(TestHarness h, string url) =>
            Path.Combine(h.Root, "wwwroot", "uploads", "organization-logos", Path.GetFileName(url));

        private static async Task<OrganizationLogoException> Fails(Func<Task> action) =>
            await Assert.ThrowsAsync<OrganizationLogoException>(action);

        [Fact]
        public async Task Upload_then_replace_then_get_then_delete()
        {
            using var h = new TestHarness();

            Assert.Null((await Service(h).GetAsync()).LogoUrl);

            var (first, replacedFirst) = await Service(h).SaveAsync(TestHarness.Png(seed: 1));
            Assert.False(replacedFirst);
            Assert.StartsWith("/uploads/organization-logos/1_", first);
            Assert.True(File.Exists(FileFor(h, first)));

            var (second, replacedSecond) = await Service(h).SaveAsync(TestHarness.Png(seed: 2));
            Assert.True(replacedSecond);
            Assert.False(File.Exists(FileFor(h, first)));          // old file cleaned up after replace
            Assert.True(File.Exists(FileFor(h, second)));

            var (organizationId, current) = await Service(h).GetAsync();
            Assert.Equal(1, organizationId);
            Assert.Equal(second, current);

            Assert.True(await Service(h).RemoveAsync());
            Assert.False(File.Exists(FileFor(h, second)));
            Assert.Null((await Service(h).GetAsync()).LogoUrl);
            Assert.False(await Service(h).RemoveAsync());
        }

        [Fact]
        public async Task Each_organization_only_changes_its_own_logo()
        {
            using var h = new TestHarness();
            var (orgOneLogo, _) = await Service(h, organizationId: 1).SaveAsync(TestHarness.Png());

            Assert.Null((await Service(h, organizationId: 2).GetAsync()).LogoUrl);
            Assert.False(await Service(h, organizationId: 2).RemoveAsync());
            Assert.Equal(orgOneLogo, (await Service(h, organizationId: 1).GetAsync()).LogoUrl);

            Assert.Equal(404, (await Fails(() => Service(h, organizationId: 999).SaveAsync(TestHarness.Png()))).StatusCode);
        }

        [Fact]
        public async Task Rejects_svg_non_images_and_files_over_2_MB()
        {
            using var h = new TestHarness();
            var svg = TestHarness.File(Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"), "logo.svg", "image/svg+xml");

            Assert.Equal(400, (await Fails(() => Service(h).SaveAsync(svg))).StatusCode);
            Assert.Equal(400, (await Fails(() => Service(h).SaveAsync(TestHarness.TextAsPng()))).StatusCode);
            Assert.Equal(400, (await Fails(() => Service(h).SaveAsync(TestHarness.Png(extraBytes: (int)OrganizationLogoService.MaxBytes)))).StatusCode);
            Assert.Equal(400, (await Fails(() => Service(h).SaveAsync(null))).StatusCode);

            await using var db = h.FreshContext();
            Assert.Null((await db.Organizations.SingleAsync(o => o.OrganizationId == 1)).LogoUrl);
        }
    }
}
