using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Websites;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Phase 7G: enquiry -> admission conversion (link and track only).</summary>
    public class EnquiryConversionTests
    {
        private sealed class Clock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private sealed class Env
        {
            private readonly DbContextOptions<ApplicationDbContext> _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            public readonly Clock Clock = new();
            public static readonly EnquiryActor AdminA = new(3, "OrganizationAdmin:3", "A (admin)", true, null);
            public DateTime T0 => Clock.Now.UtcDateTime;

            public Env()
            {
                using var db = Db();
                db.Courses.AddRange(
                    new Course { CourseId = 12, OrganizationId = 3, CourseName = "Full Stack", Price = 1000, Status = true, IsPublic = true },
                    new Course { CourseId = 14, OrganizationId = 3, CourseName = "Draft course", Status = true, IsPublic = false },
                    new Course { CourseId = 13, OrganizationId = 4, CourseName = "B course", Status = true, IsPublic = true });
                db.GetInTouches.AddRange(
                    new GetInTouch { Id = 1, OrganizationId = 3, Name = "Priya", Email = "Priya@Kini-Test.test", Subject = "Fees", Message = "m", CreatedDate = T0 },
                    new GetInTouch { Id = 2, OrganizationId = 3, Name = "Arun", Email = "arun@kini-test.test", Subject = "Batch", Message = "m", CreatedDate = T0 });
                db.SaveChanges();
            }

            public ApplicationDbContext Db() => new(_options);
            public T Run<T>(Func<WebsiteEnquiryWorkService, Task<T>> f) { using var db = Db(); return f(new WebsiteEnquiryWorkService(db, Clock)).GetAwaiter().GetResult(); }

            public int Apply(int org, string email, DateTime at, EnrollmentApplicationStatus status = EnrollmentApplicationStatus.PendingPayment, int course = 12)
            {
                using var db = Db();
                var a = new CourseEnrollment { OrganizationId = org, CourseId = course, FullName = "x", Email = email, Phone = "9000000000", EnrollmentNumber = $"ENR-{Guid.NewGuid():N}"[..14], PaymentReference = "p", EnrollmentStatus = status, CreatedAt = at };
                db.CourseEnrollments.Add(a);
                db.SaveChanges();
                return a.CourseEnrollmentId;
            }

            public void Approve(int appId)
            {
                using var db = Db();
                var a = db.CourseEnrollments.Single(x => x.CourseEnrollmentId == appId);
                a.EnrollmentStatus = EnrollmentApplicationStatus.Approved;
                a.ReviewedAt = T0.AddDays(2);
                db.SaveChanges();
            }
        }

        [Fact]
        public void Application_with_the_same_email_is_linked_and_converts_when_approved()
        {
            var env = new Env();
            var app = env.Apply(3, "priya@kini-test.test", env.T0.AddHours(1));
            var d = env.Run(s => s.DetailAsync(Env.AdminA, 1));
            Assert.Equal(app, d.Enquiry.Admission!.CourseEnrollmentId);
            Assert.Equal("PendingPayment", d.Enquiry.Admission.Status);
            Assert.Null(d.Enquiry.ConvertedAt);

            env.Approve(app);
            d = env.Run(s => s.DetailAsync(Env.AdminA, 1));
            Assert.Equal(env.T0.AddDays(2), d.Enquiry.ConvertedAt);
            Assert.Equal(EnquiryStatuses.Resolved, d.Enquiry.Status);
            Assert.Contains(d.Activity, a => a.Type == "Converted");
            Assert.Contains(d.Activity, a => a.Type == "ApplicationLinked" && a.Note == "Matched by email");
        }

        [Fact]
        public void Not_linked_across_institutes_or_from_before_the_enquiry()
        {
            var env = new Env();
            env.Apply(4, "priya@kini-test.test", env.T0.AddHours(1), course: 13);   // other institute
            env.Apply(3, "priya@kini-test.test", env.T0.AddDays(-3));              // applied before the enquiry
            Assert.Null(env.Run(s => s.DetailAsync(Env.AdminA, 1)).Enquiry.Admission);
        }

        [Fact]
        public void Staff_link_by_hand_unlink_and_one_enquiry_per_application()
        {
            var env = new Env();
            var app = env.Apply(3, "different@kini-test.test", env.T0.AddHours(1), EnrollmentApplicationStatus.Approved);
            var list = env.Run(s => s.LinkableApplicationsAsync(Env.AdminA, 2, "different"));
            Assert.Contains(list, x => x.CourseEnrollmentId == app);
            var d = env.Run(s => s.LinkApplicationAsync(Env.AdminA, 2, app));
            Assert.NotNull(d.Enquiry.ConvertedAt);                    // already approved -> converted at once
            var dup = Assert.Throws<BillingException>(() => env.Run(s => s.LinkApplicationAsync(Env.AdminA, 1, app)));
            Assert.Equal(409, dup.StatusCode);
            d = env.Run(s => s.LinkApplicationAsync(Env.AdminA, 2, null));
            Assert.Null(d.Enquiry.Admission);
            Assert.Null(d.Enquiry.ConvertedAt);
            Assert.Contains(d.Activity, a => a.Type == "ApplicationUnlinked" && a.Note == "Conversion removed");
        }

        [Fact]
        public void Another_institutes_application_cannot_be_linked()
        {
            var env = new Env();
            var other = env.Apply(4, "arun@kini-test.test", env.T0.AddHours(1), course: 13);
            var ex = Assert.Throws<BillingException>(() => env.Run(s => s.LinkApplicationAsync(Env.AdminA, 2, other)));
            Assert.Equal(400, ex.StatusCode);
        }

        [Fact]
        public void Start_admission_needs_a_published_course_of_the_institute()
        {
            var env = new Env();
            Assert.Throws<BillingException>(() => env.Run(s => s.StartAdmissionAsync(Env.AdminA, 1, 14)));   // not public
            Assert.Throws<BillingException>(() => env.Run(s => s.StartAdmissionAsync(Env.AdminA, 1, 13)));   // other institute
            var d = env.Run(s => s.StartAdmissionAsync(Env.AdminA, 1, 12));
            Assert.Equal("Full Stack", d.Enquiry.ConversionCourseName);
            Assert.Equal(EnquiryStatuses.InProgress, d.Enquiry.Status);
            Assert.Equal(new[] { 12 }, env.Run(s => s.AdmissionCoursesAsync(3)).Select(c => c.CourseId));
        }

        [Fact]
        public void Employee_only_converts_assigned_enquiries()
        {
            var env = new Env();
            var staff = new EnquiryActor(3, "User:101", "Staff", false, 7);
            Assert.Throws<BillingException>(() => env.Run(s => s.StartAdmissionAsync(staff, 1, 12)));
            Assert.Throws<BillingException>(() => env.Run(s => s.LinkableApplicationsAsync(staff, 1, null)));
        }

        [Fact]
        public void Converted_filter_and_counts()
        {
            var env = new Env();
            var app = env.Apply(3, "priya@kini-test.test", env.T0.AddHours(1));
            env.Approve(app);
            env.Run(s => s.StartAdmissionAsync(Env.AdminA, 2, 12));
            var page = env.Run(s => s.ListAsync(Env.AdminA, 1, 20, null, null, null, null, default, "converted"));
            Assert.Equal(new[] { 1 }, page.Items.Select(i => i.Id));
            Assert.Equal(1, page.ConversionCounts["converted"]);
            Assert.Equal(1, page.ConversionCounts["started"]);
        }
    }
}
