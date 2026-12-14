using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;

namespace TalentSphereAPI.Controllers
{
    /// <summary>Public: "Book a demo" and questions from the Kini EduHub /platform page.</summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/v1/public/platform/enquiries")]
    public class PublicPlatformEnquiriesController : ControllerBase
    {
        private readonly PlatformLeadService _leads;
        public PublicPlatformEnquiriesController(PlatformLeadService leads) => _leads = leads;

        [HttpPost]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentWrite)]
        [RequestSizeLimit(16 * 1024)]
        public Task<IActionResult> Create([FromBody] PlatformEnquiryDto dto, CancellationToken ct) => BillingResults.Run(async () =>
        {
            await _leads.CreateAsync(dto, ct);   // the spam trap answers the same way, so it can't be probed
            return StatusCode(StatusCodes.Status201Created, new { message = "Thank you. Kini EduHub will contact you soon." });
        });
    }

    /// <summary>Super Admin: Kini EduHub's own leads (never an institute's website enquiries).</summary>
    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/leads")]
    public class SuperAdminLeadsController : ControllerBase
    {
        private readonly PlatformLeadService _leads;
        public SuperAdminLeadsController(PlatformLeadService leads) => _leads = leads;

        [HttpGet]
        [PlatformPermission(PlatformPermissionCodes.OrganizationsView)]
        public Task<IActionResult> List([FromQuery] string? source, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
            BillingResults.Run(async () => Ok(await _leads.ListAsync(source, search, page, pageSize, ct)));
    }
}
