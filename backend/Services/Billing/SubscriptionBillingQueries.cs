using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Billing
{
    // ---------------- DTOs ----------------

    public class PagedDto<T>
    {
        public List<T> Data { get; set; } = new();
        public int TotalRecords { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public class SubscriptionListItemDto
    {
        public int SubscriptionId { get; set; }
        public int OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string? OrganizationCode { get; set; }
        public string OrganizationStatus { get; set; } = string.Empty;
        public string SubscriptionPolicy { get; set; } = string.Empty;
        public int? PlanId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public string BillingCycle { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "INR";
        public DateTime StartDate { get; set; }
        public DateTime ExpiryDate { get; set; }
        public DateTime? GraceEndsAt { get; set; }
        public int RemainingDays { get; set; }
        public bool ExpiringSoon { get; set; }
        public string Status { get; set; } = string.Empty;
        public string PaymentStatus { get; set; } = string.Empty;
        public string? ScheduledPlanName { get; set; }
        public DateTime? ScheduledChangeAt { get; set; }
        public string? CancelReason { get; set; }
    }

    public class SubscriptionListDto : PagedDto<SubscriptionListItemDto>
    {
        public Dictionary<string, int> Summary { get; set; } = new();
    }

    public class SubscriptionListQuery
    {
        public string? Status { get; set; }
        public string? Search { get; set; }
        public int? PlanId { get; set; }
        public bool ExpiringSoon { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class OrderDto
    {
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int OrganizationId { get; set; }
        public string? OrganizationName { get; set; }
        public int PlanId { get; set; }
        public string PlanCode { get; set; } = string.Empty;
        public string PlanName { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public string BillingCycle { get; set; } = string.Empty;
        public int PeriodMonths { get; set; }
        public int TrialDays { get; set; }
        public decimal BaseAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public string? TaxLabel { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string Currency { get; set; } = "INR";
        public int CreditDays { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? LastRejectionReason { get; set; }

        public static OrderDto From(SubscriptionOrder o, string? rejection = null) => new()
        {
            OrderId = o.OrderId, OrderNumber = o.OrderNumber, OrganizationId = o.OrganizationId, OrganizationName = o.Organization?.OrganizationName,
            PlanId = o.PlanId, PlanCode = o.PlanCode, PlanName = o.PlanName, Kind = o.Kind.ToString(), BillingCycle = o.BillingCycle.ToString(),
            PeriodMonths = o.PeriodMonths, TrialDays = o.Kind == SubscriptionOrderKind.Trial ? o.CreditDays : 0,
            BaseAmount = o.BaseAmount, DiscountAmount = o.DiscountAmount, TaxLabel = o.TaxLabel, TaxPercent = o.TaxPercent, TaxAmount = o.TaxAmount,
            TotalAmount = o.TotalAmount, Currency = o.Currency, CreditDays = o.Kind == SubscriptionOrderKind.Upgrade ? o.CreditDays : 0,
            Status = o.Status.ToString(), ExpiresAt = o.ExpiresAt, CreatedAt = o.CreatedAt, LastRejectionReason = rejection,
        };
    }

    public class PaymentDto
    {
        public int PaymentId { get; set; }
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string? OrganizationCode { get; set; }
        public string OrganizationStatus { get; set; } = string.Empty;
        public string PlanName { get; set; } = string.Empty;
        public string BillingCycle { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public decimal ExpectedAmount { get; set; }
        public string Currency { get; set; } = "INR";
        public string Utr { get; set; } = string.Empty;
        public DateTime PaidOn { get; set; }
        public DateTime SubmittedAt { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? RejectionReason { get; set; }
        public DateTime? VerifiedAt { get; set; }
        public string ProofContentType { get; set; } = string.Empty;
        public long ProofSizeBytes { get; set; }
        /// <summary>"Manual" (screenshot uploaded) or "YOUPI" (detected by the gateway, no screenshot).</summary>
        public string Source { get; set; } = SubscriptionPaymentSource.Manual;
        public bool HasProof => ProofSizeBytes > 0;
        public string? InvoiceNumber { get; set; }
        public int? InvoiceId { get; set; }
    }

    public class PaymentListQuery
    {
        public string? Status { get; set; }
        public string? Search { get; set; }
        public int? OrganizationId { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class PaymentListDto : PagedDto<PaymentDto>
    {
        public Dictionary<string, int> Counts { get; set; } = new();
    }

    public class InvoiceDto
    {
        public int InvoiceId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateTime IssuedAt { get; set; }
        public int OrganizationId { get; set; }
        public string BuyerName { get; set; } = string.Empty;
        public string? BuyerCode { get; set; }
        public string? BuyerAddress { get; set; }
        public string? BuyerGstNumber { get; set; }
        public string? BuyerEmail { get; set; }
        public string SellerName { get; set; } = string.Empty;
        public string? SellerAddress { get; set; }
        public string? SellerGstNumber { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public string BillingCycle { get; set; } = string.Empty;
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
        public string Status { get; set; } = string.Empty;
        public DateTime? EmailedAt { get; set; }
        public string OrderNumber { get; set; } = string.Empty;

        public static InvoiceDto From(SubscriptionInvoice i) => new()
        {
            InvoiceId = i.InvoiceId, InvoiceNumber = i.InvoiceNumber, IssuedAt = i.IssuedAt, OrganizationId = i.OrganizationId,
            BuyerName = i.BuyerName, BuyerCode = i.BuyerCode, BuyerAddress = i.BuyerAddress, BuyerGstNumber = i.BuyerGstNumber, BuyerEmail = i.BuyerEmail,
            SellerName = i.SellerName, SellerAddress = i.SellerAddress, SellerGstNumber = i.SellerGstNumber, PlanName = i.PlanName,
            BillingCycle = i.BillingCycle.ToString(), PeriodStart = i.PeriodStart, PeriodEnd = i.PeriodEnd, BaseAmount = i.BaseAmount,
            DiscountAmount = i.DiscountAmount, TaxLabel = i.TaxLabel, TaxPercent = i.TaxPercent, TaxAmount = i.TaxAmount, TotalAmount = i.TotalAmount,
            Currency = i.Currency, PaymentReference = i.PaymentReference, Status = i.Status, EmailedAt = i.EmailedAt,
            OrderNumber = i.Order?.OrderNumber ?? string.Empty,
        };
    }

    public class InvoiceListQuery
    {
        public string? Search { get; set; }
        public int? OrganizationId { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class HistoryDto
    {
        public long Id { get; set; }
        public string Action { get; set; } = string.Empty;
        public string? FromStatus { get; set; }
        public string? ToStatus { get; set; }
        public string? FromPlan { get; set; }
        public string? ToPlan { get; set; }
        public DateTime? PeriodStart { get; set; }
        public DateTime? PeriodEnd { get; set; }
        public string? OrderNumber { get; set; }
        public string ActorType { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class UsageDto
    {
        public int Students { get; set; }
        public int Mentors { get; set; }
        public int Employees { get; set; }
        public int Branches { get; set; }
        public int Courses { get; set; }
        public int Batches { get; set; }
    }

    public class OrganizationSubscriptionDto
    {
        public int OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string? OrganizationCode { get; set; }
        public string SubscriptionPolicy { get; set; } = string.Empty;
        public string TimeZone { get; set; } = "Asia/Kolkata";
        public SubscriptionListItemDto? Subscription { get; set; }
        public SubscriptionPlanDto? Plan { get; set; }
        public string Access { get; set; } = "Full";
        public UsageDto Usage { get; set; } = new();
        public OrderDto? OpenOrder { get; set; }
        public CheckoutPaymentDetailsDto? PaymentDetails { get; set; }
        public List<SubscriptionPlanDto> AvailablePlans { get; set; } = new();
        public bool TrialAvailable { get; set; }
    }

    public partial class SubscriptionBillingService
    {
        // =====================================================================
        // Subscriptions
        // =====================================================================

        public async Task<SubscriptionListDto> ListSubscriptionsAsync(SubscriptionListQuery q, CancellationToken ct = default)
        {
            var page = Math.Max(1, q.Page);
            var pageSize = Math.Clamp(q.PageSize, 1, 100);
            var all = await LoadSubscriptionItemsAsync(null, ct);

            var summary = new Dictionary<string, int>
            {
                ["Total"] = all.Count,
                ["Active"] = all.Count(s => s.Status == nameof(SubscriptionStatus.Active)),
                ["Trial"] = all.Count(s => s.Status == nameof(SubscriptionStatus.Trial)),
                ["ExpiringSoon"] = all.Count(s => s.ExpiringSoon),
                ["Expired"] = all.Count(s => s.Status == nameof(SubscriptionStatus.Expired)),
                ["GracePeriod"] = all.Count(s => s.Status == nameof(SubscriptionStatus.GracePeriod)),
                ["PendingPayments"] = await _db.SubscriptionPayments.CountAsync(p => p.Status == PlatformPaymentStatus.PendingVerification, ct),
                ["Suspended"] = all.Count(s => s.Status == nameof(SubscriptionStatus.Suspended)),
                ["Cancelled"] = all.Count(s => s.Status == nameof(SubscriptionStatus.Cancelled)),
            };

            IEnumerable<SubscriptionListItemDto> rows = all;
            if (!string.IsNullOrWhiteSpace(q.Status)) rows = rows.Where(s => string.Equals(s.Status, q.Status.Trim(), StringComparison.OrdinalIgnoreCase));
            if (q.PlanId is int planId) rows = rows.Where(s => s.PlanId == planId);
            if (q.ExpiringSoon) rows = rows.Where(s => s.ExpiringSoon);
            if (!string.IsNullOrWhiteSpace(q.Search))
            {
                var term = q.Search.Trim();
                rows = rows.Where(s => s.OrganizationName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (s.OrganizationCode ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase)
                    || s.PlanName.Contains(term, StringComparison.OrdinalIgnoreCase));
            }
            var list = rows.OrderBy(s => s.ExpiringSoon ? 0 : 1).ThenBy(s => s.ExpiryDate).ToList();
            return new SubscriptionListDto
            {
                Data = list.Skip((page - 1) * pageSize).Take(pageSize).ToList(), TotalRecords = list.Count, Page = page, PageSize = pageSize, Summary = summary,
            };
        }

        public async Task<SubscriptionListItemDto> GetSubscriptionAsync(int subscriptionId, CancellationToken ct = default) =>
            (await LoadSubscriptionItemsAsync(subscriptionId, ct)).FirstOrDefault() ?? throw BillingException.NotFound("Subscription");

        /// <summary>
        /// Subscriptions with their effective status (computed now, so a lagging background job
        /// never shows an expired subscription as active). Loaded in memory: one row per organization.
        /// </summary>
        private async Task<List<SubscriptionListItemDto>> LoadSubscriptionItemsAsync(int? subscriptionId, CancellationToken ct)
        {
            var now = Now;
            var rows = await _db.Subscriptions.AsNoTracking()
                .Where(s => subscriptionId == null || s.SubscriptionId == subscriptionId)
                .Select(s => new
                {
                    S = s,
                    s.Organization!.OrganizationName, s.Organization.OrganizationCode, OrgStatus = s.Organization.Status, s.Organization.SubscriptionPolicy,
                    GraceDays = s.Plan != null ? s.Plan.GraceDays : 0,
                    LatestOrderStatus = _db.SubscriptionOrders.Where(o => o.OrganizationId == s.OrganizationId)
                        .OrderByDescending(o => o.OrderId).Select(o => (SubscriptionOrderStatus?)o.Status).FirstOrDefault(),
                    ScheduledPlanName = _db.SubscriptionPlans.Where(p => p.PlanId == s.ScheduledPlanId).Select(p => p.Name).FirstOrDefault(),
                }).ToListAsync(ct);

            // Only the newest subscription of each organization is current.
            return rows.GroupBy(r => r.S.OrganizationId).Select(g => g.OrderByDescending(r => r.S.SubscriptionId).First())
                .Where(r => subscriptionId == null || r.S.SubscriptionId == subscriptionId)
                .Select(r =>
                {
                    var effective = SubscriptionRules.EffectiveStatus(r.S, r.GraceDays, now);
                    var remaining = BillingMath.RemainingDays(r.S.ExpiryDate, now);
                    return new SubscriptionListItemDto
                    {
                        SubscriptionId = r.S.SubscriptionId, OrganizationId = r.S.OrganizationId, OrganizationName = r.OrganizationName,
                        OrganizationCode = r.OrganizationCode, OrganizationStatus = r.OrgStatus.ToString(), SubscriptionPolicy = r.SubscriptionPolicy.ToString(),
                        PlanId = r.S.PlanId, PlanName = r.S.PlanName, BillingCycle = r.S.BillingCycle.ToString(), Amount = r.S.Price, Currency = r.S.Currency,
                        StartDate = r.S.StartDate, ExpiryDate = r.S.ExpiryDate,
                        GraceEndsAt = effective == SubscriptionStatus.GracePeriod ? r.S.GraceEndsAt ?? r.S.ExpiryDate.AddDays(r.GraceDays) : null,
                        RemainingDays = effective is SubscriptionStatus.Active or SubscriptionStatus.Trial ? remaining : 0,
                        ExpiringSoon = effective is SubscriptionStatus.Active or SubscriptionStatus.Trial && remaining <= _options.ExpiringSoonDays,
                        Status = effective.ToString(), PaymentStatus = PaymentLabel(r.LatestOrderStatus),
                        ScheduledPlanName = r.ScheduledPlanName, ScheduledChangeAt = r.S.ScheduledChangeAt, CancelReason = r.S.CancelReason,
                    };
                }).ToList();
        }

        private static string PaymentLabel(SubscriptionOrderStatus? status) => status switch
        {
            SubscriptionOrderStatus.AwaitingPayment => "Awaiting payment",
            SubscriptionOrderStatus.PendingVerification => "Pending verification",
            SubscriptionOrderStatus.Paid => "Verified, awaiting approval",
            SubscriptionOrderStatus.Completed => "Paid",
            SubscriptionOrderStatus.Rejected => "Rejected",
            SubscriptionOrderStatus.Expired => "Checkout expired",
            SubscriptionOrderStatus.Cancelled => "Cancelled",
            _ => "—"
        };

        public async Task<List<HistoryDto>> HistoryAsync(int subscriptionId, CancellationToken ct = default)
        {
            var organizationId = await _db.Subscriptions.Where(s => s.SubscriptionId == subscriptionId).Select(s => (int?)s.OrganizationId).FirstOrDefaultAsync(ct)
                ?? throw BillingException.NotFound("Subscription");
            var plans = await _db.SubscriptionPlans.AsNoTracking().ToDictionaryAsync(p => p.PlanId, p => p.Name, ct);
            var orders = await _db.SubscriptionOrders.AsNoTracking().Where(o => o.OrganizationId == organizationId)
                .ToDictionaryAsync(o => o.OrderId, o => o.OrderNumber, ct);
            return (await _db.SubscriptionHistories.AsNoTracking().Where(h => h.OrganizationId == organizationId)
                    .OrderByDescending(h => h.CreatedAt).ThenByDescending(h => h.Id).Take(200).ToListAsync(ct))
                .Select(h => new HistoryDto
                {
                    Id = h.Id, Action = h.Action, FromStatus = h.FromStatus, ToStatus = h.ToStatus,
                    FromPlan = h.FromPlanId is int f ? plans.GetValueOrDefault(f) : null, ToPlan = h.ToPlanId is int t ? plans.GetValueOrDefault(t) : null,
                    PeriodStart = h.PeriodStart, PeriodEnd = h.PeriodEnd, OrderNumber = h.OrderId is int o ? orders.GetValueOrDefault(o) : null,
                    ActorType = h.ActorType, Notes = h.Notes, CreatedAt = h.CreatedAt,
                }).ToList();
        }

        public async Task<UsageDto> UsageAsync(int organizationId, CancellationToken ct = default) => new()
        {
            Students = await _db.Students.CountAsync(s => s.OrganizationId == organizationId, ct),
            Mentors = await _db.Mentors.CountAsync(m => m.OrganizationId == organizationId, ct),
            Employees = await _db.Employees.CountAsync(e => e.OrganizationId == organizationId, ct),
            Branches = await _db.Branches.CountAsync(b => b.OrganizationId == organizationId, ct),
            Courses = await _db.Courses.CountAsync(c => c.OrganizationId == organizationId && !c.IsArchived, ct),
            Batches = await _db.Batches.CountAsync(b => b.OrganizationId == organizationId, ct),
        };

        /// <summary>The organization's own view (also used by the Super Admin).</summary>
        public async Task<OrganizationSubscriptionDto> GetOrganizationSubscriptionAsync(int organizationId, CancellationToken ct = default)
        {
            var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("Organization");
            var current = await CurrentSubscriptionAsync(organizationId, tracked: false, ct);
            var item = current == null ? null : (await LoadSubscriptionItemsAsync(current.SubscriptionId, ct)).FirstOrDefault();
            var plan = current?.PlanId is int pid ? await _db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == pid, ct) : null;
            var open = await _db.SubscriptionOrders.AsNoTracking().Where(o => o.OrganizationId == organizationId &&
                    (o.Status == SubscriptionOrderStatus.AwaitingPayment || o.Status == SubscriptionOrderStatus.PendingVerification ||
                     o.Status == SubscriptionOrderStatus.Rejected || o.Status == SubscriptionOrderStatus.Paid))
                .OrderByDescending(o => o.OrderId).FirstOrDefaultAsync(ct);
            string? rejection = open?.Status == SubscriptionOrderStatus.Rejected
                ? await _db.SubscriptionPayments.Where(p => p.OrderId == open.OrderId && p.Status == PlatformPaymentStatus.Rejected)
                    .OrderByDescending(p => p.PaymentId).Select(p => p.RejectionReason).FirstOrDefaultAsync(ct)
                : null;
            var access = org.SubscriptionPolicy == OrganizationSubscriptionPolicy.Legacy || item == null
                ? EffectiveAccess.Full
                : SubscriptionRules.Access(Enum.Parse<SubscriptionStatus>(item.Status));

            return new OrganizationSubscriptionDto
            {
                OrganizationId = org.OrganizationId, OrganizationName = org.OrganizationName, OrganizationCode = org.OrganizationCode,
                SubscriptionPolicy = org.SubscriptionPolicy.ToString(), TimeZone = org.TimeZone, Subscription = item,
                Plan = plan == null ? null : SubscriptionPlanService.ToDto(plan, 0), Access = access.ToString(),
                Usage = await UsageAsync(organizationId, ct), OpenOrder = open == null ? null : OrderDto.From(open, rejection),
                PaymentDetails = await _settings.GetCheckoutDetailsAsync(ct),
                AvailablePlans = (await _db.SubscriptionPlans.AsNoTracking().Where(p => p.Status == SubscriptionPlanStatus.Active)
                    .OrderBy(p => p.SortOrder).ThenBy(p => p.MonthlyPrice).ToListAsync(ct)).Select(p => SubscriptionPlanService.ToDto(p, 0)).ToList(),
                TrialAvailable = !await _db.SubscriptionOrders.AnyAsync(o => o.OrganizationId == organizationId && o.Kind == SubscriptionOrderKind.Trial
                    && o.Status != SubscriptionOrderStatus.Cancelled, ct),
            };
        }

        public async Task<OrderDto> GetOrderAsync(int orderId, CancellationToken ct = default)
        {
            var o = await _db.SubscriptionOrders.AsNoTracking().Include(x => x.Organization).FirstOrDefaultAsync(x => x.OrderId == orderId, ct)
                ?? throw BillingException.NotFound("Order");
            var rejection = await _db.SubscriptionPayments.Where(p => p.OrderId == orderId && p.Status == PlatformPaymentStatus.Rejected)
                .OrderByDescending(p => p.PaymentId).Select(p => p.RejectionReason).FirstOrDefaultAsync(ct);
            return OrderDto.From(o, o.Status == SubscriptionOrderStatus.Rejected ? rejection : null);
        }

        // =====================================================================
        // Payments
        // =====================================================================

        public async Task<PaymentListDto> ListPaymentsAsync(PaymentListQuery q, CancellationToken ct = default)
        {
            var page = Math.Max(1, q.Page);
            var pageSize = Math.Clamp(q.PageSize, 1, 100);
            var query = _db.SubscriptionPayments.AsNoTracking();
            if (q.OrganizationId is int org) query = query.Where(p => p.OrganizationId == org);

            var counts = await query.GroupBy(p => p.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
            if (!string.IsNullOrWhiteSpace(q.Status))
            {
                if (!Enum.TryParse<PlatformPaymentStatus>(q.Status.Trim(), true, out var status))
                    throw BillingException.Invalid("status", "Unknown payment status.");
                query = query.Where(p => p.Status == status);
            }
            if (!string.IsNullOrWhiteSpace(q.Search))
            {
                var term = q.Search.Trim();
                query = query.Where(p => p.Utr.Contains(term) || p.Organization!.OrganizationName.Contains(term) ||
                                         (p.Organization.OrganizationCode != null && p.Organization.OrganizationCode.Contains(term)) ||
                                         p.Order!.OrderNumber.Contains(term));
            }

            var total = await query.CountAsync(ct);
            var data = await ProjectPayments(query.OrderByDescending(p => p.SubmittedAt).ThenByDescending(p => p.PaymentId)
                .Skip((page - 1) * pageSize).Take(pageSize)).ToListAsync(ct);
            return new PaymentListDto
            {
                Data = data, TotalRecords = total, Page = page, PageSize = pageSize,
                Counts = Enum.GetValues<PlatformPaymentStatus>().ToDictionary(s => s.ToString(), s => counts.FirstOrDefault(c => c.Key == s)?.Count ?? 0),
            };
        }

        public async Task<PaymentDto> GetPaymentAsync(int paymentId, int? organizationId = null, CancellationToken ct = default) =>
            await ProjectPayments(_db.SubscriptionPayments.AsNoTracking()
                    .Where(p => p.PaymentId == paymentId && (organizationId == null || p.OrganizationId == organizationId)))
                .FirstOrDefaultAsync(ct) ?? throw BillingException.NotFound("Payment");

        private IQueryable<PaymentDto> ProjectPayments(IQueryable<SubscriptionPayment> query) => query.Select(p => new PaymentDto
        {
            PaymentId = p.PaymentId, OrderId = p.OrderId, OrderNumber = p.Order!.OrderNumber, OrganizationId = p.OrganizationId,
            OrganizationName = p.Organization!.OrganizationName, OrganizationCode = p.Organization.OrganizationCode,
            OrganizationStatus = p.Organization.Status.ToString(), PlanName = p.Order.PlanName, BillingCycle = p.Order.BillingCycle.ToString(),
            Kind = p.Order.Kind.ToString(), Amount = p.Amount, ExpectedAmount = p.Order.TotalAmount, Currency = p.Order.Currency, Utr = p.Utr,
            PaidOn = p.PaidOn, SubmittedAt = p.SubmittedAt, Status = p.Status.ToString(), RejectionReason = p.RejectionReason, VerifiedAt = p.VerifiedAt,
            ProofContentType = p.ProofContentType, ProofSizeBytes = p.ProofSizeBytes, Source = p.Source,
            InvoiceNumber = _db.SubscriptionInvoices.Where(i => i.PaymentId == p.PaymentId).Select(i => i.InvoiceNumber).FirstOrDefault(),
            InvoiceId = _db.SubscriptionInvoices.Where(i => i.PaymentId == p.PaymentId).Select(i => (int?)i.InvoiceId).FirstOrDefault(),
        });

        /// <summary>The payment screenshot from private storage. organizationId limits it to the owner.</summary>
        public async Task<(Stream Content, string ContentType)?> OpenProofAsync(int paymentId, int? organizationId = null, CancellationToken ct = default)
        {
            var p = await _db.SubscriptionPayments.AsNoTracking()
                .Where(x => x.PaymentId == paymentId && (organizationId == null || x.OrganizationId == organizationId))
                .Select(x => new { x.ProofPath, x.ProofContentType }).FirstOrDefaultAsync(ct);
            if (p == null || string.IsNullOrEmpty(p.ProofPath)) return null;   // YOUPI-detected payments have no screenshot
            var stream = _storage.OpenRead(p.ProofPath);
            return stream == null ? null : (stream, p.ProofContentType);
        }

        // =====================================================================
        // Invoices
        // =====================================================================

        private IQueryable<SubscriptionInvoice> FilterInvoices(InvoiceListQuery q)
        {
            var query = _db.SubscriptionInvoices.AsNoTracking().Include(i => i.Order).AsQueryable();
            if (q.OrganizationId is int org) query = query.Where(i => i.OrganizationId == org);
            if (q.From is { } from) { var f = from.Date; query = query.Where(i => i.IssuedAt >= f); }
            if (q.To is { } to) { var t = to.Date.AddDays(1); query = query.Where(i => i.IssuedAt < t); }
            if (!string.IsNullOrWhiteSpace(q.Search))
            {
                var term = q.Search.Trim();
                query = query.Where(i => i.InvoiceNumber.Contains(term) || i.BuyerName.Contains(term) ||
                                         (i.BuyerCode != null && i.BuyerCode.Contains(term)) || (i.PaymentReference != null && i.PaymentReference.Contains(term)));
            }
            return query.OrderByDescending(i => i.IssuedAt).ThenByDescending(i => i.InvoiceId);
        }

        public async Task<PagedDto<InvoiceDto>> ListInvoicesAsync(InvoiceListQuery q, CancellationToken ct = default)
        {
            var page = Math.Max(1, q.Page);
            var pageSize = Math.Clamp(q.PageSize, 1, 100);
            var query = FilterInvoices(q);
            return new PagedDto<InvoiceDto>
            {
                TotalRecords = await query.CountAsync(ct), Page = page, PageSize = pageSize,
                Data = (await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct)).Select(InvoiceDto.From).ToList(),
            };
        }

        public async Task<InvoiceDto> GetInvoiceAsync(int invoiceId, int? organizationId = null, CancellationToken ct = default) =>
            InvoiceDto.From(await InvoiceEntityAsync(invoiceId, organizationId, ct));

        public async Task<(byte[] Pdf, string FileName)> InvoicePdfAsync(int invoiceId, int? organizationId = null, CancellationToken ct = default)
        {
            var invoice = await InvoiceEntityAsync(invoiceId, organizationId, ct);
            return (_pdf.Render(invoice, await InvoiceIssuerAsync(ct)), $"{invoice.InvoiceNumber}.pdf");
        }

        /// <summary>
        /// Pirnav (the platform owner) as the invoice issuer: logo from Settings → Branding, support email, phone
        /// and website from Settings → General. Read-only; missing or unreadable settings fall back to the wordmark.
        /// </summary>
        private async Task<InvoiceIssuer> InvoiceIssuerAsync(CancellationToken ct)
        {
            try
            {
                var rows = await _db.PlatformSettings.AsNoTracking().Where(s => s.Key == "general" || s.Key == "branding")
                    .ToDictionaryAsync(s => s.Key, s => s.ValueJson, ct);
                T Read<T>(string key) where T : new()
                {
                    try { return rows.TryGetValue(key, out var json) && !string.IsNullOrWhiteSpace(json)
                        ? System.Text.Json.JsonSerializer.Deserialize<T>(json, Operations.OperationsJson.Options) ?? new T() : new T(); }
                    catch (System.Text.Json.JsonException) { return new T(); }
                }
                var general = Read<Operations.GeneralSettings>("general");
                var branding = Read<Operations.BrandingSettings>("branding");

                byte[]? logo = null;
                var stream = branding.LogoPath == null ? null : _storage.OpenRead(branding.LogoPath);
                if (stream != null)
                    await using (stream)
                    {
                        if (stream.Length <= 2 * 1024 * 1024)
                        {
                            using var ms = new MemoryStream();
                            await stream.CopyToAsync(ms, ct);
                            logo = ms.ToArray();
                        }
                    }

                string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
                return new InvoiceIssuer(Logo: logo, SupportEmail: Clean(general.SupportEmail), SupportPhone: Clean(general.SupportPhone), Website: Clean(general.Website));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Invoice issuer branding could not be loaded; using the Pirnav wordmark");
                return new InvoiceIssuer();
            }
        }

        public async Task EmailInvoiceAsync(int invoiceId, int superAdminId, CancellationToken ct = default)
        {
            var invoice = await _db.SubscriptionInvoices.Include(i => i.Order).Include(i => i.Payment).FirstOrDefaultAsync(i => i.InvoiceId == invoiceId, ct)
                ?? throw BillingException.NotFound("Invoice");
            var to = await _db.Organizations.Where(o => o.OrganizationId == invoice.OrganizationId).Select(o => o.Email).FirstAsync(ct);
            try
            {
                await _email.SendEmailWithAttachmentAsync(to, $"Kini EduHub invoice {invoice.InvoiceNumber}",
                    $"<p>Please find attached invoice {System.Net.WebUtility.HtmlEncode(invoice.InvoiceNumber)} for {System.Net.WebUtility.HtmlEncode(invoice.PlanName)}.</p>",
                    _pdf.Render(invoice, await InvoiceIssuerAsync(ct)), $"{invoice.InvoiceNumber}.pdf");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Invoice email for {InvoiceNumber} failed", invoice.InvoiceNumber);
                throw new BillingException(502, "EMAIL_FAILED", "The invoice email could not be sent. Try again later.");
            }
            invoice.EmailedAt = Now;
            _audit.Add("Invoice.Emailed", superAdminId, null, invoice.InvoiceNumber, "Organization", invoice.OrganizationId.ToString());
            await _db.SaveChangesAsync(ct);
        }

        public async Task<(string FileName, byte[] Content)> ExportInvoicesCsvAsync(InvoiceListQuery q, int superAdminId, CancellationToken ct = default)
        {
            var rows = await FilterInvoices(q).Take(10_000).ToListAsync(ct);
            var csv = new StringBuilder();
            string C(string? v) => OrganizationLifecycleService.Csv(v);
            string D(decimal v) => C(v.ToString("0.00", CultureInfo.InvariantCulture));
            csv.AppendLine(string.Join(",", new[] { "Invoice", "Date", "Organization", "Code", "Plan", "Cycle", "Period start", "Period end",
                "Base", "Discount", "Tax", "Total", "Currency", "UTR", "Status" }.Select(C)));
            foreach (var i in rows)
                csv.AppendLine(string.Join(",", new[]
                {
                    C(i.InvoiceNumber), C(i.IssuedAt.ToString("yyyy-MM-dd")), C(i.BuyerName), C(i.BuyerCode), C(i.PlanName), C(i.BillingCycle.ToString()),
                    C(i.PeriodStart.ToString("yyyy-MM-dd")), C(i.PeriodEnd.ToString("yyyy-MM-dd")), D(i.BaseAmount), D(i.DiscountAmount), D(i.TaxAmount),
                    D(i.TotalAmount), C(i.Currency), C(i.PaymentReference), C(i.Status),
                }));
            _audit.Add("Invoice.Exported", superAdminId, null, $"{rows.Count} invoices exported", "SubscriptionInvoice", null);
            await _db.SaveChangesAsync(ct);
            return ($"subscription-invoices-{Now:yyyyMMdd-HHmm}.csv", Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray());
        }

        private async Task<SubscriptionInvoice> InvoiceEntityAsync(int invoiceId, int? organizationId, CancellationToken ct) =>
            await _db.SubscriptionInvoices.AsNoTracking().Include(i => i.Order).Include(i => i.Payment)
                .FirstOrDefaultAsync(i => i.InvoiceId == invoiceId && (organizationId == null || i.OrganizationId == organizationId), ct)
            ?? throw BillingException.NotFound("Invoice");
    }
}
