using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Repositories.Interfaces;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Organization portal fixes: certificate signatory, course PDF lookup, student enrollment details.</summary>
    public class OrganizationPortalBugFixTests
    {
        private static ITenantContext Tenant(int organizationId)
        {
            var tenant = new Mock<ITenantContext>();
            tenant.SetupGet(t => t.OrganizationId).Returns(organizationId);
            return tenant.Object;
        }

        // ---------------- Certificate signatory (bug 2) ----------------

        private static OrganizationSignatoryService Signatory(TestHarness h, int organizationId = 1) =>
            new(h.FreshContext(), Tenant(organizationId), h.Storage);

        private static async Task<byte[]> ReadSignature(OrganizationSignatoryService service)
        {
            var file = await service.OpenSignatureAsync();
            Assert.NotNull(file);
            await using var content = file.Value.Content;
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer);
            return buffer.ToArray();
        }

        [Fact]
        public async Task Signatory_is_saved_per_organization_and_the_signature_is_private()
        {
            using var h = new TestHarness();

            var empty = await Signatory(h).GetAsync();
            Assert.Null(empty.SignatoryName);
            Assert.False(empty.HasSignature);
            Assert.Null(await Signatory(h).OpenSignatureAsync());

            var saved = await Signatory(h).UpdateAsync("  Dr.  Anita   Rao ", " Director ");
            Assert.Equal("Dr. Anita Rao", saved.SignatoryName);
            Assert.Equal("Director", saved.SignatoryTitle);
            Assert.Equal("KINI", saved.OrganizationName);

            var withImage = await Signatory(h).SaveSignatureAsync(TestHarness.Png(seed: 7));
            Assert.True(withImage.HasSignature);
            var file = await Signatory(h).OpenSignatureAsync();
            Assert.Equal("image/png", file!.Value.ContentType);
            file.Value.Content.Dispose();
            Assert.Equal(7, (await ReadSignature(Signatory(h)))[^1]);

            // Stored under App_Data (not wwwroot), so it is never a public static file.
            var path = h.FreshContext().Organizations.Single(o => o.OrganizationId == 1).CertificateSignaturePath!;
            Assert.StartsWith("certificatesignatures/1/", path);
            Assert.False(Directory.Exists(Path.Combine(h.Root, "wwwroot", "certificatesignatures")));

            // Another organization sees none of it and cannot read the file.
            var other = await Signatory(h, organizationId: 2).GetAsync();
            Assert.Null(other.SignatoryName);
            Assert.False(other.HasSignature);
            Assert.Null(await Signatory(h, organizationId: 2).OpenSignatureAsync());
        }

        [Fact]
        public async Task Replacing_and_removing_the_signature_cleans_up_the_old_file()
        {
            using var h = new TestHarness();
            await Signatory(h).SaveSignatureAsync(TestHarness.Png(seed: 1));
            var firstPath = h.FreshContext().Organizations.Single(o => o.OrganizationId == 1).CertificateSignaturePath!;

            await Signatory(h).SaveSignatureAsync(TestHarness.Png(seed: 2));
            Assert.Null(h.Storage.OpenRead(firstPath));
            Assert.Equal(2, (await ReadSignature(Signatory(h)))[^1]);

            var removed = await Signatory(h).RemoveSignatureAsync();
            Assert.False(removed.HasSignature);
            Assert.Null(await Signatory(h).OpenSignatureAsync());
        }

        [Fact]
        public async Task Signatory_input_is_validated()
        {
            using var h = new TestHarness();
            Assert.Equal(400, (await Assert.ThrowsAsync<OrganizationSignatoryException>(() => Signatory(h).UpdateAsync("   ", "x"))).StatusCode);
            Assert.Equal(400, (await Assert.ThrowsAsync<OrganizationSignatoryException>(() => Signatory(h).UpdateAsync(new string('a', 121), null))).StatusCode);
            Assert.Equal(400, (await Assert.ThrowsAsync<OrganizationSignatoryException>(() => Signatory(h).SaveSignatureAsync(null))).StatusCode);
            Assert.Equal(400, (await Assert.ThrowsAsync<OrganizationSignatoryException>(() => Signatory(h).SaveSignatureAsync(TestHarness.TextAsPng()))).StatusCode);

            // WebP can't be embedded in the certificate PDF.
            var webp = "RIFF"u8.ToArray().Concat(new byte[4]).Concat("WEBP"u8.ToArray()).Concat(new byte[32]).ToArray();
            Assert.Equal(400, (await Assert.ThrowsAsync<OrganizationSignatoryException>(() =>
                Signatory(h).SaveSignatureAsync(TestHarness.File(webp, "s.webp", "image/webp")))).StatusCode);

            var tooBig = TestHarness.Png(extraBytes: (int)OrganizationSignatoryService.MaxBytes);
            Assert.Equal(400, (await Assert.ThrowsAsync<OrganizationSignatoryException>(() => Signatory(h).SaveSignatureAsync(tooBig))).StatusCode);
            Assert.False((await Signatory(h).GetAsync()).HasSignature);
        }

        // ---------------- Course PDF lookup (bug 8) ----------------

        private static CourseService Courses(TestHarness h, int organizationId = 1)
        {
            var tenant = Tenant(organizationId);
            return new CourseService(new CourseRepository(h.FreshContext(), tenant), Mock.Of<INotificationService>(), tenant, new FakeEnvironment(h.Root));
        }

        private static void SetPdf(TestHarness h, int courseId, string? url)
        {
            using var db = h.FreshContext();
            db.Courses.Single(c => c.CourseId == courseId).PdfUrl = url;
            db.SaveChanges();
        }

        [Fact]
        public async Task Course_pdf_is_read_from_the_api_web_root_and_each_failure_has_its_own_reason()
        {
            using var h = new TestHarness();
            var service = Courses(h);
            Assert.Equal(Path.Combine(h.Root, "wwwroot", "coursepdfs"), service.PdfFolder);

            Assert.Equal(CoursePdfStatus.CourseNotFound, (await service.GetPdfAsync(999)).Status);
            Assert.Equal(CoursePdfStatus.NoPdf, (await service.GetPdfAsync(10)).Status);

            SetPdf(h, 10, "/coursepdfs/missing.pdf");
            Assert.Equal(CoursePdfStatus.FileMissing, (await Courses(h).GetPdfAsync(10)).Status);

            Directory.CreateDirectory(service.PdfFolder);
            await File.WriteAllBytesAsync(Path.Combine(service.PdfFolder, "notes.pdf"), "%PDF-1.4"u8.ToArray());
            SetPdf(h, 10, "/coursepdfs/notes.pdf");
            var found = await Courses(h).GetPdfAsync(10);
            Assert.Equal(CoursePdfStatus.Ok, found.Status);
            Assert.Equal(Path.Combine(service.PdfFolder, "notes.pdf"), found.FilePath);
            Assert.Equal("React.pdf", found.FileName);
        }

        [Fact]
        public async Task Course_pdf_path_cannot_escape_the_folder_or_cross_organizations()
        {
            using var h = new TestHarness();
            var folder = Courses(h).PdfFolder;
            Directory.CreateDirectory(folder);
            await File.WriteAllBytesAsync(Path.Combine(h.Root, "wwwroot", "secret.pdf"), "%PDF"u8.ToArray());

            SetPdf(h, 10, "/coursepdfs/../secret.pdf");
            Assert.Equal(CoursePdfStatus.FileMissing, (await Courses(h).GetPdfAsync(10)).Status);

            await File.WriteAllBytesAsync(Path.Combine(folder, "other.pdf"), "%PDF"u8.ToArray());
            SetPdf(h, 20, "/coursepdfs/other.pdf");
            Assert.Equal(CoursePdfStatus.CourseNotFound, (await Courses(h, organizationId: 1).GetPdfAsync(20)).Status);
            Assert.Equal(CoursePdfStatus.Ok, (await Courses(h, organizationId: 2).GetPdfAsync(20)).Status);
        }

        // ---------------- Student enrollment details (bug 5) ----------------

        private static StudentService Students(TestHarness h)
        {
            var tenant = Tenant(1);
            var db = h.FreshContext();
            return new StudentService(new StudentRepository(db, tenant), Mock.Of<IAuthRepository>(), Mock.Of<IEmailService>(),
                Mock.Of<IBatchRepository>(), db, tenant, Mock.Of<INotificationService>(), Mock.Of<IJwtService>(),
                new ConfigurationBuilder().Build());
        }

        [Fact]
        public async Task Student_details_include_batch_mode_mentor_from_batch_and_enrolled_date()
        {
            using var h = new TestHarness();
            var enrolledAt = new DateTime(2026, 11, 3, 9, 0, 0, DateTimeKind.Utc);
            using (var db = h.FreshContext())
            {
                db.Mentors.Add(new Mentor { MentorId = 1, OrganizationId = 1, FirstName = "Hima", LastName = "G", Email = "m@test", Phone = "1", Status = true });
                db.Students.Add(new Student { StudentId = 5, OrganizationId = 1, FirstName = "Test", LastName = "Student", Email = "s@test", Phone = "9", CourseId = 10, BatchId = 100, MentorId = null });
                db.StudentEnrollments.AddRange(
                    new StudentEnrollment { OrganizationId = 1, StudentId = 5, CourseId = 10, BatchId = 100, EnrolledAt = enrolledAt.AddDays(5) },
                    new StudentEnrollment { OrganizationId = 1, StudentId = 5, CourseId = 10, BatchId = 100, EnrolledAt = enrolledAt },
                    new StudentEnrollment { OrganizationId = 1, StudentId = 5, CourseId = 11, BatchId = 100, EnrolledAt = enrolledAt.AddYears(-1) });
                db.SaveChanges();
            }

            var dto = await Students(h).GetByIdAsync(5);

            Assert.NotNull(dto);
            Assert.Equal("React", dto!.CourseName);
            Assert.Equal("Hima G", dto.MentorName);           // the batch's mentor when none is set on the student
            Assert.False(string.IsNullOrWhiteSpace(dto.BatchType));
            Assert.NotNull(dto.BatchStartDate);
            Assert.Equal(enrolledAt, dto.EnrolledAt);          // earliest enrollment of the student's own course
        }
    }
}
