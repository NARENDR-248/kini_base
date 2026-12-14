using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.ModuleProgress;
using TalentSphereAPI.Services.ModuleProgress;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Module-based course progress. Every percentage is calculated on the server from syllabus versions,
    /// class completion reports and attendance; the caller's role and organization come from the token.
    /// </summary>
    [ApiController]
    [Authorize]
    [ModuleProgressErrors]
    public class ModuleProgressController : ControllerBase
    {
        private readonly IProgressActorResolver _actors;
        private readonly IModuleProgressService _progress;
        private readonly ISyllabusVersionService _versions;

        public ModuleProgressController(IProgressActorResolver actors, IModuleProgressService progress, ISyllabusVersionService versions)
        {
            _actors = actors;
            _progress = progress;
            _versions = versions;
        }

        private CancellationToken Ct => HttpContext.RequestAborted;

        private Task<ProgressActor> ActorAsync() => _actors.ResolveAsync(User, Ct);

        private static OkObjectResult Data(object? data, string? message = null) => new(new { success = true, message, data });

        // ── Progress ────────────────────────────────────────────────────────────────────────────

        /// <summary>The caller's own progress: a student's learning progress or a mentor's teaching progress.</summary>
        [HttpGet("api/v1/progress/me")]
        [HasPermission("Dashboard", "View")]
        public async Task<IActionResult> Mine()
        {
            var actor = await ActorAsync();
            return actor.Kind switch
            {
                ProgressActorKind.Student => Data(await _progress.GetStudentProgressAsync(actor, Ct)),
                ProgressActorKind.Mentor => Data(await _progress.GetMentorProgressAsync(actor, Ct)),
                _ => throw ModuleProgressException.Forbidden("Personal progress is available to students and mentors. Use the organization progress view instead."),
            };
        }

        [HttpGet("api/v1/progress/batches/{batchId:int}")]
        [HasPermission("Batches", "View")]
        public async Task<IActionResult> Batch(int batchId) =>
            Data(await _progress.GetBatchProgressAsync(await ActorAsync(), batchId, Ct));

        [HttpGet("api/v1/progress/organization")]
        [HasPermission("Batches", "View")]
        public async Task<IActionResult> Organization([FromQuery] int? courseId) =>
            Data(await _progress.GetOrganizationProgressAsync(await ActorAsync(), courseId, Ct));

        // ── Syllabus versions ───────────────────────────────────────────────────────────────────

        [HttpGet("api/v1/organization/courses/{courseId:int}/syllabus/versions")]
        [HasPermission("Courses", "View")]
        public async Task<IActionResult> Versions(int courseId) =>
            Data(await _versions.ListAsync(await ActorAsync(), courseId, Ct));

        [HttpPost("api/v1/organization/courses/{courseId:int}/syllabus/versions")]
        [HasPermission("Courses", "Edit")]
        public async Task<IActionResult> CreateVersion(int courseId, [FromBody] CreateSyllabusVersionDto? dto) =>
            Data(await _versions.CreateDraftAsync(await ActorAsync(), courseId, dto ?? new CreateSyllabusVersionDto(), Ct), "Draft syllabus version created.");

        [HttpPut("api/v1/organization/courses/{courseId:int}/syllabus/versions/{versionId:int}")]
        [HasPermission("Courses", "Edit")]
        public async Task<IActionResult> UpdateVersion(int courseId, int versionId, [FromBody] UpdateSyllabusVersionDto dto) =>
            Data(await _versions.UpdateDraftAsync(await ActorAsync(), courseId, versionId, dto, Ct), "Draft syllabus version updated.");

        [HttpPost("api/v1/organization/courses/{courseId:int}/syllabus/versions/{versionId:int}/submit")]
        [HasPermission("Courses", "Edit")]
        public async Task<IActionResult> SubmitVersion(int courseId, int versionId) =>
            Data(await _versions.SubmitAsync(await ActorAsync(), courseId, versionId, Ct), "Syllabus version submitted for approval.");

        [HttpPost("api/v1/organization/courses/{courseId:int}/syllabus/versions/{versionId:int}/approve")]
        [HasPermission("Courses", "Edit")]
        public async Task<IActionResult> ApproveVersion(int courseId, int versionId) =>
            Data(await _versions.ApproveAsync(await ActorAsync(), courseId, versionId, Ct), "Syllabus version published.");

        // ── Batch management ────────────────────────────────────────────────────────────────────

        [HttpPut("api/v1/organization/batches/{batchId:int}/syllabus-version")]
        [HasPermission("Batches", "Edit")]
        public async Task<IActionResult> AssignVersion(int batchId, [FromBody] AssignBatchVersionDto dto)
        {
            var actor = await ActorAsync();
            await _versions.AssignBatchVersionAsync(actor, batchId, dto?.SyllabusVersionId ?? 0, Ct);
            return Data(await _progress.GetBatchProgressAsync(actor, batchId, Ct), "Batch syllabus version updated.");
        }

        [HttpPut("api/v1/organization/batches/{batchId:int}/modules/{moduleId:int}/mentor")]
        [HasPermission("Batches", "Edit")]
        public async Task<IActionResult> AssignMentor(int batchId, int moduleId, [FromBody] AssignModuleMentorDto dto) =>
            Data(await _progress.AssignModuleMentorAsync(await ActorAsync(), batchId, moduleId, dto?.MentorId ?? 0, Ct), "Module mentor assigned.");

        [HttpPost("api/v1/organization/batches/{batchId:int}/close")]
        [HasPermission("Batches", "Edit")]
        public async Task<IActionResult> Close(int batchId, [FromBody] CloseBatchDto? dto) =>
            Data(await _progress.CloseBatchAsync(await ActorAsync(), batchId, dto ?? new CloseBatchDto(), Ct), "Batch closed.");
    }
}
