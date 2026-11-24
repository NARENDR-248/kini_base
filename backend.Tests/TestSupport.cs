using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;

namespace TalentSphereAPI.Tests
{
    internal sealed class FakeEnvironment : IWebHostEnvironment
    {
        public FakeEnvironment(string root) { ContentRootPath = root; WebRootPath = Path.Combine(root, "wwwroot"); }
        public string WebRootPath { get; set; }
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; }
        public string EnvironmentName { get; set; } = "Test";
    }

    /// <summary>In-memory DB + real services with fake email/notifications.</summary>
    internal sealed class TestHarness : IDisposable
    {
        public ApplicationDbContext Db { get; }
        public string Root { get; }
        public PrivateFileStorage Storage { get; }
        public Mock<IEmailService> Email { get; } = new();
        public Mock<INotificationService> Notifications { get; } = new();
        public PublicEnrollmentOptions Options { get; } = new() { FrontendBaseUrl = "https://app.test" };

        public Organization Org { get; private set; } = null!;
        public Course Course { get; private set; } = null!;
        public Batch Batch { get; private set; } = null!;

        public TestHarness()
        {
            Root = Path.Combine(Path.GetTempPath(), "kini-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);

            Db = NewContext(Guid.NewGuid().ToString());
            Storage = new PrivateFileStorage(new FakeEnvironment(Root), NullLogger<PrivateFileStorage>.Instance);
            Seed();
        }

        private DbContextOptions<ApplicationDbContext> _dbOptions = null!;

        private ApplicationDbContext NewContext(string name)
        {
            _dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(name)
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            return new ApplicationDbContext(_dbOptions);
        }

        /// <summary>A fresh context on the same in-memory DB (no tracked state).</summary>
        public ApplicationDbContext FreshContext() => new(_dbOptions);

        public PublicEnrollmentService Service(ApplicationDbContext? db = null) =>
            new(db ?? Db, Storage, Email.Object, Notifications.Object,
                Microsoft.Extensions.Options.Options.Create(Options),
                NullLogger<PublicEnrollmentService>.Instance);

        private void Seed()
        {
            Org = new Organization
            {
                OrganizationId = 1, OrganizationName = "KINI", Email = "org@test", Phone = "1",
                Industry = "Edu", Country = "IN", Website = "x"
            };
            var otherOrg = new Organization
            {
                OrganizationId = 2, OrganizationName = "Other", Email = "o2@test", Phone = "2",
                Industry = "Edu", Country = "IN", Website = "y"
            };
            Course = new Course
            {
                CourseId = 10, OrganizationId = 1, CourseName = "React", CourseCode = "R1", Duration = "3m",
                Level = "Beginner", Price = 4999.50m, Status = true, IsPublic = true
            };
            var privateCourse = new Course
            {
                CourseId = 11, OrganizationId = 1, CourseName = "Private", CourseCode = "P1", Duration = "1m",
                Level = "x", Price = 100, Status = true, IsPublic = false
            };
            var otherOrgCourse = new Course
            {
                CourseId = 20, OrganizationId = 2, CourseName = "Other", CourseCode = "O1", Duration = "1m",
                Level = "x", Price = 999, Status = true, IsPublic = true
            };
            Batch = new Batch
            {
                BatchId = 100, OrganizationId = 1, CourseId = 10, BatchName = "B1", MentorId = 1,
                Capacity = 30, EnrolledStudents = 5, Status = BatchStatus.Active,
                StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddMonths(3)
            };
            var otherCourseBatch = new Batch
            {
                BatchId = 200, OrganizationId = 2, CourseId = 20, BatchName = "O-B", MentorId = 1,
                Capacity = 30, Status = BatchStatus.Active
            };

            Db.Organizations.AddRange(Org, otherOrg);
            Db.OrganizationPaymentSettings.Add(new OrganizationPaymentSetting
            {
                OrganizationId = 1, UpiId = "kini@upi", PayeeName = "KINI EDU", IsActive = true
            });
            Db.Courses.AddRange(Course, privateCourse, otherOrgCourse);
            Db.Batches.AddRange(Batch, otherCourseBatch);
            Db.SaveChanges();
            Db.ChangeTracker.Clear();
        }

        public OrganizationEnrollmentService OrgService(ApplicationDbContext? db = null) =>
            new(db ?? FreshContext(), Storage, Email.Object,
                Microsoft.Extensions.Options.Options.Create(Options),
                NullLogger<OrganizationEnrollmentService>.Instance);

        public PasswordSetupService SetupService(ApplicationDbContext? db = null) => new(db ?? FreshContext());

        public static OrganizationActor OrgAdmin(int organizationId = 1) =>
            new(organizationId, $"OrganizationAdmin:{organizationId}", true);

        public static TalentSphereAPI.DTOs.PublicEnrollment.CreatePublicEnrollmentDto ValidEnrollment(
            string email = "Student@Example.com") => new()
        {
            CourseId = 10,
            BatchId = 100,
            FirstName = "Asha",
            LastName = "Rao",
            Email = email,
            Phone = "+91 98765 43210",
            HighestQualification = "B.Tech"
        };

        public static IFormFile Png(int extraBytes = 64, byte seed = 1)
        {
            var bytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }
                .Concat(Enumerable.Repeat(seed, extraBytes)).ToArray();
            return File(bytes, "proof.png", "image/png");
        }

        public static IFormFile File(byte[] bytes, string name, string contentType)
        {
            var stream = new MemoryStream(bytes);
            return new FormFile(stream, 0, bytes.Length, "screenshot", name)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };
        }

        public static IFormFile TextAsPng() =>
            File(Encoding.UTF8.GetBytes("<script>alert(1)</script>"), "evil.png", "image/png");

        public void Dispose()
        {
            Db.Dispose();
            try { Directory.Delete(Root, recursive: true); } catch { /* temp */ }
        }
    }
}
