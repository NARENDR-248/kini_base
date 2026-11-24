using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.DTOs.Course;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Course names are unique per organization: two courses both called "RPA"
    /// look identical in batches and approvals, so batches of one never show
    /// up when approving an enrollment for the other.
    /// Seeded org 1 has "React" (10) and "Private" (11); org 2 has "Other" (20).
    /// </summary>
    public class CourseDuplicateNameTests
    {
        private static CourseService Service(TestHarness h)
        {
            var tenant = new Mock<ITenantContext>();
            tenant.SetupGet(t => t.OrganizationId).Returns(1);
            return new CourseService(new CourseRepository(h.FreshContext(), tenant.Object), Mock.Of<INotificationService>(), tenant.Object);
        }

        private static CreateCourseDto Create(string name) => new()
        {
            CourseName = name, Duration = "1 Month", Level = "Beginner", Price = 1000
        };

        private static UpdateCourseDto Update(string name) => new()
        {
            CourseName = name, Duration = "1m", Level = "Beginner", Price = 1000, Status = true
        };

        [Theory]
        [InlineData("React")]
        [InlineData("  react ")]
        [InlineData("REACT")]
        public async Task Creating_a_course_with_an_existing_name_is_refused(string name)
        {
            using var h = new TestHarness();
            var ex = await Assert.ThrowsAsync<Exception>(() => Service(h).CreateAsync(Create(name)));
            Assert.Contains("already exists", ex.Message);
            Assert.Equal(1, await h.FreshContext().Courses.CountAsync(c => c.OrganizationId == 1 && c.CourseName.ToLower().Trim() == "react"));
        }

        [Fact]
        public async Task A_name_used_only_by_another_organization_is_allowed()
        {
            using var h = new TestHarness();
            var created = await Service(h).CreateAsync(Create("Other"));
            Assert.Equal("Other", created.CourseName);
        }

        [Fact]
        public async Task Renaming_a_course_to_another_courses_name_is_refused()
        {
            using var h = new TestHarness();
            var ex = await Assert.ThrowsAsync<Exception>(() => Service(h).UpdateAsync(11, Update("react")));
            Assert.Contains("already exists", ex.Message);
            Assert.Equal("Private", (await h.FreshContext().Courses.SingleAsync(c => c.CourseId == 11)).CourseName);
        }

        [Fact]
        public async Task Saving_a_course_without_changing_its_name_still_works_even_if_a_duplicate_already_exists()
        {
            using var h = new TestHarness();
            // Recreate today's data: an older second course already named "React".
            var db = h.FreshContext();
            var original = await db.Courses.AsNoTracking().SingleAsync(c => c.CourseId == 10);
            db.Courses.Add(new TalentSphereAPI.Models.Course
            {
                CourseId = 12, OrganizationId = 1, CourseName = "React", CourseCode = "R2",
                Duration = original.Duration, Level = original.Level, Price = original.Price, Status = true
            });
            await db.SaveChangesAsync();

            Assert.True(await Service(h).UpdateAsync(12, Update("React")));          // unchanged name: allowed
            Assert.True(await Service(h).UpdateAsync(12, Update("React Advanced"))); // renamed apart: allowed
            Assert.Equal("React Advanced", (await h.FreshContext().Courses.SingleAsync(c => c.CourseId == 12)).CourseName);
        }
    }
}
