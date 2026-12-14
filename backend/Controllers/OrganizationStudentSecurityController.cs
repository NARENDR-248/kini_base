using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Security;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Phase 7I: Organization → Students → Login Security. The institute comes from the database
    /// (OrganizationActorResolver), never from the request. Uses the existing "Students" permission:
    /// view to see sessions and history, edit to force a student to sign out. Organization Admins pass both.
    /// </summary>
    [ApiController]
    [Authorize]
    [Route("api/v1/organization/student-security")]
    public class OrganizationStudentSecurityController : ControllerBase
    {
        private readonly StudentSecurityAdminService _service;
        private readonly IOrganizationActorResolver _actors;

        public OrganizationStudentSecurityController(StudentSecurityAdminService service, IOrganizationActorResolver actors)
        {
            _service = service;
            _actors = actors;
        }

        private async Task<IActionResult> Run(Func<OrganizationActor, Task<IActionResult>> action)
        {
            try
            {
                return await action(await _actors.ResolveAsync(User, HttpContext.RequestAborted));
            }
            catch (Exception ex) when (ex is EnrollmentValidationException or EnrollmentWorkflowException)
            {
                return EnrollmentApi.FromException(ex);
            }
        }

        [HttpGet("summary")]
        [HasPermission("Students", "view")]
        public Task<IActionResult> Summary(CancellationToken ct) =>
            Run(async a => Ok(new { success = true, data = await _service.SummaryAsync(a.OrganizationId, ct) }));

        /// <summary>view=active (in use now) | history (every session). Optional search and studentUserId.</summary>
        [HttpGet("sessions")]
        [HasPermission("Students", "view")]
        public Task<IActionResult> Sessions([FromQuery] string? view, [FromQuery] string? search, [FromQuery] int? studentUserId,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
            Run(async a => Ok(new { success = true, data = await _service.SessionsAsync(a.OrganizationId, view, search, studentUserId, page, pageSize, ct) }));

        /// <summary>Sign-in attempts; suspicious=true for flagged ones, outcome=Success|Failed.</summary>
        [HttpGet("events")]
        [HasPermission("Students", "view")]
        public Task<IActionResult> Events([FromQuery] bool suspicious = false, [FromQuery] string? outcome = null, [FromQuery] string? search = null,
            [FromQuery] int? studentUserId = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
            Run(async a => Ok(new { success = true, data = await _service.EventsAsync(a.OrganizationId, suspicious, outcome, search, studentUserId, page, pageSize, ct) }));

        /// <summary>Force logout: ends that session at once; the student's device is told on its next request.</summary>
        [HttpPost("sessions/{id:long}/revoke")]
        [HasPermission("Students", "edit")]
        public Task<IActionResult> Revoke(long id, CancellationToken ct) =>
            Run(async a => await _service.RevokeAsync(a.OrganizationId, id, a.Actor, ct)
                ? Ok(new { success = true, message = "The student has been signed out of that device." })
                : NotFound(new { success = false, message = "Session not found." }));
    }
}
