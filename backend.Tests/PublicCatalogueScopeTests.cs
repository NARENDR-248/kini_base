using Microsoft.AspNetCore.Mvc;
using Moq;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.DTOs.Common;
using TalentSphereAPI.DTOs.Course;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// The anonymous catalogue (GET /api/v1/courses/public) belongs to the main public site's institute
    /// (PublicSite:OrganizationId). Another institute's published courses never appear on that site.
    /// Seeded: org 1 "KINI" (public course 10, private course 11), org 2 "Other" (public course 20).
    /// </summary>
    public class PublicCatalogueScopeTests
    {
        private static async Task<List<PublicCourseDto>> CatalogueAsync(TestHarness h, int? siteOrganizationId)
        {
            var options = siteOrganizationId == null ? null
                : Microsoft.Extensions.Options.Options.Create(new PublicSiteOptions { OrganizationId = siteOrganizationId.Value });
            var controller = new CoursesController(Mock.Of<ICourseService>(), h.FreshContext(), options);
            var result = Assert.IsType<OkObjectResult>(await controller.GetPublicCourses(pageSize: 100));
            return Assert.IsType<PagedResponse<PublicCourseDto>>(result.Value).Data.ToList();
        }

        [Fact]
        public async Task Main_site_lists_only_its_own_institutes_public_courses()
        {
            using var h = new TestHarness();

            var kini = await CatalogueAsync(h, siteOrganizationId: null);          // default: KINI (1)
            Assert.Equal(new[] { 10 }, kini.Select(c => c.CourseId).ToArray());    // not private 11, not org 2's 20
            Assert.All(kini, c => Assert.Equal(1, c.OrganizationId));

            var other = await CatalogueAsync(h, siteOrganizationId: 2);
            Assert.Equal(new[] { 20 }, other.Select(c => c.CourseId).ToArray());
        }
    }
}
