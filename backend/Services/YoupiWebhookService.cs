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
        Task<YoupiWebhookResult> HandleAsync(string rawBody, string? signature, string? signatureV2, string? timestamp, CancellationToken ct = default);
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

        public YoupiWebhookService(
            ApplicationDbContext context,
            INotificationService notificationService,
            IOptions<YoupiOptions> options,
            ILogger<YoupiWebhookService> logger)
        {
            _context = context;
            _notificationService = notificationService;
            _options = options.Value;
            _logger = logger;
        }

        public async Task<YoupiWebhookResult> HandleAsync(
            string rawBody, string? signature, string? signatureV2, string? timestamp, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
            {
                _logger.LogWarning("YOUPI webhook received but Youpi:WebhookSecret is not configured");
                return YoupiWebhookResult.Rejected;
            }

            if (!SignatureMatches(_options.WebhookSecret, rawBody, signature))
            {
                _logger.LogWarning("YOUPI webhook rejected: bad signature");
                return YoupiWebhookResult.Rejected;
            }

            // The timestamped signature, when sent, must also match, and the delivery must be recent.
            if (!string.IsNullOrEmpty(timestamp))
            {
                if (!string.IsNullOrEmpty(signatureV2) && !SignatureMatches(_options.WebhookSecret, timestamp + "." + rawBody, signatureV2))
                {
                    _logger.LogWarning("YOUPI webhook rejected: bad timestamped signature");
                    return YoupiWebhookResult.Rejected;
                }
                if (!long.TryParse(timestamp, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms) ||
                    Math.Abs((DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds(ms)).TotalMinutes) > _options.WebhookMaxAgeMinutes)
                {
                    _logger.LogWarning("YOUPI webhook rejected: timestamp outside the allowed window");
                    return YoupiWebhookResult.Rejected;
                }
            }

            YoupiEvent evt;
            try
            {
                evt = YoupiEvent.Parse(rawBody);
            }
            catch (JsonException)
            {
                _logger.LogWarning("YOUPI webhook rejected: body is not JSON");
                return YoupiWebhookResult.Rejected;
            }

            if (!DetectionEvents.Contains(evt.Event) || !string.Equals(evt.Method, "UPI", StringComparison.OrdinalIgnoreCase))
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
                .FirstOrDefaultAsync(a => a.EnrollmentNumber == evt.OrderId, ct);

            if (application == null)
            {
                _logger.LogWarning("YOUPI {Event} for unknown order {OrderId}; ignored", evt.Event, evt.OrderId);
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

            if (await _context.CoursePayments.AsNoTracking().AnyAsync(p => p.UtrNumber == utr, ct))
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

        private sealed record YoupiEvent(string Event, string? Method, string? OrderId, string? Utr, long AmountPaise, DateTime? CompletedAt)
        {
            public static YoupiEvent Parse(string json)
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

                return new YoupiEvent(Str("event") ?? string.Empty, Str("method"), Str("orderId"), Str("utr"), paise, completed);
            }
        }
    }
}
