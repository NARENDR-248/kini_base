using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Websites;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Public: the website designs an institute can start with, and which ones the chosen plan includes
    /// (from PlanFeatures, managed by Super Admin). Used by "Choose Your Default Landing Page" at registration.
    /// </summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/v1/public/website-templates")]
    public class PublicWebsiteTemplatesController : ControllerBase
    {
        private readonly WebsiteTemplateService _templates;
        public PublicWebsiteTemplatesController(WebsiteTemplateService templates) => _templates = templates;

        [HttpGet]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentRead)]
        public Task<IActionResult> List([FromQuery] int planId, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _templates.ListForPlanAsync(planId, ct)));
    }
}
