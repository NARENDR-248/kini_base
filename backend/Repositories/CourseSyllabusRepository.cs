using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.CourseSyllabus;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Tenancy;
using static TalentSphereAPI.DTOs.CourseSyllabus.CourseLessonDto;

namespace TalentSphereAPI.Repositories
{
    public class CourseSyllabusRepository
        : ICourseSyllabusRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantContext _tenantContext;

        public CourseSyllabusRepository(
            ApplicationDbContext context,
            ITenantContext tenantContext)
        {
            _context = context;
            _tenantContext = tenantContext;
        }

        private int OrganizationId =>
            _tenantContext.OrganizationId;

        // =====================================================
        // GET SYLLABUS
        // =====================================================

        public async Task<CourseSyllabusDto?> GetByCourseIdAsync(
    int courseId,
    int? batchId = null)
        {
            var course = await _context.Courses
                .AsNoTracking()
                .Where(c =>
                    c.CourseId == courseId &&
                    c.OrganizationId == OrganizationId)
                .Include(c => c.Modules)
                    .ThenInclude(m => m.Topics)
                        .ThenInclude(t => t.Lessons)
                .AsSplitQuery()
                .FirstOrDefaultAsync();

            if (course == null)
                return null;

            var result = MapToDto(course);

            if (!batchId.HasValue)
                return result;

            var batch = await _context.Batches
                .AsNoTracking()
                .FirstOrDefaultAsync(b =>
                    b.BatchId == batchId.Value &&
                    b.CourseId == courseId &&
                    b.OrganizationId == OrganizationId);

            if (batch == null)
                throw new ArgumentException(
                    "The selected batch does not belong to this course.");

            var progress = await _context.BatchModuleCompletions
                .AsNoTracking()
                .Where(x =>
                    x.BatchId == batchId.Value &&
                    x.CourseId == courseId)
                .Select(x => new
                {
                    x.ModuleId,
                    x.IsCompleted,
                    x.Status
                })
                .ToListAsync();

            var progressByModule = progress.ToDictionary(
                x => x.ModuleId,
                x => x.IsCompleted);

            var statusByModule = progress.ToDictionary(
                x => x.ModuleId,
                x => x.IsCompleted == true ? "Completed" : string.IsNullOrEmpty(x.Status) ? "Pending" : x.Status);

            foreach (var module in result.Modules)
            {
                module.BatchProgress = new List<BatchModuleProgressDto>
        {
            new BatchModuleProgressDto
            {
                BatchId = batchId.Value,
                IsCompleted = progressByModule.TryGetValue(
                    module.ModuleId,
                    out var completed)
                        ? completed
                        : null,
                Status = statusByModule.GetValueOrDefault(module.ModuleId) ?? "Pending"
            }
        };
            }

            return result;
        }
        // =====================================================
        // CREATE / REPLACE SYLLABUS
        // =====================================================

