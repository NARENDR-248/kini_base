using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using TalentSphereAPI.DTOs.Common;
using TalentSphereAPI.DTOs.Course;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services.Tenancy;
using TalentSphereAPI.Services.Interfaces;

namespace TalentSphereAPI.Services
{
    public class CourseService : ICourseService
    {
        private readonly ICourseRepository _repository;

        private readonly INotificationService _notificationService;

        private readonly ITenantContext _tenantContext;

        private readonly IWebHostEnvironment? _environment;

        public CourseService(
    ICourseRepository repository,
    INotificationService notificationService,
    ITenantContext tenantContext,
    IWebHostEnvironment? environment = null)
        {
            _environment = environment;

            _repository = repository;

            _notificationService =
                notificationService;

            _tenantContext =
                tenantContext;
        }

        /// <summary>
        /// wwwroot/coursepdfs of this API. Taken from the host (content root), not the process's current
        /// directory, so uploads and downloads always use the same folder however the API was started.
        /// </summary>
        public string PdfFolder => Path.Combine(
            _environment?.WebRootPath
                ?? Path.Combine(_environment?.ContentRootPath ?? AppContext.BaseDirectory, "wwwroot"),
            "coursepdfs");

        private static string DuplicateNameMessage(string courseName) =>
            $"A course named \"{courseName.Trim()}\" already exists. Please use a different name.";

        // =====================================================
        // GET ALL
        // =====================================================

        public async Task<PagedResponse<CourseDto>>
            GetAllAsync(
                string? search,
                bool? status,
                int? mentorId,
                int? batchId,
                string? level,
                string? sortBy,
                string? sortOrder,
                int page,
                int pageSize)
        {
            if (page <= 0)
                page = 1;

            if (pageSize <= 0)
                pageSize = 10;

            if (pageSize > 100)
                pageSize = 100;

            var result =
                await _repository.GetAllAsync(
                    search,
                    status,
                    mentorId,
                    batchId,
                    level,
                    sortBy,
                    sortOrder,
                    page,
                    pageSize);

            var courses =
                result.Courses.Select(c =>
                    MapToDto(c))
                .ToList();

            return new PagedResponse<CourseDto>
            {
                Data = courses,

                TotalRecords =
                    result.TotalCount,

                PageNumber =
                    page,

                PageSize =
                    pageSize
            };
        }

        // =====================================================
        // GET BY ID
        // =====================================================

        public async Task<CourseDto?> GetByIdAsync(
            int id)
        {
            var course =
                await _repository.GetByIdAsync(id);

            if (course == null)
                return null;

            return MapToDto(course);
        }

        // =====================================================
        // CREATE
        // =====================================================

        public async Task<CourseDto> CreateAsync(
    CreateCourseDto dto)
        {
            // -------------------------------------------------
            // Validate Course Name
            // -------------------------------------------------

            if (string.IsNullOrWhiteSpace(
                dto.CourseName))
            {
                throw new Exception(
                    "Course name is required.");
            }

            if (await _repository.NameExistsAsync(dto.CourseName))
            {
                throw new Exception(
                    DuplicateNameMessage(dto.CourseName));
            }

            // -------------------------------------------------
            // Validate Duration
            // -------------------------------------------------

            if (string.IsNullOrWhiteSpace(
                dto.Duration))
            {
                throw new Exception(
                    "Course duration is required.");
            }

            // -------------------------------------------------
            // Validate Level
            // -------------------------------------------------

            if (string.IsNullOrWhiteSpace(
                dto.Level))
            {
                throw new Exception(
                    "Course level is required.");
            }

            // -------------------------------------------------
            // Validate Price
            // -------------------------------------------------

            if (dto.Price < 0)
            {
                throw new Exception(
                    "Course price cannot be negative.");
            }

            // -------------------------------------------------
            // Create Course
            // OrganizationId is automatically assigned
            // by CourseRepository using TenantContext.
            // -------------------------------------------------

            var course =
                new Course
                {
                    CourseName =
                        dto.CourseName.Trim(),

                    Duration =
                        dto.Duration.Trim(),

                    Level =
                        dto.Level.Trim(),

                    Price =
                        dto.Price,

                    // The form's Active / Draft choice (Active when not sent).
                    Status = dto.Status ?? true,

                    // Listed on the public catalogue; Draft (Status = false)
                    // courses stay hidden because the catalogue requires Status.
                    IsPublic = true
                };

            await _repository
                .CreateAsync(course);

            // -------------------------------------------------
            // Reload Course
            // -------------------------------------------------

            var createdCourse =
                await _repository
                    .GetByIdAsync(course.CourseId);

            if (createdCourse == null)
            {
                throw new Exception(
                    "Course was created but could not be retrieved.");
            }

            // =====================================================
            // ORGANIZATION NOTIFICATION - COURSE CREATED
            // =====================================================

            await _notificationService
                .CreateOrganizationNotificationAsync(
                    _tenantContext.OrganizationId,
                    "New Course Created",
                    $"Course '{createdCourse.CourseName}' has been created.",
                    NotificationType.CourseCreated,
                    createdCourse.CourseId,
                    ReferenceType.Course);

            // =====================================================
            // RETURN CREATED COURSE
            // =====================================================

            return MapToDto(createdCourse);
        }
        // =====================================================
        // UPDATE
        // =====================================================

