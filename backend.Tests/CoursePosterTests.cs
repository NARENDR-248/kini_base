using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Course poster upload / replace / remove (organization-owned, content-validated).</summary>
    public class CoursePosterTests
    {
        private static CoursePosterService Service(TestHarness h, int organizationId = 1)
        {
            var tenant = new Mock<ITenantContext>();
            tenant.SetupGet(t => t.OrganizationId).Returns(organizationId);
            return new CoursePosterService(h.FreshContext(), tenant.Object, new FakeEnvironment(h.Root), NullLogger<CoursePosterService>.Instance);
        }

        private static string FileFor(TestHarness h, string url) =>
            Path.Combine(h.Root, "wwwroot", "uploads", "course-posters", Path.GetFileName(url));

        private static async Task<CoursePosterException> Fails(Func<Task> action) =>
            await Assert.ThrowsAsync<CoursePosterException>(action);

        [Fact]
        public async Task Upload_saves_poster_on_the_course_and_replace_removes_the_old_file()
        {
            using var h = new TestHarness();
            var courseId = h.Course.CourseId;

            var first = await Service(h).UploadAsync(courseId, TestHarness.Png(seed: 1));
            Assert.StartsWith($"/uploads/course-posters/{courseId}_", first);
            Assert.EndsWith(".png", first);
            Assert.True(File.Exists(FileFor(h, first)));

            var second = await Service(h).UploadAsync(courseId, TestHarness.Png(seed: 2));
            Assert.NotEqual(first, second);
            Assert.True(File.Exists(FileFor(h, second)));
            Assert.False(File.Exists(FileFor(h, first)));                 // replaced file cleaned up

            await using var db = h.FreshContext();
            var course = await db.Courses.SingleAsync(c => c.CourseId == courseId);
            Assert.Equal(second, course.PosterUrl);
            Assert.Equal(h.Course.Price, course.Price);                    // fee untouched
        }

        [Fact]
        public async Task Remove_clears_the_reference_and_deletes_the_file()
        {
            using var h = new TestHarness();
            var courseId = h.Course.CourseId;
            var url = await Service(h).UploadAsync(courseId, TestHarness.Png());

            Assert.True(await Service(h).RemoveAsync(courseId));
            Assert.False(File.Exists(FileFor(h, url)));
            Assert.False(await Service(h).RemoveAsync(courseId));          // nothing left to remove

            await using var db = h.FreshContext();
            Assert.Null((await db.Courses.SingleAsync(c => c.CourseId == courseId)).PosterUrl);
        }

        [Fact]
        public async Task Rejects_non_images_by_content_and_files_over_5_MB()
        {
            using var h = new TestHarness();
            var courseId = h.Course.CourseId;

            Assert.Equal(400, (await Fails(() => Service(h).UploadAsync(courseId, TestHarness.TextAsPng()))).StatusCode);

            var pdfNamedJpg = TestHarness.File(Encoding.ASCII.GetBytes("%PDF-1.7 not an image"), "poster.jpg", "image/jpeg");
            Assert.Equal(400, (await Fails(() => Service(h).UploadAsync(courseId, pdfNamedJpg))).StatusCode);

            var big = TestHarness.Png(extraBytes: (int)CoursePosterService.MaxBytes);
            Assert.Equal(400, (await Fails(() => Service(h).UploadAsync(courseId, big))).StatusCode);

            Assert.Equal(400, (await Fails(() => Service(h).UploadAsync(courseId, null))).StatusCode);

            await using var db = h.FreshContext();
            Assert.Null((await db.Courses.SingleAsync(c => c.CourseId == courseId)).PosterUrl);
        }

        [Fact]
        public async Task Another_organization_cannot_change_the_poster()
        {
            using var h = new TestHarness();
            var courseId = h.Course.CourseId;

            Assert.Equal(404, (await Fails(() => Service(h, organizationId: 2).UploadAsync(courseId, TestHarness.Png()))).StatusCode);
            Assert.Equal(404, (await Fails(() => Service(h, organizationId: 2).RemoveAsync(courseId))).StatusCode);
            Assert.Equal(404, (await Fails(() => Service(h).UploadAsync(999999, TestHarness.Png()))).StatusCode);
        }
    }
}
