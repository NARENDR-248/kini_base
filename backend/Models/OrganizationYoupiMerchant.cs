namespace TalentSphereAPI.Models
{
    /// <summary>
    /// An institute's own YOUPI merchant for student course fees: payments go to the institute's
    /// own UPI account, never to Kini EduHub's or another institute's. One per organization.
    /// The merchant key and webhook secret are stored encrypted and never returned by any API.
    /// </summary>
    public class OrganizationYoupiMerchant
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }

        /// <summary>YOUPI merchant id (X-Merchant-Id). Not secret.</summary>
        public string MerchantId { get; set; } = string.Empty;

        /// <summary>Encrypted YOUPI merchant API key (PlatformSecretProtector).</summary>
        public string MerchantKeyProtected { get; set; } = string.Empty;

        /// <summary>Encrypted HMAC secret YOUPI signs this merchant's webhooks with.</summary>
        public string WebhookSecretProtected { get; set; } = string.Empty;

        /// <summary>
        /// Random, unguessable path segment of this merchant's webhook URL
        /// (/api/v1/webhooks/youpi/org/{RouteKey}). YOUPI payloads don't name the merchant, so the
        /// URL picks the merchant and its secret; the signature still has to match.
        /// </summary>
        public string RouteKey { get; set; } = string.Empty;

        /// <summary>UPI ID YOUPI reported for this merchant when it was linked (must match the institute's UPI).</summary>
        public string VerifiedUpiId { get; set; } = string.Empty;

        public bool IsEnabled { get; set; } = true;
        public int? LinkedBy { get; set; }
        public DateTime LinkedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    }
}
