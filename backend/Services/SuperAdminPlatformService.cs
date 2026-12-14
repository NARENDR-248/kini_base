using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.SuperAdmin;
using TalentSphereAPI.Services.Access;

namespace TalentSphereAPI.Services
{
    public class SuperAdminPlatformDashboardDto
    {
        // Kept from the previous /api/v1/super-admin/dashboard response.
        public int TotalOrganizations { get; set; }
        public int TotalUsers { get; set; }
        public int TotalEmployees { get; set; }
        /// <summary>Organizations with a subscription that is active today (previously: every organization).</summary>
        public int ActiveOrganizations { get; set; }

        public int TotalStudents { get; set; }
        public int TotalMentors { get; set; }
        public int TotalCourses { get; set; }
        public int ActiveSubscriptions { get; set; }
        /// <summary>Active subscriptions that end within the next 30 days.</summary>
        public int ExpiringSubscriptions { get; set; }
        /// <summary>Verified Kini EduHub subscription payments this calendar month (UTC). Phase 4: real collections, not prices.</summary>
        public decimal SubscriptionRevenueThisMonth { get; set; }
        /// <summary>All verified subscription payments ever collected.</summary>
        public decimal SubscriptionRevenueTotal { get; set; }
        /// <summary>Subscription payments waiting for Super Admin verification.</summary>
        public int PendingPlatformPayments { get; set; }
        public string Currency { get; set; } = "INR";
        public List<RecentOrganizationDto> RecentOrganizations { get; set; } = new();
        public DateTime GeneratedAt { get; set; }

        // ---- Full dashboard, all from real records ----
        public int PendingApprovals { get; set; }
        public int SuspendedOrganizations { get; set; }
        public int RejectedOrganizations { get; set; }
        /// <summary>Organizations that had a subscription but none is current now.</summary>
        public int ExpiredSubscriptions { get; set; }
        /// <summary>Verified subscription payments in the last 12 calendar months.</summary>
        public decimal SubscriptionRevenueLast12Months { get; set; }

        /// <summary>Last 12 calendar months, oldest first (yyyy-MM).</summary>
        public List<MonthlyPointDto> MonthlyRevenue { get; set; } = new();
        public List<MonthlyPointDto> OrganizationGrowth { get; set; } = new();
        /// <summary>New course enrollments per month (students have no creation date).</summary>
        public List<MonthlyPointDto> EnrollmentGrowth { get; set; } = new();
        public List<NamedCountDto> PlanDistribution { get; set; } = new();
        public List<NamedCountDto> OrganizationStatus { get; set; } = new();

        public List<RecentOrganizationDto> PendingApprovalsList { get; set; } = new();
        public List<UpcomingRenewalDto> UpcomingRenewals { get; set; } = new();
        public List<SuperAdminAuditLogDto> RecentActivity { get; set; } = new();

        /// <summary>False when the viewer lacks revenue.view: money figures are blanked, not just hidden.</summary>
        public bool CanViewRevenue { get; set; } = true;
        /// <summary>False when the viewer lacks audit.view: recent activity is left out.</summary>
        public bool CanViewAudit { get; set; } = true;
    }

    public class MonthlyPointDto
    {
        public string Month { get; set; } = string.Empty; // yyyy-MM
        public decimal Value { get; set; }
    }

