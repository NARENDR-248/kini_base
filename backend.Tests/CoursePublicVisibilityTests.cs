using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.DTOs.Course;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Courses an organization creates or activates appear in the public catalogue; drafts do not.</summary>
    public class CoursePublicVisibilityTests
    {
        private static CourseService Service(TestHarness h)
        {
            var tenant = new Mock<ITenantContext>();
            tenant.SetupGet(t => t.OrganizationId).Returns(1);
            var db = h.FreshContext();
            return new CourseService(new CourseRepository(db, tenant.Object), Mock.Of<INotificationService>(), tenant.Object);
        }

        // Same filter as GET /api/v1/courses/public.
        private static Task<bool> IsListedPublicly(TestHarness h, int courseId)
        {
            var db = h.FreshContext();
            return db.Courses.AnyAsync(c => c.CourseId == courseId && c.Status && c.IsPublic && !c.IsArchived);
        }

        private static CreateCourseDto NewCourse(bool? status = null) => new()
        {
            CourseName = "TypeScript", Duration = "1 Month", Level = "Beginner", Price = 25000, Status = status
        };

        [Fact]
        public async Task A_new_active_course_is_listed_publicly()
        {
            using var h = new TestHarness();
            var created = await Service(h).CreateAsync(NewCourse());
            Assert.True(await IsListedPublicly(h, created.CourseId));
        }

        [Fact]
        public async Task A_new_draft_course_stays_hidden_until_it_is_activated()
        {
            using var h = new TestHarness();
            var created = await Service(h).CreateAsync(NewCourse(status: false));
            Assert.False(created.Status);
            Assert.False(await IsListedPublicly(h, created.CourseId));

            await Service(h).UpdateAsync(created.CourseId, new UpdateCourseDto
            {
                CourseName = "TypeScript", Duration = "1 Month", Level = "Beginner", Price = 25000, Status = true
            });
            Assert.True(await IsListedPublicly(h, created.CourseId));
        }

        [Fact]
        public async Task Saving_an_older_hidden_active_course_publishes_it_without_changing_its_fee()
        {
            using var h = new TestHarness();
            var hidden = await h.Db.Courses.SingleAsync(c => c.CourseId == 11);   // seeded: active, IsPublic = false
            Assert.False(await IsListedPublicly(h, 11));

            await Service(h).UpdateAsync(11, new UpdateCourseDto
            {
                CourseName = hidden.CourseName, Duration = hidden.Duration, Level = hidden.Level, Price = hidden.Price, Status = true
            });

            Assert.True(await IsListedPublicly(h, 11));
            var db = h.FreshContext();
            Assert.Equal(hidden.Price, (await db.Courses.SingleAsync(c => c.CourseId == 11)).Price);
        }
    }
}
