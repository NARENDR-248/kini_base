using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Services.Websites;

namespace TalentSphereAPI.Controllers
{
    public class WebsiteThemeVersionInput { public string? Version { get; set; } }

    /// <summary>
    /// Website Management → Branding &amp; Theme. Same roles as the website settings; the institute comes from
    /// the signed-in token only. Plan limits (palette editing, typography, presets) are enforced in the service.
    /// </summary>
    [ApiController]
    [Authorize(Roles = "OrganizationAdmin,Organization")]
    [Route("api/v1/organization/website/theme")]
    public class OrganizationWebsiteThemeController : ControllerBase
    {
        private readonly WebsiteThemeService _themes;

        public OrganizationWebsiteThemeController(WebsiteThemeService themes) => _themes = themes;

        private int UserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

        /// <summary>Draft and published theme, what the plan allows, and the font/preset registry.</summary>
        [HttpGet]
        public Task<IActionResult> Get(CancellationToken ct) => BillingResults.Run(async () => Ok(await _themes.GetAsync(ct)));

        /// <summary>Save Draft. Visitors see no change until Publish Theme.</summary>
        [HttpPut]
        public Task<IActionResult> SaveDraft([FromBody] WebsiteThemeInput input, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _themes.SaveDraftAsync(input, ct)));

        /// <summary>Restore Default Theme: the draft returns to the template's own look.</summary>
        [HttpPost("restore-default")]
        public Task<IActionResult> RestoreDefault([FromBody] WebsiteThemeVersionInput? input, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _themes.RestoreDefaultAsync(input?.Version, ct)));

        /// <summary>Publish Theme: the saved draft becomes what visitors see.</summary>
        [HttpPost("publish")]
        public Task<IActionResult> Publish([FromBody] WebsiteThemeVersionInput? input, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _themes.PublishAsync(UserId, input?.Version, ct)));
    }
}