        public async Task<CourseSyllabusDto>
            CreateOrReplaceAsync(
                int courseId,
                CreateCourseSyllabusDto dto)
        {
            var course =
                await _context.Courses
                    .Where(c =>
                        c.CourseId == courseId &&
                        c.OrganizationId == OrganizationId)
                    .Include(c => c.Modules)
                        .ThenInclude(m => m.Topics)
                            .ThenInclude(t => t.Lessons)
                    .AsSplitQuery()
                    .FirstOrDefaultAsync();

            if (course == null)
            {
                throw new KeyNotFoundException(
                    "Course not found.");
            }

            var incoming = dto?.Modules ?? new List<CreateCourseModuleDto>();

            foreach (var m in incoming)
            {
                if (string.IsNullOrWhiteSpace(m.ModuleName))
                    throw new ArgumentException("Every module needs a name.");
                if (m.EstimatedDurationMinutes is < 0 or > 100000)
                    throw new ArgumentException("Estimated duration must be between 0 and 100000 minutes.");
                if (m.PlannedClassCount is < 0 or > 500)
                    throw new ArgumentException($"Planned classes for \"{m.ModuleName.Trim()}\" must be between 0 and 500.");
                if (m.Topics.Any(t => string.IsNullOrWhiteSpace(t.TopicName)))
                    throw new ArgumentException($"Every topic in \"{m.ModuleName.Trim()}\" needs a name.");
            }

            // =================================================
            // UPDATE IN PLACE (module and topic ids stay stable)
            // =================================================
            // Live classes, class reports, syllabus versions and progress
            // point at module/topic ids, so the syllabus is never wiped and
            // recreated. Existing rows are matched by id, then by number;
            // removed rows are deleted when nothing references them and
            // archived otherwise.

            var active = course.Modules.Where(m => !m.IsArchived).ToList();
            var keptModules = new HashSet<CourseModule>();

            // A request that identifies modules/topics by id (the course planning editor does) means a row
            // without an id is new. Only id-less requests (older screens) fall back to matching by number;
            // otherwise a new module could take over a just-removed module's row, classes and progress.
            var modulesById = incoming.Any(m => m.ModuleId != null);
            var topicsById = incoming.Any(m => m.Topics.Any(t => t.TopicId != null));

            foreach (var moduleDto in incoming)
            {
                var module =
                    (moduleDto.ModuleId is int moduleId
                        ? active.FirstOrDefault(m => m.ModuleId == moduleId)
                        : null)
                    ?? (modulesById ? null : active.FirstOrDefault(m =>
                        !keptModules.Contains(m) &&
                        m.ModuleNumber == moduleDto.ModuleNumber &&
                        moduleDto.ModuleId == null));

                if (moduleDto.ModuleId is int requested && module == null)
                    throw new ArgumentException($"Module {requested} is not part of this course's syllabus.");

                if (module == null)
                {
                    module = new CourseModule { CourseId = course.CourseId };
                    course.Modules.Add(module);
                }
                else if (!keptModules.Add(module))
                {
                    throw new ArgumentException($"Module {module.ModuleId} appears more than once.");
                }

                keptModules.Add(module);
                module.ModuleNumber = moduleDto.ModuleNumber;
                module.ModuleName = moduleDto.ModuleName.Trim();
                module.Description = moduleDto.Description?.Trim();
                module.EstimatedDurationMinutes = moduleDto.EstimatedDurationMinutes;
                if (moduleDto.PlannedClassCount is int planned)
                    module.PlannedClassCount = planned == 0 ? null : planned;

                var activeTopics = module.Topics.Where(t => !t.IsArchived).ToList();
                var keptTopics = new HashSet<CourseTopic>();

                foreach (var topicDto in moduleDto.Topics)
                {
                    var topic =
                        (topicDto.TopicId is int topicId
                            ? activeTopics.FirstOrDefault(t => t.TopicId == topicId)
                            : null)
                        ?? (topicsById ? null : activeTopics.FirstOrDefault(t =>
                            !keptTopics.Contains(t) &&
                            t.TopicNumber == topicDto.TopicNumber &&
                            topicDto.TopicId == null));

                    if (topicDto.TopicId is int requestedTopic && topic == null)
                        throw new ArgumentException($"Topic {requestedTopic} is not part of module \"{module.ModuleName}\".");

                    if (topic == null)
                    {
                        topic = new CourseTopic { IsMandatory = true };
                        module.Topics.Add(topic);
                    }

                    keptTopics.Add(topic);
                    topic.TopicNumber = topicDto.TopicNumber;
                    topic.TopicName = topicDto.TopicName.Trim();
                    topic.Description = topicDto.Description?.Trim();
                    if (topicDto.IsMandatory is bool mandatory)
                        topic.IsMandatory = mandatory;

                    // Lessons are not referenced elsewhere: update by id/number, remove the rest.
                    var keptLessons = new HashSet<CourseLesson>();
                    foreach (var lessonDto in topicDto.Lessons)
                    {
                        var lesson =
                            (lessonDto.LessonId is int lessonId
                                ? topic.Lessons.FirstOrDefault(l => l.LessonId == lessonId)
                                : null)
                            ?? topic.Lessons.FirstOrDefault(l =>
                                !keptLessons.Contains(l) &&
                                l.LessonNumber == lessonDto.LessonNumber);

                        if (lesson == null)
                        {
                            lesson = new CourseLesson();
                            topic.Lessons.Add(lesson);
                        }

                        keptLessons.Add(lesson);
                        lesson.LessonNumber = lessonDto.LessonNumber;
                        lesson.LessonName = lessonDto.LessonName.Trim();
                        lesson.Description = lessonDto.Description?.Trim();
                    }

                    foreach (var removed in topic.Lessons.Where(l => !keptLessons.Contains(l)).ToList())
                        topic.Lessons.Remove(removed);
                }

                foreach (var removed in activeTopics.Where(t => !keptTopics.Contains(t)))
                    await RemoveTopicAsync(module, removed);
            }

            foreach (var removed in active.Where(m => !keptModules.Contains(m)))
                await RemoveModuleAsync(course, removed);

            await _context.SaveChangesAsync();

            return MapToDto(course);
        }