        public async Task<bool> UpdateAsync(
            int id,
            UpdateCourseDto dto)
        {
            var course =
                await _repository
                    .GetByIdAsync(id);

            if (course == null)
                return false;

            // -------------------------------------------------
            // Validate Course Name
            // -------------------------------------------------

            if (string.IsNullOrWhiteSpace(
                dto.CourseName))
            {
                throw new Exception(
                    "Course name is required.");
            }

            // Only checked when the name changes, so courses that already
            // share a name can still be edited (and renamed apart).
            var nameChanged = !string.Equals(
                (course.CourseName ?? string.Empty).Trim(),
                dto.CourseName.Trim(),
                StringComparison.OrdinalIgnoreCase);

            if (nameChanged &&
                await _repository.NameExistsAsync(dto.CourseName, id))
            {
                throw new Exception(
                    DuplicateNameMessage(dto.CourseName));
            }

            // -------------------------------------------------
            // Validate Duration
            // -------------------------------------------------

            if (string.IsNullOrWhiteSpace(
                dto.Duration))
            {
                throw new Exception(
                    "Course duration is required.");
            }

            // -------------------------------------------------
            // Validate Level
            // -------------------------------------------------

            if (string.IsNullOrWhiteSpace(
                dto.Level))
            {
                throw new Exception(
                    "Course level is required.");
            }

            // -------------------------------------------------
            // Validate Price
            // -------------------------------------------------

            if (dto.Price < 0)
            {
                throw new Exception(
                    "Course price cannot be negative.");
            }

            // -------------------------------------------------
            // Update Course
            // -------------------------------------------------

            course.CourseName =
                dto.CourseName.Trim();

            course.Duration =
                dto.Duration.Trim();

            course.Level =
                dto.Level.Trim();

            course.Price =
                dto.Price;

            course.Status =
                dto.Status;

            // An Active course is shown on the public catalogue (courses
            // created before this rule were saved hidden).
            if (dto.Status)
                course.IsPublic = true;

            var result =
     await _repository
         .UpdateAsync(course);

            if (result)
            {
                // =====================================================
                // ORGANIZATION NOTIFICATION - COURSE UPDATED
                // =====================================================

                await _notificationService
    .CreateOrganizationNotificationAsync(
        _tenantContext.OrganizationId,
        "Course Updated",
        $"Course '{course.CourseName}' has been updated.",
        NotificationType.CourseUpdated,
        course.CourseId,
        ReferenceType.Course);
            }

                return result;
        }

        // =====================================================
        // DELETE
        // =====================================================

        public async Task<bool> DeleteAsync(
            int id)
        {
            return await _repository
                .DeleteAsync(id);
        }

        // =====================================================
        // UPLOAD PDF
        // =====================================================

