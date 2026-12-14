using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services
{
    public record YoupiPaymentSession(string PaymentId, string CheckoutUrl, string Status);

    /// <summary>One YOUPI merchant's server-side credentials (never sent to a browser).</summary>
    public record YoupiMerchantCredentials(string MerchantId, string MerchantKey);

    /// <summary>The UPI ID YOUPI collects into for a merchant.</summary>
    public record YoupiReceivingAccount(string UpiId, string PayeeName, bool Enabled);

    /// <summary>Which configured YOUPI merchant a payment goes to. Chosen by the server only.</summary>
    public enum YoupiMerchant
    {
        /// <summary>Legacy single student-fee merchant (Youpi:MerchantId), only for Youpi:OrganizationId.</summary>
        Student,
        /// <summary>Application Owner subscription fees (Youpi:Platform:MerchantId).</summary>
        Platform
    }

    public interface IYoupiGatewayClient
    {
        bool IsConfigured { get; }

        /// <summary>True when the Application Owner (subscription) merchant is configured.</summary>
        bool IsPlatformConfigured => false;

        /// <summary>True when the YOUPI API URL is set (needed for per-institute merchants).</summary>
        bool HasApiUrl => false;

        /// <summary>Availability of a configured merchant.</summary>
        Task<bool> IsAcceptingPaymentsAsync(YoupiMerchant merchant, CancellationToken ct = default) =>
            merchant == YoupiMerchant.Student ? IsAcceptingPaymentsAsync(ct) : Task.FromResult(false);

        /// <summary>Availability of any merchant by id (public health check; cached briefly).</summary>
        Task<bool> IsMerchantAcceptingPaymentsAsync(string merchantId, CancellationToken ct = default) => Task.FromResult(false);

        /// <summary>Creates (or returns the existing) session on a configured merchant.</summary>
        Task<YoupiPaymentSession> CreatePaymentAsync(
            YoupiMerchant merchant, string orderId, decimal amount, string? returnUrl, string description,
            object customer, IDictionary<string, string> metadata, CancellationToken ct = default) =>
            merchant == YoupiMerchant.Student
                ? CreatePaymentAsync(orderId, amount, returnUrl, description, customer, metadata, ct)
                : throw YoupiGatewayClient.NotConfigured();

        /// <summary>Creates (or returns the existing) session on an institute's own merchant.</summary>
        Task<YoupiPaymentSession> CreatePaymentAsync(
            YoupiMerchantCredentials merchant, string idempotencyKey, string orderId, decimal amount, string? returnUrl,
            string description, object customer, IDictionary<string, string> metadata, CancellationToken ct = default) =>
            throw YoupiGatewayClient.NotConfigured();

        /// <summary>
        /// The UPI ID a merchant collects into, read with that merchant's own key.
        /// Throws YOUPI_INVALID_CREDENTIALS (400) for a wrong id/key, YOUPI_UNAVAILABLE (503) when unreachable.
        /// </summary>
        Task<YoupiReceivingAccount?> GetReceivingAccountAsync(YoupiMerchantCredentials merchant, CancellationToken ct = default) =>
            throw YoupiGatewayClient.NotConfigured();

        /// <summary>
        /// True when YOUPI would start a UPI payment right now on the legacy student merchant
        /// (configured, reachable, and a bank observer is reporting). Cached briefly; false on any doubt.
        /// </summary>
        Task<bool> IsAcceptingPaymentsAsync(CancellationToken ct = default);

        /// <summary>Creates (or, for the same orderId, returns the existing) session on the legacy student merchant.</summary>
        Task<YoupiPaymentSession> CreatePaymentAsync(
            string orderId, decimal amount, string? returnUrl, string description,
            object customer, IDictionary<string, string> metadata, CancellationToken ct = default);
    }

    /// <summary>Server-to-server calls to the YOUPI payment API (needs the merchant key).</summary>
    public class YoupiGatewayClient : IYoupiGatewayClient
    {
        private readonly HttpClient _http;
        private readonly YoupiOptions _options;
        private readonly ILogger<YoupiGatewayClient> _logger;

        public YoupiGatewayClient(HttpClient http, IOptions<YoupiOptions> options, ILogger<YoupiGatewayClient> logger)
        {
            _http = http;
            _options = options.Value;
            _logger = logger;
        }

        internal static EnrollmentWorkflowException NotConfigured() =>
            new(503, "YOUPI_NOT_CONFIGURED", "Online UPI payment is not available right now. Please pay using the QR code.");

        public bool IsConfigured => _options.IsConfigured;
        public bool IsPlatformConfigured => _options.IsPlatformConfigured;
        public bool HasApiUrl => !string.IsNullOrWhiteSpace(_options.ApiUrl);

        private bool Configured(YoupiMerchant merchant) => merchant == YoupiMerchant.Platform ? IsPlatformConfigured : IsConfigured;

        private YoupiMerchantCredentials Credentials(YoupiMerchant merchant) => merchant == YoupiMerchant.Platform
            ? new(_options.Platform.MerchantId!, _options.Platform.MerchantKey!)
            : new(_options.MerchantId!, _options.MerchantKey!);

        private string Url(string path) => _options.ApiUrl!.TrimEnd('/') + path;

        // Shared across requests (the typed client itself is short-lived). One entry per merchant.
        private static readonly TimeSpan AvailabilityCacheFor = TimeSpan.FromSeconds(30);
        private static readonly object AvailabilityLock = new();
        private static readonly Dictionary<string, (DateTime CheckedAtUtc, bool Available)> _availability = new(StringComparer.Ordinal);

        private static void Remember(string merchantId, bool available)
        {
            lock (AvailabilityLock) _availability[merchantId] = (DateTime.UtcNow, available);
        }

        public Task<bool> IsAcceptingPaymentsAsync(CancellationToken ct = default) => IsAcceptingPaymentsAsync(YoupiMerchant.Student, ct);

        public Task<bool> IsAcceptingPaymentsAsync(YoupiMerchant merchant, CancellationToken ct = default) =>
            Configured(merchant) ? IsMerchantAcceptingPaymentsAsync(Credentials(merchant).MerchantId, ct) : Task.FromResult(false);

        public async Task<bool> IsMerchantAcceptingPaymentsAsync(string merchantId, CancellationToken ct = default)
        {
            if (!HasApiUrl || string.IsNullOrWhiteSpace(merchantId)) return false;

            lock (AvailabilityLock)
            {
                if (_availability.TryGetValue(merchantId, out var cached) && DateTime.UtcNow - cached.CheckedAtUtc < AvailabilityCacheFor)
                    return cached.Available;
            }

            var available = false;
            try
            {
                // YOUPI's own rule for new UPI sessions: a fresh observer heartbeat for THIS merchant's
                // account, and not a simulated ("false narrative") health state.
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(5));
                using var response = await _http.GetAsync(Url("/api/v1/checkout/server-health?merchantId=" + Uri.EscapeDataString(merchantId)), cts.Token);
                if (response.IsSuccessStatusCode)
                {
                    using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cts.Token));
                    var root = doc.RootElement;
                    available = root.TryGetProperty("smsHealthy", out var sms) && sms.ValueKind == JsonValueKind.True
                        && !(root.TryGetProperty("isFalseNarrative", out var fake) && fake.ValueKind == JsonValueKind.True);
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                _logger.LogInformation(ex, "YOUPI health check failed for merchant {MerchantId}; online UPI hidden", merchantId);
            }

            Remember(merchantId, available);
            return available;
        }

        public Task<YoupiPaymentSession> CreatePaymentAsync(
            string orderId, decimal amount, string? returnUrl, string description,
            object customer, IDictionary<string, string> metadata, CancellationToken ct = default) =>
            CreatePaymentAsync(YoupiMerchant.Student, orderId, amount, returnUrl, description, customer, metadata, ct);

        public Task<YoupiPaymentSession> CreatePaymentAsync(
            YoupiMerchant merchant, string orderId, decimal amount, string? returnUrl, string description,
            object customer, IDictionary<string, string> metadata, CancellationToken ct = default)
        {
            if (!Configured(merchant)) throw NotConfigured();
            return CreatePaymentAsync(Credentials(merchant), (merchant == YoupiMerchant.Platform ? "kini-sub-" : "kini-") + orderId,
                orderId, amount, returnUrl, description, customer, metadata, ct);
        }

        public async Task<YoupiPaymentSession> CreatePaymentAsync(
            YoupiMerchantCredentials merchant, string idempotencyKey, string orderId, decimal amount, string? returnUrl,
            string description, object customer, IDictionary<string, string> metadata, CancellationToken ct = default)
        {
            if (!HasApiUrl) throw NotConfigured();

            using var request = new HttpRequestMessage(HttpMethod.Post, Url("/api/v1/payments"))
            {
                Content = JsonContent.Create(new
                {
                    orderId,
                    amount = amount.ToString("0.00", CultureInfo.InvariantCulture),
                    currency = "INR",
                    description,
                    returnUrl,
                    customer,
                    metadata,
                })
            };
            request.Headers.Add("X-Merchant-Id", merchant.MerchantId);
            request.Headers.Add("X-Merchant-Key", merchant.MerchantKey);
            request.Headers.Add("Idempotency-Key", idempotencyKey);

            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                _logger.LogWarning(ex, "YOUPI gateway unreachable creating payment for {OrderId}", orderId);
                throw new EnrollmentWorkflowException(503, "YOUPI_UNAVAILABLE", "The online UPI payment service is not reachable. Please try again or pay using the QR code.");
            }

            using (response)
            {
                var text = await response.Content.ReadAsStringAsync(ct);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("YOUPI create payment for {OrderId} failed: {Status} {Body}", orderId, (int)response.StatusCode, text);
                    // 503 = YOUPI is up but not taking payments (e.g. no bank observer connected).
                    if (response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable)
                    {
                        Remember(merchant.MerchantId, false);
                        throw new EnrollmentWorkflowException(503, "YOUPI_UNAVAILABLE", "Online UPI payment is temporarily unavailable. Please pay using the QR code below.");
                    }
                    throw new EnrollmentWorkflowException(502, "YOUPI_PAYMENT_FAILED", "The online UPI payment could not be started. Please try again or pay using the QR code.");
                }

                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                string Read(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

                var checkoutUrl = Read("checkoutUrl");
                if (string.IsNullOrEmpty(checkoutUrl))
                    throw new EnrollmentWorkflowException(502, "YOUPI_PAYMENT_FAILED", "The online UPI payment could not be started. Please try again or pay using the QR code.");

                return new YoupiPaymentSession(Read("paymentId"), checkoutUrl, Read("status"));
            }
        }

        public async Task<YoupiReceivingAccount?> GetReceivingAccountAsync(YoupiMerchantCredentials merchant, CancellationToken ct = default)
        {
            if (!HasApiUrl) throw NotConfigured();
            using var request = new HttpRequestMessage(HttpMethod.Get, Url("/api/v1/merchant/receiving-account"));
            request.Headers.Add("X-Merchant-Id", merchant.MerchantId);
            request.Headers.Add("X-Merchant-Key", merchant.MerchantKey);

            HttpResponseMessage response;
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(8));
                response = await _http.SendAsync(request, cts.Token);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                _logger.LogWarning(ex, "YOUPI unreachable reading the receiving account of merchant {MerchantId}", merchant.MerchantId);
                throw new EnrollmentWorkflowException(503, "YOUPI_UNAVAILABLE", "The YOUPI gateway is not reachable. Try again later.");
            }

            using (response)
            {
                if (response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
                    throw new EnrollmentWorkflowException(400, "YOUPI_INVALID_CREDENTIALS", "YOUPI did not accept this merchant id and key.");
                if (!response.IsSuccessStatusCode)
                    throw new EnrollmentWorkflowException(502, "YOUPI_UNAVAILABLE", "YOUPI could not return this merchant's receiving account.");

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                if (!doc.RootElement.TryGetProperty("receivingAccount", out var acc) || acc.ValueKind != JsonValueKind.Object) return null;
                string Read(string name) => acc.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
                var enabled = !acc.TryGetProperty("isMerchantEnabled", out var e) || e.ValueKind != JsonValueKind.False;
                return new YoupiReceivingAccount(Read("upiId"), Read("payeeName"), enabled);
            }
        }
    }
}
