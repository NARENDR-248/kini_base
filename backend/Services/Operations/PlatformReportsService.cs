using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;
using P = TalentSphereAPI.Services.Access.PlatformPermissionCodes;

namespace TalentSphereAPI.Services.Operations
{
    // ---------------- Generic report shape (rendered by one frontend component) ----------------

    public class ReportFilters
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int? OrganizationId { get; set; }
        public string? OrganizationStatus { get; set; }
        public int? PlanId { get; set; }
        public string? SubscriptionStatus { get; set; }
        public string? PaymentStatus { get; set; }
    }

    public class MetricDto
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public decimal? Value { get; set; }
        public string Format { get; set; } = "number";   // number, currency, percent, minutes
        public string? Note { get; set; }
    }

    public class ChartPointDto
    {
        public string Label { get; set; } = string.Empty;
        public List<decimal> Values { get; set; } = new();
    }

    public class ChartDto
    {
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Kind { get; set; } = "bar";        // bar, line, hbar
        public string Format { get; set; } = "number";
        public List<string> Series { get; set; } = new();
        public List<ChartPointDto> Points { get; set; } = new();
        public string? Note { get; set; }
    }

    public class ColumnDto
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Format { get; set; } = "text";     // text, number, currency, percent, date
    }

    public class TableDto
    {
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public List<ColumnDto> Columns { get; set; } = new();
        public List<Dictionary<string, object?>> Rows { get; set; } = new();
        public string? Note { get; set; }
    }

    public class ReportDto
    {
        public string Section { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public DateTime GeneratedAt { get; set; }
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public Dictionary<string, string> AppliedFilters { get; set; } = new();
        public List<MetricDto> Metrics { get; set; } = new();
        public List<ChartDto> Charts { get; set; } = new();
        public List<TableDto> Tables { get; set; } = new();
        public List<string> Notes { get; set; } = new();
    }

    /// <summary>
    /// Platform reports from real database rows only. Student personal data is never included:
    /// academic sections are counts per organization/course/batch. Revenue means verified platform
    /// subscription payments (never student course fees); recurring revenue is a labelled estimate.
    /// </summary>
    public partial class PlatformReportsService
    {
        public static readonly string[] Sections =
        {
            "overview", "organizations", "subscriptions", "payments", "revenue", "students", "mentors", "employees",
            "courses", "batches", "features", "support", "monitoring",
        };

        private static readonly SubscriptionStatus[] Live = { SubscriptionStatus.Active, SubscriptionStatus.Trial, SubscriptionStatus.GracePeriod };

        private readonly ApplicationDbContext _db;
        private readonly IEntitlementService? _entitlements;
        private readonly IPlatformRevenueService? _revenue;
        private readonly PlatformSettingsService _settings;
        private readonly TimeProvider _clock;

        private readonly IPrivateFileStorage? _files;

        public PlatformReportsService(ApplicationDbContext db, PlatformSettingsService settings, IEntitlementService? entitlements = null,
            IPlatformRevenueService? revenue = null, TimeProvider? clock = null, IPrivateFileStorage? files = null)
        {
            _files = files;
            _db = db;
            _settings = settings;
            _entitlements = entitlements;
            _revenue = revenue;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        /// <summary>Permission needed (besides reports.view) to see a section.</summary>
        public static string? ExtraPermission(string section) => section switch
        {
            "payments" => P.PaymentsView,
            "revenue" => P.RevenueView,
            "subscriptions" => P.SubscriptionsView,
            "support" => P.SupportView,
            _ => null,
        };

        /// <summary>Removes figures the viewer may not see from a section they may open.
        /// The overview mixes platform-wide counts with cash collections; collections need revenue.view.</summary>
        public static ReportDto ForViewer(PlatformActor actor, ReportDto report)
        {
            if (report.Section == "overview" && !actor.Has(P.RevenueView))
            {
                report.Metrics.RemoveAll(m => m.Key == "collections");
                report.Charts.RemoveAll(c => c.Key == "collections");
            }
            return report;
        }

        public static void RequireView(PlatformActor actor, string section)
        {
            if (!Sections.Contains(section)) throw BillingException.NotFound("Report");
            if (section == "monitoring")
            {
                if (!actor.Has(P.OrganizationsMonitor)) throw Denied(P.OrganizationsMonitor);
                return;
            }
            if (!actor.Has(P.ReportsView)) throw Denied(P.ReportsView);
            var extra = ExtraPermission(section);
            if (extra != null && !actor.Has(extra)) throw Denied(extra);
        }

        public static void RequireExport(PlatformActor actor, string section)
        {
            RequireView(actor, section);
            var ok = actor.Has(P.ReportsExport) || (section == "support" && actor.Has(P.SupportExport))
                     || (section is "revenue" or "payments" && actor.Has(P.RevenueExport));
            if (!ok) throw Denied(P.ReportsExport);
        }

        private static BillingException Denied(string permission) =>
            new(403, "PERMISSION_DENIED", $"You need the {permission} permission for this report.");

        public async Task<ReportDto> GetAsync(string section, ReportFilters f, CancellationToken ct = default)
        {
            var (from, to) = Range(f);
            var scope = await ScopeAsync(f, ct);
            var report = section switch
            {
                "overview" => await OverviewAsync(scope, from, to, ct),
                "organizations" => await OrganizationsAsync(scope, from, to, ct),
                "subscriptions" => await SubscriptionsAsync(scope, from, to, ct),
                "payments" => await PaymentsAsync(scope, f, from, to, ct),
                "revenue" => await RevenueAsync(scope, from, to, ct),
                "students" => await StudentsAsync(scope, from, to, ct),
                "mentors" => await MentorsAsync(scope, ct),
                "employees" => await EmployeesAsync(scope, ct),
                "courses" => await CoursesAsync(scope, ct),
                "batches" => await BatchesAsync(scope, ct),
                "features" => await FeaturesAsync(scope, ct),
                "support" => await SupportAsync(scope, from, to, ct),
                "monitoring" => await MonitoringAsync(scope, ct),
                _ => throw BillingException.NotFound("Report"),
            };
            report.Section = section;
            report.GeneratedAt = Now;
            report.From = from;
            report.To = to;
            report.AppliedFilters = await DescribeAsync(f, from, to, ct);
            return report;
        }

        // ---------------- Scope (filters → organizations) ----------------

        private sealed class OrgRow
        {
            public int Id { get; init; }
            public string Name { get; init; } = string.Empty;
            public string? Code { get; init; }
            public string? City { get; init; }
            public string? State { get; init; }
            public string? Type { get; init; }
            public OrganizationStatus Status { get; init; }
            public OrganizationSubscriptionPolicy Policy { get; init; }
            public DateTime CreatedDate { get; init; }
        }

        private sealed class SubRow
        {
            public int SubscriptionId { get; init; }
            public int OrganizationId { get; init; }
            public int? PlanId { get; init; }
            public string PlanName { get; init; } = string.Empty;
            public SubscriptionStatus Status { get; init; }
            public BillingCycle Cycle { get; init; }
            public decimal Price { get; init; }
            public DateTime StartDate { get; init; }
            public DateTime ExpiryDate { get; init; }
            public DateTime? CancelledAt { get; init; }
            public DateTime CreatedAt { get; init; }
        }

        private sealed class Scope
        {
            public List<OrgRow> Orgs { get; init; } = new();
            public HashSet<int> Ids { get; init; } = new();
            public Dictionary<int, SubRow> Current { get; init; } = new();   // latest subscription per organization
            public bool Filtered { get; init; }
        }

        private async Task<Scope> ScopeAsync(ReportFilters f, CancellationToken ct)
        {
            var orgs = await _db.Organizations.AsNoTracking().Select(o => new OrgRow
            {
                Id = o.OrganizationId, Name = o.OrganizationName, Code = o.OrganizationCode, City = o.City, State = o.State,
                Type = o.OrganizationType, Status = o.Status, Policy = o.SubscriptionPolicy, CreatedDate = o.CreatedDate,
            }).ToListAsync(ct);
            var subs = await _db.Subscriptions.AsNoTracking().Select(s => new SubRow
            {
                SubscriptionId = s.SubscriptionId, OrganizationId = s.OrganizationId, PlanId = s.PlanId,
                PlanName = s.Plan != null ? s.Plan.Name : s.PlanName, Status = s.Status, Cycle = s.BillingCycle, Price = s.Price,
                StartDate = s.StartDate, ExpiryDate = s.ExpiryDate, CancelledAt = s.CancelledAt, CreatedAt = s.CreatedAt,
            }).ToListAsync(ct);
            var current = subs.GroupBy(s => s.OrganizationId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(s => Live.Contains(s.Status)).ThenByDescending(s => s.ExpiryDate).First());

            var filtered = false;
            IEnumerable<OrgRow> q = orgs;
            if (f.OrganizationId != null) { q = q.Where(o => o.Id == f.OrganizationId); filtered = true; }
            if (Enum.TryParse<OrganizationStatus>(f.OrganizationStatus, true, out var os)) { q = q.Where(o => o.Status == os); filtered = true; }
            if (f.PlanId != null) { q = q.Where(o => current.TryGetValue(o.Id, out var s) && s.PlanId == f.PlanId); filtered = true; }
            if (Enum.TryParse<SubscriptionStatus>(f.SubscriptionStatus, true, out var ss)) { q = q.Where(o => current.TryGetValue(o.Id, out var s) && s.Status == ss); filtered = true; }
            var list = q.ToList();
            return new Scope { Orgs = list, Ids = list.Select(o => o.Id).ToHashSet(), Current = current, Filtered = filtered };
        }

        private (DateTime From, DateTime To) Range(ReportFilters f)
        {
            var now = Now;
            var to = (f.To?.Date.AddDays(1) ?? now.Date.AddDays(1));
            var from = f.From?.Date ?? new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11);
            if (from >= to) from = to.AddMonths(-1);
            if ((to - from).TotalDays > 366 * 5) from = to.AddYears(-5);
            return (DateTime.SpecifyKind(from, DateTimeKind.Utc), DateTime.SpecifyKind(to, DateTimeKind.Utc));
        }

        private async Task<Dictionary<string, string>> DescribeAsync(ReportFilters f, DateTime from, DateTime to, CancellationToken ct)
        {
            var d = new Dictionary<string, string> { ["Date range"] = $"{from:yyyy-MM-dd} to {to.AddDays(-1):yyyy-MM-dd} (UTC)" };
            if (f.OrganizationId != null)
                d["Organization"] = await _db.Organizations.AsNoTracking().Where(o => o.OrganizationId == f.OrganizationId).Select(o => o.OrganizationName).FirstOrDefaultAsync(ct) ?? $"#{f.OrganizationId}";
            if (!string.IsNullOrWhiteSpace(f.OrganizationStatus)) d["Organization status"] = f.OrganizationStatus!;
            if (f.PlanId != null)
                d["Plan"] = await _db.SubscriptionPlans.AsNoTracking().Where(p => p.PlanId == f.PlanId).Select(p => p.Name).FirstOrDefaultAsync(ct) ?? $"#{f.PlanId}";
            if (!string.IsNullOrWhiteSpace(f.SubscriptionStatus)) d["Subscription status"] = f.SubscriptionStatus!;
            if (!string.IsNullOrWhiteSpace(f.PaymentStatus)) d["Payment status"] = f.PaymentStatus!;
            return d;
        }

        private static List<DateTime> Months(DateTime from, DateTime to)
        {
            var list = new List<DateTime>();
            for (var m = new DateTime(from.Year, from.Month, 1, 0, 0, 0, DateTimeKind.Utc); m < to && list.Count < 60; m = m.AddMonths(1)) list.Add(m);
            return list;
        }

        private static MetricDto M(string key, string label, decimal? value, string format = "number", string? note = null) =>
            new() { Key = key, Label = label, Value = value, Format = format, Note = note };

        private static ChartDto Bars(string key, string title, IEnumerable<(string Label, decimal Value)> points, string kind = "bar", string format = "number", string? note = null) =>
            new()
            {
                Key = key, Title = title, Kind = kind, Format = format, Series = new() { title }, Note = note,
                Points = points.Select(p => new ChartPointDto { Label = p.Label, Values = new() { p.Value } }).ToList(),
            };

        private static ColumnDto C(string key, string label, string format = "text") => new() { Key = key, Label = label, Format = format };

        private static decimal? Pct(decimal part, decimal whole) => whole == 0 ? null : Math.Round(100m * part / whole, 1);

        private string PlanLabel(Scope s, int orgId)
        {
            var org = s.Orgs.FirstOrDefault(o => o.Id == orgId);
            if (org?.Policy == OrganizationSubscriptionPolicy.Legacy) return "Legacy (no plan)";
            return s.Current.TryGetValue(orgId, out var sub) && Live.Contains(sub.Status) ? sub.PlanName : "No active plan";
        }
    }
}
