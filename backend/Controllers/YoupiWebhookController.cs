using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Services;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Receives YOUPI PG webhooks. Anonymous, but every request must carry a
    /// valid HMAC-SHA256 signature over the raw body (X-Gateway-Signature).
    /// </summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/v1/webhooks/youpi")]
    public class YoupiWebhookController : ControllerBase
    {
        private const int MaxBodyBytes = 64 * 1024;

        private readonly IYoupiWebhookService _service;
        private readonly IYoupiPlatformWebhookService _platform;

        public YoupiWebhookController(IYoupiWebhookService service, IYoupiPlatformWebhookService platform)
        {
            _service = service;
            _platform = platform;
        }

        /// <summary>An institute's own merchant (student course fees). The route key picks the merchant and its secret.</summary>
        [HttpPost("org/{routeKey}")]
        [RequestSizeLimit(MaxBodyBytes)]
        public async Task<IActionResult> ReceiveOrganization(string routeKey, CancellationToken ct)
        {
            using var reader = new StreamReader(Request.Body);
            var rawBody = await reader.ReadToEndAsync(ct);

            var result = await _service.HandleOrganizationAsync(
                routeKey,
                rawBody,
                Request.Headers["X-Gateway-Signature"].ToString(),
                Request.Headers["X-Gateway-Signature-V2"].ToString(),
                Request.Headers["X-Gateway-Timestamp"].ToString(),
                ct);

            return result == YoupiWebhookResult.Accepted
                ? Ok(new { received = true })
                : Unauthorized(new { error = "Invalid webhook signature" });
        }

        /// <summary>
        /// Application Owner merchant (subscription fees). A separate URL so each merchant is
        /// verified with its own secret: YOUPI's payload does not name the merchant.
        /// </summary>
        [HttpPost("platform")]
        [RequestSizeLimit(MaxBodyBytes)]
        public async Task<IActionResult> ReceivePlatform(CancellationToken ct)
        {
            using var reader = new StreamReader(Request.Body);
            var rawBody = await reader.ReadToEndAsync(ct);

            var result = await _platform.HandleAsync(
                rawBody,
                Request.Headers["X-Gateway-Signature"].ToString(),
                Request.Headers["X-Gateway-Signature-V2"].ToString(),
                Request.Headers["X-Gateway-Timestamp"].ToString(),
                ct);

            return result == YoupiWebhookResult.Accepted
                ? Ok(new { received = true })
                : Unauthorized(new { error = "Invalid webhook signature" });
        }

        [HttpPost]
        [RequestSizeLimit(MaxBodyBytes)]
        public async Task<IActionResult> Receive(CancellationToken ct)
        {
            // The signature covers the exact bytes sent, so read them unparsed.
            using var reader = new StreamReader(Request.Body);
            var rawBody = await reader.ReadToEndAsync(ct);

            var result = await _service.HandleAsync(
                rawBody,
                Request.Headers["X-Gateway-Signature"].ToString(),
                Request.Headers["X-Gateway-Signature-V2"].ToString(),
                Request.Headers["X-Gateway-Timestamp"].ToString(),
                ct);

            return result == YoupiWebhookResult.Accepted
                ? Ok(new { received = true })
                : Unauthorized(new { error = "Invalid webhook signature" });
        }
    }
}
