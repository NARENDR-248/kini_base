using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.ModuleProgress;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.ModuleProgress;

namespace TalentSphereAPI.Services.ModuleProgress
{
    public interface IModuleProgressService
    {
        /// <summary>
        /// Checks that a class may be scheduled for this batch/module/topic/class type and returns the mentor
        /// who teaches the module (the class's mentor). actor null = a system caller (no mentor restriction).
        /// </summary>
        Task<int> ValidateScheduleAsync(ProgressActor? actor, int batchId, int courseId, int moduleId, int? topicId, string classType, CancellationToken ct = default);

        Task<ModuleOptionsResponseDto> GetModuleOptionsAsync(ProgressActor actor, int batchId, string? classType, CancellationToken ct = default);

        Task<ClassReportContextDto> GetReportContextAsync(ProgressActor actor, int liveClassId, CancellationToken ct = default);
        Task<ClassReportDto> SubmitReportAsync(ProgressActor actor, int liveClassId, SubmitClassReportDto dto, CancellationToken ct = default);

        Task<StudentProgressDto> GetStudentProgressAsync(ProgressActor actor, CancellationToken ct = default);
        Task<MentorProgressDto> GetMentorProgressAsync(ProgressActor actor, CancellationToken ct = default);
        Task<BatchProgressDto> GetBatchProgressAsync(ProgressActor actor, int batchId, CancellationToken ct = default);
        Task<OrganizationProgressDto> GetOrganizationProgressAsync(ProgressActor actor, int? courseId, CancellationToken ct = default);

        Task<ModuleProgressItemDto> AssignModuleMentorAsync(ProgressActor actor, int batchId, int moduleId, int mentorId, CancellationToken ct = default);
        Task<BatchProgressDto> CloseBatchAsync(ProgressActor actor, int batchId, CloseBatchDto dto, CancellationToken ct = default);
    }

    /// <summary>
    /// The one place progress is calculated. Every number comes from database records (syllabus version modules,
    /// class completion reports, attendance); nothing a browser sends is ever taken as a percentage or status.
    /// </summary>
    public class ModuleProgressService : IModuleProgressService
    {
        private static readonly AttendanceStatus[] AttendedStatuses = { AttendanceStatus.Present, AttendanceStatus.Late };

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _time;

        public ModuleProgressService(ApplicationDbContext db, TimeProvider? time = null)
        {
            _db = db;
            _time = time ?? TimeProvider.System;
        }

        private DateTime LocalNow => _time.GetLocalNow().DateTime;

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Batch state (shared by every read and write)
        // ══════════════════════════════════════════════════════════════════════════════════════════

        internal sealed class ModuleState
        {
            public int ModuleId { get; init; }
            public int Sequence { get; init; }
            public string Name { get; init; } = string.Empty;
            public int? DurationMinutes { get; init; }
            public string Status { get; set; } = ModuleDeliveryStatus.Pending;
            public int AssignedMentorId { get; set; }
            public List<CourseTopic> Topics { get; init; } = new();
            public HashSet<int> MandatoryTopicIds { get; init; } = new();
            public HashSet<int> CoveredTopicIds { get; init; } = new();
            public int ClassesHeld { get; set; }
        }

        internal sealed class BatchState
        {
            public Batch Batch { get; init; } = null!;
            public string CourseName { get; init; } = string.Empty;
            public CourseSyllabusVersion? Version { get; init; }
            public List<ModuleState> Modules { get; init; } = new();
            public int Completed => Modules.Count(m => m.Status == ModuleDeliveryStatus.Completed);
        }

        internal async Task<List<BatchState>> LoadBatchStatesAsync(IReadOnlyCollection<Batch> batches, CancellationToken ct)
        {
            if (batches.Count == 0) return new List<BatchState>();
            var batchIds = batches.Select(b => b.BatchId).ToList();
            var courseIds = batches.Select(b => b.CourseId).Distinct().ToList();

            var courses = await _db.Courses.AsNoTracking().Where(c => courseIds.Contains(c.CourseId))
                .Select(c => new { c.CourseId, c.CourseName }).ToDictionaryAsync(c => c.CourseId, c => c.CourseName, ct);

            // Pinned versions, plus the latest published version for batches that are not pinned yet.
            var pinnedIds = batches.Where(b => b.SyllabusVersionId != null).Select(b => b.SyllabusVersionId!.Value).Distinct().ToList();
            var versions = await _db.CourseSyllabusVersions.AsNoTracking()
                .Where(v => pinnedIds.Contains(v.SyllabusVersionId) ||
                            (courseIds.Contains(v.CourseId) && v.Status == SyllabusVersionStatus.Published))
                .ToListAsync(ct);
            var versionById = versions.ToDictionary(v => v.SyllabusVersionId);
            var latestPublished = versions.Where(v => v.Status == SyllabusVersionStatus.Published)
                .GroupBy(v => v.CourseId).ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.VersionNumber).First());

            CourseSyllabusVersion? VersionOf(Batch b) =>
                b.SyllabusVersionId is int id
                    ? (versionById.TryGetValue(id, out var v) && v.CourseId == b.CourseId && v.OrganizationId == b.OrganizationId ? v : null)
                    : (latestPublished.TryGetValue(b.CourseId, out var p) && p.OrganizationId == b.OrganizationId ? p : null);

            var versionIds = batches.Select(VersionOf).Where(v => v != null).Select(v => v!.SyllabusVersionId).Distinct().ToList();
            var versionModules = await (
                from vm in _db.CourseSyllabusVersionModules.AsNoTracking()
                join m in _db.CourseModules.AsNoTracking() on vm.ModuleId equals m.ModuleId
                where versionIds.Contains(vm.SyllabusVersionId)
                select new { vm.SyllabusVersionId, vm.SequenceNumber, m.ModuleId, m.ModuleName, m.EstimatedDurationMinutes }).ToListAsync(ct);

            var moduleIds = versionModules.Select(m => m.ModuleId).Distinct().ToList();
            var topics = await _db.CourseTopics.AsNoTracking()
                .Where(t => moduleIds.Contains(t.ModuleId) && !t.IsArchived)
                .OrderBy(t => t.TopicNumber).ToListAsync(ct);
            var topicsByModule = topics.GroupBy(t => t.ModuleId).ToDictionary(g => g.Key, g => g.ToList());

            var completions = await _db.BatchModuleCompletions.AsNoTracking()
                .Where(c => batchIds.Contains(c.BatchId)).ToListAsync(ct);
            var assignments = await _db.BatchModuleAssignments.AsNoTracking()
                .Where(a => batchIds.Contains(a.BatchId)).ToListAsync(ct);

