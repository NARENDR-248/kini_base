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

        public YoupiWebhookController(IYoupiWebhookService service)
        {
            _service = service;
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
