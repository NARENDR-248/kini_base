using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.PublicAssistant;
using TalentSphereAPI.Services.Tenancy;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Public: an institute's AI admission assistant. The institute is found on the server from the website
    /// address in the route ("sites/{slug}") or, on the main-site route, from PublicSite:OrganizationId. No
    /// request field names an institute, and a slug can only come from the route.
    /// </summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/v1/public/assistant")]
    [Route("api/v1/public/sites/{slug}/assistant")]
    public class PublicAssistantController : ControllerBase
    {
        private readonly IPublicAssistantService _assistant;
        public PublicAssistantController(IPublicAssistantService assistant) => _assistant = assistant;

        // RemoteIpAddress only (same rule as RateLimitPolicies: forwarded headers count only behind a trusted proxy).
        private string VisitorAddress => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        [HttpGet("config")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentRead)]
        public Task<IActionResult> Config([FromRoute] string? slug, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _assistant.ConfigAsync(slug, ct)));

        /// <summary>Starts a session, or returns the visitor's existing one (with its messages) when its token is still valid here.</summary>
        [HttpPost("sessions")]
        [EnableRateLimiting(RateLimitPolicies.PublicAiChat)]
        public Task<IActionResult> Session([FromRoute] string? slug, [FromBody] PublicAssistantSessionInput? input, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _assistant.SessionAsync(slug, input?.SessionToken, VisitorAddress, ct)));

        [HttpPost("chat")]
        [EnableRateLimiting(RateLimitPolicies.PublicAiChat)]
        [RequestSizeLimit(16 * 1024)]
        public Task<IActionResult> Chat([FromRoute] string? slug, [FromBody] PublicAssistantChatInput? input, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _assistant.ChatAsync(slug, input ?? new PublicAssistantChatInput(), VisitorAddress, ct)));

        [HttpPost("leads")]
        [EnableRateLimiting(RateLimitPolicies.PublicSiteEnquiry)]
        [RequestSizeLimit(16 * 1024)]
        public Task<IActionResult> Lead([FromRoute] string? slug, [FromBody] PublicAssistantLeadInput? input, CancellationToken ct) =>
            BillingResults.Run(async () =>
            {
                await _assistant.SubmitLeadAsync(slug, input ?? new PublicAssistantLeadInput(), ct);
                return StatusCode(201, new { success = true, message = "Thanks! A counselor will contact you soon." });
            });

        [HttpPost("feedback")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentRead)]
        public Task<IActionResult> Feedback([FromRoute] string? slug, [FromBody] PublicAssistantFeedbackInput? input, CancellationToken ct) =>
            BillingResults.Run(async () =>
            {
                await _assistant.FeedbackAsync(slug, input ?? new PublicAssistantFeedbackInput(), ct);
                return Ok(new { success = true });
            });
    }

    /// <summary>
    /// Institute: Settings → AI Assistant. The institute always comes from the signed-in token (ITenantContext),
    /// never from the request. Reading needs Settings:view, changing needs Settings:edit.
    /// </summary>
    [ApiController]
    [Authorize(Roles = "OrganizationAdmin,Organization")]
    [Route("api/v1/organization/ai-assistant")]
    public class OrganizationAiAssistantController : ControllerBase
    {
        private readonly PublicAssistantAdminService _admin;
        private readonly ITenantContext _tenant;

        public OrganizationAiAssistantController(PublicAssistantAdminService admin, ITenantContext tenant)
        {
            _admin = admin;
            _tenant = tenant;
        }

        private int OrgId => _tenant.OrganizationId;
        private string Actor => User.IsInRole("OrganizationAdmin")
            ? $"OrganizationAdmin:{OrgId}"
            : $"User:{User.FindFirstValue(ClaimTypes.NameIdentifier)}";

        [HttpGet("settings")]
        [HasPermission("Settings", "view")]
        public Task<IActionResult> Settings(CancellationToken ct) => BillingResults.Run(async () => Ok(await _admin.GetSettingsAsync(OrgId, ct)));

        [HttpPut("settings")]
        [HasPermission("Settings", "edit")]
        public Task<IActionResult> SaveSettings([FromBody] PublicAssistantSettingsInput? input, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _admin.SaveSettingsAsync(OrgId, input ?? new PublicAssistantSettingsInput(), Actor, ct)));

        [HttpGet("faqs")]
        [HasPermission("Settings", "view")]
        public Task<IActionResult> Faqs(CancellationToken ct) => BillingResults.Run(async () => Ok(await _admin.FaqsAsync(OrgId, ct)));

        [HttpPost("faqs")]
        [HasPermission("Settings", "edit")]
        public Task<IActionResult> AddFaq([FromBody] PublicAssistantFaqInput? input, CancellationToken ct) =>
            BillingResults.Run(async () => StatusCode(201, await _admin.AddFaqAsync(OrgId, input ?? new PublicAssistantFaqInput(), ct)));

        [HttpPut("faqs/{id:int}")]
        [HasPermission("Settings", "edit")]
        public Task<IActionResult> UpdateFaq(int id, [FromBody] PublicAssistantFaqInput? input, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _admin.UpdateFaqAsync(OrgId, id, input ?? new PublicAssistantFaqInput(), ct)));

        [HttpDelete("faqs/{id:int}")]
        [HasPermission("Settings", "edit")]
        public Task<IActionResult> DeleteFaq(int id, CancellationToken ct) =>
            BillingResults.Run(async () => { await _admin.DeleteFaqAsync(OrgId, id, ct); return NoContent(); });

        [HttpGet("conversations")]
        [HasPermission("Settings", "view")]
        public Task<IActionResult> Conversations([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
            BillingResults.Run(async () => Ok(await _admin.ConversationsAsync(OrgId, page, pageSize, ct)));

        [HttpGet("conversations/{id:int}")]
        [HasPermission("Settings", "view")]
        public Task<IActionResult> Conversation(int id, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _admin.ConversationAsync(OrgId, id, ct)));

        /// <summary>Counselor requests from the assistant. They are also in Website Enquiries, where they are worked on.</summary>
        [HttpGet("leads")]
        [HasPermission("Settings", "view")]
        public Task<IActionResult> Leads([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
            BillingResults.Run(async () => Ok(await _admin.LeadsAsync(OrgId, page, pageSize, ct)));

        /// <summary>range = 7d | 30d | 90d.</summary>
        [HttpGet("analytics")]
        [HasPermission("Settings", "view")]
        public Task<IActionResult> Analytics([FromQuery] string? range, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _admin.AnalyticsAsync(OrgId, range, ct)));
    }
}
