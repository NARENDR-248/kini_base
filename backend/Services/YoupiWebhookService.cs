using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services
{
    public enum YoupiWebhookResult
    {
        /// <summary>Signature invalid, stale or malformed: answer 401/400, YOUPI must not treat it as delivered.</summary>
        Rejected,
        /// <summary>Authentic; recorded, or deliberately ignored (wrong event, duplicate, unknown order).</summary>
        Accepted
    }

    public interface IYoupiWebhookService
    {
        /// <summary>Legacy single student merchant (Youpi:WebhookSecret), only for Youpi:OrganizationId.</summary>
        Task<YoupiWebhookResult> HandleAsync(string rawBody, string? signature, string? signatureV2, string? timestamp, CancellationToken ct = default);

        /// <summary>An institute's own merchant, identified by its webhook route key and verified with its own secret.</summary>
        Task<YoupiWebhookResult> HandleOrganizationAsync(string routeKey, string rawBody, string? signature, string? signatureV2, string? timestamp, CancellationToken ct = default)
            => Task.FromResult(YoupiWebhookResult.Rejected);
    }

    /// <summary>
    /// Records a YOUPI-detected UPI payment as a payment proof waiting for the
    /// organization's verification. A detection never verifies a payment or
    /// approves an enrollment: YOUPI's own docs say an observed bank alert is
    /// not proof of settlement.
    /// </summary>
    public class YoupiWebhookService : IYoupiWebhookService
    {
        public const string PaymentMethod = "YOUPI";
        public const string Actor = "YOUPI";

        private static readonly HashSet<string> DetectionEvents = new(StringComparer.Ordinal) { "OBSERVED_SUCCESS", "RECONCILED" };

        private readonly ApplicationDbContext _context;
        private readonly INotificationService _notificationService;
        private readonly YoupiOptions _options;
        private readonly ILogger<YoupiWebhookService> _logger;
        private readonly IOrganizationYoupiMerchantResolver? _merchants;

        public YoupiWebhookService(
            ApplicationDbContext context,
            INotificationService notificationService,
            IOptions<YoupiOptions> options,
            ILogger<YoupiWebhookService> logger,
            IOrganizationYoupiMerchantResolver? merchants = null)
        {
            _context = context;
            _notificationService = notificationService;
            _options = options.Value;
            _logger = logger;
            _merchants = merchants;
        }

        public async Task<YoupiWebhookResult> HandleAsync(
            string rawBody, string? signature, string? signatureV2, string? timestamp, CancellationToken ct = default)
        {
            var evt = Authenticate(_options.WebhookSecret, _options.WebhookMaxAgeMinutes, rawBody, signature, signatureV2, timestamp, _logger);
            if (evt == null) return YoupiWebhookResult.Rejected;

            // The legacy merchant collects into ONE institute's account; never record for another.
            if (_options.OrganizationId is not int organizationId)
            {
                _logger.LogWarning("YOUPI legacy webhook {Event} for order {OrderId} ignored: Youpi:OrganizationId is not set", evt.Event, evt.OrderId);
                return YoupiWebhookResult.Accepted;
            }
            return await RecordAsync(evt, organizationId, ct);
        }

        public async Task<YoupiWebhookResult> HandleOrganizationAsync(
            string routeKey, string rawBody, string? signature, string? signatureV2, string? timestamp, CancellationToken ct = default)
        {
            var target = _merchants == null ? null : await _merchants.ResolveWebhookAsync(routeKey, ct);
            if (target == null)
            {
                _logger.LogWarning("YOUPI webhook for an unknown or disabled institute route rejected");
                return YoupiWebhookResult.Rejected;
            }
            var evt = Authenticate(target.Value.WebhookSecret, _options.WebhookMaxAgeMinutes, rawBody, signature, signatureV2, timestamp, _logger);
            if (evt == null) return YoupiWebhookResult.Rejected;
            return await RecordAsync(evt, target.Value.OrganizationId, ct);
        }

        /// <summary>Records a verified detection for an enrollment of THIS organization only.</summary>
        private async Task<YoupiWebhookResult> RecordAsync(YoupiWebhookEvent evt, int organizationId, CancellationToken ct)
        {
            if (!IsUpiDetection(evt))
            {
                _logger.LogInformation("YOUPI webhook {Event} ({Method}) for order {OrderId} ignored", evt.Event, evt.Method, evt.OrderId);
                return YoupiWebhookResult.Accepted;
            }

            var utr = new string((evt.Utr ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
            if (utr.Length is < 12 or > 30 || string.IsNullOrEmpty(evt.OrderId))
            {
                _logger.LogWarning("YOUPI {Event} for order {OrderId} has no usable UTR; ignored", evt.Event, evt.OrderId);
                return YoupiWebhookResult.Accepted;
            }

            var application = await _context.CourseEnrollments
                .Include(a => a.Course)
                .Include(a => a.Payments)
                .FirstOrDefaultAsync(a => a.EnrollmentNumber == evt.OrderId && a.OrganizationId == organizationId, ct);

            if (application == null)
            {
                // Unknown, or an enrollment of another institute: this merchant's money is not theirs.
                _logger.LogWarning("YOUPI {Event} for order {OrderId} not found for organization {OrganizationId}; ignored", evt.Event, evt.OrderId, organizationId);
                return YoupiWebhookResult.Accepted;
            }

            // Already recorded (this or an earlier delivery, or the student typed the same UTR).
            var existing = application.Payments.FirstOrDefault(p => p.UtrNumber == utr);
            if (existing != null)
            {
                if (evt.Event == "RECONCILED" && existing.Status == EnrollmentPaymentStatus.PendingVerification)
                {
                    EnrollmentWorkflow.Transition(_context, application, "YoupiReconciled", Actor,
                        reason: $"Bank statement line matched UTR {utr}.");
                    await _context.SaveChangesAsync(ct);
                }
                return YoupiWebhookResult.Accepted;
            }

            if (evt.AmountPaise != decimal.ToInt64(decimal.Round(application.FeeAmount * 100m)))
            {
                _logger.LogWarning("YOUPI {Event} for {OrderId}: amount {Paise} paise does not match fee {Fee}; ignored",
                    evt.Event, evt.OrderId, evt.AmountPaise, application.FeeAmount);
                return YoupiWebhookResult.Accepted;
            }

            if (application.EnrollmentStatus != EnrollmentApplicationStatus.PendingPayment ||
                application.PaymentStatus is EnrollmentPaymentStatus.PendingVerification or EnrollmentPaymentStatus.Verified)
            {
                _logger.LogWarning("YOUPI {Event} for {OrderId} arrived while the enrollment is {Enrollment}/{Payment}; not recorded",
                    evt.Event, evt.OrderId, application.EnrollmentStatus, application.PaymentStatus);
                return YoupiWebhookResult.Accepted;
            }

            if (await _context.CoursePayments.AsNoTracking().AnyAsync(p => p.UtrNumber == utr, ct) ||
                await _context.SubscriptionPayments.AsNoTracking().AnyAsync(p => p.ActiveUtrKey == utr, ct))
            {
                _logger.LogWarning("YOUPI {Event} for {OrderId}: UTR already used by another enrollment; not recorded", evt.Event, evt.OrderId);
                return YoupiWebhookResult.Accepted;
            }

            var now = DateTime.UtcNow;
            application.Payments.Add(new CoursePayment
            {
                CourseEnrollment = application,
                Amount = application.FeeAmount,
                PaymentMethod = PaymentMethod,
                UtrNumber = utr,
                PaymentDate = (evt.CompletedAt ?? now).Date,
                ScreenshotStoragePath = string.Empty,
                Status = EnrollmentPaymentStatus.PendingVerification,
                SubmittedAt = now,
            });

            EnrollmentWorkflow.Transition(_context, application, "PaymentDetectedByYoupi", Actor,
                paymentStatus: EnrollmentPaymentStatus.PendingVerification,
                reason: evt.Event == "RECONCILED"
                    ? $"YOUPI matched a bank statement line (UTR {utr})."
                    : $"YOUPI observed a bank alert (UTR {utr}); not yet matched to a bank statement.");

            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (EnrollmentWorkflow.IsDuplicateKey(ex))
            {
                // A parallel delivery or proof saved the same UTR first.
                return YoupiWebhookResult.Accepted;
            }
            catch (DbUpdateConcurrencyException)
            {
                // The student submitted proof at the same moment; theirs stands.
                return YoupiWebhookResult.Accepted;
            }

            try
            {
                await _notificationService.CreateOrganizationNotificationAsync(
                    application.OrganizationId,
                    "UPI payment detected",
                    $"YOUPI detected a UPI payment from {application.FullName} for {application.Course.CourseName} " +
                    $"({application.EnrollmentNumber}, UTR {utr}). Verify it against your bank statement.",
                    NotificationType.PaymentPending,
                    application.CourseEnrollmentId,
                    ReferenceType.Payment);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Organization notification failed for enrollment {Id}", application.CourseEnrollmentId);
            }

            return YoupiWebhookResult.Accepted;
        }

        /// <summary>True for the events that report money seen on the receiving account.</summary>
        public static bool IsUpiDetection(YoupiWebhookEvent evt) =>
            DetectionEvents.Contains(evt.Event) && string.Equals(evt.Method, "UPI", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Verifies a delivery with one merchant's webhook secret (signature, optional timestamped
        /// signature, freshness) and parses it. Null when it must be refused.
        /// </summary>
        public static YoupiWebhookEvent? Authenticate(string? secret, int maxAgeMinutes, string rawBody,
            string? signature, string? signatureV2, string? timestamp, ILogger logger)
        {
            if (string.IsNullOrWhiteSpace(secret))
            {
                logger.LogWarning("YOUPI webhook received but its webhook secret is not configured");
                return null;
            }

            if (!SignatureMatches(secret, rawBody, signature))
            {
                logger.LogWarning("YOUPI webhook rejected: bad signature");
                return null;
            }

            // The timestamped signature, when sent, must also match, and the delivery must be recent.
            if (!string.IsNullOrEmpty(timestamp))
            {
                if (!string.IsNullOrEmpty(signatureV2) && !SignatureMatches(secret, timestamp + "." + rawBody, signatureV2))
                {
                    logger.LogWarning("YOUPI webhook rejected: bad timestamped signature");
                    return null;
                }
                if (!long.TryParse(timestamp, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms) ||
                    Math.Abs((DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds(ms)).TotalMinutes) > maxAgeMinutes)
                {
                    logger.LogWarning("YOUPI webhook rejected: timestamp outside the allowed window");
                    return null;
                }
            }

            try
            {
                return YoupiWebhookEvent.Parse(rawBody);
            }
            catch (JsonException)
            {
                logger.LogWarning("YOUPI webhook rejected: body is not JSON");
                return null;
            }
        }

        /// <summary>Constant-time check of "sha256=&lt;hex&gt;" against HMAC-SHA256(secret, payload).</summary>
        public static bool SignatureMatches(string secret, string payload, string? header)
        {
            if (string.IsNullOrWhiteSpace(header)) return false;
            var presented = header.Trim();
            if (presented.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase)) presented = presented[7..];

            byte[] presentedBytes;
            try { presentedBytes = Convert.FromHexString(presented); }
            catch (FormatException) { return false; }

            var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload));
            return CryptographicOperations.FixedTimeEquals(expected, presentedBytes);
        }

    }

    /// <summary>The fields Kini uses from a YOUPI webhook body.</summary>
    public sealed record YoupiWebhookEvent(string Event, string? Method, string? OrderId, string? Utr, long AmountPaise, DateTime? CompletedAt, string? PaymentId)
    {
            public static YoupiWebhookEvent Parse(string json)
            {
                using var doc = JsonDocument.Parse(json);
                var r = doc.RootElement;
                string? Str(string name) => r.TryGetProperty(name, out var v) ? v.ValueKind switch
                {
                    JsonValueKind.String => v.GetString(),
                    JsonValueKind.Number => v.GetRawText(),
                    _ => null
                } : null;

                long paise = 0;
                if (r.TryGetProperty("amountPaise", out var p))
                {
                    if (p.ValueKind == JsonValueKind.Number) p.TryGetInt64(out paise);
                    else if (p.ValueKind == JsonValueKind.String) long.TryParse(p.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out paise);
                }

                DateTime? completed = DateTime.TryParse(Str("completedAt"), CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var c) ? c : null;

                return new YoupiWebhookEvent(Str("event") ?? string.Empty, Str("method"), Str("orderId"), Str("utr"), paise, completed, Str("paymentId"));
            }
    }
}
