using Microsoft.Extensions.Options;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services
{
    public interface IYoupiPlatformWebhookService
    {
        Task<YoupiWebhookResult> HandleAsync(string rawBody, string? signature, string? signatureV2, string? timestamp, CancellationToken ct = default);
    }

    /// <summary>
    /// Webhooks from the Application Owner's YOUPI merchant (subscription fees). Verified with that
    /// merchant's own secret (Youpi:Platform:WebhookSecret), never the student merchant's, so an
    /// institute's merchant can't report a subscription payment and the owner's merchant can't
    /// report a student fee. A detection is recorded for Finance to verify; nothing is approved here.
    /// </summary>
    public class YoupiPlatformWebhookService : IYoupiPlatformWebhookService
    {
        private readonly SubscriptionBillingService _billing;
        private readonly YoupiOptions _options;
        private readonly ILogger<YoupiPlatformWebhookService> _logger;

        public YoupiPlatformWebhookService(SubscriptionBillingService billing, IOptions<YoupiOptions> options, ILogger<YoupiPlatformWebhookService> logger)
        {
            _billing = billing;
            _options = options.Value;
            _logger = logger;
        }

        public async Task<YoupiWebhookResult> HandleAsync(string rawBody, string? signature, string? signatureV2, string? timestamp, CancellationToken ct = default)
        {
            var evt = YoupiWebhookService.Authenticate(_options.Platform.WebhookSecret, _options.WebhookMaxAgeMinutes, rawBody, signature, signatureV2, timestamp, _logger);
            if (evt == null) return YoupiWebhookResult.Rejected;

            if (!YoupiWebhookService.IsUpiDetection(evt) || string.IsNullOrEmpty(evt.OrderId))
            {
                _logger.LogInformation("YOUPI platform webhook {Event} ({Method}) for order {OrderId} ignored", evt.Event, evt.Method, evt.OrderId);
                return YoupiWebhookResult.Accepted;
            }

            var outcome = await _billing.RecordYoupiDetectionAsync(evt.OrderId, evt.Utr ?? string.Empty, evt.AmountPaise, evt.CompletedAt,
                evt.PaymentId, reconciled: evt.Event == "RECONCILED", ct);
            _logger.LogInformation("YOUPI platform webhook {Event} for order {OrderId}: {Outcome}", evt.Event, evt.OrderId, outcome);
            return YoupiWebhookResult.Accepted;
        }
    }
}
