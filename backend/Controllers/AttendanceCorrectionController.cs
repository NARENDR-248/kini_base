using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.StaffAttendance;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// HRMS Phase 2: attendance correction requests.
    /// <list type="bullet">
    /// <item>Staff (the roles that check in: Employee, Mentor, HR) request corrections of their own attendance.</item>
    /// <item>Reviewers need the Attendance permission (view for the queue, edit to decide) and must be HR or the institute
    /// admin; the service also refuses own requests and keeps HR requests for the institute admin.</item>
    /// <item>The institute comes from the caller's account, never from the request. The path is under the hr.attendance
    /// feature and the subscription check, like the rest of staff attendance.</item>
    /// </list>
    /// </summary>
    [ApiController]
    [Authorize]
    [StaffAttendanceErrors]
    [Route("api/hr/attendance/corrections")]
    public class AttendanceCorrectionController : ControllerBase
    {
        /// <summary>The roles that can check in (same as the self-service attendance endpoints).</summary>
        public const string RequesterRoles = "Employee,Mentor,HR";

        private readonly IOrganizationActorResolver _actors;
        private readonly IAttendanceCorrectionService _corrections;

        public AttendanceCorrectionController(IOrganizationActorResolver actors, IAttendanceCorrectionService corrections)
        {
            _actors = actors;
            _corrections = corrections;
        }

        private CancellationToken Ct => HttpContext.RequestAborted;
        private Task<OrganizationActor> ActorAsync() => _actors.ResolveAsync(User, Ct);
        private static OkObjectResult Data(object? data, string? message = null) => new(new { success = true, message, data });

        // ------------------------------------------------------------------ requester

        [HttpPost]
        [Authorize(Roles = RequesterRoles)]
        public async Task<IActionResult> Submit([FromBody] CreateCorrectionDto dto) =>
            Data(await _corrections.SubmitAsync(await ActorAsync(), dto, Ct), "Correction request submitted.");

        [HttpGet("my")]
        [Authorize(Roles = RequesterRoles)]
        public async Task<IActionResult> Mine() =>
            Data(await _corrections.GetMineAsync(await ActorAsync(), Ct));

        [HttpPost("{id:int}/withdraw")]
        [Authorize(Roles = RequesterRoles)]
        public async Task<IActionResult> Withdraw(int id) =>
            Data(await _corrections.WithdrawAsync(await ActorAsync(), id, Ct), "Request withdrawn.");

        [HttpPost("{id:int}/attachments")]
        [Authorize(Roles = RequesterRoles)]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> Upload(int id, IFormFile? file) =>
            Data(await _corrections.AddAttachmentAsync(await ActorAsync(), id, file, Ct), "Document added.");

        // ------------------------------------------------------------------ requester or reviewer (checked by the service)

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id) =>
            Data(await _corrections.GetAsync(await ActorAsync(), id, Ct));

        [HttpGet("{id:int}/attachments")]
        public async Task<IActionResult> Attachments(int id) =>
            Data(await _corrections.ListAttachmentsAsync(await ActorAsync(), id, Ct));

        [HttpGet("{id:int}/attachments/{attachmentId:int}")]
        public async Task<IActionResult> Download(int id, int attachmentId)
        {
            var (content, type, name) = await _corrections.OpenAttachmentAsync(await ActorAsync(), id, attachmentId, Ct);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(content, type, name);
        }

        /// <summary>Change history of one staff member: their own, or anyone's for HR and the institute admin.</summary>
        [HttpGet("~/api/hr/attendance/changes")]
        public async Task<IActionResult> Changes([FromQuery] int employeeId, [FromQuery] string? from, [FromQuery] string? to) =>
            Data(await _corrections.GetChangesAsync(await ActorAsync(), employeeId, from, to, Ct));

        // ------------------------------------------------------------------ reviewer

        [HttpGet("queue")]
        [HasPermission("Attendance", "View")]
        public async Task<IActionResult> Queue() =>
            Data(await _corrections.GetQueueAsync(await ActorAsync(), Ct));

        [HttpPost("{id:int}/approve")]
        [HasPermission("Attendance", "Edit")]
        public async Task<IActionResult> Approve(int id, [FromBody] DecideCorrectionDto? dto) =>
            Data(await _corrections.ApproveAsync(await ActorAsync(), id, dto ?? new DecideCorrectionDto(), Ct), "Correction approved and applied.");

        [HttpPost("{id:int}/reject")]
        [HasPermission("Attendance", "Edit")]
        public async Task<IActionResult> Reject(int id, [FromBody] DecideCorrectionDto? dto) =>
            Data(await _corrections.RejectAsync(await ActorAsync(), id, dto ?? new DecideCorrectionDto(), Ct), "Correction rejected.");
    }
}
