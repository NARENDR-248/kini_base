using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services
{
    public class OrganizationYoupiMerchantDto
    {
        public int OrganizationId { get; set; }
        public bool Linked { get; set; }
        public bool IsEnabled { get; set; }
        public string? MerchantId { get; set; }
        /// <summary>UPI ID YOUPI reported for the merchant when it was linked.</summary>
        public string? VerifiedUpiId { get; set; }
        /// <summary>The institute's own UPI ID (Payment Settings).</summary>
        public string? InstituteUpiId { get; set; }
        public bool UpiMatches { get; set; }
        /// <summary>Path to set as this merchant's webhook URL in YOUPI (append to the backend's public URL).</summary>
        public string? WebhookPath { get; set; }
        public DateTime? LinkedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class LinkOrganizationYoupiMerchantDto
    {
        public string? MerchantId { get; set; }
        public string? MerchantKey { get; set; }
        public string? WebhookSecret { get; set; }
    }

    /// <summary>The merchant a student-fee payment of one organization must use (server-side only).</summary>
    public sealed record ResolvedYoupiMerchant(int OrganizationId, YoupiMerchantCredentials Credentials, string ExpectedUpiId, bool IsLegacy);

    public interface IOrganizationYoupiMerchantResolver
    {
        /// <summary>
        /// The institute's own enabled YOUPI merchant, or the legacy single merchant when
        /// Youpi:OrganizationId names this institute; otherwise null (no online UPI for it).
        /// </summary>
        Task<ResolvedYoupiMerchant?> ResolveAsync(int organizationId, CancellationToken ct = default);

        /// <summary>Organization id and webhook secret for a webhook route key (enabled links only).</summary>
        Task<(int OrganizationId, string WebhookSecret)?> ResolveWebhookAsync(string routeKey, CancellationToken ct = default);
    }

    /// <summary>
    /// Links each institute to its OWN YOUPI merchant for student course fees (Super Admin).
    /// A link is accepted only when YOUPI, asked with that merchant's own key, reports that it
    /// collects into the institute's own UPI ID. Keys and secrets are encrypted and never returned.
    /// </summary>
    public class OrganizationYoupiMerchantService : IOrganizationYoupiMerchantResolver
    {
        public const string WebhookRoutePrefix = "/api/v1/webhooks/youpi/org/";

        private readonly ApplicationDbContext _db;
        private readonly IPlatformSecretProtector _protector;
        private readonly IYoupiGatewayClient _youpi;
        private readonly IPlatformAuditLogger _audit;
        private readonly YoupiOptions _options;
        private readonly TimeProvider _clock;

        public OrganizationYoupiMerchantService(ApplicationDbContext db, IPlatformSecretProtector protector, IYoupiGatewayClient youpi,
            IPlatformAuditLogger audit, IOptions<YoupiOptions> options, TimeProvider? clock = null)
        {
            _db = db;
            _protector = protector;
            _youpi = youpi;
            _audit = audit;
            _options = options.Value;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        public static bool SameUpi(string? a, string? b) =>
            !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) &&
            string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

        private async Task<string?> InstituteUpiAsync(int organizationId, CancellationToken ct) =>
            await _db.OrganizationPaymentSettings.AsNoTracking()
                .Where(s => s.OrganizationId == organizationId && s.IsActive)
                .Select(s => s.UpiId).FirstOrDefaultAsync(ct);

        public async Task<OrganizationYoupiMerchantDto> GetAsync(int organizationId, CancellationToken ct = default)
        {
            if (!await _db.Organizations.AnyAsync(o => o.OrganizationId == organizationId, ct)) throw BillingException.NotFound("Organization");
            var link = await _db.OrganizationYoupiMerchants.AsNoTracking().FirstOrDefaultAsync(x => x.OrganizationId == organizationId, ct);
            var upi = await InstituteUpiAsync(organizationId, ct);
            return new OrganizationYoupiMerchantDto
            {
                OrganizationId = organizationId,
                Linked = link != null,
                IsEnabled = link?.IsEnabled ?? false,
                MerchantId = link?.MerchantId,
                VerifiedUpiId = link?.VerifiedUpiId,
                InstituteUpiId = upi,
                UpiMatches = link != null && SameUpi(link.VerifiedUpiId, upi),
                WebhookPath = link == null ? null : WebhookRoutePrefix + link.RouteKey,
                LinkedAt = link?.LinkedAt,
                UpdatedAt = link?.UpdatedAt,
            };
        }

        public async Task<OrganizationYoupiMerchantDto> LinkAsync(int organizationId, LinkOrganizationYoupiMerchantDto dto, int superAdminId, CancellationToken ct = default)
        {
            var organization = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("Organization");
            if (!_youpi.HasApiUrl)
                throw new BillingException(409, "YOUPI_NOT_CONFIGURED", "The YOUPI gateway URL (Youpi:ApiUrl) is not configured on this server.");

            var merchantId = (dto.MerchantId ?? string.Empty).Trim();
            var key = (dto.MerchantKey ?? string.Empty).Trim();
            var secret = (dto.WebhookSecret ?? string.Empty).Trim();
            var errors = new Dictionary<string, string>();
            if (merchantId.Length is < 3 or > 64) errors["merchantId"] = "Enter the YOUPI merchant id.";
            if (key.Length is < 16 or > 200) errors["merchantKey"] = "Enter the merchant's API key from YOUPI.";
            if (secret.Length is < 16 or > 200) errors["webhookSecret"] = "Enter the merchant's webhook secret from YOUPI.";
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            var instituteUpi = await InstituteUpiAsync(organizationId, ct);
            if (string.IsNullOrWhiteSpace(instituteUpi))
                throw new BillingException(409, "INSTITUTE_UPI_MISSING", "This institute has no active UPI ID in its Payment Settings. It must add its own UPI ID first.");

            if (await _db.OrganizationYoupiMerchants.AnyAsync(x => x.MerchantId == merchantId && x.OrganizationId != organizationId, ct))
                throw new BillingException(409, "MERCHANT_ALREADY_LINKED", "This YOUPI merchant is already linked to another institute. Each institute needs its own merchant.", new() { ["merchantId"] = "Already linked to another institute." });
            if (string.Equals(merchantId, _options.Platform.MerchantId, StringComparison.OrdinalIgnoreCase))
                throw new BillingException(409, "MERCHANT_IS_PLATFORM", "This is Kini EduHub's own subscription merchant. Institutes need their own merchant.", new() { ["merchantId"] = "Kini EduHub's own merchant." });

            // Ask YOUPI, with this merchant's own key, where its payments go.
            YoupiReceivingAccount? account;
            try
            {
                account = await _youpi.GetReceivingAccountAsync(new YoupiMerchantCredentials(merchantId, key), ct);
            }
            catch (EnrollmentWorkflowException ex)
            {
                throw new BillingException(ex.StatusCode, ex.Code, ex.Message,
                    ex.Code == "YOUPI_INVALID_CREDENTIALS" ? new() { ["merchantKey"] = "YOUPI did not accept this merchant id and key." } : null);
            }
            if (account == null || string.IsNullOrWhiteSpace(account.UpiId))
                throw new BillingException(409, "YOUPI_NO_RECEIVING_ACCOUNT", "This YOUPI merchant has no active receiving UPI ID. Add the institute's UPI ID to it in YOUPI first.");
            if (!SameUpi(account.UpiId, instituteUpi))
                throw new BillingException(409, "YOUPI_UPI_MISMATCH",
                    $"This YOUPI merchant collects into {account.UpiId}, but the institute's UPI ID is {instituteUpi}. Students' money must go to the institute's own account.");

            var now = Now;
            var link = await _db.OrganizationYoupiMerchants.FirstOrDefaultAsync(x => x.OrganizationId == organizationId, ct);
            var created = link == null;
            if (link == null)
            {
                link = new OrganizationYoupiMerchant
                {
                    OrganizationId = organizationId,
                    RouteKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(),
                    LinkedAt = now,
                };
                _db.OrganizationYoupiMerchants.Add(link);
            }
            link.MerchantId = merchantId;
            link.MerchantKeyProtected = _protector.Protect(key);
            link.WebhookSecretProtected = _protector.Protect(secret);
            link.VerifiedUpiId = account.UpiId.Trim();
            link.IsEnabled = true;
            link.LinkedBy = superAdminId;
            link.UpdatedAt = now;
            link.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            _audit.Add(created ? "Organization.YoupiMerchantLinked" : "Organization.YoupiMerchantUpdated", superAdminId, null,
                $"{organization.OrganizationName}: YOUPI merchant {merchantId} collecting into {account.UpiId}",
                "Organization", organizationId.ToString());
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                throw new BillingException(409, "MERCHANT_ALREADY_LINKED", "This merchant or institute was linked by someone else just now. Reload and try again.");
            }
            return await GetAsync(organizationId, ct);
        }

        public async Task<OrganizationYoupiMerchantDto> SetEnabledAsync(int organizationId, bool enabled, int superAdminId, CancellationToken ct = default)
        {
            var link = await _db.OrganizationYoupiMerchants.Include(x => x.Organization).FirstOrDefaultAsync(x => x.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("YOUPI merchant link");
            if (link.IsEnabled != enabled)
            {
                link.IsEnabled = enabled;
                link.UpdatedAt = Now;
                link.ConcurrencyStamp = Guid.NewGuid().ToString("N");
                _audit.Add(enabled ? "Organization.YoupiMerchantEnabled" : "Organization.YoupiMerchantDisabled", superAdminId, null,
                    $"{link.Organization?.OrganizationName}: YOUPI merchant {link.MerchantId}", "Organization", organizationId.ToString());
                await _db.SaveChangesAsync(ct);
            }
            return await GetAsync(organizationId, ct);
        }

        public async Task<ResolvedYoupiMerchant?> ResolveAsync(int organizationId, CancellationToken ct = default)
        {
            var link = await _db.OrganizationYoupiMerchants.AsNoTracking()
                .FirstOrDefaultAsync(x => x.OrganizationId == organizationId && x.IsEnabled, ct);
            if (link != null)
            {
                var key = _protector.Unprotect(link.MerchantKeyProtected);
                if (string.IsNullOrEmpty(key)) return null;
                return new ResolvedYoupiMerchant(organizationId, new YoupiMerchantCredentials(link.MerchantId, key), link.VerifiedUpiId, IsLegacy: false);
            }

            // Legacy single student merchant: only for the one institute it was set up for.
            if (_youpi.IsConfigured && _options.OrganizationId == organizationId && link == null &&
                !await _db.OrganizationYoupiMerchants.AnyAsync(x => x.OrganizationId == organizationId, ct))
            {
                var upi = await InstituteUpiAsync(organizationId, ct);
                return new ResolvedYoupiMerchant(organizationId, new YoupiMerchantCredentials(_options.MerchantId!, _options.MerchantKey!), upi ?? string.Empty, IsLegacy: true);
            }
            return null;
        }

        public async Task<(int OrganizationId, string WebhookSecret)?> ResolveWebhookAsync(string routeKey, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(routeKey) || routeKey.Length > 64) return null;
            var link = await _db.OrganizationYoupiMerchants.AsNoTracking()
                .FirstOrDefaultAsync(x => x.RouteKey == routeKey && x.IsEnabled, ct);
            var secret = link == null ? null : _protector.Unprotect(link.WebhookSecretProtected);
            return link == null || string.IsNullOrEmpty(secret) ? null : (link.OrganizationId, secret);
        }
    }
}
