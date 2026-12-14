namespace TalentSphereAPI.Models
{
    // =====================================================================
    // Super Admin Phase 4: Kini EduHub's own billing of institutes.
    // Completely separate from student course fees (CourseEnrollments,
    // CoursePayments, Invoices). Money is decimal(18,2); times are UTC.
    // =====================================================================

    public enum SubscriptionPlanStatus { Active, Inactive, Archived }

    public enum BillingCycle { Monthly, Annual, Trial }

    /// <summary>
    /// Subscription lifecycle (separate from the organization's own status).
    /// "Expiring soon" is calculated from ExpiryDate, never stored.
    /// </summary>
    public enum SubscriptionStatus { PendingPayment, PendingVerification, Trial, Active, GracePeriod, Expired, Suspended, Cancelled }

    public enum SubscriptionOrderKind { New, Renewal, Upgrade, Trial }

    /// <summary>
    /// AwaitingPayment → PendingVerification → Paid (payment verified, or a trial waiting for
    /// organization approval) → Completed (applied to the subscription, invoiced).
    /// Stored as text, so adding a value needs no migration.
    /// </summary>
    public enum SubscriptionOrderStatus { AwaitingPayment, PendingVerification, Paid, Rejected, Expired, Cancelled, Completed }

    public enum PlatformPaymentStatus { PendingVerification, Verified, Rejected }

    /// <summary>
    /// Legacy: organizations that existed before subscriptions (KINI); full access until a plan is assigned.
    /// Enforced: subscription status decides access (read-only for staff after expiry + grace).
    /// </summary>
    public enum OrganizationSubscriptionPolicy { Legacy, Enforced }

    public class SubscriptionPlan
    {
        public int PlanId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string Currency { get; set; } = "INR";
        public decimal MonthlyPrice { get; set; }
        public decimal AnnualPrice { get; set; }
        public decimal DiscountPercent { get; set; }
        public int TrialDays { get; set; }
        public int GraceDays { get; set; }

        // Limits; null = unlimited. Enforcement per module comes in Phase 5.
        public int? MaxStudents { get; set; }
        public int? MaxMentors { get; set; }
        public int? MaxEmployees { get; set; }
        public int? MaxBranches { get; set; }
        public int? MaxCourses { get; set; }
        public int? MaxBatches { get; set; }
        public int? MaxStorageMb { get; set; }

        /// <summary>JSON array of feature labels shown to buyers.</summary>
        public string? FeaturesJson { get; set; }

        public SubscriptionPlanStatus Status { get; set; } = SubscriptionPlanStatus.Active;
        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    }

    /// <summary>
    /// A checkout: what is being bought and the price fixed at that moment.
    /// Later plan price changes never alter an existing order.
    /// </summary>
    public class SubscriptionOrder
    {
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public int? SubscriptionId { get; set; }
        public Subscription? Subscription { get; set; }
        public int PlanId { get; set; }
        public SubscriptionPlan? Plan { get; set; }

        public SubscriptionOrderKind Kind { get; set; }
        public BillingCycle BillingCycle { get; set; }
        public int PeriodMonths { get; set; }

        // Immutable price snapshot (computed on the server)
        public string PlanCode { get; set; } = string.Empty;
        public string PlanName { get; set; } = string.Empty;
        public decimal BaseAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public string? TaxLabel { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string Currency { get; set; } = "INR";
        /// <summary>Upgrade: extra days credited from the unused old plan (decision D1).</summary>
        public int CreditDays { get; set; }

        public SubscriptionOrderStatus Status { get; set; } = SubscriptionOrderStatus.AwaitingPayment;
        public DateTime ExpiresAt { get; set; }

        /// <summary>SHA-256 of the guest applicant's checkout key (the key itself is never stored).</summary>
        public string? AccessKeyHash { get; set; }
        public string? IdempotencyKeyHash { get; set; }
        public int? CreatedBySuperAdminId { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    }

    /// <summary>One proof-of-payment submission. Rejected submissions are kept as history.</summary>
    public static class SubscriptionPaymentSource
    {
        public const string Manual = "Manual";
        public const string Youpi = "YOUPI";
    }

    public class SubscriptionPayment
    {
        public int PaymentId { get; set; }
        public int OrderId { get; set; }
        public SubscriptionOrder? Order { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }

        public string Utr { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public DateTime PaidOn { get; set; }

        // Private storage (never under wwwroot)
        public string ProofPath { get; set; } = string.Empty;
        public string ProofContentType { get; set; } = string.Empty;
        public long ProofSizeBytes { get; set; }
        public string ProofSha256 { get; set; } = string.Empty;

        /// <summary>
        /// "Manual": UTR and screenshot uploaded by the payer. "YOUPI": detected by the YOUPI gateway
        /// on the Application Owner's account (no screenshot). Either way Finance verifies it.
        /// </summary>
        public string Source { get; set; } = SubscriptionPaymentSource.Manual;
        /// <summary>YOUPI payment session id, for reconciliation. Null for manual proofs.</summary>
        public string? GatewayPaymentId { get; set; }

        public PlatformPaymentStatus Status { get; set; } = PlatformPaymentStatus.PendingVerification;
        public string? RejectionReason { get; set; }
        public int? VerifiedBy { get; set; }
        public DateTime? VerifiedAt { get; set; }
        public DateTime SubmittedAt { get; set; }

        /// <summary>= Utr while pending or verified, null once rejected. Unique: one UTR can't count twice.</summary>
        public string? ActiveUtrKey { get; set; }

        /// <summary>= OrderId once verified. Unique: an order is verified (renewed, invoiced) only once.</summary>
        public int? VerifiedOrderKey { get; set; }

        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    }

    /// <summary>Platform (Kini EduHub → institute) invoice. Snapshot of seller, buyer and purchase.</summary>
    public class SubscriptionInvoice
    {
        public int InvoiceId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public int OrderId { get; set; }
        public SubscriptionOrder? Order { get; set; }
        public int? PaymentId { get; set; }
        public SubscriptionPayment? Payment { get; set; }

        public string SellerName { get; set; } = string.Empty;
        public string? SellerAddress { get; set; }
        public string? SellerGstNumber { get; set; }
        public string BuyerName { get; set; } = string.Empty;
        public string? BuyerCode { get; set; }
        public string? BuyerAddress { get; set; }
        public string? BuyerGstNumber { get; set; }
        public string? BuyerEmail { get; set; }

        public string PlanName { get; set; } = string.Empty;
        public BillingCycle BillingCycle { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public decimal BaseAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public string? TaxLabel { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string Currency { get; set; } = "INR";
        public string? PaymentReference { get; set; }
        public string Status { get; set; } = "Paid";
        public DateTime IssuedAt { get; set; }
        public DateTime? EmailedAt { get; set; }
    }

    public class SubscriptionHistory
    {
        public long Id { get; set; }
        public int SubscriptionId { get; set; }
        public Subscription? Subscription { get; set; }
        public int OrganizationId { get; set; }
        public string Action { get; set; } = string.Empty;
        public string? FromStatus { get; set; }
        public string? ToStatus { get; set; }
        public int? FromPlanId { get; set; }
        public int? ToPlanId { get; set; }
        public DateTime? PeriodStart { get; set; }
        public DateTime? PeriodEnd { get; set; }
        public int? OrderId { get; set; }
        public string ActorType { get; set; } = "System";
        public int? ActorId { get; set; }
        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>One row per reminder sent. Unique (subscription, kind, period end, channel) stops repeats.</summary>
    public class SubscriptionNotification
    {
        public long Id { get; set; }
        public int SubscriptionId { get; set; }
        public Subscription? Subscription { get; set; }
        public string Kind { get; set; } = string.Empty;   // D30, D15, D7, D3, D1, Expired, GraceEnding
        public DateTime PeriodEnd { get; set; }
        public string Channel { get; set; } = "Email";       // Email, InApp
        public DateTime SentAt { get; set; }
    }

    /// <summary>Kini EduHub's own payment details (single row, Id = 1). Never an institute's UPI.</summary>
    public class PlatformPaymentSetting
    {
        public int Id { get; set; }
        public string OwnerName { get; set; } = string.Empty;
        public string BusinessName { get; set; } = string.Empty;
        public string? BusinessAddress { get; set; }
        public string? GstNumber { get; set; }

        public string? UpiId { get; set; }
        public string? QrCodePath { get; set; }

        public string? BankName { get; set; }
        public string? AccountHolderName { get; set; }
        /// <summary>Encrypted with ASP.NET Core Data Protection; never returned in full.</summary>
        public string? AccountNumberProtected { get; set; }
        public string? AccountNumberLast4 { get; set; }
        public string? Ifsc { get; set; }
        public bool ShowBankDetails { get; set; }

        public string? Instructions { get; set; }
        public string Currency { get; set; } = "INR";
        public string InvoicePrefix { get; set; } = "KINI";
        public int NextInvoiceSequence { get; set; } = 1;

        public bool TaxEnabled { get; set; }
        public string? TaxLabel { get; set; }
        public decimal TaxPercent { get; set; }

        public int? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    }
}
