using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Billing
{
    public class SubscriptionYoupiCheckoutDto
    {
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "INR";
        public string PaymentId { get; set; } = string.Empty;
        public string CheckoutUrl { get; set; } = string.Empty;
    }

    /// <summary>What a YOUPI subscription detection did (for logs and tests).</summary>
    public enum YoupiDetectionOutcome
    {
        Recorded,
        AlreadyRecorded,
        ReconciledExisting,
        UnknownOrder,
        AmountMismatch,
        InvalidUtr,
        DuplicateUtr,
        OrderNotPayable
    }

    /// <summary>
    /// Online UPI for subscription fees through the Application Owner's own YOUPI merchant
    /// (Youpi:Platform). The gateway only reports a detected payment: it is recorded as a
    /// PendingVerification payment and Platform Finance still verifies it against the bank
    /// before the invoice is issued and the subscription changes.
    /// </summary>
    public partial class SubscriptionBillingService
    {
        private readonly IYoupiGatewayClient? _youpi;

        public bool IsYoupiConfigured => _youpi?.IsPlatformConfigured == true;

        /// <summary>True when the owner's YOUPI merchant would take a payment now (observer connected).</summary>
        public async Task<bool> IsYoupiAvailableAsync(CancellationToken ct = default) =>
            _youpi != null && _youpi.IsPlatformConfigured && await _youpi.IsAcceptingPaymentsAsync(YoupiMerchant.Platform, ct);

        /// <summary>
        /// Opens (or reuses) the YOUPI session for an organization's own payable order.
        /// The amount and order number come from the stored order, never from the client.
        /// </summary>
        public async Task<SubscriptionYoupiCheckoutDto> StartYoupiCheckoutAsync(int orderId, int organizationId, string returnPath, CancellationToken ct = default)
        {
            if (!IsYoupiConfigured)
                throw new BillingException(503, "YOUPI_NOT_CONFIGURED", "Online UPI payment is not available right now. Please pay using the QR code.");

            var order = await _db.SubscriptionOrders.Include(o => o.Organization)
                .FirstOrDefaultAsync(o => o.OrderId == orderId && o.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("Order");
            switch (order.Status)
            {
                case SubscriptionOrderStatus.PendingVerification:
                    throw new BillingException(409, "ALREADY_SUBMITTED", "A payment for this checkout is already waiting for verification.");
                case SubscriptionOrderStatus.Paid or SubscriptionOrderStatus.Completed:
                    throw new BillingException(409, "ALREADY_PAID", "This checkout is already paid.");
                case SubscriptionOrderStatus.Cancelled or SubscriptionOrderStatus.Expired:
                    throw new BillingException(409, "CHECKOUT_CLOSED", "This checkout is closed. Start a new one.");
            }
            if (order.TotalAmount <= 0)
                throw new BillingException(409, "NOTHING_TO_PAY", "There is nothing to pay for this checkout.");
            if (order.ExpiresAt <= Now)
                throw new BillingException(409, "CHECKOUT_EXPIRED", "This checkout has expired. Start a new one to see the current price.");

            var returnUrl = string.IsNullOrWhiteSpace(_frontend.FrontendBaseUrl)
                ? null
                : _frontend.FrontendBaseUrl.TrimEnd('/') + returnPath;

            YoupiPaymentSession session;
            try
            {
                session = await _youpi!.CreatePaymentAsync(
                    YoupiMerchant.Platform,
                    orderId: order.OrderNumber,
                    amount: order.TotalAmount,
                    returnUrl: returnUrl,
                    description: $"Kini EduHub {order.PlanName} ({order.BillingCycle}) {order.OrderNumber}",
                    customer: new { name = order.Organization!.OrganizationName, email = order.Organization.Email },
                    metadata: new Dictionary<string, string>
                    {
                        ["kind"] = "subscription",
                        ["orderId"] = order.OrderId.ToString(CultureInfo.InvariantCulture),
                        ["organizationId"] = order.OrganizationId.ToString(CultureInfo.InvariantCulture),
                    },
                    ct);
            }
            catch (EnrollmentWorkflowException ex)
            {
                throw new BillingException(ex.StatusCode, ex.Code, ex.Message);
            }

            return new SubscriptionYoupiCheckoutDto
            {
                OrderId = order.OrderId, OrderNumber = order.OrderNumber, Amount = order.TotalAmount,
                Currency = order.Currency, PaymentId = session.PaymentId, CheckoutUrl = session.CheckoutUrl,
            };
        }

        /// <summary>
        /// Records a payment YOUPI detected on the owner's account for a subscription order.
        /// Called only after the webhook signature (owner merchant secret) is verified.
        /// Never verifies, invoices or activates anything.
        /// </summary>
        public async Task<YoupiDetectionOutcome> RecordYoupiDetectionAsync(
            string orderNumber, string utrRaw, long amountPaise, DateTime? completedAt, string? gatewayPaymentId, bool reconciled,
            CancellationToken ct = default)
        {
            var utr = new string((utrRaw ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
            if (!UtrPattern.IsMatch(utr)) return YoupiDetectionOutcome.InvalidUtr;

            var order = await _db.SubscriptionOrders.Include(o => o.Organization)
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, ct);
            if (order == null) return YoupiDetectionOutcome.UnknownOrder;

            var existing = await _db.SubscriptionPayments.FirstOrDefaultAsync(p => p.OrderId == order.OrderId && p.Utr == utr, ct);
            if (existing != null)
            {
                if (reconciled && existing.Status == PlatformPaymentStatus.PendingVerification)
                {
                    _audit.Add("Payment.YoupiReconciled", null, "YOUPI",
                        $"{order.Organization!.OrganizationName}: {order.OrderNumber} bank statement line matched UTR …{utr[^4..]}",
                        "Organization", order.OrganizationId.ToString(), actorType: "System");
                    await _db.SaveChangesAsync(ct);
                    return YoupiDetectionOutcome.ReconciledExisting;
                }
                return YoupiDetectionOutcome.AlreadyRecorded;
            }

            if (amountPaise != decimal.ToInt64(decimal.Round(order.TotalAmount * 100m)))
            {
                _logger.LogWarning("YOUPI detection for {Order}: {Paise} paise does not match total {Total}; not recorded",
                    order.OrderNumber, amountPaise, order.TotalAmount);
                return YoupiDetectionOutcome.AmountMismatch;
            }

            if (await _db.SubscriptionPayments.AnyAsync(p => p.ActiveUtrKey == utr || (p.Utr == utr && p.Status == PlatformPaymentStatus.Verified), ct) ||
                await _db.CoursePayments.AnyAsync(p => p.UtrNumber == utr, ct))
            {
                _logger.LogWarning("YOUPI detection for {Order}: UTR already used; not recorded", order.OrderNumber);
                return YoupiDetectionOutcome.DuplicateUtr;
            }

            if (order.Status is not (SubscriptionOrderStatus.AwaitingPayment or SubscriptionOrderStatus.Rejected))
            {
                // Money arrived for a checkout that can't take it (closed, already paid or already waiting).
                // Nothing is recorded against the order; Finance is told so it can check the bank and refund.
                _logger.LogWarning("YOUPI detection for {Order} while it is {Status}; not recorded", order.OrderNumber, order.Status);
                _audit.Add("Payment.YoupiDetectedUnpayable", null, "YOUPI",
                    $"{order.Organization!.OrganizationName}: {order.OrderNumber} is {order.Status}; UPI payment UTR …{utr[^4..]} detected",
                    "Organization", order.OrganizationId.ToString(), actorType: "System");
                await _db.SaveChangesAsync(ct);
                await PublishStaffAsync(NotificationType.SubscriptionPaymentSubmitted, $"Check a UPI payment: {order.Organization.OrganizationName}",
                    $"YOUPI detected {Money(order.TotalAmount, order.Currency)} for {order.OrderNumber}, which is {order.Status}. Check the bank and refund if needed.",
                    "/super-admin/payments", ReferenceType.SubscriptionPayment, order.OrderId, $"order:{order.OrderId}:youpi-unpayable:{utr}",
                    TalentSphereAPI.Services.Access.PlatformPermissionCodes.PaymentsVerify, ct);
                return YoupiDetectionOutcome.OrderNotPayable;
            }

            var now = Now;
            var payment = new SubscriptionPayment
            {
                OrderId = order.OrderId, OrganizationId = order.OrganizationId, Utr = utr, Amount = order.TotalAmount,
                PaidOn = (completedAt ?? now).Date, ProofPath = string.Empty, ProofContentType = string.Empty, ProofSizeBytes = 0, ProofSha256 = string.Empty,
                Source = SubscriptionPaymentSource.Youpi, GatewayPaymentId = Truncate(gatewayPaymentId, 64),
                Status = PlatformPaymentStatus.PendingVerification, SubmittedAt = now, UpdatedAt = now, ActiveUtrKey = utr,
            };
            await AddPendingPaymentAsync(order, payment, now, ct);
            _audit.Add("Payment.DetectedByYoupi", null, "YOUPI",
                $"{order.Organization!.OrganizationName}: {order.OrderNumber} {order.TotalAmount:0.00} {order.Currency} UTR …{utr[^4..]} " +
                (reconciled ? "(bank statement line matched)" : "(bank alert observed, not yet matched to a statement)"),
                "Organization", order.OrganizationId.ToString(), actorType: "System");

            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // A parallel delivery or an uploaded proof saved the same UTR or changed the order first.
                return YoupiDetectionOutcome.AlreadyRecorded;
            }

            await PublishStaffAsync(NotificationType.SubscriptionPaymentSubmitted, $"Payment to verify: {order.Organization.OrganizationName}",
                $"{order.OrderNumber} · {order.PlanName} · {Money(order.TotalAmount, order.Currency)} · detected by YOUPI", "/super-admin/payments",
                ReferenceType.SubscriptionPayment, payment.PaymentId, $"payment:{payment.PaymentId}:submitted",
                TalentSphereAPI.Services.Access.PlatformPermissionCodes.PaymentsVerify, ct);
            return YoupiDetectionOutcome.Recorded;
        }

        private static string? Truncate(string? value, int max) =>
            string.IsNullOrEmpty(value) ? null : value.Length <= max ? value : value[..max];
    }
}
