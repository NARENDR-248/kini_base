using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Services;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Portal branding of the signed-in user's organization (never an id from the request).
    /// GET: any signed-in user of the organization (its portals brand themselves from it).
    /// PUT/DELETE: the organization's admin only. The logo is managed by api/v1/organization/logo.
    /// </summary>
    [ApiController]
    [Route("api/v1/organization/branding")]
    public class OrganizationBrandingController : ControllerBase
    {
        private readonly OrganizationBrandingService _branding;

        public OrganizationBrandingController(OrganizationBrandingService branding) => _branding = branding;

        private int? UserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

        [HttpGet]
        [Authorize]
        public Task<IActionResult> Get(CancellationToken ct) =>
            Run(async () => Ok(new { success = true, message = "Organization branding retrieved.", data = await _branding.GetAsync(ct) }));

        [HttpPut]
        [Authorize(Roles = "OrganizationAdmin,Organization")]
        public Task<IActionResult> Save([FromBody] OrganizationBrandingInput input, CancellationToken ct) =>
            Run(async () => Ok(new { success = true, message = "Portal branding saved.", data = await _branding.SaveAsync(input, UserId, ct) }));

        [HttpDelete]
        [Authorize(Roles = "OrganizationAdmin,Organization")]
        public Task<IActionResult> Reset(CancellationToken ct) =>
            Run(async () =>
            {
                var removed = await _branding.ResetAsync(ct);
                return Ok(new { success = true, message = removed ? "Portal branding reset to the default theme." : "No portal branding was saved.", data = await _branding.GetAsync(ct) });
            });

        private static async Task<IActionResult> Run(Func<Task<IActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (OrganizationBrandingException ex)
            {
                return new ObjectResult(new { success = false, message = ex.Message, errors = ex.Errors }) { StatusCode = ex.StatusCode };
            }
            catch (UnauthorizedAccessException ex)
            {
                return new UnauthorizedObjectResult(new { success = false, message = ex.Message });
            }
        }
    }
}