        public async Task<string?> UploadPdfAsync(
            int courseId,
            IFormFile file)
        {
            var course =
                await _repository
                    .GetByIdAsync(courseId);

            if (course == null)
                return null;

            var folder = PdfFolder;

            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            // The original name rides along in the stored name ("<guid>--<original>.pdf") so a
            // download returns the file under the name it was uploaded with, without a schema change.
            var fileName =
                StoredPdfName(file.FileName);

            var path =
                Path.Combine(
                    folder,
                    fileName);

            await using (
                var stream =
                    new FileStream(
                        path,
                        FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            course.PdfUrl =
                "/coursepdfs/" + fileName;

            await _repository
                .UpdateAsync(course);

            return course.PdfUrl;
        }

        // =====================================================
        // GET / OPEN COURSE PDF
        // =====================================================

        public async Task<CoursePdfLookup> GetPdfAsync(
            int courseId)
        {
            // CourseRepository.GetByIdAsync() is scoped to the current organization (TenantContext),
            // so another organization's course is "not found", never its file.
            var course =
                await _repository.GetByIdAsync(courseId);

            if (course == null)
                return new CoursePdfLookup(CoursePdfStatus.CourseNotFound);

            if (string.IsNullOrWhiteSpace(course.PdfUrl))
                return new CoursePdfLookup(CoursePdfStatus.NoPdf);

            // Only the file name is used, so a stored path can never point outside the folder.
            var fileName =
                Path.GetFileName(course.PdfUrl.Replace('\\', '/'));

            if (string.IsNullOrWhiteSpace(fileName))
                return new CoursePdfLookup(CoursePdfStatus.NoPdf);

            var filePath =
                Path.Combine(PdfFolder, fileName);

            if (!System.IO.File.Exists(filePath))
                return new CoursePdfLookup(CoursePdfStatus.FileMissing);

            return new CoursePdfLookup(CoursePdfStatus.Ok, filePath, DownloadPdfName(fileName, course.CourseName));
        }

        private const string StoredNameSeparator = "--";

        /// <summary>"Week 1 Notes.pdf" is stored as "&lt;guid&gt;--Week 1 Notes.pdf"; unsafe characters are dropped.</summary>
        public static string StoredPdfName(string? uploadedName)
        {
            var original = SafeFileStem(Path.GetFileNameWithoutExtension(uploadedName ?? string.Empty));
            var id = Guid.NewGuid().ToString("N");
            return original.Length > 0 ? $"{id}{StoredNameSeparator}{original}.pdf" : $"{id}.pdf";
        }

        /// <summary>
        /// The name a downloaded course PDF is saved as: the uploaded file's own name when it was kept
        /// (see <see cref="StoredPdfName"/>); for PDFs uploaded before that, the course name.
        /// </summary>
        public static string DownloadPdfName(string storedFileName, string? courseName)
        {
            var stem = Path.GetFileNameWithoutExtension(storedFileName);
            var separator = stem.IndexOf(StoredNameSeparator, StringComparison.Ordinal);
            var original = separator >= 0 ? SafeFileStem(stem[(separator + StoredNameSeparator.Length)..]) : string.Empty;
            if (original.Length == 0) original = SafeFileStem(courseName ?? string.Empty);
            return $"{(original.Length > 0 ? original : "course")}.pdf";
        }

        private static string SafeFileStem(string value)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var cleaned = new string(value.Where(c => !invalid.Contains(c) && !char.IsControl(c)).ToArray()).Trim().Trim('.');
            return cleaned.Length > 120 ? cleaned[..120].TrimEnd() : cleaned;
        }

        // =====================================================
        // MAPPING
        // =====================================================

        private static CourseDto MapToDto(
    Course c)
        {
            return new CourseDto
            {
                CourseId =
                    c.CourseId,

                CourseName =
                    c.CourseName,

                Duration =
                    c.Duration,

                BatchIds =
                    c.Batches
                        .Select(b => b.BatchId)
                        .ToList(),

                BatchNames =
                    c.Batches
                        .Select(b => b.BatchName)
                        .ToList(),

                Level =
                    c.Level,

                Price =
                    c.Price,

                PdfUrl =
                    c.PdfUrl,

                PosterUrl =
                    c.PosterUrl,

                TotalPurchases = 0,

                TotalAssessments =
                    c.Assessments?.Count ?? 0,

                Status =
                    c.Status
            };
        }
    }

    public enum CoursePdfStatus { Ok, CourseNotFound, NoPdf, FileMissing }

    /// <summary>Result of looking up a course's PDF: the file when Ok, otherwise why there is none.</summary>
    public record CoursePdfLookup(CoursePdfStatus Status, string? FilePath = null, string? FileName = null);
}
