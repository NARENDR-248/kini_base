using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Websites;

namespace TalentSphereAPI.Controllers
{
    /// <summary>Super Admin: review, approve, reject, suspend and reactivate institutes.</summary>
    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/organizations")]
    public class SuperAdminOrganizationsController : ControllerBase
    {
        private readonly IOrganizationLifecycleService _service;

        public SuperAdminOrganizationsController(IOrganizationLifecycleService service)
        {
            _service = service;
        }

        private int SuperAdminId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

        // GET /api/v1/super-admin/organizations?status=&search=&type=&city=&state=&plan=&createdFrom=&createdTo=&sortBy=&sortDir=&page=1&pageSize=20
        // Archived organizations are hidden unless status=Archived.
        [PlatformPermission(PlatformPermissionCodes.OrganizationsView)]
        [HttpGet]
        public Task<IActionResult> List([FromQuery] OrganizationListQuery query, CancellationToken ct = default) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.ListAsync(query, ct)));

        // GET /api/v1/super-admin/organizations/export — same filters as the list; CSV, formula-safe, audited
        [PlatformPermission(PlatformPermissionCodes.OrganizationsExport)]
        [HttpGet("export")]
        public Task<IActionResult> Export([FromQuery] OrganizationListQuery query, CancellationToken ct = default) =>
            OrganizationLifecycleResults.Run(async () =>
            {
                var (fileName, content, _) = await _service.ExportCsvAsync(query, SuperAdminId, ct);
                Response.Headers.CacheControl = "no-store";
                return File(content, "text/csv; charset=utf-8", fileName);
            });

        [PlatformPermission(PlatformPermissionCodes.OrganizationsView)]
        [HttpGet("{id:int}")]
        public Task<IActionResult> Get(int id, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.GetAsync(id, ct)));

        // POST /api/v1/super-admin/organizations — manual onboarding (Active + activation email)
        [PlatformPermission(PlatformPermissionCodes.OrganizationsCreate)]
        [HttpPost]
        public Task<IActionResult> Create([FromBody] OrganizationApplicationDto dto, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => StatusCode(StatusCodes.Status201Created, await _service.CreateAsync(dto, SuperAdminId, ct)));

        [PlatformPermission(PlatformPermissionCodes.OrganizationsApprove)]
        [HttpPost("{id:int}/approve")]
        public Task<IActionResult> Approve(int id, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.ApproveAsync(id, SuperAdminId, ct)));

        [PlatformPermission(PlatformPermissionCodes.OrganizationsReject)]
        [HttpPost("{id:int}/reject")]
        public Task<IActionResult> Reject(int id, [FromBody] OrganizationStatusReasonDto dto, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.RejectAsync(id, dto.Reason, SuperAdminId, ct)));

        [PlatformPermission(PlatformPermissionCodes.OrganizationsSuspend)]
        [HttpPost("{id:int}/suspend")]
        public Task<IActionResult> Suspend(int id, [FromBody] OrganizationStatusReasonDto dto, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.SuspendAsync(id, dto.Reason, SuperAdminId, ct)));

        [PlatformPermission(PlatformPermissionCodes.OrganizationsActivate)]
        [HttpPost("{id:int}/reactivate")]
        public Task<IActionResult> Reactivate(int id, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.ReactivateAsync(id, SuperAdminId, ct)));

        // PUT /api/v1/super-admin/organizations/{id} — edit the profile (status changes have their own actions)
        [PlatformPermission(PlatformPermissionCodes.OrganizationsEdit)]
        [HttpPut("{id:int}")]
        public Task<IActionResult> Update(int id, [FromBody] OrganizationUpdateDto dto, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.UpdateAsync(id, dto, SuperAdminId, ct)));

        [PlatformPermission(PlatformPermissionCodes.OrganizationsArchive)]
        [HttpPost("{id:int}/archive")]
        public Task<IActionResult> Archive(int id, [FromBody] OrganizationStatusReasonDto dto, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.ArchiveAsync(id, dto.Reason, SuperAdminId, ct)));

        // Same as reactivate: restores a suspended or archived organization to Active.
        [PlatformPermission(PlatformPermissionCodes.OrganizationsActivate)]
        [HttpPost("{id:int}/activate")]
        public Task<IActionResult> Activate(int id, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.ReactivateAsync(id, SuperAdminId, ct)));

        [PlatformPermission(PlatformPermissionCodes.OrganizationsView)]
        [HttpGet("{id:int}/statistics")]
        public Task<IActionResult> Statistics(int id, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.GetStatisticsAsync(id, ct)));

        [PlatformPermission(PlatformPermissionCodes.OrganizationsView)]
        [HttpGet("{id:int}/activity")]
        public Task<IActionResult> Activity(int id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.GetActivityAsync(id, page, pageSize, ct)));

        // GET /api/v1/super-admin/organizations/{id}/branches|students|mentors|employees|courses|batches
        [PlatformPermission(PlatformPermissionCodes.OrganizationsView)]
        [HttpGet("{id:int}/{tab:regex(^(branches|students|mentors|employees|courses|batches)$)}")]
        public Task<IActionResult> Tab(int id, string tab, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
            CancellationToken ct = default) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.GetTabAsync(id, tab, search, page, pageSize, ct)));

        // POST /api/v1/super-admin/organizations/{id}/logo — multipart field "file": PNG, JPG or WebP, max 2 MB
        [PlatformPermission(PlatformPermissionCodes.OrganizationsEdit)]
        [HttpPost("{id:int}/logo")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(OrganizationLogoService.MaxBytes + 64 * 1024)]
        public Task<IActionResult> UploadLogo(int id, IFormFile? file, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => Ok(new { logoUrl = await _service.SetLogoAsync(id, file, SuperAdminId, ct) }));

        [PlatformPermission(PlatformPermissionCodes.OrganizationsEdit)]
        [HttpDelete("{id:int}/logo")]
        public Task<IActionResult> RemoveLogo(int id, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () =>
            {
                await _service.RemoveLogoAsync(id, SuperAdminId, ct);
                return Ok(new { logoUrl = (string?)null });
            });

        [PlatformPermission(PlatformPermissionCodes.OrganizationsEdit)]
        [HttpPost("{id:int}/resend-activation")]
        public Task<IActionResult> ResendActivation(int id, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () =>
            {
                await _service.ResendActivationAsync(id, SuperAdminId, ct);
                return Ok(new { message = "Activation link sent." });
            });
    }

    /// <summary>Public: "Register your institute" and the owner's one-time activation link.</summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/v1/public/organizations")]
    public class PublicOrganizationsController : ControllerBase
    {
        private readonly IOrganizationLifecycleService _service;

        public PublicOrganizationsController(IOrganizationLifecycleService service)
        {
            _service = service;
        }

        // POST /api/v1/public/organizations/register
        [HttpPost("register")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentWrite)]
        public Task<IActionResult> Register([FromBody] OrganizationApplicationDto dto, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () =>
            {
                // Used only when no subscription plans are configured: there is no plan to check, so the default design.
                dto.ResolvedWebsiteTemplate = WebsiteTemplateCatalog.Default.Id;
                dto.RequireWebsiteAddress = true;   // Phase 6D (D3): every public registration chooses its address
                var created = await _service.ApplyAsync(dto, ct);
                return StatusCode(StatusCodes.Status201Created, new
                {
                    success = true,
                    message = "Registration received. We'll email you once your institute is approved.",
                    organizationId = created.OrganizationId,
                    status = created.Status
                });
            });

        // POST /api/v1/public/organizations/activation/inspect  { token }
        [HttpPost("activation/inspect")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentRead)]
        public Task<IActionResult> Inspect([FromBody] OrganizationActivationCompleteDto dto, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () => Ok(await _service.InspectActivationAsync(dto.Token, ct)));

        // POST /api/v1/public/organizations/activation/complete  { token, password, confirmPassword }
        [HttpPost("activation/complete")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentWrite)]
        public Task<IActionResult> Complete([FromBody] OrganizationActivationCompleteDto dto, CancellationToken ct) =>
            OrganizationLifecycleResults.Run(async () =>
            {
                await _service.CompleteActivationAsync(dto, ct);
                return Ok(new { success = true, message = "Password set. You can now sign in." });
            });
    }

    internal static class OrganizationLifecycleResults
    {
        public static async Task<IActionResult> Run(Func<Task<IActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (OrganizationLifecycleException ex)
            {
                return new ObjectResult(new { success = false, code = ex.Code, message = ex.Message, errors = ex.Errors })
                {
                    StatusCode = ex.StatusCode
                };
            }
        }
    }
}
