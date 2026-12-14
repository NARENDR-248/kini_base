namespace TalentSphereAPI.Models
{
    public class Subscription
    {
        public int SubscriptionId { get; set; }

        public int OrganizationId { get; set; }

        public string PlanName { get; set; } = string.Empty;

        public decimal Price { get; set; }

        public int DurationInMonths { get; set; }

        public int MaxUsers { get; set; }

        public DateTime StartDate { get; set; }

        public DateTime ExpiryDate { get; set; }

        public bool IsActive { get; set; }

        public Organization? Organization { get; set; }

        // ---- Phase 4 platform billing ----
        // PlanName, Price, DurationInMonths, MaxUsers and IsActive stay for older code;
        // Price is the amount of the current paid period and IsActive mirrors Status.

        public int? PlanId { get; set; }
        public SubscriptionPlan? Plan { get; set; }
        public BillingCycle BillingCycle { get; set; } = BillingCycle.Monthly;
        public SubscriptionStatus Status { get; set; } = SubscriptionStatus.PendingPayment;
        public string Currency { get; set; } = "INR";
        public DateTime? GraceEndsAt { get; set; }
        public DateTime? CancelledAt { get; set; }
        public string? CancelReason { get; set; }

        /// <summary>Downgrade waiting for the next renewal (decision D1).</summary>
        public int? ScheduledPlanId { get; set; }
        public DateTime? ScheduledChangeAt { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>
        /// Phase 5 (decision D6): feature codes of the plan copied when the period was activated or
        /// renewed (JSON array). Removing a feature from a plan doesn't take it away before renewal.
        /// </summary>
        public string? EntitledFeaturesJson { get; set; }
    }
}