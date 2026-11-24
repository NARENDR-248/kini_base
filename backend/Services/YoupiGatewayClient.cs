using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services
{
    public record YoupiPaymentSession(string PaymentId, string CheckoutUrl, string Status);

    public interface IYoupiGatewayClient
    {
        bool IsConfigured { get; }

        /// <summary>
        /// True when YOUPI would start a UPI payment right now (configured, reachable,
        /// and a bank observer is reporting). Cached briefly; false on any doubt.
        /// </summary>
        Task<bool> IsAcceptingPaymentsAsync(CancellationToken ct = default);

        /// <summary>
        /// Creates (or, for the same orderId, returns the existing) YOUPI payment session.
        /// </summary>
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

        public bool IsConfigured => _options.IsConfigured;

        // Shared across requests (the typed client itself is short-lived).
        private static readonly TimeSpan AvailabilityCacheFor = TimeSpan.FromSeconds(30);
        private static readonly object AvailabilityLock = new();
        private static (DateTime CheckedAtUtc, bool Available)? _availability;

        public async Task<bool> IsAcceptingPaymentsAsync(CancellationToken ct = default)
        {
            if (!IsConfigured) return false;

            lock (AvailabilityLock)
            {
                if (_availability is { } cached && DateTime.UtcNow - cached.CheckedAtUtc < AvailabilityCacheFor)
                    return cached.Available;
            }

            var available = false;
            try
            {
                // YOUPI's own rule for new UPI sessions: a fresh SMS observer heartbeat,
                // and not a simulated ("false narrative") health state.
                var url = _options.ApiUrl!.TrimEnd('/') + "/api/v1/checkout/server-health?merchantId=" + Uri.EscapeDataString(_options.MerchantId!);
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(5));
                using var response = await _http.GetAsync(url, cts.Token);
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
                _logger.LogInformation(ex, "YOUPI health check failed; online UPI hidden");
            }

            lock (AvailabilityLock) _availability = (DateTime.UtcNow, available);
            return available;
        }

        public async Task<YoupiPaymentSession> CreatePaymentAsync(
            string orderId, decimal amount, string? returnUrl, string description,
            object customer, IDictionary<string, string> metadata, CancellationToken ct = default)
        {
            if (!IsConfigured)
                throw new EnrollmentWorkflowException(503, "YOUPI_NOT_CONFIGURED", "Online UPI payment is not available right now. Please pay using the QR code.");

            using var request = new HttpRequestMessage(HttpMethod.Post, _options.ApiUrl!.TrimEnd('/') + "/api/v1/payments")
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
            request.Headers.Add("X-Merchant-Id", _options.MerchantId);
            request.Headers.Add("X-Merchant-Key", _options.MerchantKey);
            request.Headers.Add("Idempotency-Key", "kini-" + orderId);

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
                        lock (AvailabilityLock) _availability = (DateTime.UtcNow, false);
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
    }
}
