using System.Data;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Helpers;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Billing
{
    /// <summary>Who is acting: shown in history and the audit log.</summary>
    public sealed record BillingActor(string Type, int? Id, string? Email = null)
    {
        public static BillingActor SuperAdmin(int id) => new("SuperAdmin", id);
        public static BillingActor OrganizationAdmin(int organizationId) => new("OrganizationAdmin", organizationId);
        public static BillingActor Applicant(string? email) => new("Applicant", null, email);
        public static readonly BillingActor System = new("System", null);
    }

    public sealed record CheckoutCreated(SubscriptionOrder Order, string? AccessKey);

    /// <summary>Lets the organization lifecycle apply paid orders when an institute is approved (no circular dependency).</summary>
    public interface IOrganizationApprovalHook
    {
        Task OnOrganizationApprovedAsync(int organizationId, int superAdminId, CancellationToken ct = default);
    }

    public interface ISubscriptionBillingService : IOrganizationApprovalHook
    {
        // Checkout
        Task ValidatePublicSelectionAsync(int planId, BillingCycle cycle, CancellationToken ct = default);
        Task<CheckoutCreated> CreatePublicCheckoutAsync(int organizationId, int planId, BillingCycle cycle, string? applicantEmail, CancellationToken ct = default);
        Task<SubscriptionOrder> CreateOrderAsync(int organizationId, int planId, BillingCycle cycle, BillingActor actor, CancellationToken ct = default);
        Task<SubscriptionOrder> RenewAsync(int organizationId, BillingCycle cycle, BillingActor actor, CancellationToken ct = default);
        Task<DowngradeResultDto> ScheduleDowngradeAsync(int organizationId, int planId, BillingActor actor, CancellationToken ct = default);
        Task<SubscriptionOrder?> FindOrderByAccessKeyAsync(string? accessKey, CancellationToken ct = default);

        // Payment
        Task<SubscriptionPayment> SubmitPaymentAsync(int orderId, int organizationId, PaymentProofInput input, BillingActor actor, CancellationToken ct = default);
        Task<SubscriptionPayment> VerifyPaymentAsync(int paymentId, bool bankTransactionConfirmed, int superAdminId, CancellationToken ct = default);
        Task<SubscriptionPayment> RejectPaymentAsync(int paymentId, string reason, int superAdminId, CancellationToken ct = default);

        // Subscription administration
        Task<SubscriptionOrder> AssignAsync(int organizationId, int planId, BillingCycle cycle, int superAdminId, CancellationToken ct = default);
        Task CancelAsync(int subscriptionId, string reason, int superAdminId, CancellationToken ct = default);
        Task SuspendAsync(int subscriptionId, string reason, int superAdminId, CancellationToken ct = default);
        Task ReactivateAsync(int subscriptionId, int superAdminId, CancellationToken ct = default);
        Task ExtendTrialAsync(int subscriptionId, int days, int superAdminId, CancellationToken ct = default);
        Task CancelOrderAsync(int orderId, int organizationId, BillingActor actor, CancellationToken ct = default);
        Task<int> ApplyPaidOrdersAsync(int organizationId, BillingActor actor, CancellationToken ct = default);
    }

    public class PaymentProofInput
    {
        public string? Utr { get; set; }
        public decimal Amount { get; set; }
        public DateTime? PaidOn { get; set; }
        public IFormFile? Screenshot { get; set; }
    }

    public class DowngradeResultDto
    {
        public string PlanName { get; set; } = string.Empty;
        public DateTime? EffectiveAt { get; set; }
        public List<string> Warnings { get; set; } = new();
    }

    /// <summary>
    /// Kini EduHub subscription billing: checkout with a server price snapshot, proof of
    /// payment, verification (transactional and idempotent), activation/renewal, invoices.
    /// Policies (approved 2026-11-25): D1 upgrades immediate with unused days credited by
    /// value, downgrades at the next renewal; D2 late renewals start on verification;
    /// D3 expired (after grace) makes staff read-only.
    /// </summary>
    public partial class SubscriptionBillingService : ISubscriptionBillingService
    {
        public const string ProofCategory = "subscription-payments";
        private static readonly Regex UtrPattern = new("^[A-Z0-9]{12,30}$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _db;
        private readonly IPlatformAuditLogger _audit;
        private readonly IPrivateFileStorage _storage;
        private readonly IEmailService _email;
        private readonly INotificationService? _notifications;
        private readonly ISubscriptionInvoicePdf _pdf;
        private readonly IPlatformPaymentSettingsService _settings;
        private readonly ISubscriptionAccessCache? _accessCache;
        private readonly TalentSphereAPI.Services.Access.IEntitlementService? _entitlements;
        private readonly SubscriptionBillingOptions _options;
        private readonly PublicEnrollmentOptions _frontend;
        private readonly ILogger<SubscriptionBillingService> _logger;
        private readonly TimeProvider _clock;

        public SubscriptionBillingService(
            ApplicationDbContext db,
            IPlatformAuditLogger audit,
            IPrivateFileStorage storage,
            IEmailService email,
            ISubscriptionInvoicePdf pdf,
            IPlatformPaymentSettingsService settings,
            IOptions<SubscriptionBillingOptions> options,
            IOptions<PublicEnrollmentOptions> frontend,
            ILogger<SubscriptionBillingService> logger,
            INotificationService? notifications = null,
            ISubscriptionAccessCache? accessCache = null,
            TimeProvider? clock = null,
            TalentSphereAPI.Services.Access.IEntitlementService? entitlements = null,
            TalentSphereAPI.Services.Operations.IPlatformEventPublisher? events = null,
            IYoupiGatewayClient? youpi = null)
        {
            _events = events;
            _youpi = youpi;
            _db = db;
            _audit = audit;
            _storage = storage;
            _email = email;
            _pdf = pdf;
            _settings = settings;
            _options = options.Value;
            _frontend = frontend.Value;
            _logger = logger;
            _notifications = notifications;
            _accessCache = accessCache;
            _clock = clock ?? TimeProvider.System;
            _entitlements = entitlements;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        private readonly TalentSphereAPI.Services.Operations.IPlatformEventPublisher? _events;

        private Task PublishStaffAsync(NotificationType type, string title, string message, string link, ReferenceType refType, int refId, string key,
            string permission, CancellationToken ct) =>
            _events?.StaffAsync(new TalentSphereAPI.Services.Operations.PlatformEvent(type, title, message, link, refType, refId, key), permission, ct)
            ?? Task.CompletedTask;

        // =====================================================================
        // Checkout
        // =====================================================================

        public async Task ValidatePublicSelectionAsync(int planId, BillingCycle cycle, CancellationToken ct = default)
        {
            var plan = await ActivePlanAsync(planId, ct);
            if (cycle == BillingCycle.Trial && plan.TrialDays <= 0)
                throw BillingException.Invalid("billingCycle", "This plan has no free trial.");
            if (cycle != BillingCycle.Trial && BillingMath.Quote(plan, cycle, null).TotalAmount <= 0)
                throw BillingException.Invalid("planId", "This plan isn't available for purchase.");
            if (cycle != BillingCycle.Trial && await CheckoutDetailsMissingAsync(ct))
                throw new BillingException(503, "PAYMENTS_NOT_CONFIGURED", "Online subscription payments aren't available yet. Please choose the free trial or contact Kini EduHub.");
        }

        public async Task<CheckoutCreated> CreatePublicCheckoutAsync(int organizationId, int planId, BillingCycle cycle, string? applicantEmail, CancellationToken ct = default)
        {
            await ValidatePublicSelectionAsync(planId, cycle, ct);
            var key = SecureTokenHelper.GenerateToken();
            var order = await CreateOrderCoreAsync(organizationId, planId, cycle, cycle == BillingCycle.Trial ? SubscriptionOrderKind.Trial : SubscriptionOrderKind.New,
                BillingActor.Applicant(applicantEmail), SecureTokenHelper.Hash(key), ct);
            return new CheckoutCreated(order, key);
        }

        public async Task<SubscriptionOrder> CreateOrderAsync(int organizationId, int planId, BillingCycle cycle, BillingActor actor, CancellationToken ct = default)
        {
            if (cycle == BillingCycle.Trial)
                throw BillingException.Invalid("billingCycle", "Trials are started by Kini EduHub; choose Monthly or Annual.");
            var plan = await ActivePlanAsync(planId, ct);
            var current = await CurrentSubscriptionAsync(organizationId, tracked: false, ct);
            var kind = DecideKind(current, plan, await PlanAsync(current?.PlanId, ct));
            return await CreateOrderCoreAsync(organizationId, planId, cycle, kind, actor, null, ct);
        }

        public async Task<SubscriptionOrder> RenewAsync(int organizationId, BillingCycle cycle, BillingActor actor, CancellationToken ct = default)
        {
            var current = await CurrentSubscriptionAsync(organizationId, tracked: false, ct);
            var planId = current?.ScheduledPlanId ?? current?.PlanId
                ?? throw new BillingException(409, "NO_PLAN", "There is no plan to renew. Choose a plan first.");
            return await CreateOrderAsync(organizationId, planId, cycle, actor, ct);
        }

        private static SubscriptionOrderKind DecideKind(Subscription? current, SubscriptionPlan target, SubscriptionPlan? currentPlan)
        {
            if (current == null || current.PlanId == null || currentPlan == null || current.Status == SubscriptionStatus.Trial
                || current.Status is SubscriptionStatus.Cancelled or SubscriptionStatus.PendingPayment or SubscriptionStatus.PendingVerification)
                return SubscriptionOrderKind.New;
            if (target.PlanId == current.PlanId || target.PlanId == current.ScheduledPlanId)
                return SubscriptionOrderKind.Renewal;
            if (current.Status == SubscriptionStatus.Expired)
                return SubscriptionOrderKind.New;
            if (target.MonthlyPrice > currentPlan.MonthlyPrice)
                return SubscriptionOrderKind.Upgrade;
            throw new BillingException(409, "USE_DOWNGRADE",
                "Moving to a smaller plan takes effect at your next renewal. Use “Change plan at renewal” instead.");
        }

        private async Task<SubscriptionOrder> CreateOrderCoreAsync(int organizationId, int planId, BillingCycle cycle, SubscriptionOrderKind kind,
            BillingActor actor, string? accessKeyHash, CancellationToken ct)
        {
            var organization = await _db.Organizations.FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("Organization");
            if (organization.Status is OrganizationStatus.Archived or OrganizationStatus.Rejected)
                throw new BillingException(409, "ORGANIZATION_NOT_ELIGIBLE", "This organization can't buy a subscription in its current status.");

            var plan = await ActivePlanAsync(planId, ct);
            if (kind == SubscriptionOrderKind.Trial)
            {
                if (plan.TrialDays <= 0) throw BillingException.Invalid("billingCycle", "This plan has no free trial.");
                if (await _db.SubscriptionOrders.AnyAsync(o => o.OrganizationId == organizationId && o.Kind == SubscriptionOrderKind.Trial
                        && o.Status != SubscriptionOrderStatus.Cancelled, ct))
                    throw new BillingException(409, "TRIAL_USED", "This organization has already used its free trial.");
            }
            else if (await CheckoutDetailsMissingAsync(ct))
                throw new BillingException(503, "PAYMENTS_NOT_CONFIGURED", "Kini EduHub payment details aren't set up yet. Ask the platform administrator.");

            // One open checkout at a time: a submitted payment must be reviewed first; an unpaid one is replaced.
            var open = await _db.SubscriptionOrders.Where(o => o.OrganizationId == organizationId &&
                (o.Status == SubscriptionOrderStatus.AwaitingPayment || o.Status == SubscriptionOrderStatus.PendingVerification ||
                 o.Status == SubscriptionOrderStatus.Rejected || o.Status == SubscriptionOrderStatus.Paid)).ToListAsync(ct);
            if (open.Any(o => o.Status is SubscriptionOrderStatus.PendingVerification or SubscriptionOrderStatus.Paid))
                throw new BillingException(409, "PAYMENT_UNDER_REVIEW", "A payment for this organization is waiting for verification or approval. Please wait for it to be processed.");

            var settings = await _db.PlatformPaymentSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == PlatformPaymentSettingsService.SettingsId, ct);
            var quote = BillingMath.Quote(plan, cycle, settings);
            if (kind != SubscriptionOrderKind.Trial && quote.TotalAmount <= 0)
                throw BillingException.Invalid("planId", "This plan has no price for the chosen billing period.");

            var now = Now;
            await using var tx = await BeginAsync(ct);
            foreach (var stale in open)
            {
                stale.Status = SubscriptionOrderStatus.Cancelled;
                stale.UpdatedAt = now;
                stale.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            }

            var subscription = await CurrentSubscriptionAsync(organizationId, tracked: true, ct);
            var isNewSubscription = subscription == null;
            if (subscription == null)
            {
                subscription = new Subscription
                {
                    OrganizationId = organizationId, PlanId = plan.PlanId, PlanName = plan.Name, Price = 0, Currency = plan.Currency,
                    BillingCycle = cycle, StartDate = now, ExpiryDate = now, IsActive = false, CreatedAt = now, UpdatedAt = now,
                    Status = kind == SubscriptionOrderKind.Trial ? SubscriptionStatus.PendingVerification : SubscriptionStatus.PendingPayment,
                };
                _db.Subscriptions.Add(subscription);
                await _db.SaveChangesAsync(ct);
            }

            var order = new SubscriptionOrder
            {
                OrderNumber = $"SO-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
                OrganizationId = organizationId, SubscriptionId = subscription.SubscriptionId, PlanId = plan.PlanId, Kind = kind,
                BillingCycle = cycle, PeriodMonths = quote.PeriodMonths, PlanCode = plan.Code, PlanName = plan.Name,
                BaseAmount = quote.BaseAmount, DiscountAmount = quote.DiscountAmount, TaxLabel = quote.TaxLabel, TaxPercent = quote.TaxPercent,
                TaxAmount = quote.TaxAmount, TotalAmount = quote.TotalAmount, Currency = quote.Currency,
                CreditDays = kind == SubscriptionOrderKind.Trial ? plan.TrialDays : 0,
                // A trial has nothing to pay: it waits only for the organization's approval.
                Status = kind == SubscriptionOrderKind.Trial ? SubscriptionOrderStatus.Paid : SubscriptionOrderStatus.AwaitingPayment,
                ExpiresAt = now.AddDays(_options.CheckoutValidDays), AccessKeyHash = accessKeyHash,
                CreatedBySuperAdminId = actor.Type == "SuperAdmin" ? actor.Id : null, CreatedAt = now, UpdatedAt = now,
            };
            _db.SubscriptionOrders.Add(order);
            await _db.SaveChangesAsync(ct);   // the history row below records the order id
            AddHistory(subscription, isNewSubscription ? "Created" : "CheckoutStarted", null, subscription.Status, null, plan.PlanId, null, null, order, actor,
                $"{kind} · {plan.Name} · {cycle} · {quote.TotalAmount:0.00} {quote.Currency}");
            _audit.Add(kind == SubscriptionOrderKind.Trial ? "Subscription.TrialRequested" : "Subscription.CheckoutCreated", actor.Type == "SuperAdmin" ? actor.Id : null,
                actor.Email, $"{organization.OrganizationName}: {kind} {plan.Name} {cycle} {quote.TotalAmount:0.00} {quote.Currency}",
                "Organization", organizationId.ToString(), actorType: actor.Type);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return order;
        }

        public async Task<DowngradeResultDto> ScheduleDowngradeAsync(int organizationId, int planId, BillingActor actor, CancellationToken ct = default)
        {
            var subscription = await CurrentSubscriptionAsync(organizationId, tracked: true, ct)
                ?? throw new BillingException(409, "NO_PLAN", "This organization has no subscription to change.");
            var target = await ActivePlanAsync(planId, ct);
            var currentPlan = await PlanAsync(subscription.PlanId, ct);
            if (currentPlan == null || subscription.Status is not (SubscriptionStatus.Active or SubscriptionStatus.GracePeriod))
                throw new BillingException(409, "NOT_ACTIVE", "Only an active paid subscription can be moved to another plan at renewal.");
            if (target.PlanId == currentPlan.PlanId)
                throw BillingException.Invalid("planId", "This is already the current plan.");
            if (target.MonthlyPrice >= currentPlan.MonthlyPrice)
                throw new BillingException(409, "USE_UPGRADE", "That plan costs the same or more. Use Upgrade, which takes effect immediately.");

            var usage = await UsageAsync(organizationId, ct);
            var warnings = new List<string>();
            void Check(string what, int used, int? limit)
            {
                if (limit.HasValue && used > limit.Value)
                    warnings.Add($"{used} {what} in use; {target.Name} allows {limit.Value}. Nothing is deleted, but new {what} may be limited.");
            }
            Check("students", usage.Students, target.MaxStudents);
            Check("mentors", usage.Mentors, target.MaxMentors);
            Check("employees", usage.Employees, target.MaxEmployees);
            Check("branches", usage.Branches, target.MaxBranches);
            Check("courses", usage.Courses, target.MaxCourses);
            Check("batches", usage.Batches, target.MaxBatches);

            subscription.ScheduledPlanId = target.PlanId;
            subscription.ScheduledChangeAt = subscription.ExpiryDate;
            subscription.UpdatedAt = Now;
            subscription.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            AddHistory(subscription, "DowngradeScheduled", subscription.Status, subscription.Status, currentPlan.PlanId, target.PlanId,
                null, subscription.ExpiryDate, null, actor, warnings.Count > 0 ? string.Join(" ", warnings) : null);
            _audit.Add("Subscription.DowngradeScheduled", actor.Type == "SuperAdmin" ? actor.Id : null, null,
                $"{currentPlan.Name} → {target.Name} at {subscription.ExpiryDate:yyyy-MM-dd}", "Organization", organizationId.ToString(), actorType: actor.Type);
            await SaveAsync(ct);
            return new DowngradeResultDto { PlanName = target.Name, EffectiveAt = subscription.ExpiryDate, Warnings = warnings };
        }

        public async Task<SubscriptionOrder?> FindOrderByAccessKeyAsync(string? accessKey, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(accessKey) || accessKey.Length > 200) return null;
            var hash = SecureTokenHelper.Hash(accessKey.Trim());
            var order = await _db.SubscriptionOrders.Include(o => o.Organization)
                .FirstOrDefaultAsync(o => o.AccessKeyHash == hash, ct);
            // The key works for status and resubmission for a limited time only.
            if (order == null || order.CreatedAt.AddDays(_options.CheckoutKeyValidDays) <= Now) return null;
            return order;
        }

        public async Task CancelOrderAsync(int orderId, int organizationId, BillingActor actor, CancellationToken ct = default)
        {
            var order = await _db.SubscriptionOrders.FirstOrDefaultAsync(o => o.OrderId == orderId && o.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("Order");
            if (order.Status is not (SubscriptionOrderStatus.AwaitingPayment or SubscriptionOrderStatus.Rejected))
                throw new BillingException(409, "ORDER_NOT_CANCELLABLE", "Only an unpaid checkout can be cancelled.");
            order.Status = SubscriptionOrderStatus.Cancelled;
            order.UpdatedAt = Now;
            order.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            _audit.Add("Subscription.CheckoutCancelled", actor.Type == "SuperAdmin" ? actor.Id : null, null, order.OrderNumber,
                "Organization", organizationId.ToString(), actorType: actor.Type);
            await SaveAsync(ct);
        }

        // =====================================================================
        // Payment proof
        // =====================================================================

        public async Task<SubscriptionPayment> SubmitPaymentAsync(int orderId, int organizationId, PaymentProofInput input, BillingActor actor, CancellationToken ct = default)
        {
            var order = await _db.SubscriptionOrders.Include(o => o.Organization)
                .FirstOrDefaultAsync(o => o.OrderId == orderId && o.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("Order");
            var now = Now;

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
            if (order.ExpiresAt <= now)
            {
                order.Status = SubscriptionOrderStatus.Expired;
                order.UpdatedAt = now;
                await _db.SaveChangesAsync(ct);
                throw new BillingException(409, "CHECKOUT_EXPIRED", "This checkout has expired. Start a new one to see the current price.");
            }

            var errors = new Dictionary<string, string>();
            var utr = Regex.Replace(input.Utr ?? string.Empty, @"\s+", string.Empty).ToUpperInvariant();
            if (!UtrPattern.IsMatch(utr)) errors["utr"] = "Enter the 12–30 character UTR / UPI transaction ID (letters and digits only).";
            if (BillingMath.Money(input.Amount) != order.TotalAmount)
                errors["amount"] = $"The amount must be exactly {order.TotalAmount:0.00} {order.Currency}, the payable total.";
            var paidOn = input.PaidOn ?? now;
            if (paidOn > now.AddDays(1) || paidOn < order.CreatedAt.AddDays(-1))
                errors["paidOn"] = "Enter the date you made the payment.";
            if (input.Screenshot == null || input.Screenshot.Length == 0) errors["screenshot"] = "Upload the payment screenshot.";
            else if (input.Screenshot.Length > _options.MaxProofBytes) errors["screenshot"] = $"The screenshot must be {_options.MaxProofBytes / (1024 * 1024)} MB or smaller.";
            if (errors.Count > 0)
                throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            // A UTR identifies one bank transaction: it can't be reused here or for a student course fee.
            if (await _db.SubscriptionPayments.AnyAsync(p => p.ActiveUtrKey == utr, ct) ||
                await _db.CoursePayments.AnyAsync(p => p.UtrNumber == utr, ct))
                throw new BillingException(409, "DUPLICATE_UTR", "This UTR number has already been submitted.", new() { ["utr"] = "This UTR number has already been submitted." });

            var (image, error) = await _storage.SaveImageAsync(input.Screenshot!, ProofCategory, organizationId, _options.MaxProofBytes, ct);
            if (image == null) throw BillingException.Invalid("screenshot", error ?? "Only JPG, PNG or WebP images are allowed.");

            var payment = new SubscriptionPayment
            {
                OrderId = order.OrderId, OrganizationId = organizationId, Utr = utr, Amount = order.TotalAmount, PaidOn = paidOn,
                ProofPath = image.StoragePath, ProofContentType = image.ContentType, ProofSizeBytes = image.SizeBytes, ProofSha256 = image.Sha256,
                Status = PlatformPaymentStatus.PendingVerification, SubmittedAt = now, UpdatedAt = now, ActiveUtrKey = utr,
            };
            await AddPendingPaymentAsync(order, payment, now, ct);
            _audit.Add("Payment.Submitted", null, actor.Email, $"{order.Organization!.OrganizationName}: {order.OrderNumber} {order.TotalAmount:0.00} {order.Currency}",
                "Organization", organizationId.ToString(), actorType: actor.Type);

            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                _storage.TryDelete(image.StoragePath);
                if (ex is DbUpdateConcurrencyException)
                    throw new BillingException(409, "ALREADY_SUBMITTED", "This checkout was just updated. Reload to see its status.");
                throw new BillingException(409, "DUPLICATE_UTR", "This UTR number has already been submitted.", new() { ["utr"] = "This UTR number has already been submitted." });
            }
            await PublishStaffAsync(NotificationType.SubscriptionPaymentSubmitted, $"Payment to verify: {order.Organization!.OrganizationName}",
                $"{order.OrderNumber} · {order.PlanName} · {Money(order.TotalAmount, order.Currency)}", "/super-admin/payments",
                ReferenceType.SubscriptionPayment, payment.PaymentId, $"payment:{payment.PaymentId}:submitted", TalentSphereAPI.Services.Access.PlatformPermissionCodes.PaymentsVerify, ct);
            return payment;
        }

        /// <summary>
        /// Adds a payment waiting for Finance and moves the order (and a pending subscription) to
        /// PendingVerification. Shared by uploaded proofs and YOUPI detections. Does not save.
        /// </summary>
        private async Task AddPendingPaymentAsync(SubscriptionOrder order, SubscriptionPayment payment, DateTime now, CancellationToken ct)
        {
            order.Status = SubscriptionOrderStatus.PendingVerification;
            order.UpdatedAt = now;
            order.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            _db.SubscriptionPayments.Add(payment);

            var subscription = order.SubscriptionId == null ? null
                : await _db.Subscriptions.FirstOrDefaultAsync(s => s.SubscriptionId == order.SubscriptionId, ct);
            if (subscription?.Status == SubscriptionStatus.PendingPayment)
            {
                subscription.Status = SubscriptionStatus.PendingVerification;
                subscription.UpdatedAt = now;
                subscription.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            }
        }

        // =====================================================================
        // Verification
        // =====================================================================

        public async Task<SubscriptionPayment> VerifyPaymentAsync(int paymentId, bool bankTransactionConfirmed, int superAdminId, CancellationToken ct = default)
        {
            if (!bankTransactionConfirmed)
                throw new BillingException(400, "CONFIRMATION_REQUIRED",
                    "Confirm that the bank transaction matches the UTR and the payable amount before verifying.");

            var payment = await _db.SubscriptionPayments.Include(p => p.Order).ThenInclude(o => o!.Organization)
                .FirstOrDefaultAsync(p => p.PaymentId == paymentId, ct) ?? throw BillingException.NotFound("Payment");

            // Idempotent: repeated clicks after success change nothing.
            if (payment.Status == PlatformPaymentStatus.Verified) return payment;
            if (payment.Status != PlatformPaymentStatus.PendingVerification)
                throw new BillingException(409, "PAYMENT_NOT_PENDING", "This payment was already rejected.");

            var order = payment.Order!;
            if (order.OrganizationId != payment.OrganizationId)
                throw new BillingException(409, "OWNERSHIP_MISMATCH", "This payment does not belong to the order's organization.");
            if (payment.Amount != order.TotalAmount)
                throw new BillingException(409, "AMOUNT_MISMATCH", "The paid amount does not match the order total. Reject this payment instead.");
            if (order.Status != SubscriptionOrderStatus.PendingVerification)
                throw new BillingException(409, "ORDER_NOT_PENDING", "This order is not waiting for verification.");
            if (await _db.SubscriptionPayments.AnyAsync(p => p.PaymentId != paymentId && p.Utr == payment.Utr && p.Status == PlatformPaymentStatus.Verified, ct))
                throw new BillingException(409, "DUPLICATE_UTR", "Another verified payment already uses this UTR.");

            var now = Now;
            await using (var tx = await BeginAsync(ct))
            {
                payment.Status = PlatformPaymentStatus.Verified;
                payment.VerifiedBy = superAdminId;
                payment.VerifiedAt = now;
                payment.VerifiedOrderKey = order.OrderId;   // unique: an order is verified once
                payment.UpdatedAt = now;
                payment.ConcurrencyStamp = Guid.NewGuid().ToString("N");
                order.Status = SubscriptionOrderStatus.Paid;
                order.UpdatedAt = now;
                order.ConcurrencyStamp = Guid.NewGuid().ToString("N");
                _audit.Add("Payment.Verified", superAdminId, null,
                    $"{order.Organization!.OrganizationName}: {order.OrderNumber} {payment.Amount:0.00} {order.Currency} UTR …{payment.Utr[^4..]}",
                    "Organization", order.OrganizationId.ToString());
                try
                {
                    await _db.SaveChangesAsync(ct);
                }
                catch (DbUpdateException)
                {
                    // A concurrent click got there first; its result stands.
                    throw new BillingException(409, "ALREADY_PROCESSED", "This payment was just processed by another request. Reload to see the result.");
                }
                await tx.CommitAsync(ct);
            }

            var applied = await ApplyOrderAsync(order.OrderId, BillingActor.SuperAdmin(superAdminId), ct);
            if (applied && order.Kind == SubscriptionOrderKind.Renewal)
                await PublishStaffAsync(NotificationType.SubscriptionRenewed, $"Subscription renewed: {order.Organization!.OrganizationName}",
                    $"{order.PlanName} renewed ({Money(order.TotalAmount, order.Currency)}).", "/super-admin/subscriptions",
                    ReferenceType.SubscriptionPayment, payment.PaymentId, $"payment:{payment.PaymentId}:renewed", TalentSphereAPI.Services.Access.PlatformPermissionCodes.SubscriptionsView, ct);
            if (!applied)
                await SendAsync(order.Organization!.Email, "We received your Kini EduHub payment",
                    $"<p>Your payment of <strong>{H(Money(order.TotalAmount, order.Currency))}</strong> for {H(order.PlanName)} is verified.</p>" +
                    "<p>Your subscription starts as soon as your institute is approved. We'll email you then.</p>");
            return payment;
        }

        public async Task<SubscriptionPayment> RejectPaymentAsync(int paymentId, string reason, int superAdminId, CancellationToken ct = default)
        {
            var why = (reason ?? string.Empty).Trim();
            if (why.Length is < 5 or > 500)
                throw BillingException.Invalid("reason", "Give a reason of 5 to 500 characters.");

            var payment = await _db.SubscriptionPayments.Include(p => p.Order).ThenInclude(o => o!.Organization)
                .FirstOrDefaultAsync(p => p.PaymentId == paymentId, ct) ?? throw BillingException.NotFound("Payment");
            if (payment.Status != PlatformPaymentStatus.PendingVerification)
                throw new BillingException(409, "PAYMENT_NOT_PENDING", "Only a payment waiting for verification can be rejected.");

            var now = Now;
            var order = payment.Order!;
            payment.Status = PlatformPaymentStatus.Rejected;
            payment.RejectionReason = why;
            payment.ActiveUtrKey = null;              // the payer may resubmit
            payment.VerifiedBy = superAdminId;
            payment.VerifiedAt = now;
            payment.UpdatedAt = now;
            payment.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            order.Status = SubscriptionOrderStatus.Rejected;
            order.ExpiresAt = now.AddDays(_options.CheckoutValidDays);   // time to resubmit
            order.UpdatedAt = now;
            order.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            var subscription = order.SubscriptionId == null ? null : await _db.Subscriptions.FirstOrDefaultAsync(s => s.SubscriptionId == order.SubscriptionId, ct);
            if (subscription?.Status == SubscriptionStatus.PendingVerification && order.Kind != SubscriptionOrderKind.Trial)
            {
                subscription.Status = SubscriptionStatus.PendingPayment;
                subscription.UpdatedAt = now;
                subscription.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            }
            _audit.Add("Payment.Rejected", superAdminId, null, $"{order.Organization!.OrganizationName}: {order.OrderNumber}: {why}",
                "Organization", order.OrganizationId.ToString());
            await SaveAsync(ct);
            InvalidateAccess(order.OrganizationId);

            await SendAsync(order.Organization.Email, "Your Kini EduHub payment needs attention",
                $"<p>We couldn't verify your payment of <strong>{H(Money(order.TotalAmount, order.Currency))}</strong> for {H(order.PlanName)}.</p>" +
                $"<p>Reason: {H(why)}</p><p>Please check the details and submit the payment proof again. Your earlier submission is kept on record.</p>");
            await NotifyOrganizationAsync(order.Organization, "Subscription payment not verified", $"Reason: {why}. Please resubmit the payment proof.",
                NotificationType.PaymentFailed, payment.PaymentId, ct);
            return payment;
        }

        // =====================================================================
        // Activation / renewal (applied once per order)
        // =====================================================================

        public async Task OnOrganizationApprovedAsync(int organizationId, int superAdminId, CancellationToken ct = default) =>
            await ApplyPaidOrdersAsync(organizationId, BillingActor.SuperAdmin(superAdminId), ct);

        public async Task<int> ApplyPaidOrdersAsync(int organizationId, BillingActor actor, CancellationToken ct = default)
        {
            var ids = await _db.SubscriptionOrders.AsNoTracking()
                .Where(o => o.OrganizationId == organizationId && o.Status == SubscriptionOrderStatus.Paid)
                .OrderBy(o => o.CreatedAt).Select(o => o.OrderId).ToListAsync(ct);
            var applied = 0;
            foreach (var id in ids)
                if (await ApplyOrderAsync(id, actor, ct)) applied++;
            return applied;
        }

        /// <summary>
        /// Activates or extends the subscription for a paid order and issues its invoice.
        /// Runs only when the order is Paid and the organization is approved (Active).
        /// Safe to call repeatedly or concurrently: the order's concurrency stamp and the
        /// unique invoice-per-order index make sure it happens once.
        /// </summary>
        private async Task<bool> ApplyOrderAsync(int orderId, BillingActor actor, CancellationToken ct)
        {
            Organization organization;
            Subscription subscription;
            SubscriptionOrder order;
            SubscriptionInvoice? invoice = null;
            string action;
            var now = Now;

            await using (var tx = await BeginAsync(ct))
            {
                order = await _db.SubscriptionOrders.Include(o => o.Organization).Include(o => o.Plan)
                    .FirstOrDefaultAsync(o => o.OrderId == orderId, ct) ?? throw BillingException.NotFound("Order");
                if (order.Status != SubscriptionOrderStatus.Paid) return false;
                organization = order.Organization!;
                if (organization.Status != OrganizationStatus.Active) return false;   // waits for approval

                subscription = await CurrentSubscriptionAsync(order.OrganizationId, tracked: true, ct) ?? new Subscription
                {
                    OrganizationId = order.OrganizationId, CreatedAt = now, Status = SubscriptionStatus.PendingPayment,
                };
                if (subscription.SubscriptionId == 0) _db.Subscriptions.Add(subscription);

                var fromStatus = subscription.Status;
                var fromPlan = subscription.PlanId;
                DateTime start, end;
                switch (order.Kind)
                {
                    case SubscriptionOrderKind.Trial:
                        start = now;
                        end = now.AddDays(order.CreditDays);
                        action = "TrialStarted";
                        break;
                    case SubscriptionOrderKind.Renewal when subscription.Status is SubscriptionStatus.Active or SubscriptionStatus.GracePeriod
                                                          && subscription.ExpiryDate > now:
                        // Early renewal keeps every paid day: the new period follows the current one.
                        start = subscription.StartDate;
                        end = subscription.ExpiryDate.AddMonths(order.PeriodMonths);
                        action = "Renewed";
                        break;
                    case SubscriptionOrderKind.Renewal:
                        // Decision D2: after expiry the new period starts on verification.
                        start = now;
                        end = now.AddMonths(order.PeriodMonths);
                        action = "Renewed";
                        break;
                    case SubscriptionOrderKind.Upgrade:
                        // Decision D1: immediate, unused days of the old plan credited by value.
                        order.CreditDays = BillingMath.CreditDays(subscription, order.TotalAmount - order.TaxAmount, order.PeriodMonths, now);
                        start = now;
                        end = now.AddMonths(order.PeriodMonths).AddDays(order.CreditDays);
                        action = "Upgraded";
                        break;
                    default:
                        start = now;
                        end = now.AddMonths(order.PeriodMonths);
                        action = "Activated";
                        break;
                }

                var plan = order.Plan!;
                subscription.PlanId = order.PlanId;
                subscription.PlanName = order.PlanName;
                subscription.BillingCycle = order.BillingCycle;
                subscription.Currency = order.Currency;
                subscription.Price = order.TotalAmount;
                subscription.DurationInMonths = order.PeriodMonths;
                subscription.MaxUsers = plan.MaxStudents ?? 0;
                subscription.StartDate = start;
                subscription.ExpiryDate = end;
                subscription.Status = order.Kind == SubscriptionOrderKind.Trial ? SubscriptionStatus.Trial : SubscriptionStatus.Active;
                subscription.IsActive = true;
                subscription.GraceEndsAt = null;
                subscription.CancelledAt = null;
                subscription.CancelReason = null;
                if (order.Kind != SubscriptionOrderKind.Renewal || subscription.ScheduledPlanId == order.PlanId)
                {
                    subscription.ScheduledPlanId = null;
                    subscription.ScheduledChangeAt = null;
                }
                subscription.UpdatedAt = now;
                subscription.ConcurrencyStamp = Guid.NewGuid().ToString("N");

                // Decision D6: this period keeps the features it was bought with, even if the plan changes later.
                subscription.EntitledFeaturesJson = System.Text.Json.JsonSerializer.Serialize(
                    await _db.PlanFeatures.Where(pf => pf.PlanId == order.PlanId).Select(pf => pf.Feature!.Code).OrderBy(c => c).ToListAsync(ct));

                // Assigning a plan ends the transition policy for a legacy organization.
                organization.SubscriptionPolicy = OrganizationSubscriptionPolicy.Enforced;

                order.Status = SubscriptionOrderStatus.Completed;
                order.SubscriptionId = subscription.SubscriptionId == 0 ? null : subscription.SubscriptionId;
                order.UpdatedAt = now;
                order.ConcurrencyStamp = Guid.NewGuid().ToString("N");
                await _db.SaveChangesAsync(ct);   // gives a new subscription its id
                order.SubscriptionId = subscription.SubscriptionId;

                AddHistory(subscription, action, fromStatus, subscription.Status, fromPlan, order.PlanId, start, end, order, actor,
                    order.CreditDays > 0 && order.Kind == SubscriptionOrderKind.Upgrade ? $"{order.CreditDays} days credited from the previous plan" : null);
                _audit.Add($"Subscription.{action}", actor.Type == "SuperAdmin" ? actor.Id : null, actor.Email,
                    $"{organization.OrganizationName}: {order.PlanName} {order.BillingCycle} until {end:yyyy-MM-dd}", "Organization",
                    organization.OrganizationId.ToString(), actorType: actor.Type);

                if (order.TotalAmount > 0)
                    invoice = await IssueInvoiceAsync(order, organization, start, end, ct);

                try
                {
                    await _db.SaveChangesAsync(ct);
                }
                catch (DbUpdateException)
                {
                    // Another request applied this order first (concurrency stamp / unique invoice per order).
                    return false;
                }
                await tx.CommitAsync(ct);
            }

            InvalidateAccess(organization.OrganizationId);
            await SendActivationEmailAsync(organization, order, subscription, action, invoice);
            await NotifyOrganizationAsync(organization, action == "TrialStarted" ? "Free trial started" : "Subscription active",
                $"{order.PlanName} is active until {subscription.ExpiryDate:dd MMM yyyy}.", NotificationType.PaymentSuccessful, order.OrderId, ct);
            return true;
        }

        private async Task<SubscriptionInvoice> IssueInvoiceAsync(SubscriptionOrder order, Organization organization, DateTime start, DateTime end, CancellationToken ct)
        {
            var settings = await _db.PlatformPaymentSettings.FirstOrDefaultAsync(s => s.Id == PlatformPaymentSettingsService.SettingsId, ct);
            var payment = await _db.SubscriptionPayments.AsNoTracking()
                .Where(p => p.OrderId == order.OrderId && p.Status == PlatformPaymentStatus.Verified).FirstOrDefaultAsync(ct);
            var now = Now;
            int sequence;
            string prefix;
            if (settings != null)
            {
                sequence = settings.NextInvoiceSequence;
                settings.NextInvoiceSequence = sequence + 1;     // same transaction; concurrency-stamped
                settings.ConcurrencyStamp = Guid.NewGuid().ToString("N");
                prefix = settings.InvoicePrefix;
            }
            else
            {
                prefix = "KINI";
                sequence = await _db.SubscriptionInvoices.CountAsync(ct) + 1;
            }

            var invoice = new SubscriptionInvoice
            {
                InvoiceNumber = $"{prefix}-{now:yyyy}-{sequence:D5}",
                OrganizationId = organization.OrganizationId, OrderId = order.OrderId, PaymentId = payment?.PaymentId,
                SellerName = settings?.BusinessName ?? "Kini EduHub", SellerAddress = settings?.BusinessAddress, SellerGstNumber = settings?.GstNumber,
                BuyerName = organization.OrganizationName, BuyerCode = organization.OrganizationCode, BuyerEmail = organization.Email,
                BuyerGstNumber = organization.GstNumber,
                BuyerAddress = string.Join(", ", new[] { organization.Address, organization.City, organization.State, organization.PinCode, organization.Country }
                    .Where(s => !string.IsNullOrWhiteSpace(s))),
                PlanName = order.PlanName, BillingCycle = order.BillingCycle, PeriodStart = start, PeriodEnd = end,
                BaseAmount = order.BaseAmount, DiscountAmount = order.DiscountAmount, TaxLabel = order.TaxLabel, TaxPercent = order.TaxPercent,
                TaxAmount = order.TaxAmount, TotalAmount = order.TotalAmount, Currency = order.Currency, PaymentReference = payment?.Utr,
                Status = "Paid", IssuedAt = now,
            };
            _db.SubscriptionInvoices.Add(invoice);
            _audit.Add("Invoice.Generated", null, null, $"{invoice.InvoiceNumber} for {organization.OrganizationName}: {invoice.TotalAmount:0.00} {invoice.Currency}",
                "Organization", organization.OrganizationId.ToString(), actorType: "System");
            return invoice;
        }

        // =====================================================================
        // Super Admin subscription actions
        // =====================================================================

        public async Task<SubscriptionOrder> AssignAsync(int organizationId, int planId, BillingCycle cycle, int superAdminId, CancellationToken ct = default)
        {
            var actor = BillingActor.SuperAdmin(superAdminId);
            if (cycle != BillingCycle.Trial)
                return await CreateOrderAsync(organizationId, planId, cycle, actor, ct);

            var order = await CreateOrderCoreAsync(organizationId, planId, cycle, SubscriptionOrderKind.Trial, actor, null, ct);
            await ApplyOrderAsync(order.OrderId, actor, ct);   // active organizations start right away; others on approval
            return await _db.SubscriptionOrders.AsNoTracking().FirstAsync(o => o.OrderId == order.OrderId, ct);
        }

        public async Task CancelAsync(int subscriptionId, string reason, int superAdminId, CancellationToken ct = default)
        {
            var why = RequireReason(reason);
            var s = await SubscriptionByIdAsync(subscriptionId, ct);
            if (s.Status == SubscriptionStatus.Cancelled) return;
            var from = s.Status;
            var now = Now;
            s.Status = SubscriptionStatus.Cancelled;
            s.IsActive = false;
            s.CancelledAt = now;
            s.CancelReason = why;
            s.ScheduledPlanId = null;
            s.ScheduledChangeAt = null;
            Touch(s);
            foreach (var open in await _db.SubscriptionOrders.Where(o => o.OrganizationId == s.OrganizationId && o.Status == SubscriptionOrderStatus.AwaitingPayment).ToListAsync(ct))
            {
                open.Status = SubscriptionOrderStatus.Cancelled;
                open.UpdatedAt = now;
            }
            AddHistory(s, "Cancelled", from, s.Status, s.PlanId, s.PlanId, null, null, null, BillingActor.SuperAdmin(superAdminId), why);
            _audit.Add("Subscription.Cancelled", superAdminId, null, $"{s.Organization!.OrganizationName}: {why}", "Organization", s.OrganizationId.ToString());
            await SaveAsync(ct);
            InvalidateAccess(s.OrganizationId);
            await SendAsync(s.Organization.Email, "Your Kini EduHub subscription was cancelled",
                $"<p>The subscription of <strong>{H(s.Organization.OrganizationName)}</strong> has been cancelled.</p><p>Reason: {H(why)}</p>" +
                "<p>Your data is kept. You can still sign in, view your data and renew from <em>My Subscription</em>.</p>");
        }

        public async Task SuspendAsync(int subscriptionId, string reason, int superAdminId, CancellationToken ct = default)
        {
            var why = RequireReason(reason);
            var s = await SubscriptionByIdAsync(subscriptionId, ct);
            if (s.Status is not (SubscriptionStatus.Active or SubscriptionStatus.Trial or SubscriptionStatus.GracePeriod))
                throw new BillingException(409, "INVALID_STATUS_TRANSITION", "Only an active, trial or grace-period subscription can be suspended.");
            var from = s.Status;
            s.Status = SubscriptionStatus.Suspended;
            s.IsActive = false;
            Touch(s);
            AddHistory(s, "Suspended", from, s.Status, s.PlanId, s.PlanId, null, null, null, BillingActor.SuperAdmin(superAdminId), why);
            _audit.Add("Subscription.Suspended", superAdminId, null, $"{s.Organization!.OrganizationName}: {why}", "Organization", s.OrganizationId.ToString());
            await SaveAsync(ct);
            InvalidateAccess(s.OrganizationId);
            await SendAsync(s.Organization.Email, "Your Kini EduHub subscription is suspended",
                $"<p>The subscription of <strong>{H(s.Organization.OrganizationName)}</strong> is suspended.</p><p>Reason: {H(why)}</p>" +
                "<p>Your data is kept; staff accounts are read-only until it is restored. Contact Kini EduHub support.</p>");
        }

        public async Task ReactivateAsync(int subscriptionId, int superAdminId, CancellationToken ct = default)
        {
            var s = await SubscriptionByIdAsync(subscriptionId, ct);
            if (s.Status is not (SubscriptionStatus.Suspended or SubscriptionStatus.Cancelled))
                throw new BillingException(409, "INVALID_STATUS_TRANSITION", "Only a suspended or cancelled subscription can be reactivated.");
            var from = s.Status;
            var now = Now;
            // Back to what the paid period allows: never extends it.
            s.Status = s.ExpiryDate > now ? (s.BillingCycle == BillingCycle.Trial ? SubscriptionStatus.Trial : SubscriptionStatus.Active) : SubscriptionStatus.Expired;
            s.IsActive = s.Status != SubscriptionStatus.Expired;
            s.CancelledAt = null;
            s.CancelReason = null;
            Touch(s);
            AddHistory(s, "Reactivated", from, s.Status, s.PlanId, s.PlanId, null, null, null, BillingActor.SuperAdmin(superAdminId), null);
            _audit.Add("Subscription.Reactivated", superAdminId, null, $"{s.Organization!.OrganizationName}: now {s.Status}", "Organization", s.OrganizationId.ToString());
            await SaveAsync(ct);
            InvalidateAccess(s.OrganizationId);
        }

        public async Task ExtendTrialAsync(int subscriptionId, int days, int superAdminId, CancellationToken ct = default)
        {
            if (days is < 1 or > 90) throw BillingException.Invalid("days", "Extend by 1 to 90 days.");
            var s = await SubscriptionByIdAsync(subscriptionId, ct);
            var now = Now;
            var effective = SubscriptionRules.EffectiveStatus(s, 0, now);
            if (s.BillingCycle != BillingCycle.Trial || effective is not (SubscriptionStatus.Trial or SubscriptionStatus.Expired))
                throw new BillingException(409, "NOT_A_TRIAL", "Only a trial subscription can be extended.");
            var from = s.Status;
            var oldEnd = s.ExpiryDate;
            s.ExpiryDate = (s.ExpiryDate > now ? s.ExpiryDate : now).AddDays(days);
            s.Status = SubscriptionStatus.Trial;
            s.IsActive = true;
            Touch(s);
            AddHistory(s, "TrialExtended", from, s.Status, s.PlanId, s.PlanId, s.StartDate, s.ExpiryDate, null, BillingActor.SuperAdmin(superAdminId),
                $"+{days} days (was {oldEnd:yyyy-MM-dd})");
            _audit.Add("Subscription.TrialExtended", superAdminId, null, $"{s.Organization!.OrganizationName}: +{days} days until {s.ExpiryDate:yyyy-MM-dd}",
                "Organization", s.OrganizationId.ToString());
            await SaveAsync(ct);
            InvalidateAccess(s.OrganizationId);
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginAsync(CancellationToken ct) =>
            _db.Database.IsRelational()
                ? await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct)
                : await _db.Database.BeginTransactionAsync(ct);

        private async Task<bool> CheckoutDetailsMissingAsync(CancellationToken ct) =>
            !await _db.PlatformPaymentSettings.AnyAsync(s => s.Id == PlatformPaymentSettingsService.SettingsId &&
                ((s.UpiId != null && s.UpiId != "") || (s.QrCodePath != null && s.QrCodePath != "")), ct);

        private async Task<SubscriptionPlan> ActivePlanAsync(int planId, CancellationToken ct) =>
            await _db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == planId && p.Status == SubscriptionPlanStatus.Active, ct)
            ?? throw BillingException.Invalid("planId", "Choose an available plan.");

        private async Task<SubscriptionPlan?> PlanAsync(int? planId, CancellationToken ct) =>
            planId == null ? null : await _db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == planId, ct);

        /// <summary>One subscription row per organization; the newest is the current one.</summary>
        private async Task<Subscription?> CurrentSubscriptionAsync(int organizationId, bool tracked, CancellationToken ct)
        {
            var query = _db.Subscriptions.Where(s => s.OrganizationId == organizationId);
            if (!tracked) query = query.AsNoTracking();
            return await query.OrderByDescending(s => s.SubscriptionId).FirstOrDefaultAsync(ct);
        }

        private async Task<Subscription> SubscriptionByIdAsync(int subscriptionId, CancellationToken ct) =>
            await _db.Subscriptions.Include(s => s.Organization).FirstOrDefaultAsync(s => s.SubscriptionId == subscriptionId, ct)
            ?? throw BillingException.NotFound("Subscription");

        private void Touch(Subscription s)
        {
            s.UpdatedAt = Now;
            s.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        }

        private void AddHistory(Subscription s, string action, SubscriptionStatus? from, SubscriptionStatus? to, int? fromPlan, int? toPlan,
            DateTime? start, DateTime? end, SubscriptionOrder? order, BillingActor actor, string? notes)
        {
            var row = new SubscriptionHistory
            {
                Subscription = s, OrganizationId = s.OrganizationId, Action = action, FromStatus = from?.ToString(), ToStatus = to?.ToString(),
                FromPlanId = fromPlan, ToPlanId = toPlan, PeriodStart = start, PeriodEnd = end, ActorType = actor.Type, ActorId = actor.Id,
                Notes = notes?.Length > 1000 ? notes[..1000] : notes, CreatedAt = Now,
            };
            if (order != null && order.OrderId != 0) row.OrderId = order.OrderId;
            _db.SubscriptionHistories.Add(row);
        }

        private async Task SaveAsync(CancellationToken ct)
        {
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new BillingException(409, "CONCURRENT_UPDATE", "This subscription was changed by another request. Reload and try again.");
            }
        }

        private static string RequireReason(string? reason)
        {
            var why = (reason ?? string.Empty).Trim();
            if (why.Length is < 5 or > 500) throw BillingException.Invalid("reason", "Give a reason of 5 to 500 characters.");
            return why;
        }

        private void InvalidateAccess(int organizationId)
        {
            _accessCache?.Invalidate(organizationId);
            _entitlements?.Invalidate(organizationId);
        }

        private async Task SendActivationEmailAsync(Organization organization, SubscriptionOrder order, Subscription subscription, string action, SubscriptionInvoice? invoice)
        {
            var subject = action switch
            {
                "TrialStarted" => "Your Kini EduHub free trial has started",
                "Renewed" => "Your Kini EduHub subscription is renewed",
                "Upgraded" => "Your Kini EduHub plan is upgraded",
                _ => "Your Kini EduHub subscription is active"
            };
            var body = $"<p>Hello {H(organization.OwnerName ?? organization.OrganizationName)},</p>" +
                       $"<p><strong>{H(order.PlanName)}</strong> is active for {H(organization.OrganizationName)} until <strong>{subscription.ExpiryDate:dd MMM yyyy}</strong>.</p>" +
                       (order.CreditDays > 0 && order.Kind == SubscriptionOrderKind.Upgrade ? $"<p>{order.CreditDays} days from your previous plan were added.</p>" : string.Empty) +
                       (invoice != null ? $"<p>Invoice {H(invoice.InvoiceNumber)} for {H(Money(invoice.TotalAmount, invoice.Currency))} is attached and available under <em>My Subscription</em>.</p>" : string.Empty);
            try
            {
                if (invoice != null)
                    await _email.SendEmailWithAttachmentAsync(organization.Email, subject, body, _pdf.Render(invoice, await InvoiceIssuerAsync(CancellationToken.None)), $"{invoice.InvoiceNumber}.pdf");
                else
                    await _email.SendEmailAsync(organization.Email, subject, body);
                if (invoice != null)
                {
                    invoice.EmailedAt = Now;
                    await _db.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Subscription email '{Subject}' for organization {OrganizationId} failed", subject, organization.OrganizationId);
            }
        }

        private async Task SendAsync(string to, string subject, string html)
        {
            try
            {
                await _email.SendEmailAsync(to, subject, html);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Billing email '{Subject}' failed", subject);
            }
        }

        private async Task NotifyOrganizationAsync(Organization organization, string title, string message, NotificationType type, int referenceId, CancellationToken ct)
        {
            if (_notifications == null || organization.Status != OrganizationStatus.Active) return;
            try
            {
                await _notifications.CreateOrganizationNotificationAsync(organization.OrganizationId, title, message, type, referenceId, ReferenceType.Payment);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "In-app billing notification for organization {OrganizationId} failed", organization.OrganizationId);
            }
        }

        internal static string Money(decimal amount, string currency) =>
            currency == "INR" ? $"₹{amount.ToString("N2", new System.Globalization.CultureInfo("en-IN"))}" : $"{amount:N2} {currency}";

        private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
    }
}