    public class NamedCountDto
    {
        public string Name { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class UpcomingRenewalDto
    {
        public int SubscriptionId { get; set; }
        public int OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string PlanName { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public DateTime ExpiryDate { get; set; }
        public int DaysLeft { get; set; }
    }

    public class RecentOrganizationDto
    {
        public int OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
        public string? PlanName { get; set; }
        /// <summary>"Active", "Expired" or "No subscription".</summary>
        public string SubscriptionStatus { get; set; } = "No subscription";
    }

    public class PagedAuditLogDto
    {
        public List<SuperAdminAuditLogDto> Data { get; set; } = new();
        public int TotalRecords { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public interface ISuperAdminPlatformService
    {
        Task<SuperAdminPlatformDashboardDto> GetDashboardAsync(CancellationToken ct = default);
        Task<PagedAuditLogDto> GetAuditLogsAsync(int page, int pageSize, string? action, string? search, CancellationToken ct = default);
    }

    /// <summary>Platform-wide figures for the Super Admin, all read from real records.</summary>
    public class SuperAdminPlatformService : ISuperAdminPlatformService
    {
        public const int ExpiringWithinDays = 30;

        private readonly ApplicationDbContext _context;
        private readonly TimeProvider _clock;

        public SuperAdminPlatformService(ApplicationDbContext context, TimeProvider? clock = null)
        {
            _context = context;
            _clock = clock ?? TimeProvider.System;
        }

        /// <summary>
        /// The dashboard is open to every platform role (dashboard.view), but revenue and the audit trail
        /// are not: strip them on the server for viewers without revenue.view / audit.view.
        /// </summary>
        public static SuperAdminPlatformDashboardDto ForViewer(SuperAdminPlatformDashboardDto d, PlatformAccess access)
        {
            d.CanViewRevenue = access.Has(PlatformPermissionCodes.RevenueView);
            d.CanViewAudit = access.Has(PlatformPermissionCodes.AuditView);
            if (!d.CanViewRevenue)
            {
                d.SubscriptionRevenueThisMonth = 0;
                d.SubscriptionRevenueTotal = 0;
                d.SubscriptionRevenueLast12Months = 0;
                d.MonthlyRevenue = new();
                foreach (var r in d.UpcomingRenewals) r.Price = 0;
            }
            if (!access.Has(PlatformPermissionCodes.PaymentsView)) d.PendingPlatformPayments = 0;
            if (!d.CanViewAudit) d.RecentActivity = new();
            return d;
        }

        public async Task<SuperAdminPlatformDashboardDto> GetDashboardAsync(CancellationToken ct = default)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var expiringBy = now.AddDays(ExpiringWithinDays);

            var activeSubs = _context.Subscriptions.AsNoTracking()
                .Where(s => s.IsActive && s.StartDate <= now && s.ExpiryDate > now);

            var dashboard = new SuperAdminPlatformDashboardDto
            {
                TotalOrganizations = await _context.Organizations.CountAsync(ct),
                TotalUsers = await _context.Users.CountAsync(ct),
                TotalEmployees = await _context.Employees.CountAsync(ct),
                TotalStudents = await _context.Students.CountAsync(ct),
                TotalMentors = await _context.Mentors.CountAsync(ct),
                TotalCourses = await _context.Courses.CountAsync(ct),
                ActiveSubscriptions = await activeSubs.CountAsync(ct),
                ActiveOrganizations = await activeSubs.Select(s => s.OrganizationId).Distinct().CountAsync(ct),
                ExpiringSubscriptions = await activeSubs.CountAsync(s => s.ExpiryDate <= expiringBy, ct),
                // Phase 4: collected money = verified platform payments only (never prices, never student fees).
                SubscriptionRevenueThisMonth = await VerifiedPayments()
                    .Where(p => p.VerifiedAt >= monthStart && p.VerifiedAt <= now)
                    .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m,
                SubscriptionRevenueTotal = await VerifiedPayments().SumAsync(p => (decimal?)p.Amount, ct) ?? 0m,
                PendingPlatformPayments = await _context.SubscriptionPayments.CountAsync(p => p.Status == Models.PlatformPaymentStatus.PendingVerification, ct),
                GeneratedAt = now
            };

            var recent = await _context.Organizations.AsNoTracking()
                .OrderByDescending(o => o.CreatedDate).ThenByDescending(o => o.OrganizationId)
                .Take(5)
                .Select(o => new
                {
                    o.OrganizationId,
                    o.OrganizationName,
                    o.CreatedDate,
                    Latest = o.Subscriptions
                        .OrderByDescending(s => s.ExpiryDate)
                        .Select(s => new { s.PlanName, s.IsActive, s.StartDate, s.ExpiryDate })
                        .FirstOrDefault()
                })
                .ToListAsync(ct);

            dashboard.RecentOrganizations = recent.Select(o => new RecentOrganizationDto
            {
                OrganizationId = o.OrganizationId,
                OrganizationName = o.OrganizationName,
                CreatedDate = o.CreatedDate,
                PlanName = o.Latest?.PlanName,
                SubscriptionStatus = o.Latest == null
                    ? "No subscription"
                    : o.Latest.IsActive && o.Latest.StartDate <= now && o.Latest.ExpiryDate > now ? "Active" : "Expired"
            }).ToList();

            await AddLifecycleAndChartsAsync(dashboard, now, expiringBy, ct);
            return dashboard;
        }

        private async Task AddLifecycleAndChartsAsync(SuperAdminPlatformDashboardDto d, DateTime now, DateTime expiringBy, CancellationToken ct)
        {
            var statusCounts = await _context.Organizations.AsNoTracking()
                .GroupBy(o => o.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
            int Count(Models.OrganizationStatus st) => statusCounts.FirstOrDefault(c => c.Key == st)?.Count ?? 0;
            d.PendingApprovals = Count(Models.OrganizationStatus.PendingApproval);
            d.SuspendedOrganizations = Count(Models.OrganizationStatus.Suspended);
            d.RejectedOrganizations = Count(Models.OrganizationStatus.Rejected);
            d.OrganizationStatus = Enum.GetValues<Models.OrganizationStatus>()
                .Select(st => new NamedCountDto { Name = st.ToString(), Count = Count(st) }).ToList();

            d.ExpiredSubscriptions = await _context.Organizations.AsNoTracking()
                .Where(o => o.Subscriptions.Any() && !o.Subscriptions.Any(s => s.IsActive && s.StartDate <= now && s.ExpiryDate > now))
                .CountAsync(ct);

            var firstMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11);
            var months = Enumerable.Range(0, 12).Select(i => firstMonth.AddMonths(i)).ToList();

            var revenue = (await VerifiedPayments()
                    .Where(p => p.VerifiedAt >= firstMonth && p.VerifiedAt <= now)
                    .Select(p => new { p.VerifiedAt, p.Amount }).ToListAsync(ct))
                .GroupBy(p => new { p.VerifiedAt!.Value.Year, p.VerifiedAt.Value.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(p => p.Amount) }).ToList();
            d.MonthlyRevenue = months.Select(m => new MonthlyPointDto
            {
                Month = MonthKey(m),
                Value = revenue.FirstOrDefault(r => r.Year == m.Year && r.Month == m.Month)?.Total ?? 0m
            }).ToList();
            d.SubscriptionRevenueLast12Months = d.MonthlyRevenue.Sum(p => p.Value);

            var orgs = await _context.Organizations.AsNoTracking()
                .Where(o => o.CreatedDate >= firstMonth && o.CreatedDate <= now)
                .GroupBy(o => new { o.CreatedDate.Year, o.CreatedDate.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() }).ToListAsync(ct);
            d.OrganizationGrowth = months.Select(m => new MonthlyPointDto
            {
                Month = MonthKey(m),
                Value = orgs.FirstOrDefault(r => r.Year == m.Year && r.Month == m.Month)?.Count ?? 0
            }).ToList();

            var enrollments = await _context.StudentEnrollments.AsNoTracking()
                .Where(e => e.EnrolledAt >= firstMonth && e.EnrolledAt <= now)
                .GroupBy(e => new { e.EnrolledAt.Year, e.EnrolledAt.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() }).ToListAsync(ct);
            d.EnrollmentGrowth = months.Select(m => new MonthlyPointDto
            {
                Month = MonthKey(m),
                Value = enrollments.FirstOrDefault(r => r.Year == m.Year && r.Month == m.Month)?.Count ?? 0
            }).ToList();

            d.PlanDistribution = (await _context.Subscriptions.AsNoTracking()
                    .Where(s => s.IsActive && s.StartDate <= now && s.ExpiryDate > now)
                    .GroupBy(s => s.PlanName).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct))
                .Select(x => new NamedCountDto { Name = string.IsNullOrWhiteSpace(x.Key) ? "Unnamed plan" : x.Key, Count = x.Count })
                .OrderByDescending(x => x.Count).ToList();

            d.PendingApprovalsList = await _context.Organizations.AsNoTracking()
                .Where(o => o.Status == Models.OrganizationStatus.PendingApproval)
                .OrderBy(o => o.CreatedDate).Take(5)
                .Select(o => new RecentOrganizationDto
                {
                    OrganizationId = o.OrganizationId,
                    OrganizationName = o.OrganizationName,
                    CreatedDate = o.CreatedDate,
                    SubscriptionStatus = "Pending approval"
                }).ToListAsync(ct);

            d.UpcomingRenewals = (await _context.Subscriptions.AsNoTracking()
                    .Where(s => s.IsActive && s.StartDate <= now && s.ExpiryDate > now && s.ExpiryDate <= expiringBy)
                    .OrderBy(s => s.ExpiryDate).Take(5)
                    .Select(s => new { s.SubscriptionId, s.OrganizationId, OrganizationName = s.Organization!.OrganizationName, s.PlanName, s.Price, s.ExpiryDate })
                    .ToListAsync(ct))
                .Select(s => new UpcomingRenewalDto
                {
                    SubscriptionId = s.SubscriptionId,
                    OrganizationId = s.OrganizationId,
                    OrganizationName = s.OrganizationName,
                    PlanName = s.PlanName,
                    Price = s.Price,
                    ExpiryDate = s.ExpiryDate,
                    DaysLeft = Math.Max(0, (int)Math.Ceiling((s.ExpiryDate - now).TotalDays))
                }).ToList();

            d.RecentActivity = (await GetAuditLogsAsync(1, 8, null, null, ct)).Data;
        }

        private IQueryable<Models.SubscriptionPayment> VerifiedPayments() =>
            _context.SubscriptionPayments.AsNoTracking().Where(p => p.Status == Models.PlatformPaymentStatus.Verified && p.VerifiedAt != null);

        private static string MonthKey(DateTime m) => m.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

        public async Task<PagedAuditLogDto> GetAuditLogsAsync(int page, int pageSize, string? action, string? search, CancellationToken ct = default)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = _context.PlatformAuditLogs.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(action))
            {
                var a = action.Trim();
                query = query.Where(l => l.Action.StartsWith(a));
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(l =>
                    (l.ActorEmail != null && l.ActorEmail.Contains(term)) ||
                    (l.Details != null && l.Details.Contains(term)) ||
                    l.Action.Contains(term) ||
                    (l.IpAddress != null && l.IpAddress.Contains(term)));
            }

            var total = await query.CountAsync(ct);
            var rows = await query
                .OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.PlatformAuditLogId)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .Select(l => new SuperAdminAuditLogDto
                {
                    Id = l.PlatformAuditLogId,
                    CreatedAt = l.CreatedAt,
                    Action = l.Action,
                    ActorType = l.ActorType,
                    ActorId = l.ActorId,
                    ActorEmail = l.ActorEmail,
                    TargetType = l.TargetType,
                    TargetId = l.TargetId,
                    Details = l.Details,
                    IpAddress = l.IpAddress
                })
                .ToListAsync(ct);

            return new PagedAuditLogDto { Data = rows, TotalRecords = total, Page = page, PageSize = pageSize };
        }
    }
}
