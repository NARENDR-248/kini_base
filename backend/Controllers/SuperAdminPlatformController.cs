using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Platform-level Super Admin APIs. Requires a full Super Admin session
    /// (password + authenticator code); see the OnTokenValidated rule in Program.cs.
    /// </summary>
    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin")]
    public class SuperAdminPlatformController : ControllerBase
    {
        private readonly ISuperAdminPlatformService _service;
        private readonly IPlatformPermissionService _permissions;

        public SuperAdminPlatformController(ISuperAdminPlatformService service, IPlatformPermissionService permissions)
        {
            _service = service;
            _permissions = permissions;
        }

        // GET /api/v1/super-admin/dashboard   (/stats kept as an alias)
        [PlatformPermission(PlatformPermissionCodes.DashboardView)]
        [HttpGet("dashboard")]
        [HttpGet("stats")]
        public async Task<IActionResult> GetDashboard(CancellationToken ct)
        {
            Response.Headers.CacheControl = "no-store";
            var access = await _permissions.GetAsync(BillingResults.SuperAdminId(User), ct);
            return Ok(SuperAdminPlatformService.ForViewer(await _service.GetDashboardAsync(ct), access));
        }

        // GET /api/v1/super-admin/audit-logs?page=1&pageSize=20&action=SignIn&search=...
        [PlatformPermission(PlatformPermissionCodes.AuditView)]
        [HttpGet("audit-logs")]
        public async Task<IActionResult> GetAuditLogs(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? action = null,
            [FromQuery] string? search = null,
            CancellationToken ct = default)
        {
            Response.Headers.CacheControl = "no-store";
            return Ok(await _service.GetAuditLogsAsync(page, pageSize, action, search, ct));
        }
    }
}
