using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.ModuleProgress;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.ModuleProgress;

namespace TalentSphereAPI.Services.ModuleProgress
{
    public interface ISyllabusVersionService
    {
        Task<List<SyllabusVersionDto>> ListAsync(ProgressActor actor, int courseId, CancellationToken ct = default);
        Task<SyllabusVersionDto> CreateDraftAsync(ProgressActor actor, int courseId, CreateSyllabusVersionDto dto, CancellationToken ct = default);
        Task<SyllabusVersionDto> UpdateDraftAsync(ProgressActor actor, int courseId, int versionId, UpdateSyllabusVersionDto dto, CancellationToken ct = default);
        Task<SyllabusVersionDto> SubmitAsync(ProgressActor actor, int courseId, int versionId, CancellationToken ct = default);
        Task<SyllabusVersionDto> ApproveAsync(ProgressActor actor, int courseId, int versionId, CancellationToken ct = default);
        Task AssignBatchVersionAsync(ProgressActor actor, int batchId, int versionId, CancellationToken ct = default);

        /// <summary>
        /// After a syllabus save: a course that has modules but no version yet gets version 1 — published at once
        /// when an organization admin saved it, otherwise waiting for an organization admin's approval.
        /// </summary>
        Task EnsureInitialVersionAsync(ProgressActor actor, int courseId, CancellationToken ct = default);
    }

    /// <summary>
    /// Syllabus versions: Draft → PendingApproval → Published (the previous published version becomes Superseded).
    /// Mentors and organization users with Courses:Edit prepare and submit drafts; only organization admins approve.
    /// </summary>
    public class SyllabusVersionService : ISyllabusVersionService
    {
        private readonly ApplicationDbContext _db;

        public SyllabusVersionService(ApplicationDbContext db) => _db = db;

        private static void EnsureCanEdit(ProgressActor actor)
        {
            if (actor.Kind == ProgressActorKind.Student)
                throw ModuleProgressException.Forbidden("Students cannot change a syllabus.");
        }

        private async Task<Course> CourseAsync(ProgressActor actor, int courseId, CancellationToken ct) =>
            await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.CourseId == courseId && c.OrganizationId == actor.OrganizationId, ct)
            ?? throw ModuleProgressException.NotFound("Course");

        private async Task<CourseSyllabusVersion> VersionAsync(ProgressActor actor, int courseId, int versionId, CancellationToken ct) =>
            await _db.CourseSyllabusVersions.Include(v => v.Modules)
                .FirstOrDefaultAsync(v => v.SyllabusVersionId == versionId && v.CourseId == courseId && v.OrganizationId == actor.OrganizationId, ct)
            ?? throw ModuleProgressException.NotFound("Syllabus version");

        private void Audit(ProgressActor actor, int versionId, string action, object details) =>
            _db.ModuleProgressAuditLogs.Add(new ModuleProgressAuditLog
            {
                OrganizationId = actor.OrganizationId,
                EntityType = "SyllabusVersion",
                EntityId = versionId,
                Action = action,
                Actor = actor.Key,
                Details = JsonSerializer.Serialize(details),
                AtUtc = DateTime.UtcNow,
            });

        public async Task<List<SyllabusVersionDto>> ListAsync(ProgressActor actor, int courseId, CancellationToken ct = default)
        {
            await CourseAsync(actor, courseId, ct);
            var versions = await _db.CourseSyllabusVersions.AsNoTracking().Include(v => v.Modules)
                .Where(v => v.CourseId == courseId && v.OrganizationId == actor.OrganizationId)
                .OrderByDescending(v => v.VersionNumber).ToListAsync(ct);
            return await ToDtosAsync(versions, ct);
        }

        private async Task<List<SyllabusVersionDto>> ToDtosAsync(List<CourseSyllabusVersion> versions, CancellationToken ct)
        {
            var moduleIds = versions.SelectMany(v => v.Modules.Select(m => m.ModuleId)).Distinct().ToList();
            var modules = await _db.CourseModules.AsNoTracking().Where(m => moduleIds.Contains(m.ModuleId))
                .ToDictionaryAsync(m => m.ModuleId, ct);
            var versionIds = versions.Select(v => v.SyllabusVersionId).ToList();
            var pinned = await _db.Batches.AsNoTracking().Where(b => b.SyllabusVersionId != null && versionIds.Contains(b.SyllabusVersionId.Value))
                .GroupBy(b => b.SyllabusVersionId!.Value).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);

