using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Websites;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Public: an institute's website by its address. The institute is found by slug on the server; nothing
    /// from the browser picks which institute's data is returned.
    /// </summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/v1/public/sites")]
    public class PublicInstituteSitesController : ControllerBase
    {
        private readonly InstituteSiteService _sites;
        public PublicInstituteSitesController(InstituteSiteService sites) => _sites = sites;

        /// <summary>Phase 6D: is this website address free? Used while registering. Says nothing about whose it is.</summary>
        [HttpGet("~/api/v1/public/site-address-availability")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentRead)]
        public async Task<IActionResult> Availability([FromQuery] string? address, CancellationToken ct) =>
            Ok(await _sites.CheckAddressAsync(address, ct));

        /// <summary>The website's Contact Us form. The institute comes from the address, checked on the server.</summary>
        [HttpPost("{slug}/enquiries")]
        [EnableRateLimiting(RateLimitPolicies.PublicSiteEnquiry)]
        public Task<IActionResult> Enquire(string slug, [FromBody] PublicSiteEnquiryInput input, CancellationToken ct) =>
            BillingResults.Run(async () =>
            {
                await _sites.SubmitEnquiryAsync(slug, input ?? new PublicSiteEnquiryInput(), ct);
                return StatusCode(201, new { success = true, message = "Thanks! Your message has been sent. The team will get back to you soon." });
            });

        [HttpGet("{slug}")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentRead)]
        public async Task<IActionResult> Get(string slug, CancellationToken ct)
        {
            var result = await _sites.GetPublicSiteAsync(slug, ct);
            return result.Outcome switch
            {
                PublicSiteOutcome.Online => Ok(new { status = "online", site = result.Site }),
                PublicSiteOutcome.Redirect => Ok(new { status = "redirect", redirectTo = result.RedirectTo }),
                PublicSiteOutcome.Unavailable => Ok(new
                {
                    status = "unavailable",
                    name = result.Name,
                    message = "This institute's website is temporarily unavailable. Please check back soon.",
                }),
                _ => NotFound(new { status = "not-found", message = "No institute website at this address." }),
            };
        }
    }

    public class WebsiteSlugInput { public string? Slug { get; set; } }
    public class WebsiteOfflineInput { public string? Reason { get; set; } }

    /// <summary>Super Admin: an institute's website address and status (6B/6D). Publishing is the institute's (6C).</summary>
    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/organizations/{organizationId:int}/website")]
    public class SuperAdminOrganizationWebsiteController : ControllerBase
    {
        private readonly InstituteSiteService _sites;
        public SuperAdminOrganizationWebsiteController(InstituteSiteService sites) => _sites = sites;
        private int SuperAdminId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

        [HttpGet]
        [PlatformPermission(PlatformPermissionCodes.OrganizationsView)]
        public Task<IActionResult> Get(int organizationId, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _sites.GetAdminAsync(organizationId, ct)));

        [HttpPut("address")]
        [PlatformPermission(PlatformPermissionCodes.OrganizationsEdit)]
        public Task<IActionResult> SetAddress(int organizationId, [FromBody] WebsiteSlugInput dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _sites.SetSlugAsync(organizationId, dto.Slug, SuperAdminId, ct)));

        [HttpPost("offline")]
        [PlatformPermission(PlatformPermissionCodes.OrganizationsSuspend)]
        public Task<IActionResult> TakeOffline(int organizationId, [FromBody] WebsiteOfflineInput dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _sites.SetOfflineAsync(organizationId, true, dto.Reason, SuperAdminId, ct)));

        [HttpPost("restore")]
        [PlatformPermission(PlatformPermissionCodes.OrganizationsSuspend)]
        public Task<IActionResult> Restore(int organizationId, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _sites.SetOfflineAsync(organizationId, false, null, SuperAdminId, ct)));
    }
}