        private async Task RemoveTopicAsync(CourseModule module, CourseTopic topic)
        {
            var referenced =
                await _context.LiveClasses.AnyAsync(c => c.TopicId == topic.TopicId) ||
                await _context.ClassCompletionReportTopics.AnyAsync(t => t.TopicId == topic.TopicId);

            if (referenced)
                topic.IsArchived = true;
            else
                module.Topics.Remove(topic);
        }

        private async Task RemoveModuleAsync(Course course, CourseModule module)
        {
            var id = module.ModuleId;
            var referenced =
                await _context.LiveClasses.AnyAsync(c => c.ModuleId == id) ||
                await _context.ClassCompletionReports.AnyAsync(r => r.ModuleId == id) ||
                await _context.BatchModuleCompletions.AnyAsync(c => c.ModuleId == id) ||
                await _context.BatchModuleAssignments.AnyAsync(a => a.ModuleId == id) ||
                await _context.StudentModuleProgresses.AnyAsync(p => p.ModuleId == id) ||
                await _context.CourseSyllabusVersionModules.AnyAsync(vm =>
                    vm.ModuleId == id &&
                    _context.CourseSyllabusVersions.Any(v =>
                        v.SyllabusVersionId == vm.SyllabusVersionId &&
                        v.Status != Models.ModuleProgress.SyllabusVersionStatus.Draft));

            if (referenced)
            {
                // Published versions and past classes keep pointing at it.
                module.IsArchived = true;
                return;
            }

            var draftEntries = await _context.CourseSyllabusVersionModules
                .Where(vm => vm.ModuleId == id)
                .ToListAsync();
            _context.CourseSyllabusVersionModules.RemoveRange(draftEntries);
            course.Modules.Remove(module);
        }

        // =====================================================
        // MAP COURSE -> SYLLABUS DTO
        // =====================================================

        private static CourseSyllabusDto MapToDto(
            Course course)
        {
            return new CourseSyllabusDto
            {
                CourseId =
                    course.CourseId,

                CourseName =
                    course.CourseName,

                CourseCode =
                    course.CourseCode,

                Description =
                    course.Description ?? string.Empty,

                Modules =
                    course.Modules
                        .Where(m => !m.IsArchived)
                        .OrderBy(m => m.ModuleNumber)
                        .Select(m =>
                            new CourseModuleDto
                            {
                                ModuleId =
                                    m.ModuleId,

                                ModuleNumber =
                                    m.ModuleNumber,

                                ModuleName =
                                    m.ModuleName,

                                EstimatedDurationMinutes =
                                    m.EstimatedDurationMinutes,

                                PlannedClassCount =
                                    m.PlannedClassCount,

                                Description =
                                    m.Description
                                    ?? string.Empty,

                                Topics =
                                    m.Topics
                                        .Where(t => !t.IsArchived)
                                        .OrderBy(t =>
                                            t.TopicNumber)
                                        .Select(t =>
                                            new CourseTopicDto
                                            {
                                                TopicId =
                                                    t.TopicId,

                                                TopicNumber =
                                                    t.TopicNumber,

                                                TopicName =
                                                    t.TopicName,

                                                IsMandatory =
                                                    t.IsMandatory,

                                                Description =
                                                    t.Description
                                                    ?? string.Empty,

                                                Lessons =
                                                    t.Lessons
                                                        .OrderBy(l =>
                                                            l.LessonNumber)
                                                        .Select(l =>
                                                            new CourseLessonDto
                                                            {
                                                                LessonId =
                                                                    l.LessonId,

                                                                LessonNumber =
                                                                    l.LessonNumber,

                                                                LessonName =
                                                                    l.LessonName,

                                                                Description =
                                                                    l.Description
                                                                    ?? string.Empty
                                                            })
                                                        .ToList()
                                            })
                                        .ToList()
                            })
                        .ToList()
            };
        }
    }
}