            return versions.Select(v => new SyllabusVersionDto
            {
                SyllabusVersionId = v.SyllabusVersionId,
                CourseId = v.CourseId,
                VersionNumber = v.VersionNumber,
                Status = v.Status,
                Notes = v.Notes,
                CreatedAtUtc = ProgressTime.AsUtc(v.CreatedAtUtc),
                SubmittedAtUtc = ProgressTime.AsUtc(v.SubmittedAtUtc),
                ApprovedAtUtc = ProgressTime.AsUtc(v.ApprovedAtUtc),
                BatchCount = pinned.GetValueOrDefault(v.SyllabusVersionId),
                Modules = v.Modules.OrderBy(m => m.SequenceNumber).Select(m => new SyllabusVersionModuleDto
                {
                    ModuleId = m.ModuleId,
                    SequenceNumber = m.SequenceNumber,
                    ModuleName = modules.GetValueOrDefault(m.ModuleId)?.ModuleName ?? string.Empty,
                    IsArchived = modules.GetValueOrDefault(m.ModuleId)?.IsArchived ?? true,
                }).ToList(),
            }).ToList();
        }

        private async Task<SyllabusVersionDto> ToDtoAsync(CourseSyllabusVersion version, CancellationToken ct) =>
            (await ToDtosAsync(new List<CourseSyllabusVersion> { version }, ct)).Single();

        private async Task<List<CourseModule>> CurrentModulesAsync(int courseId, CancellationToken ct) =>
            await _db.CourseModules.AsNoTracking().Where(m => m.CourseId == courseId && !m.IsArchived)
                .OrderBy(m => m.ModuleNumber).ThenBy(m => m.ModuleId).ToListAsync(ct);

        public async Task<SyllabusVersionDto> CreateDraftAsync(ProgressActor actor, int courseId, CreateSyllabusVersionDto dto, CancellationToken ct = default)
        {
            EnsureCanEdit(actor);
            await CourseAsync(actor, courseId, ct);
            var open = await _db.CourseSyllabusVersions.AnyAsync(v => v.CourseId == courseId &&
                (v.Status == SyllabusVersionStatus.Draft || v.Status == SyllabusVersionStatus.PendingApproval), ct);
            if (open)
                throw ModuleProgressException.Conflict("OPEN_DRAFT_EXISTS", "This course already has a draft or a version waiting for approval.");

            var modules = await CurrentModulesAsync(courseId, ct);
            var next = (await _db.CourseSyllabusVersions.Where(v => v.CourseId == courseId).MaxAsync(v => (int?)v.VersionNumber, ct) ?? 0) + 1;
            var version = new CourseSyllabusVersion
            {
                CourseId = courseId,
                OrganizationId = actor.OrganizationId,
                VersionNumber = next,
                Status = SyllabusVersionStatus.Draft,
                Notes = Clean(dto?.Notes),
                CreatedBy = actor.Key,
                CreatedAtUtc = DateTime.UtcNow,
                Modules = modules.Select((m, i) => new CourseSyllabusVersionModule { ModuleId = m.ModuleId, SequenceNumber = i + 1 }).ToList(),
            };
            _db.CourseSyllabusVersions.Add(version);
            await SaveAsync(ct);
            Audit(actor, version.SyllabusVersionId, "DraftCreated", new { courseId, version.VersionNumber, modules = modules.Count });
            await _db.SaveChangesAsync(ct);
            return await ToDtoAsync(version, ct);
        }

        public async Task<SyllabusVersionDto> UpdateDraftAsync(ProgressActor actor, int courseId, int versionId, UpdateSyllabusVersionDto dto, CancellationToken ct = default)
        {
            EnsureCanEdit(actor);
            var version = await VersionAsync(actor, courseId, versionId, ct);
            if (version.Status != SyllabusVersionStatus.Draft)
                throw ModuleProgressException.Conflict("VERSION_NOT_EDITABLE", "Only draft versions can be changed.");

            var ids = dto?.ModuleIds ?? new List<int>();
            if (ids.Count == 0)
                throw ModuleProgressException.Invalid("MODULES_REQUIRED", "A syllabus version needs at least one module.");
            if (ids.Distinct().Count() != ids.Count)
                throw ModuleProgressException.Invalid("DUPLICATE_MODULES", "A module can appear only once in a syllabus version.");
            var valid = (await CurrentModulesAsync(courseId, ct)).Select(m => m.ModuleId).ToHashSet();
            var invalid = ids.Where(id => !valid.Contains(id)).ToList();
            if (invalid.Count > 0)
                throw ModuleProgressException.Invalid("MODULE_NOT_IN_COURSE", "Some modules do not belong to this course or were removed from its syllabus.", new { moduleIds = invalid });

            _db.CourseSyllabusVersionModules.RemoveRange(version.Modules);
            version.Modules = ids.Select((id, i) => new CourseSyllabusVersionModule { SyllabusVersionId = version.SyllabusVersionId, ModuleId = id, SequenceNumber = i + 1 }).ToList();
            if (dto!.Notes != null) version.Notes = Clean(dto.Notes);
            Audit(actor, version.SyllabusVersionId, "DraftUpdated", new { moduleIds = ids });
            await SaveAsync(ct);
            return await ToDtoAsync(version, ct);
        }

        public async Task<SyllabusVersionDto> SubmitAsync(ProgressActor actor, int courseId, int versionId, CancellationToken ct = default)
        {
            EnsureCanEdit(actor);
            var version = await VersionAsync(actor, courseId, versionId, ct);
            if (version.Status != SyllabusVersionStatus.Draft)
                throw ModuleProgressException.Conflict("VERSION_NOT_DRAFT", "Only a draft can be submitted for approval.");
            if (version.Modules.Count == 0)
                throw ModuleProgressException.Invalid("MODULES_REQUIRED", "A syllabus version needs at least one module.");
            version.Status = SyllabusVersionStatus.PendingApproval;
            version.SubmittedBy = actor.Key;
            version.SubmittedAtUtc = DateTime.UtcNow;
            Audit(actor, version.SyllabusVersionId, "Submitted", new { version.VersionNumber });
            await SaveAsync(ct);
            return await ToDtoAsync(version, ct);
        }

        public async Task<SyllabusVersionDto> ApproveAsync(ProgressActor actor, int courseId, int versionId, CancellationToken ct = default)
        {
            if (!actor.IsOrganizationAdmin)
                throw ModuleProgressException.Forbidden("Only organization admins can approve a syllabus version.");
            var version = await VersionAsync(actor, courseId, versionId, ct);
            if (version.Status is not (SyllabusVersionStatus.PendingApproval or SyllabusVersionStatus.Draft))
                throw ModuleProgressException.Conflict("VERSION_NOT_PENDING", "Only a draft or a version waiting for approval can be approved.");
            if (version.Modules.Count == 0)
                throw ModuleProgressException.Invalid("MODULES_REQUIRED", "A syllabus version needs at least one module.");
            var versionModuleIds = version.Modules.Select(x => x.ModuleId).ToList();
            var archived = await _db.CourseModules.AnyAsync(m => versionModuleIds.Contains(m.ModuleId) && m.IsArchived, ct);
            if (archived)
                throw ModuleProgressException.Invalid("MODULE_ARCHIVED", "This version contains a module that was removed from the syllabus. Update the draft first.");

            var previous = await _db.CourseSyllabusVersions
                .Where(v => v.CourseId == courseId && v.Status == SyllabusVersionStatus.Published && v.SyllabusVersionId != versionId).ToListAsync(ct);
            foreach (var p in previous) p.Status = SyllabusVersionStatus.Superseded;

            version.Status = SyllabusVersionStatus.Published;
            version.ApprovedBy = actor.Key;
            version.ApprovedAtUtc = DateTime.UtcNow;
            version.SubmittedAtUtc ??= version.ApprovedAtUtc;
            Audit(actor, version.SyllabusVersionId, "Approved", new { version.VersionNumber, superseded = previous.Select(p => p.VersionNumber) });
            await SaveAsync(ct);
            return await ToDtoAsync(version, ct);
        }

        public async Task AssignBatchVersionAsync(ProgressActor actor, int batchId, int versionId, CancellationToken ct = default)
        {
            if (!actor.IsOrganizationAdmin)
                throw ModuleProgressException.Forbidden("Only organization admins can change a batch's syllabus version.");
            var batch = await _db.Batches.FirstOrDefaultAsync(b => b.BatchId == batchId && b.OrganizationId == actor.OrganizationId, ct)
                ?? throw ModuleProgressException.NotFound("Batch");
            var version = await _db.CourseSyllabusVersions.AsNoTracking()
                .FirstOrDefaultAsync(v => v.SyllabusVersionId == versionId && v.OrganizationId == actor.OrganizationId, ct)
                ?? throw ModuleProgressException.NotFound("Syllabus version");
            if (version.CourseId != batch.CourseId)
                throw ModuleProgressException.Invalid("VERSION_COURSE_MISMATCH", "The syllabus version belongs to a different course.");
            if (version.Status != SyllabusVersionStatus.Published)
                throw ModuleProgressException.Invalid("VERSION_NOT_PUBLISHED", "Only the course's current published syllabus version can be assigned to a batch.");
            if (batch.Status is BatchStatus.Completed or BatchStatus.Cancelled)
                throw ModuleProgressException.Conflict("BATCH_CLOSED", "A closed batch keeps the syllabus it was taught with.");

            var from = batch.SyllabusVersionId;
            batch.SyllabusVersionId = version.SyllabusVersionId;
            batch.ModifiedDate = DateTime.UtcNow;
            _db.ModuleProgressAuditLogs.Add(new ModuleProgressAuditLog
            {
                OrganizationId = actor.OrganizationId,
                EntityType = "Batch",
                EntityId = batchId,
                Action = "SyllabusVersionChanged",
                Actor = actor.Key,
                Details = JsonSerializer.Serialize(new { from, to = version.SyllabusVersionId, version.VersionNumber }),
                AtUtc = DateTime.UtcNow,
            });
            await SaveAsync(ct);
        }

        public async Task EnsureInitialVersionAsync(ProgressActor actor, int courseId, CancellationToken ct = default)
        {
            if (await _db.CourseSyllabusVersions.AnyAsync(v => v.CourseId == courseId, ct)) return;
            var course = await CourseAsync(actor, courseId, ct);
            var modules = await CurrentModulesAsync(course.CourseId, ct);
            if (modules.Count == 0) return;

            var publish = actor.IsOrganizationAdmin;
            var now = DateTime.UtcNow;
            var version = new CourseSyllabusVersion
            {
                CourseId = course.CourseId,
                OrganizationId = actor.OrganizationId,
                VersionNumber = 1,
                Status = publish ? SyllabusVersionStatus.Published : SyllabusVersionStatus.PendingApproval,
                CreatedBy = actor.Key,
                CreatedAtUtc = now,
                SubmittedBy = actor.Key,
                SubmittedAtUtc = now,
                ApprovedBy = publish ? actor.Key : null,
                ApprovedAtUtc = publish ? now : null,
                Modules = modules.Select((m, i) => new CourseSyllabusVersionModule { ModuleId = m.ModuleId, SequenceNumber = i + 1 }).ToList(),
            };
            _db.CourseSyllabusVersions.Add(version);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Another save created version 1 at the same moment (unique CourseId + VersionNumber): keep that one.
                _db.ChangeTracker.Clear();
                return;
            }
            Audit(actor, version.SyllabusVersionId, publish ? "InitialVersionPublished" : "InitialVersionSubmitted", new { courseId, modules = modules.Count });
            await _db.SaveChangesAsync(ct);
        }

        private async Task SaveAsync(CancellationToken ct)
        {
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear();
                throw ModuleProgressException.Conflict("CONCURRENT_UPDATE", "The syllabus was changed at the same time. Refresh and try again.");
            }
        }

        private static string? Clean(string? value)
        {
            var v = value?.Trim();
            if (string.IsNullOrEmpty(v)) return null;
            return v.Length > 1000 ? v[..1000] : v;
        }
    }
}
