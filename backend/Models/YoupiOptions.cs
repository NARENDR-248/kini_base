namespace TalentSphereAPI.Models
{
    /// <summary>
    /// YOUPI PG (self-hosted UPI gateway) connection, section "Youpi".
    /// Keep MerchantKey and WebhookSecret in user secrets / environment, never in appsettings.
    /// All four values must be set or the gateway stays off.
    /// </summary>
    public class YoupiOptions
    {
        public const string SectionName = "Youpi";

        /// <summary>YOUPI payment API base URL, e.g. http://localhost:6100.</summary>
        public string? ApiUrl { get; set; }

        /// <summary>Merchant id sent as X-Merchant-Id.</summary>
        public string? MerchantId { get; set; }

        /// <summary>Server-side merchant API key sent as X-Merchant-Key.</summary>
        public string? MerchantKey { get; set; }

        /// <summary>HMAC-SHA256 secret YOUPI signs webhooks with.</summary>
        public string? WebhookSecret { get; set; }

        /// <summary>Webhooks older than this (by X-Gateway-Timestamp) are refused. YOUPI retries for up to 1 hour.</summary>
        public int WebhookMaxAgeMinutes { get; set; } = 90;

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(ApiUrl) &&
            !string.IsNullOrWhiteSpace(MerchantId) &&
            !string.IsNullOrWhiteSpace(MerchantKey) &&
            !string.IsNullOrWhiteSpace(WebhookSecret);
    }
}
