using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.Organization;
using TalentSphereAPI.Services;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Organization sign-up, sign-in and profile.
    /// List/delete: Super Admin only. View/update: Super Admin, or the
    /// organization's own admin for its own record. Responses never include
    /// password or token hashes.
    /// </summary>
    [Route("api/v1/organization")]
    [ApiController]
    public class OrganizationController : ControllerBase
    {
        private readonly IOrganizationService _organizationService;
        private readonly IOrganizationAccessGuard? _guard;

        public OrganizationController(
            IOrganizationService organizationService,
            IOrganizationAccessGuard? guard = null)
        {
            _organizationService = organizationService;
            _guard = guard;
        }

        // ==========================================
        // REGISTER ORGANIZATION
        // Public: creates an application waiting for approval.
        // Super Admin: creates an Active organization.
        // ==========================================

        [AllowAnonymous]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentWrite)]
        [HttpPost]
        public async Task<IActionResult> Create(
            CreateOrganizationDto dto)
        {
            var result =
                await _organizationService
                    .RegisterOrganizationAsync(dto, createdBySuperAdmin: Caller.IsSuperAdmin(User));

            return Ok(new
            {
                Message = result
            });
        }

        // ==========================================
        // NORMAL LOGIN
        // ==========================================

        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<IActionResult> Login(
            LoginOrganizationDto dto)
        {
            try
            {
                var result =
                    await _organizationService
                        .LoginAsync(dto);

                return Ok(result);
            }
            catch (OrganizationAccessException ex)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    Message = ex.Message,
                    Code = "ORGANIZATION_" + ex.Status.ToString().ToUpperInvariant()
                });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Unauthorized(new
                {
                    Message = ex.Message
                });
            }
        }

        // ==========================================
        // GOOGLE LOGIN
        // ==========================================

        [AllowAnonymous]
        [HttpPost("google-login")]
        public async Task<IActionResult> GoogleLogin(
            GoogleLoginDto dto)
        {
            try
            {
                var result =
                    await _organizationService
                        .GoogleLoginAsync(dto);

                return Ok(result);
            }
            catch (OrganizationAccessException ex)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    Message = ex.Message,
                    Code = "ORGANIZATION_" + ex.Status.ToString().ToUpperInvariant()
                });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Unauthorized(new
                {
                    Message = ex.Message
                });
            }
            catch (InvalidOperationException ex)
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        Message = ex.Message
                    });
            }
        }

        // ==========================================
        // GET ALL ORGANIZATIONS — Super Admin only
        // ==========================================

        [Authorize(Roles = Caller.SuperAdminRole)]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var organizations =
                await _organizationService
                    .GetOrganizationsAsync();

            return Ok(organizations.Select(OrganizationProfileDto.From));
        }

        // ==========================================
        // GET ORGANIZATION BY ID — Super Admin, or the organization's own admin
        // ==========================================

        [Authorize(Roles = Caller.SuperAdminRole + "," + Caller.OrganizationAdminRole)]
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(
            int id)
        {
            var organization = CanAccess(id)
                ? await _organizationService.GetByIdAsync(id)
                : null;

            if (organization == null)
            {
                return NotFound(new
                {
                    Message = "Organization Not Found"
                });
            }

            return Ok(OrganizationProfileDto.From(organization));
        }

        // ==========================================
        // UPDATE ORGANIZATION — Super Admin, or the organization's own admin
        // ==========================================

        [Authorize(Roles = Caller.SuperAdminRole + "," + Caller.OrganizationAdminRole)]
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(
            int id,
            UpdateOrganizationDto dto)
        {
            if (!CanAccess(id))
                return NotFound(new { Message = "Organization not found." });

            var result =
                await _organizationService
                    .UpdateOrganizationAsync(
                        id,
                        dto);

            return Ok(new
            {
                Message = result
            });
        }

        // ==========================================
        // DELETE ORGANIZATION — Super Admin only
        // ==========================================

        [Authorize(Roles = Caller.SuperAdminRole)]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(
            int id)
        {
            var result =
                await _organizationService
                    .DeleteOrganizationAsync(id);

            _guard?.Invalidate(id);

            return Ok(new
            {
                Message = result
            });
        }

        private bool CanAccess(int organizationId) =>
            Caller.IsSuperAdmin(User) ||
            (Caller.IsOrganizationAdmin(User) && Caller.OrganizationId(User) == organizationId);
    }
}
