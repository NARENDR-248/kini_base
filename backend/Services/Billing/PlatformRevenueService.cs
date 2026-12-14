using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Billing
{
    public class RevenuePointDto
    {
        public string Month { get; set; } = string.Empty;   // yyyy-MM
        public decimal Total { get; set; }
        public decimal New { get; set; }
        public decimal Renewal { get; set; }
        public int Payments { get; set; }
        public int NewSubscriptions { get; set; }
    }

    public class RevenueSliceDto
    {
        public string Name { get; set; } = string.Empty;
        public int? Id { get; set; }
        public decimal Total { get; set; }
        public int Payments { get; set; }
    }

    public class PlatformRevenueDto
    {
        public string Currency { get; set; } = "INR";
        public decimal TotalVerified { get; set; }
        public decimal VerifiedThisMonth { get; set; }
        public decimal VerifiedThisYear { get; set; }
        public decimal NewSubscriptionCollections { get; set; }
        public decimal RenewalCollections { get; set; }
        public decimal UpgradeCollections { get; set; }
        public int PendingPayments { get; set; }
        public decimal PendingAmount { get; set; }
        public int RejectedPayments { get; set; }
        public decimal RejectedAmount { get; set; }
        public bool RefundsSupported { get; set; }

        /// <summary>An estimate, not money received: active paid subscriptions as a monthly equivalent.</summary>
        public decimal EstimatedMonthlyRecurring { get; set; }

        /// <summary>Estimate: EstimatedMonthlyRecurring x 12. Not cash received.</summary>
        public decimal EstimatedAnnualRecurring { get; set; }

        /// <summary>Verified collections minus refunds. Refunds are not supported, so equal to TotalVerified.</summary>
        public decimal NetCollections { get; set; }

        /// <summary>All platform subscription payments by status (count and amount).</summary>
        public List<RevenueSliceDto> PaymentStatus { get; set; } = new();

        public List<RevenuePointDto> Monthly { get; set; } = new();
        public List<RevenueSliceDto> ByPlan { get; set; } = new();
        public List<RevenueSliceDto> TopOrganizations { get; set; } = new();
        public List<PaymentDto> RecentPayments { get; set; } = new();
        public List<SubscriptionListItemDto> UpcomingRenewals { get; set; } = new();
        public List<OrderDto> OutstandingOrders { get; set; } = new();
    }

    public interface IPlatformRevenueService
    {
        Task<PlatformRevenueDto> GetAsync(int months = 12, CancellationToken ct = default);
        Task<List<RevenuePointDto>> MonthlyAsync(int months = 12, CancellationToken ct = default);
    }

    /// <summary>
    /// Platform revenue = verified Kini EduHub subscription payments only (cash collected).
    /// Never subscription prices × count, never student course fees. Dates are UTC months.
    /// </summary>
    public class PlatformRevenueService : IPlatformRevenueService
    {
        private readonly ApplicationDbContext _db;
        private readonly SubscriptionBillingService _billing;
        private readonly TimeProvider _clock;

        public PlatformRevenueService(ApplicationDbContext db, SubscriptionBillingService billing, TimeProvider? clock = null)
        {
            _db = db;
            _billing = billing;
            _clock = clock ?? TimeProvider.System;
        }

        private sealed record VerifiedRow(int PaymentId, int OrganizationId, string OrganizationName, int PlanId, string PlanName,
            SubscriptionOrderKind Kind, decimal Amount, DateTime VerifiedAt);

        private Task<List<VerifiedRow>> VerifiedAsync(CancellationToken ct) =>
            _db.SubscriptionPayments.AsNoTracking().Where(p => p.Status == PlatformPaymentStatus.Verified && p.VerifiedAt != null)
                .Select(p => new VerifiedRow(p.PaymentId, p.OrganizationId, p.Organization!.OrganizationName, p.Order!.PlanId, p.Order.PlanName,
                    p.Order.Kind, p.Amount, p.VerifiedAt!.Value))
                .ToListAsync(ct);

        public async Task<List<RevenuePointDto>> MonthlyAsync(int months = 12, CancellationToken ct = default) =>
            Series(await VerifiedAsync(ct), await FirstActivationsAsync(ct), Math.Clamp(months, 1, 36));

        public async Task<PlatformRevenueDto> GetAsync(int months = 12, CancellationToken ct = default)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var verified = await VerifiedAsync(ct);
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var yearStart = new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            var pending = await _db.SubscriptionPayments.AsNoTracking().Where(p => p.Status == PlatformPaymentStatus.PendingVerification)
                .GroupBy(_ => 1).Select(g => new { Count = g.Count(), Sum = g.Sum(p => p.Amount) }).FirstOrDefaultAsync(ct);
            var rejected = await _db.SubscriptionPayments.AsNoTracking().Where(p => p.Status == PlatformPaymentStatus.Rejected)
                .GroupBy(_ => 1).Select(g => new { Count = g.Count(), Sum = g.Sum(p => p.Amount) }).FirstOrDefaultAsync(ct);

            var subscriptions = (await _billing.ListSubscriptionsAsync(new SubscriptionListQuery { PageSize = 100 }, ct));
            var allSubs = new List<SubscriptionListItemDto>(subscriptions.Data);
            for (var page = 2; allSubs.Count < subscriptions.TotalRecords; page++)
                allSubs.AddRange((await _billing.ListSubscriptionsAsync(new SubscriptionListQuery { Page = page, PageSize = 100 }, ct)).Data);

            var paidLive = allSubs.Where(s => s.Status is nameof(SubscriptionStatus.Active) or nameof(SubscriptionStatus.GracePeriod) && s.Amount > 0);
            var mrr = paidLive.Sum(s => s.BillingCycle == nameof(BillingCycle.Annual) ? s.Amount / 12m : s.Amount);

            var outstanding = await _db.SubscriptionOrders.AsNoTracking().Include(o => o.Organization)
                .Where(o => o.Status == SubscriptionOrderStatus.AwaitingPayment || o.Status == SubscriptionOrderStatus.Rejected
                         || o.Status == SubscriptionOrderStatus.PendingVerification)
                .OrderByDescending(o => o.CreatedAt).Take(20).ToListAsync(ct);

            var byStatus = await _db.SubscriptionPayments.AsNoTracking().GroupBy(p => p.Status)
                .Select(g => new { g.Key, Count = g.Count(), Sum = g.Sum(p => p.Amount) }).ToListAsync(ct);

            return new PlatformRevenueDto
            {
                TotalVerified = verified.Sum(v => v.Amount),
                VerifiedThisMonth = verified.Where(v => v.VerifiedAt >= monthStart).Sum(v => v.Amount),
                VerifiedThisYear = verified.Where(v => v.VerifiedAt >= yearStart).Sum(v => v.Amount),
                NewSubscriptionCollections = verified.Where(v => v.Kind == SubscriptionOrderKind.New).Sum(v => v.Amount),
                RenewalCollections = verified.Where(v => v.Kind == SubscriptionOrderKind.Renewal).Sum(v => v.Amount),
                UpgradeCollections = verified.Where(v => v.Kind == SubscriptionOrderKind.Upgrade).Sum(v => v.Amount),
                PendingPayments = pending?.Count ?? 0, PendingAmount = pending?.Sum ?? 0,
                RejectedPayments = rejected?.Count ?? 0, RejectedAmount = rejected?.Sum ?? 0,
                RefundsSupported = false,
                EstimatedMonthlyRecurring = BillingMath.Money(mrr),
                EstimatedAnnualRecurring = BillingMath.Money(mrr * 12m),
                NetCollections = verified.Sum(v => v.Amount),
                PaymentStatus = byStatus.Select(x => new RevenueSliceDto { Name = x.Key.ToString(), Total = x.Sum, Payments = x.Count }).ToList(),
                Monthly = Series(verified, await FirstActivationsAsync(ct), Math.Clamp(months, 1, 36)),
                ByPlan = verified.GroupBy(v => new { v.PlanId, v.PlanName }).Select(g => new RevenueSliceDto { Id = g.Key.PlanId, Name = g.Key.PlanName, Total = g.Sum(v => v.Amount), Payments = g.Count() })
                    .OrderByDescending(s => s.Total).ToList(),
                TopOrganizations = verified.GroupBy(v => new { v.OrganizationId, v.OrganizationName })
                    .Select(g => new RevenueSliceDto { Id = g.Key.OrganizationId, Name = g.Key.OrganizationName, Total = g.Sum(v => v.Amount), Payments = g.Count() })
                    .OrderByDescending(s => s.Total).Take(10).ToList(),
                RecentPayments = (await _billing.ListPaymentsAsync(new PaymentListQuery { PageSize = 10 }, ct)).Data,
                UpcomingRenewals = allSubs.Where(s => s.ExpiringSoon || s.Status == nameof(SubscriptionStatus.GracePeriod)).OrderBy(s => s.ExpiryDate).Take(20).ToList(),
                OutstandingOrders = outstanding.Select(o => OrderDto.From(o)).ToList(),
            };
        }

        private async Task<List<DateTime>> FirstActivationsAsync(CancellationToken ct) =>
            await _db.SubscriptionHistories.AsNoTracking().Where(h => h.Action == "Activated" || h.Action == "TrialStarted")
                .GroupBy(h => h.OrganizationId).Select(g => g.Min(h => h.CreatedAt)).ToListAsync(ct);

        private List<RevenuePointDto> Series(List<VerifiedRow> verified, List<DateTime> firstActivations, int months)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var first = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-(months - 1));
            return Enumerable.Range(0, months).Select(i =>
            {
                var start = first.AddMonths(i);
                var end = start.AddMonths(1);
                var inMonth = verified.Where(v => v.VerifiedAt >= start && v.VerifiedAt < end).ToList();
                return new RevenuePointDto
                {
                    Month = start.ToString("yyyy-MM"),
                    Total = inMonth.Sum(v => v.Amount),
                    New = inMonth.Where(v => v.Kind is SubscriptionOrderKind.New or SubscriptionOrderKind.Upgrade).Sum(v => v.Amount),
                    Renewal = inMonth.Where(v => v.Kind == SubscriptionOrderKind.Renewal).Sum(v => v.Amount),
                    Payments = inMonth.Count,
                    NewSubscriptions = firstActivations.Count(d => d >= start && d < end),
                };
            }).ToList();
        }
    }
}