            // Curriculum delivery counts Regular classes that were held (fully or partly).
            var delivered = await (
                from r in _db.ClassCompletionReports.AsNoTracking()
                where batchIds.Contains(r.BatchId) && r.ClassType == ClassTypes.Regular && r.Status != ClassReportStatus.NotConducted
                select new { r.ClassCompletionReportId, r.BatchId, r.ModuleId }).ToListAsync(ct);
            var deliveredIds = delivered.Select(r => r.ClassCompletionReportId).ToList();
            var deliveredTopics = await _db.ClassCompletionReportTopics.AsNoTracking()
                .Where(t => deliveredIds.Contains(t.ClassCompletionReportId))
                .Select(t => new { t.ClassCompletionReportId, t.TopicId }).ToListAsync(ct);
            var reportKey = delivered.ToDictionary(r => r.ClassCompletionReportId, r => (r.BatchId, r.ModuleId));

            var result = new List<BatchState>();
            foreach (var batch in batches)
            {
                var version = VersionOf(batch);
                var state = new BatchState
                {
                    Batch = batch,
                    CourseName = courses.GetValueOrDefault(batch.CourseId) ?? string.Empty,
                    Version = version,
                };
                if (version != null)
                {
                    foreach (var vm in versionModules.Where(x => x.SyllabusVersionId == version.SyllabusVersionId).OrderBy(x => x.SequenceNumber))
                    {
                        var moduleTopics = topicsByModule.GetValueOrDefault(vm.ModuleId) ?? new List<CourseTopic>();
                        var completion = completions.FirstOrDefault(c => c.BatchId == batch.BatchId && c.ModuleId == vm.ModuleId);
                        var assignment = assignments.FirstOrDefault(a => a.BatchId == batch.BatchId && a.ModuleId == vm.ModuleId);
                        var moduleReports = delivered.Where(r => r.BatchId == batch.BatchId && r.ModuleId == vm.ModuleId).Select(r => r.ClassCompletionReportId).ToHashSet();
                        state.Modules.Add(new ModuleState
                        {
                            ModuleId = vm.ModuleId,
                            Sequence = vm.SequenceNumber,
                            Name = vm.ModuleName,
                            DurationMinutes = vm.EstimatedDurationMinutes,
                            Status = StatusOf(completion),
                            AssignedMentorId = assignment?.MentorId ?? batch.MentorId,
                            Topics = moduleTopics,
                            MandatoryTopicIds = moduleTopics.Where(t => t.IsMandatory).Select(t => t.TopicId).ToHashSet(),
                            CoveredTopicIds = deliveredTopics.Where(t => moduleReports.Contains(t.ClassCompletionReportId)).Select(t => t.TopicId).ToHashSet(),
                            ClassesHeld = moduleReports.Count,
                        });
                    }
                }
                result.Add(state);
            }
            return result;
        }

        private static string StatusOf(BatchModuleCompletion? completion) =>
            completion == null ? ModuleDeliveryStatus.Pending
            : completion.IsCompleted == true || completion.Status == ModuleDeliveryStatus.Completed ? ModuleDeliveryStatus.Completed
            : completion.Status == ModuleDeliveryStatus.InProgress ? ModuleDeliveryStatus.InProgress
            : ModuleDeliveryStatus.Pending;

        private async Task<BatchState> LoadBatchStateAsync(Batch batch, CancellationToken ct) =>
            (await LoadBatchStatesAsync(new[] { batch }, ct)).Single();

        private async Task<Batch> BatchInOrganizationAsync(int batchId, int organizationId, CancellationToken ct) =>
            await _db.Batches.AsNoTracking().FirstOrDefaultAsync(b => b.BatchId == batchId && b.OrganizationId == organizationId, ct)
            ?? throw ModuleProgressException.NotFound("Batch");

        private static ProgressValueDto Value(int completed, int total) => new()
        {
            Completed = completed,
            Total = total,
            HasModules = total > 0,
            Percentage = total > 0 ? Math.Round(completed * 100m / total, 1, MidpointRounding.AwayFromZero) : 0m,
        };

        private static decimal? Average(IEnumerable<ProgressValueDto> values)
        {
            var list = values.Where(v => v.HasModules).Select(v => v.Percentage).ToList();
            return list.Count == 0 ? null : Math.Round(list.Average(), 1, MidpointRounding.AwayFromZero);
        }

        private async Task<Dictionary<int, string>> MentorNamesAsync(IEnumerable<int> mentorIds, CancellationToken ct)
        {
            var ids = mentorIds.Distinct().ToList();
            return await _db.Mentors.AsNoTracking().Where(m => ids.Contains(m.MentorId))
                .ToDictionaryAsync(m => m.MentorId, m => (m.FirstName + " " + m.LastName).Trim(), ct);
        }

        private static bool MentorTeachesBatch(ProgressActor actor, BatchState state) =>
            actor.MentorId is int mentorId &&
            (state.Batch.MentorId == mentorId || state.Modules.Any(m => m.AssignedMentorId == mentorId));

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Scheduling
        // ══════════════════════════════════════════════════════════════════════════════════════════

        public async Task<int> ValidateScheduleAsync(ProgressActor? actor, int batchId, int courseId, int moduleId, int? topicId, string classType, CancellationToken ct = default)
        {
            var type = ClassTypes.Normalize(classType)
                ?? throw ModuleProgressException.Invalid("INVALID_CLASS_TYPE", "Class type must be Regular or Revision.");

            var batch = await _db.Batches.AsNoTracking().FirstOrDefaultAsync(b => b.BatchId == batchId, ct)
                ?? throw ModuleProgressException.NotFound("Batch");
            if (actor != null && batch.OrganizationId != actor.OrganizationId)
                throw ModuleProgressException.NotFound("Batch");
            if (batch.CourseId != courseId)
                throw ModuleProgressException.Invalid("BATCH_COURSE_MISMATCH", "The selected batch does not belong to the selected course.");
            if (batch.Status is BatchStatus.Completed or BatchStatus.Cancelled)
                throw ModuleProgressException.Invalid("BATCH_CLOSED", $"Classes cannot be scheduled for a {batch.Status.ToString().ToLowerInvariant()} batch.");

            var state = await LoadBatchStateAsync(batch, ct);
            if (state.Version == null)
                throw ModuleProgressException.Invalid("NO_APPROVED_SYLLABUS", "This batch has no approved syllabus version yet. Publish the course syllabus before scheduling classes.");

            var module = state.Modules.FirstOrDefault(m => m.ModuleId == moduleId)
                ?? throw ModuleProgressException.Invalid("MODULE_NOT_IN_SYLLABUS", "The selected module is not part of this batch's approved syllabus.");

            if (topicId is int t && module.Topics.All(x => x.TopicId != t))
                throw ModuleProgressException.Invalid("TOPIC_NOT_IN_MODULE", "The selected topic does not belong to the selected module.");

            if (type == ClassTypes.Regular && module.Status == ModuleDeliveryStatus.Completed)
                throw ModuleProgressException.Invalid("MODULE_ALREADY_COMPLETED", "This module is already completed for the batch. Schedule a Revision class instead.");
            if (type == ClassTypes.Revision && module.Status == ModuleDeliveryStatus.Pending)
                throw ModuleProgressException.Invalid("MODULE_NOT_STARTED", "Revision classes are only for modules that have been started or completed.");

            if (actor?.Kind == ProgressActorKind.Mentor && module.AssignedMentorId != actor.MentorId)
                throw ModuleProgressException.Forbidden("This module is assigned to another mentor for this batch.");
            if (actor?.Kind == ProgressActorKind.Student)
                throw ModuleProgressException.Forbidden("Students cannot schedule classes.");

            return module.AssignedMentorId;
        }

        public async Task<ModuleOptionsResponseDto> GetModuleOptionsAsync(ProgressActor actor, int batchId, string? classType, CancellationToken ct = default)
        {
            if (actor.Kind == ProgressActorKind.Student)
                throw ModuleProgressException.Forbidden("Students cannot schedule classes.");
            var type = ClassTypes.Normalize(classType)
                ?? throw ModuleProgressException.Invalid("INVALID_CLASS_TYPE", "Class type must be Regular or Revision.");

            var batch = await BatchInOrganizationAsync(batchId, actor.OrganizationId, ct);
            var state = await LoadBatchStateAsync(batch, ct);
            if (actor.Kind == ProgressActorKind.Mentor && !MentorTeachesBatch(actor, state))
                throw ModuleProgressException.NotFound("Batch");

            var response = new ModuleOptionsResponseDto
            {
                BatchId = batch.BatchId,
                ClassType = type,
                SyllabusVersionId = state.Version?.SyllabusVersionId,
                SyllabusVersionNumber = state.Version?.VersionNumber,
            };
            if (state.Version == null)
            {
                response.EmptyReason = "This batch has no approved syllabus version yet.";
                return response;
            }

            var mine = state.Modules.Where(m => actor.Kind != ProgressActorKind.Mentor || m.AssignedMentorId == actor.MentorId).ToList();
            var eligible = mine.Where(m => type == ClassTypes.Regular
                ? m.Status != ModuleDeliveryStatus.Completed
                : m.Status != ModuleDeliveryStatus.Pending).ToList();

            var names = await MentorNamesAsync(eligible.Select(m => m.AssignedMentorId), ct);
            response.Modules = eligible.Select(m => new ModuleOptionDto
            {
                ModuleId = m.ModuleId,
                SequenceNumber = m.Sequence,
                ModuleName = m.Name,
                Status = m.Status,
                AssignedMentorId = m.AssignedMentorId,
                AssignedMentorName = names.GetValueOrDefault(m.AssignedMentorId) ?? string.Empty,
                EstimatedDurationMinutes = m.DurationMinutes,
                Topics = m.Topics.Select(t => new TopicOptionDto
                {
                    TopicId = t.TopicId,
                    TopicNumber = t.TopicNumber,
                    TopicName = t.TopicName,
                    IsMandatory = t.IsMandatory,
                    IsCovered = m.CoveredTopicIds.Contains(t.TopicId),
                }).ToList(),
            }).ToList();

            if (response.Modules.Count == 0)
            {
                response.EmptyReason =
                    state.Modules.Count == 0 ? "The approved syllabus for this batch has no modules."
                    : mine.Count == 0 ? "No modules of this batch are assigned to you."
                    : type == ClassTypes.Regular ? "Every module assigned to you has been delivered. Schedule a Revision class to revisit one."
                    : "No module has been started yet, so there is nothing to revise.";
            }
            return response;
        }

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Class completion reports
        // ══════════════════════════════════════════════════════════════════════════════════════════

        private sealed record ClassInfo(LiveClass Class, Batch Batch);

        private async Task<ClassInfo> ClassForReportAsync(ProgressActor actor, int liveClassId, CancellationToken ct)
        {
            if (actor.Kind == ProgressActorKind.Student)
                throw ModuleProgressException.Forbidden("Students cannot view or submit class reports.");

            var info = await (
                from c in _db.LiveClasses.AsNoTracking()
                join b in _db.Batches.AsNoTracking() on c.BatchId equals b.BatchId
                where c.LiveClassId == liveClassId && b.OrganizationId == actor.OrganizationId
                select new { c, b }).FirstOrDefaultAsync(ct)
                ?? throw ModuleProgressException.NotFound("Live class");

            return new ClassInfo(info.c, info.b);
        }

        private static void EnsureMayReport(ProgressActor actor, ClassInfo info, ModuleState? module)
        {
            if (actor.Kind == ProgressActorKind.Mentor)
            {
                var allowed = info.Class.MentorId == actor.MentorId || module?.AssignedMentorId == actor.MentorId;
                if (!allowed) throw ModuleProgressException.NotFound("Live class");
            }
            else if (!actor.IsOrganizationAdmin)
            {
                throw ModuleProgressException.Forbidden("Only the class mentor or an organization admin can submit class reports.");
            }
        }

        private string? CannotSubmitReason(LiveClass c)
        {
            if (c.Status == "Cancelled") return "This class was cancelled, so there is nothing to report.";
            if (c.Status is "Live" or "Completed") return null;
            var start = c.ScheduledDate.Date + c.StartTime;
            return start > LocalNow ? "A report can be submitted once the class has started." : null;
        }

        /// <summary>
        /// Attendance for a class, counted over the batch's active students only — the same students
        /// whose progress the class can change. Rows for removed or inactive students are ignored.
        /// </summary>
        private async Task<ReportAttendanceDto> AttendanceSummaryAsync(int liveClassId, int batchId, CancellationToken ct)
        {
            var statuses = await _db.Attendances.AsNoTracking()
                .Where(a => a.LiveClassId == liveClassId &&
                            _db.Students.Any(s => s.StudentId == a.StudentId && s.BatchId == batchId && s.Status == "Active" && !s.IsDeleted))
                .Select(a => a.Status).ToListAsync(ct);
            return new ReportAttendanceDto
            {
                Total = statuses.Count,
                Present = statuses.Count(s => s == AttendanceStatus.Present),
                Late = statuses.Count(s => s == AttendanceStatus.Late),
                Absent = statuses.Count(s => s == AttendanceStatus.Absent),
                Excused = statuses.Count(s => s == AttendanceStatus.Excused),
                LeftEarly = statuses.Count(s => s == AttendanceStatus.LeftEarly),
                Pending = statuses.Count(s => s == AttendanceStatus.Pending),
            };
        }

        private async Task<ClassReportDto?> ReportDtoAsync(int liveClassId, CancellationToken ct)
        {
            var report = await _db.ClassCompletionReports.AsNoTracking().Include(r => r.Topics)
                .FirstOrDefaultAsync(r => r.LiveClassId == liveClassId, ct);
            if (report == null) return null;
            var topicIds = report.Topics.Select(t => t.TopicId).ToList();
            var topics = await _db.CourseTopics.AsNoTracking().Where(t => topicIds.Contains(t.TopicId)).OrderBy(t => t.TopicNumber).ToListAsync(ct);
            var moduleName = await _db.CourseModules.AsNoTracking().Where(m => m.ModuleId == report.ModuleId).Select(m => m.ModuleName).FirstOrDefaultAsync(ct);
            return new ClassReportDto
            {
                ClassCompletionReportId = report.ClassCompletionReportId,
                LiveClassId = report.LiveClassId,
                BatchId = report.BatchId,
                ModuleId = report.ModuleId,
                ModuleName = moduleName ?? string.Empty,
                ClassType = report.ClassType,
                Status = report.Status,
                ModuleStatusAfter = report.ModuleStatusAfter,
                Remarks = report.Remarks,
                SubmittedAtUtc = ProgressTime.AsUtc(report.SubmittedAtUtc),
                CoveredTopics = topics.Select(t => new TopicOptionDto { TopicId = t.TopicId, TopicNumber = t.TopicNumber, TopicName = t.TopicName, IsMandatory = t.IsMandatory, IsCovered = true }).ToList(),
                Attendance = await AttendanceSummaryAsync(liveClassId, report.BatchId, ct),
            };
        }

        public async Task<ClassReportContextDto> GetReportContextAsync(ProgressActor actor, int liveClassId, CancellationToken ct = default)
        {
            var info = await ClassForReportAsync(actor, liveClassId, ct);
            var state = await LoadBatchStateAsync(info.Batch, ct);
            var module = state.Modules.FirstOrDefault(m => m.ModuleId == info.Class.ModuleId);
            EnsureMayReport(actor, info, module);

            var report = await ReportDtoAsync(liveClassId, ct);
            var topics = module?.Topics ?? await _db.CourseTopics.AsNoTracking()
                .Where(t => t.ModuleId == info.Class.ModuleId && !t.IsArchived).OrderBy(t => t.TopicNumber).ToListAsync(ct);
            var moduleName = await _db.CourseModules.AsNoTracking().Where(m => m.ModuleId == info.Class.ModuleId).Select(m => m.ModuleName).FirstOrDefaultAsync(ct);
            var reason = report != null ? "A report has already been submitted for this class." : CannotSubmitReason(info.Class);

            return new ClassReportContextDto
            {
                LiveClassId = info.Class.LiveClassId,
                ClassTitle = info.Class.ClassTitle,
                ClassType = ClassTypes.Normalize(info.Class.ClassType) ?? ClassTypes.Regular,
                ClassStatus = info.Class.Status,
                ModuleId = info.Class.ModuleId,
                ModuleName = moduleName ?? string.Empty,
                ModuleStatus = module?.Status ?? ModuleDeliveryStatus.Pending,
                CanSubmit = reason == null,
                CannotSubmitReason = reason,
                Topics = topics.Select(t => new TopicOptionDto
                {
                    TopicId = t.TopicId,
                    TopicNumber = t.TopicNumber,
                    TopicName = t.TopicName,
                    IsMandatory = t.IsMandatory,
                    IsCovered = module?.CoveredTopicIds.Contains(t.TopicId) == true,
                }).ToList(),
                Attendance = await AttendanceSummaryAsync(liveClassId, info.Batch.BatchId, ct),
                Report = report,
            };
        }

        public async Task<ClassReportDto> SubmitReportAsync(ProgressActor actor, int liveClassId, SubmitClassReportDto dto, CancellationToken ct = default)
        {
            if (dto == null) throw ModuleProgressException.Invalid("INVALID_REPORT", "Report details are required.");
            var status = ClassReportStatus.All.FirstOrDefault(s => s.Equals(dto.Status?.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw ModuleProgressException.Invalid("INVALID_REPORT_STATUS", "Status must be FullyCompleted, PartiallyCompleted or NotConducted.");
            var remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim();
            if (remarks?.Length > 2000) throw ModuleProgressException.Invalid("REMARKS_TOO_LONG", "Remarks can be at most 2000 characters.");

            var info = await ClassForReportAsync(actor, liveClassId, ct);
            var state = await LoadBatchStateAsync(info.Batch, ct);
            var module = state.Modules.FirstOrDefault(m => m.ModuleId == info.Class.ModuleId);
            EnsureMayReport(actor, info, module);

            if (await _db.ClassCompletionReports.AnyAsync(r => r.LiveClassId == liveClassId, ct))
                throw ModuleProgressException.Conflict("REPORT_ALREADY_SUBMITTED", "A report has already been submitted for this class.");
            if (CannotSubmitReason(info.Class) is string reason)
                throw ModuleProgressException.Conflict("CLASS_NOT_REPORTABLE", reason);
            if (state.Version == null || module == null)
                throw ModuleProgressException.Invalid("MODULE_NOT_IN_SYLLABUS", "This class's module is not part of the batch's approved syllabus, so it cannot be reported.");

            var topicIds = (dto.TopicIds ?? new List<int>()).Distinct().ToList();
            if (status == ClassReportStatus.NotConducted && topicIds.Count > 0)
                throw ModuleProgressException.Invalid("TOPICS_NOT_ALLOWED", "A class that was not conducted cannot cover topics.");
            if (status != ClassReportStatus.NotConducted && topicIds.Count == 0 && module.Topics.Count > 0)
                throw ModuleProgressException.Invalid("TOPICS_REQUIRED", "Select the topics that were covered in this class.");
            var unknown = topicIds.Where(id => module.Topics.All(t => t.TopicId != id)).ToList();
            if (unknown.Count > 0)
                throw ModuleProgressException.Invalid("TOPIC_NOT_IN_MODULE", "Some selected topics do not belong to this class's module.", new { topicIds = unknown });

            var classType = ClassTypes.Normalize(info.Class.ClassType) ?? ClassTypes.Regular;
            var countsForDelivery = classType == ClassTypes.Regular && status != ClassReportStatus.NotConducted;

            var statusAfter = module.Status;
            if (countsForDelivery && module.Status != ModuleDeliveryStatus.Completed)
            {
                var covered = module.CoveredTopicIds.Concat(topicIds).ToHashSet();
                if (status == ClassReportStatus.FullyCompleted)
                {
                    var missing = module.Topics.Where(t => t.IsMandatory && !covered.Contains(t.TopicId)).ToList();
                    if (missing.Count > 0)
                    {
                        throw ModuleProgressException.Invalid(
                            "MANDATORY_TOPICS_MISSING",
                            $"The module cannot be marked fully completed: {missing.Count} mandatory topic(s) have not been covered yet ({string.Join(", ", missing.Select(t => t.TopicName))}). Submit this class as partially completed or select the missing topics.",
                            new { topics = missing.Select(t => new { t.TopicId, t.TopicName }) });
                    }
                    statusAfter = ModuleDeliveryStatus.Completed;
                }
                else
                {
                    statusAfter = ModuleDeliveryStatus.InProgress;
                }
            }

            try
            {
                await InTransactionAsync(async () =>
                {
                    var batch = await _db.Batches.FirstAsync(b => b.BatchId == info.Batch.BatchId, ct);
                    batch.SyllabusVersionId ??= state.Version.SyllabusVersionId;

                    // Every report touches the module's completion row, so two reports for the same module can
                    // never both succeed from stale data (optimistic concurrency on ConcurrencyVersion).
                    var completion = await _db.BatchModuleCompletions
                        .FirstOrDefaultAsync(c => c.BatchId == batch.BatchId && c.ModuleId == module.ModuleId, ct);
                    if (completion == null)
                    {
                        completion = new BatchModuleCompletion
                        {
                            BatchId = batch.BatchId,
                            CourseId = batch.CourseId,
                            ModuleId = module.ModuleId,
                            Status = ModuleDeliveryStatus.Pending,
                        };
                        _db.BatchModuleCompletions.Add(completion);
                    }
                    else if (StatusOf(completion) != module.Status)
                    {
                        throw ModuleProgressException.Conflict("CONCURRENT_UPDATE", "This module was updated at the same time. Refresh and try again.");
                    }

                    completion.ConcurrencyVersion++;
                    completion.UpdatedAtUtc = DateTime.UtcNow;
                    completion.SyllabusVersionId ??= state.Version.SyllabusVersionId;
                    if (statusAfter != module.Status)
                    {
                        completion.Status = statusAfter;
                        completion.IsCompleted = statusAfter == ModuleDeliveryStatus.Completed;
                        if (statusAfter == ModuleDeliveryStatus.Completed)
                        {
                            completion.CompletedAtUtc = DateTime.UtcNow;
                            completion.CompletedByMentorId = info.Class.MentorId;
                        }
                    }

                    // Save the guarded module row first: if another request changed it since we read it,
                    // this throws before anything else (the report, the audit entries) is written.
                    await _db.SaveChangesAsync(ct);

                    var report = new ClassCompletionReport
                    {
                        LiveClassId = liveClassId,
                        OrganizationId = batch.OrganizationId,
                        BatchId = batch.BatchId,
                        ModuleId = module.ModuleId,
                        MentorId = info.Class.MentorId,
                        ClassType = classType,
                        Status = status,
                        Remarks = remarks,
                        ModuleStatusAfter = statusAfter,
                        SubmittedBy = actor.Key,
                        SubmittedAtUtc = DateTime.UtcNow,
                        Topics = topicIds.Select(id => new ClassCompletionReportTopic { TopicId = id }).ToList(),
                    };
                    _db.ClassCompletionReports.Add(report);
                    Audit(batch.OrganizationId, "LiveClass", liveClassId, "ReportSubmitted", actor,
                        new { status, classType, moduleId = module.ModuleId, topicIds, moduleStatusBefore = module.Status, moduleStatusAfter = statusAfter });
                    if (statusAfter != module.Status)
                        Audit(batch.OrganizationId, "BatchModule", module.ModuleId, "StatusChanged", actor,
                            new { batchId = batch.BatchId, from = module.Status, to = statusAfter, liveClassId });

                    await _db.SaveChangesAsync(ct);
                    await RefreshStudentSnapshotsAsync(batch, ct);
                    await _db.SaveChangesAsync(ct);
                    return true;
                }, ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                _db.ChangeTracker.Clear();
                throw ModuleProgressException.Conflict("CONCURRENT_UPDATE", "This module was updated at the same time. Refresh and try again.");
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear();
                if (await _db.ClassCompletionReports.AnyAsync(r => r.LiveClassId == liveClassId, ct))
                    throw ModuleProgressException.Conflict("REPORT_ALREADY_SUBMITTED", "A report has already been submitted for this class.");
                throw ModuleProgressException.Conflict("CONCURRENT_UPDATE", "This module was updated at the same time. Refresh and try again.");
            }

            return (await ReportDtoAsync(liveClassId, ct))!;
        }

        private async Task InTransactionAsync(Func<Task<bool>> work, CancellationToken ct)
        {
            // Join a transaction the caller already opened (End Class writes its session and the report together).
            if (!_db.Database.IsRelational() || _db.Database.CurrentTransaction != null)
            {
                await work();
                return;
            }
            var strategy = _db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                await work();
                await tx.CommitAsync(ct);
            });
        }

        private void Audit(int organizationId, string entityType, int entityId, string action, ProgressActor actor, object details) =>
            _db.ModuleProgressAuditLogs.Add(new ModuleProgressAuditLog
            {
                OrganizationId = organizationId,
                EntityType = entityType,
                EntityId = entityId,
                Action = action,
                Actor = actor.Key,
                Details = JsonSerializer.Serialize(details),
                AtUtc = DateTime.UtcNow,
            });

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Student progress
        // ══════════════════════════════════════════════════════════════════════════════════════════

        internal sealed record StudentModuleResult(int ModuleId, string Status, int Required, int Covered, List<string> Missing);

        /// <summary>
        /// A student completes a module when the batch has completed it AND the student attended (Present/Late)
        /// classes — Regular or Revision — whose reports covered every mandatory topic. A module without mandatory
        /// topics needs attendance at one held class of the module. Being marked absent is never credited.
        /// </summary>
        internal async Task<Dictionary<int, List<StudentModuleResult>>> StudentResultsAsync(BatchState state, IReadOnlyCollection<int> studentIds, CancellationToken ct)
        {
            var batchId = state.Batch.BatchId;
            var held = await (
                from r in _db.ClassCompletionReports.AsNoTracking()
                where r.BatchId == batchId && r.Status != ClassReportStatus.NotConducted
                select new { r.ClassCompletionReportId, r.LiveClassId, r.ModuleId }).ToListAsync(ct);
            var heldIds = held.Select(r => r.ClassCompletionReportId).ToList();
            var heldTopics = await _db.ClassCompletionReportTopics.AsNoTracking()
                .Where(t => heldIds.Contains(t.ClassCompletionReportId))
                .Select(t => new { t.ClassCompletionReportId, t.TopicId }).ToListAsync(ct);
            var classIds = held.Select(r => r.LiveClassId).ToList();
            var ids = studentIds.ToList();
            var attended = await _db.Attendances.AsNoTracking()
                .Where(a => classIds.Contains(a.LiveClassId) && ids.Contains(a.StudentId) && AttendedStatuses.Contains(a.Status))
                .Select(a => new { a.StudentId, a.LiveClassId }).ToListAsync(ct);

            var result = new Dictionary<int, List<StudentModuleResult>>();
            foreach (var studentId in ids)
            {
                var myClasses = attended.Where(a => a.StudentId == studentId).Select(a => a.LiveClassId).ToHashSet();
                var list = new List<StudentModuleResult>();
                foreach (var module in state.Modules)
                {
                    var myReports = held.Where(r => r.ModuleId == module.ModuleId && myClasses.Contains(r.LiveClassId)).Select(r => r.ClassCompletionReportId).ToHashSet();
                    var covered = heldTopics.Where(t => myReports.Contains(t.ClassCompletionReportId)).Select(t => t.TopicId).ToHashSet();
                    var mandatory = module.Topics.Where(t => t.IsMandatory).ToList();
                    var missing = mandatory.Where(t => !covered.Contains(t.TopicId)).Select(t => t.TopicName).ToList();
                    var requirementsMet = mandatory.Count == 0 ? myReports.Count > 0 : missing.Count == 0;
                    var status =
                        module.Status == ModuleDeliveryStatus.Completed && requirementsMet ? ModuleDeliveryStatus.Completed
                        : myReports.Count > 0 ? ModuleDeliveryStatus.InProgress
                        : ModuleDeliveryStatus.Pending;
                    list.Add(new StudentModuleResult(module.ModuleId, status, mandatory.Count, mandatory.Count - missing.Count, missing));
                }
                result[studentId] = list;
            }
            return result;
        }

        private IQueryable<Student> ActiveStudents(Batch batch) =>
            _db.Students.AsNoTracking().Where(s => s.BatchId == batch.BatchId && s.OrganizationId == batch.OrganizationId && s.Status == "Active" && !s.IsDeleted);

        /// <summary>Stores the current per-student module results (StudentModuleProgress) for reporting and audit.</summary>
        private async Task RefreshStudentSnapshotsAsync(Batch batch, CancellationToken ct)
        {
            var state = await LoadBatchStateAsync(batch, ct);
            var students = await ActiveStudents(batch).Select(s => s.StudentId).ToListAsync(ct);
            var results = await StudentResultsAsync(state, students, ct);
            var existing = await _db.StudentModuleProgresses.Where(p => p.BatchId == batch.BatchId).ToListAsync(ct);
            foreach (var (studentId, modules) in results)
            {
                foreach (var m in modules)
                {
                    var row = existing.FirstOrDefault(p => p.StudentId == studentId && p.ModuleId == m.ModuleId);
                    if (row == null)
                    {
                        row = new StudentModuleProgress { OrganizationId = batch.OrganizationId, StudentId = studentId, BatchId = batch.BatchId, ModuleId = m.ModuleId };
                        _db.StudentModuleProgresses.Add(row);
                    }
                    if (row.Status != m.Status || row.CoveredMandatoryTopics != m.Covered || row.RequiredMandatoryTopics != m.Required)
                    {
                        row.Status = m.Status;
                        row.CoveredMandatoryTopics = m.Covered;
                        row.RequiredMandatoryTopics = m.Required;
                        row.CompletedAtUtc = m.Status == ModuleDeliveryStatus.Completed ? row.CompletedAtUtc ?? DateTime.UtcNow : null;
                        row.UpdatedAtUtc = DateTime.UtcNow;
                    }
                }
            }
        }

        public async Task<StudentProgressDto> GetStudentProgressAsync(ProgressActor actor, CancellationToken ct = default)
        {
            if (actor.Kind != ProgressActorKind.Student || actor.StudentId is not int studentId)
                throw ModuleProgressException.Forbidden("Only students have personal course progress.");

            var student = await _db.Students.AsNoTracking()
                .FirstOrDefaultAsync(s => s.StudentId == studentId && s.OrganizationId == actor.OrganizationId && !s.IsDeleted, ct)
                ?? throw ModuleProgressException.NotFound("Student");
            var batch = await _db.Batches.AsNoTracking()
                .FirstOrDefaultAsync(b => b.BatchId == student.BatchId && b.OrganizationId == actor.OrganizationId, ct)
                ?? throw new ModuleProgressException(404, "NO_BATCH", "You are not enrolled in a batch yet.");

            var state = await LoadBatchStateAsync(batch, ct);
            var mine = (await StudentResultsAsync(state, new[] { studentId }, ct))[studentId];
            var completed = mine.Count(m => m.Status == ModuleDeliveryStatus.Completed);

            return new StudentProgressDto
            {
                StudentId = studentId,
                BatchId = batch.BatchId,
                BatchName = batch.BatchName,
                CourseId = batch.CourseId,
                CourseName = state.CourseName,
                SyllabusVersionNumber = state.Version?.VersionNumber,
                StudentProgress = Value(completed, state.Modules.Count),
                CurriculumProgress = Value(state.Completed, state.Modules.Count),
                IsEnrollmentComplete = state.Modules.Count > 0 && completed == state.Modules.Count,
                Modules = state.Modules.Select(m =>
                {
                    var r = mine.First(x => x.ModuleId == m.ModuleId);
                    return new StudentModuleItemDto
                    {
                        ModuleId = m.ModuleId,
                        SequenceNumber = m.Sequence,
                        ModuleName = m.Name,
                        DeliveryStatus = m.Status,
                        MyStatus = r.Status,
                        RequiredTopics = r.Required,
                        CoveredTopics = r.Covered,
                        MissingTopics = r.Missing,
                    };
                }).ToList(),
                UpcomingClasses = await UpcomingClassesAsync(new[] { batch.BatchId }, null, ct),
            };
        }

        private async Task<List<UpcomingClassDto>> UpcomingClassesAsync(IReadOnlyCollection<int> batchIds, int? mentorId, CancellationToken ct)
        {
            var today = LocalNow.Date;
            var nowTime = LocalNow.TimeOfDay;
            var ids = batchIds.ToList();
            var rows = await (
                from c in _db.LiveClasses.AsNoTracking()
                join b in _db.Batches.AsNoTracking() on c.BatchId equals b.BatchId
                join m in _db.CourseModules.AsNoTracking() on c.ModuleId equals m.ModuleId
                where ids.Contains(c.BatchId) && c.ScheduledDate >= today && (c.Status == "Scheduled" || c.Status == "Live")
                      && (mentorId == null || c.MentorId == mentorId)
                orderby c.ScheduledDate, c.StartTime
                select new UpcomingClassDto
                {
                    LiveClassId = c.LiveClassId,
                    ClassTitle = c.ClassTitle,
                    BatchId = b.BatchId,
                    BatchName = b.BatchName,
                    ModuleId = m.ModuleId,
                    ModuleName = m.ModuleName,
                    ClassType = c.ClassType,
                    ScheduledDate = c.ScheduledDate,
                    StartTime = c.StartTime,
                    EndTime = c.EndTime,
                    Status = c.Status,
                }).Take(40).ToListAsync(ct);
            return rows.Where(r => r.Status == "Live" || r.ScheduledDate.Date > today || r.EndTime > nowTime).Take(8).ToList();
        }

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Mentor progress
        // ══════════════════════════════════════════════════════════════════════════════════════════

        public async Task<MentorProgressDto> GetMentorProgressAsync(ProgressActor actor, CancellationToken ct = default)
        {
            if (actor.Kind != ProgressActorKind.Mentor || actor.MentorId is not int mentorId)
                throw ModuleProgressException.Forbidden("Only mentors have teaching progress.");

            var assignedBatchIds = await _db.BatchModuleAssignments.AsNoTracking().Where(a => a.MentorId == mentorId).Select(a => a.BatchId).Distinct().ToListAsync(ct);
            var batches = await _db.Batches.AsNoTracking()
                .Where(b => b.OrganizationId == actor.OrganizationId && b.Status != BatchStatus.Cancelled &&
                            (b.MentorId == mentorId || assignedBatchIds.Contains(b.BatchId)))
                .OrderBy(b => b.BatchName).ToListAsync(ct);
            var states = await LoadBatchStatesAsync(batches, ct);
            var names = await MentorNamesAsync(states.SelectMany(s => s.Modules.Select(m => m.AssignedMentorId)).Append(mentorId), ct);

            var myModules = states.SelectMany(s => s.Modules.Where(m => m.AssignedMentorId == mentorId)).ToList();
            var completed = myModules.Count(m => m.Status == ModuleDeliveryStatus.Completed);
            var dto = new MentorProgressDto
            {
                MentorId = mentorId,
                MentorName = names.GetValueOrDefault(mentorId) ?? string.Empty,
                MentorProgress = Value(completed, myModules.Count),
                AssignedModules = myModules.Count,
                CompletedModules = completed,
                InProgressModules = myModules.Count(m => m.Status == ModuleDeliveryStatus.InProgress),
                PendingModules = myModules.Count(m => m.Status == ModuleDeliveryStatus.Pending),
                IsAssignmentComplete = myModules.Count > 0 && completed == myModules.Count,
                Batches = states.Select(s => new MentorBatchProgressDto
                {
                    BatchId = s.Batch.BatchId,
                    BatchName = s.Batch.BatchName,
                    CourseId = s.Batch.CourseId,
                    CourseName = s.CourseName,
                    BatchStatus = s.Batch.Status.ToString(),
                    CurriculumProgress = Value(s.Completed, s.Modules.Count),
                    MyModules = Value(s.Modules.Count(m => m.AssignedMentorId == mentorId && m.Status == ModuleDeliveryStatus.Completed), s.Modules.Count(m => m.AssignedMentorId == mentorId)),
                    Modules = s.Modules.Select(m => ModuleItem(m, names)).ToList(),
                }).ToList(),
                UpcomingClasses = await UpcomingClassesAsync(batches.Select(b => b.BatchId).ToList(), mentorId, ct),
                PendingReports = await PendingReportsAsync(actor.OrganizationId, mentorId, ct),
            };
            return dto;
        }

        private async Task<List<PendingReportDto>> PendingReportsAsync(int organizationId, int mentorId, CancellationToken ct)
        {
            var now = LocalNow;
            var today = now.Date;
            var rows = await (
                from c in _db.LiveClasses.AsNoTracking()
                join b in _db.Batches.AsNoTracking() on c.BatchId equals b.BatchId
                join m in _db.CourseModules.AsNoTracking() on c.ModuleId equals m.ModuleId
                where b.OrganizationId == organizationId && c.MentorId == mentorId && c.Status != "Cancelled" && c.ScheduledDate <= today
                      && !_db.ClassCompletionReports.Any(r => r.LiveClassId == c.LiveClassId)
                orderby c.ScheduledDate descending, c.StartTime descending
                select new PendingReportDto
                {
                    LiveClassId = c.LiveClassId,
                    ClassTitle = c.ClassTitle,
                    BatchId = b.BatchId,
                    BatchName = b.BatchName,
                    ModuleName = m.ModuleName,
                    ClassType = c.ClassType,
                    ScheduledDate = c.ScheduledDate,
                    StartTime = c.StartTime,
                }).Take(60).ToListAsync(ct);
            return rows.Where(r => r.ScheduledDate.Date + r.StartTime <= now).Take(20).ToList();
        }

        private static ModuleProgressItemDto ModuleItem(ModuleState m, IReadOnlyDictionary<int, string> mentorNames) => new()
        {
            ModuleId = m.ModuleId,
            SequenceNumber = m.Sequence,
            ModuleName = m.Name,
            Status = m.Status,
            AssignedMentorId = m.AssignedMentorId,
            AssignedMentorName = mentorNames.GetValueOrDefault(m.AssignedMentorId) ?? string.Empty,
            RequiredTopics = m.MandatoryTopicIds.Count,
            CoveredTopics = m.MandatoryTopicIds.Count(id => m.CoveredTopicIds.Contains(id)),
            ClassesHeld = m.ClassesHeld,
        };

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Batch and organization progress
        // ══════════════════════════════════════════════════════════════════════════════════════════

        private async Task<BatchProgressDto> BatchProgressAsync(BatchState state, IReadOnlyDictionary<int, string> mentorNames, CancellationToken ct)
        {
            var students = await ActiveStudents(state.Batch)
                .OrderBy(s => s.FirstName).ThenBy(s => s.LastName)
                .Select(s => new { s.StudentId, Name = (s.FirstName + " " + s.LastName).Trim() }).ToListAsync(ct);
            var results = await StudentResultsAsync(state, students.Select(s => s.StudentId).ToList(), ct);
            var total = state.Modules.Count;

            var studentRows = students.Select(s => new PersonProgressDto
            {
                Id = s.StudentId,
                Name = s.Name,
                Progress = Value(results[s.StudentId].Count(r => r.Status == ModuleDeliveryStatus.Completed), total),
            }).ToList();
            var mentorRows = state.Modules.GroupBy(m => m.AssignedMentorId).Select(g => new PersonProgressDto
            {
                Id = g.Key,
                Name = mentorNames.GetValueOrDefault(g.Key) ?? string.Empty,
                Progress = Value(g.Count(m => m.Status == ModuleDeliveryStatus.Completed), g.Count()),
            }).OrderBy(m => m.Name).ToList();

            return new BatchProgressDto
            {
                BatchId = state.Batch.BatchId,
                BatchName = state.Batch.BatchName,
                CourseId = state.Batch.CourseId,
                CourseName = state.CourseName,
                BatchStatus = state.Batch.Status.ToString(),
                SyllabusVersionId = state.Version?.SyllabusVersionId,
                SyllabusVersionNumber = state.Version?.VersionNumber,
                CurriculumProgress = Value(state.Completed, total),
                IsCurriculumComplete = total > 0 && state.Completed == total,
                CompletedModules = state.Completed,
                InProgressModules = state.Modules.Count(m => m.Status == ModuleDeliveryStatus.InProgress),
                PendingModules = state.Modules.Count(m => m.Status == ModuleDeliveryStatus.Pending),
                AverageStudentProgress = Average(studentRows.Select(s => s.Progress)),
                AverageMentorProgress = Average(mentorRows.Select(m => m.Progress)),
                Modules = state.Modules.Select(m => ModuleItem(m, mentorNames)).ToList(),
                Students = studentRows,
                Mentors = mentorRows,
            };
        }

        public async Task<BatchProgressDto> GetBatchProgressAsync(ProgressActor actor, int batchId, CancellationToken ct = default)
        {
            if (actor.Kind == ProgressActorKind.Student)
                throw ModuleProgressException.Forbidden("Students can only see their own progress.");
            var batch = await BatchInOrganizationAsync(batchId, actor.OrganizationId, ct);
            var state = await LoadBatchStateAsync(batch, ct);
            if (actor.Kind == ProgressActorKind.Mentor && !MentorTeachesBatch(actor, state))
                throw ModuleProgressException.NotFound("Batch");
            var names = await MentorNamesAsync(state.Modules.Select(m => m.AssignedMentorId), ct);
            return await BatchProgressAsync(state, names, ct);
        }

        public async Task<OrganizationProgressDto> GetOrganizationProgressAsync(ProgressActor actor, int? courseId, CancellationToken ct = default)
        {
            if (!actor.IsOrganizationSide)
                throw ModuleProgressException.Forbidden("Organization progress is available to organization users.");

            var batches = await _db.Batches.AsNoTracking()
                .Where(b => b.OrganizationId == actor.OrganizationId && b.Status != BatchStatus.Cancelled && (courseId == null || b.CourseId == courseId))
                .OrderBy(b => b.BatchName).ToListAsync(ct);
            var states = await LoadBatchStatesAsync(batches, ct);
            var names = await MentorNamesAsync(states.SelectMany(s => s.Modules.Select(m => m.AssignedMentorId)), ct);

            var batchDtos = new List<BatchProgressDto>();
            foreach (var state in states) batchDtos.Add(await BatchProgressAsync(state, names, ct));

            var allModules = states.SelectMany(s => s.Modules).ToList();
            var mentors = allModules.GroupBy(m => m.AssignedMentorId).Select(g => new PersonProgressDto
            {
                Id = g.Key,
                Name = names.GetValueOrDefault(g.Key) ?? string.Empty,
                Progress = Value(g.Count(m => m.Status == ModuleDeliveryStatus.Completed), g.Count()),
            }).OrderBy(m => m.Name).ToList();

            return new OrganizationProgressDto
            {
                AverageCurriculumProgress = Average(batchDtos.Select(b => b.CurriculumProgress)),
                AverageMentorProgress = Average(mentors.Select(m => m.Progress)),
                AverageStudentProgress = Average(batchDtos.SelectMany(b => b.Students).Select(s => s.Progress)),
                CompletedModules = allModules.Count(m => m.Status == ModuleDeliveryStatus.Completed),
                PendingModules = allModules.Count(m => m.Status != ModuleDeliveryStatus.Completed),
                CompletedBatches = batches.Count(b => b.Status == BatchStatus.Completed),
                ActiveBatches = batches.Count(b => b.Status == BatchStatus.Active),
                Mentors = mentors,
                Courses = batchDtos.GroupBy(b => new { b.CourseId, b.CourseName }).Select(g => new CourseProgressSummaryDto
                {
                    CourseId = g.Key.CourseId,
                    CourseName = g.Key.CourseName,
                    AverageCurriculumProgress = Average(g.Select(b => b.CurriculumProgress)),
                    Batches = g.ToList(),
                }).OrderBy(c => c.CourseName).ToList(),
            };
        }

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Organization actions: module mentor assignment, closing a batch
        // ══════════════════════════════════════════════════════════════════════════════════════════

        public async Task<ModuleProgressItemDto> AssignModuleMentorAsync(ProgressActor actor, int batchId, int moduleId, int mentorId, CancellationToken ct = default)
        {
            if (!actor.IsOrganizationAdmin)
                throw ModuleProgressException.Forbidden("Only organization admins can assign module mentors.");
            var batch = await BatchInOrganizationAsync(batchId, actor.OrganizationId, ct);
            var state = await LoadBatchStateAsync(batch, ct);
            var module = state.Modules.FirstOrDefault(m => m.ModuleId == moduleId)
                ?? throw ModuleProgressException.Invalid("MODULE_NOT_IN_SYLLABUS", "The module is not part of this batch's syllabus.");
            var mentor = await _db.Mentors.AsNoTracking()
                .FirstOrDefaultAsync(m => m.MentorId == mentorId && m.OrganizationId == actor.OrganizationId && !m.IsDeleted, ct)
                ?? throw ModuleProgressException.Invalid("MENTOR_NOT_FOUND", "Choose a mentor from your organization.");

            var row = await _db.BatchModuleAssignments.FirstOrDefaultAsync(a => a.BatchId == batchId && a.ModuleId == moduleId, ct);
            var previous = row?.MentorId ?? batch.MentorId;
            if (row == null)
            {
                row = new BatchModuleAssignment { BatchId = batchId, ModuleId = moduleId };
                _db.BatchModuleAssignments.Add(row);
            }
            row.MentorId = mentor.MentorId;
            row.AssignedBy = actor.Key;
            row.AssignedAtUtc = DateTime.UtcNow;
            Audit(actor.OrganizationId, "BatchModule", moduleId, "MentorAssigned", actor, new { batchId, from = previous, to = mentor.MentorId });
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear();
                throw ModuleProgressException.Conflict("CONCURRENT_UPDATE", "This module was reassigned at the same time. Refresh and try again.");
            }

            module.AssignedMentorId = mentor.MentorId;
            return ModuleItem(module, new Dictionary<int, string> { [mentor.MentorId] = $"{mentor.FirstName} {mentor.LastName}".Trim() });
        }

        public async Task<BatchProgressDto> CloseBatchAsync(ProgressActor actor, int batchId, CloseBatchDto dto, CancellationToken ct = default)
        {
            if (!actor.IsOrganizationAdmin)
                throw ModuleProgressException.Forbidden("Only organization admins can close a batch.");
            var batch = await _db.Batches.FirstOrDefaultAsync(b => b.BatchId == batchId && b.OrganizationId == actor.OrganizationId, ct)
                ?? throw ModuleProgressException.NotFound("Batch");
            if (batch.Status is BatchStatus.Completed or BatchStatus.Cancelled)
                throw ModuleProgressException.Conflict("BATCH_ALREADY_CLOSED", $"This batch is already {batch.Status.ToString().ToLowerInvariant()}.");

            var state = await LoadBatchStateAsync(batch, ct);
            var complete = state.Modules.Count > 0 && state.Completed == state.Modules.Count;
            var reason = dto?.Reason?.Trim();
            if (!complete)
            {
                if (dto?.Force != true)
                    throw ModuleProgressException.Conflict("CURRICULUM_INCOMPLETE",
                        $"Only {state.Completed} of {state.Modules.Count} modules have been delivered. Close anyway with a reason, or finish the remaining modules.");
                if (string.IsNullOrWhiteSpace(reason) || reason.Length < 10)
                    throw ModuleProgressException.Invalid("REASON_REQUIRED", "Give a reason (at least 10 characters) for closing a batch before every module is delivered.");
            }

            var from = batch.Status;
            batch.Status = BatchStatus.Completed;
            batch.ModifiedDate = DateTime.UtcNow;
            batch.SyllabusVersionId ??= state.Version?.SyllabusVersionId;
            Audit(actor.OrganizationId, "Batch", batchId, complete ? "Closed" : "ClosedEarly", actor,
                new { from = from.ToString(), completedModules = state.Completed, totalModules = state.Modules.Count, reason });
            await RefreshStudentSnapshotsAsync(batch, ct);
            await _db.SaveChangesAsync(ct);

            return await GetBatchProgressAsync(actor, batchId, ct);
        }
    }
}
