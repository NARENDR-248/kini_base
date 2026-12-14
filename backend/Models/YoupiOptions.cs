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

        /// <summary>
        /// The ONE institute the legacy single student merchant (MerchantId/MerchantKey/WebhookSecret)
        /// collects for. Unset = the legacy merchant is not used for any institute's checkout and its
        /// webhook records nothing. Other institutes use their own linked merchant (OrganizationYoupiMerchants).
        /// </summary>
        public int? OrganizationId { get; set; }

        /// <summary>Public base URL of this backend as YOUPI reaches it (for institute webhook URLs). Defaults to the request host.</summary>
        public string? WebhookBaseUrl { get; set; }

        /// <summary>Webhooks older than this (by X-Gateway-Timestamp) are refused. YOUPI retries for up to 1 hour.</summary>
        public int WebhookMaxAgeMinutes { get; set; } = 90;

        /// <summary>
        /// Student course fees merchant (the top-level MerchantId / MerchantKey / WebhookSecret).
        /// </summary>
        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(ApiUrl) &&
            !string.IsNullOrWhiteSpace(MerchantId) &&
            !string.IsNullOrWhiteSpace(MerchantKey) &&
            !string.IsNullOrWhiteSpace(WebhookSecret);

        /// <summary>
        /// Application Owner merchant, section "Youpi:Platform": receives subscription fees into the
        /// owner's own UPI account. A separate YOUPI merchant with its own key, webhook secret and
        /// webhook URL (/api/v1/webhooks/youpi/platform), never shared with an institute.
        /// </summary>
        public YoupiMerchantOptions Platform { get; set; } = new();

        public bool IsPlatformConfigured => !string.IsNullOrWhiteSpace(ApiUrl) && Platform.IsComplete;
    }

    /// <summary>One YOUPI merchant's server-side credentials.</summary>
    public class YoupiMerchantOptions
    {
        public string? MerchantId { get; set; }
        public string? MerchantKey { get; set; }
        public string? WebhookSecret { get; set; }

        public bool IsComplete =>
            !string.IsNullOrWhiteSpace(MerchantId) &&
            !string.IsNullOrWhiteSpace(MerchantKey) &&
            !string.IsNullOrWhiteSpace(WebhookSecret);
    }
}
