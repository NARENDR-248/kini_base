using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Operations
{
    public partial class PlatformReportsService
    {
        private sealed class Counts
        {
            public int Students, Mentors, Employees, Courses, Batches, ActiveEnrollments;
        }

        private async Task<Dictionary<int, Counts>> CountsAsync(Scope s, CancellationToken ct)
        {
            var ids = s.Ids.ToList();
            var result = ids.ToDictionary(i => i, _ => new Counts());
            foreach (var r in await _db.Students.AsNoTracking().Where(x => ids.Contains(x.OrganizationId)).GroupBy(x => x.OrganizationId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct)) result[r.Key].Students = r.N;
            foreach (var r in await _db.Mentors.AsNoTracking().Where(x => ids.Contains(x.OrganizationId)).GroupBy(x => x.OrganizationId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct)) result[r.Key].Mentors = r.N;
            foreach (var r in await _db.Employees.AsNoTracking().Where(x => ids.Contains(x.OrganizationId)).GroupBy(x => x.OrganizationId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct)) result[r.Key].Employees = r.N;
            foreach (var r in await _db.Courses.AsNoTracking().Where(x => ids.Contains(x.OrganizationId) && !x.IsArchived).GroupBy(x => x.OrganizationId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct)) result[r.Key].Courses = r.N;
            foreach (var r in await _db.Batches.AsNoTracking().Where(x => ids.Contains(x.OrganizationId)).GroupBy(x => x.OrganizationId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct)) result[r.Key].Batches = r.N;
            foreach (var r in await _db.StudentEnrollments.AsNoTracking().Where(x => ids.Contains(x.OrganizationId) && x.IsActive).GroupBy(x => x.OrganizationId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct)) result[r.Key].ActiveEnrollments = r.N;
            return result;
        }

        private async Task<List<SubRow>> AllSubscriptionsAsync(Scope s, CancellationToken ct)
        {
            var ids = s.Ids.ToList();
            return await _db.Subscriptions.AsNoTracking().Where(x => ids.Contains(x.OrganizationId)).Select(x => new SubRow
            {
                SubscriptionId = x.SubscriptionId, OrganizationId = x.OrganizationId, PlanId = x.PlanId,
                PlanName = x.Plan != null ? x.Plan.Name : x.PlanName, Status = x.Status, Cycle = x.BillingCycle, Price = x.Price,
                StartDate = x.StartDate, ExpiryDate = x.ExpiryDate, CancelledAt = x.CancelledAt, CreatedAt = x.CreatedAt,
            }).ToListAsync(ct);
        }

        // =====================================================================

        private async Task<ReportDto> OverviewAsync(Scope s, DateTime from, DateTime to, CancellationToken ct)
        {
            var counts = await CountsAsync(s, ct);
            var ids = s.Ids.ToList();
            var verified = await _db.SubscriptionPayments.AsNoTracking()
                .Where(p => ids.Contains(p.OrganizationId) && p.Status == PlatformPaymentStatus.Verified && p.VerifiedAt >= from && p.VerifiedAt < to)
                .Select(p => new { p.Amount, p.VerifiedAt }).ToListAsync(ct);
            var openTickets = await _db.PlatformSupportTickets.AsNoTracking().CountAsync(t => ids.Contains(t.OrganizationId)
                && t.Status != SupportTicketStatus.Resolved && t.Status != SupportTicketStatus.Closed, ct);
            var months = Months(from, to);
            return new ReportDto
            {
                Title = "Platform overview",
                Metrics =
                {
                    M("organizations", "Organizations (excl. archived)", s.Orgs.Count(o => o.Status != OrganizationStatus.Archived)),
                    M("active", "Active organizations", s.Orgs.Count(o => o.Status == OrganizationStatus.Active)),
                    M("pending", "Pending approval", s.Orgs.Count(o => o.Status == OrganizationStatus.PendingApproval)),
                    M("students", "Students", counts.Values.Sum(c => c.Students)),
                    M("mentors", "Mentors", counts.Values.Sum(c => c.Mentors)),
                    M("employees", "Employees", counts.Values.Sum(c => c.Employees)),
                    M("courses", "Courses (not archived)", counts.Values.Sum(c => c.Courses)),
                    M("batches", "Batches", counts.Values.Sum(c => c.Batches)),
                    M("liveSubscriptions", "Live subscriptions", s.Orgs.Count(o => s.Current.TryGetValue(o.Id, out var c) && Live.Contains(c.Status)), note: "Active, trial or grace period"),
                    M("collections", "Verified collections in range", verified.Sum(v => v.Amount), "currency", "Verified platform subscription payments only"),
                    M("openTickets", "Open support tickets", openTickets),
                },
                Charts =
                {
                    Bars("orgGrowth", "New organizations per month", months.Select(m => (m.ToString("MMM yyyy"), (decimal)s.Orgs.Count(o => o.CreatedDate >= m && o.CreatedDate < m.AddMonths(1)))),
                        note: "By organization registration date (Organizations.CreatedDate)."),
                    Bars("collections", "Verified collections per month", months.Select(m => (m.ToString("MMM yyyy"), verified.Where(v => v.VerifiedAt >= m && v.VerifiedAt < m.AddMonths(1)).Sum(v => v.Amount))),
                        format: "currency", note: "Cash collected from verified subscription payments, by verification date."),
                },
            };
        }

        private async Task<ReportDto> OrganizationsAsync(Scope s, DateTime from, DateTime to, CancellationToken ct)
        {
            var now = Now;
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var months = Months(from, to);
            var counts = await CountsAsync(s, ct);
            var report = new ReportDto
            {
                Title = "Organization reports",
                Metrics =
                {
                    M("total", "Total organizations", s.Orgs.Count),
                    M("active", "Active", s.Orgs.Count(o => o.Status == OrganizationStatus.Active)),
                    M("pending", "Pending approval", s.Orgs.Count(o => o.Status == OrganizationStatus.PendingApproval)),
                    M("suspended", "Suspended", s.Orgs.Count(o => o.Status == OrganizationStatus.Suspended)),
                    M("archived", "Archived", s.Orgs.Count(o => o.Status == OrganizationStatus.Archived)),
                    M("rejected", "Rejected", s.Orgs.Count(o => o.Status == OrganizationStatus.Rejected)),
                    M("newThisMonth", "New this month", s.Orgs.Count(o => o.CreatedDate >= monthStart)),
                },
                Charts =
                {
                    Bars("growth", "Monthly organization registrations", months.Select(m => (m.ToString("MMM yyyy"), (decimal)s.Orgs.Count(o => o.CreatedDate >= m && o.CreatedDate < m.AddMonths(1))))),
                    new ChartDto
                    {
                        Key = "cumulative", Title = "Organizations over time (cumulative)", Kind = "line", Series = new() { "Organizations" },
                        Points = months.Select(m => new ChartPointDto { Label = m.ToString("MMM yyyy"), Values = new() { s.Orgs.Count(o => o.CreatedDate < m.AddMonths(1)) } }).ToList(),
                        Note = "Counts every organization registered by the end of each month, whatever its status today.",
                    },
                    Bars("status", "Organization status", s.Orgs.GroupBy(o => o.Status.ToString()).OrderByDescending(g => g.Count()).Select(g => (g.Key, (decimal)g.Count())), "hbar"),
                    Bars("plans", "Organizations by current plan", s.Orgs.GroupBy(o => PlanLabel(s, o.Id)).OrderByDescending(g => g.Count()).Select(g => (g.Key, (decimal)g.Count())), "hbar"),
                },
            };
            report.Tables.Add(new TableDto
            {
                Key = "location", Title = "Organizations by city and state",
                Columns = { C("city", "City"), C("state", "State"), C("count", "Organizations", "number") },
                Rows = s.Orgs.GroupBy(o => (City: string.IsNullOrWhiteSpace(o.City) ? "Not provided" : o.City!.Trim(), State: string.IsNullOrWhiteSpace(o.State) ? "Not provided" : o.State!.Trim()))
                    .OrderByDescending(g => g.Count()).Take(25)
                    .Select(g => new Dictionary<string, object?> { ["city"] = g.Key.City, ["state"] = g.Key.State, ["count"] = g.Count() }).ToList(),
            });
            report.Tables.Add(new TableDto
            {
                Key = "usage", Title = "Organization usage",
                Columns = { C("organization", "Organization"), C("plan", "Plan"), C("students", "Students", "number"), C("mentors", "Mentors", "number"),
                    C("employees", "Employees", "number"), C("courses", "Courses", "number"), C("batches", "Batches", "number") },
                Rows = s.Orgs.OrderByDescending(o => counts[o.Id].Students).Take(50).Select(o => new Dictionary<string, object?>
                {
                    ["organization"] = o.Name, ["plan"] = PlanLabel(s, o.Id), ["students"] = counts[o.Id].Students, ["mentors"] = counts[o.Id].Mentors,
                    ["employees"] = counts[o.Id].Employees, ["courses"] = counts[o.Id].Courses, ["batches"] = counts[o.Id].Batches,
                }).ToList(),
            });
            report.Tables.Add(await LimitsTableAsync(s, 80, "nearLimits", "Organizations approaching usage limits (80% or more)", ct));
            return report;
        }

        private async Task<ReportDto> SubscriptionsAsync(Scope s, DateTime from, DateTime to, CancellationToken ct)
        {
            var now = Now;
            var subs = await AllSubscriptionsAsync(s, ct);
            var ids = s.Ids.ToList();
            var history = await _db.SubscriptionHistories.AsNoTracking().Where(h => ids.Contains(h.OrganizationId))
                .Select(h => new { h.SubscriptionId, h.OrganizationId, h.Action, h.PeriodEnd, h.CreatedAt }).ToListAsync(ct);
            var current = s.Current.Values.Where(c => s.Ids.Contains(c.OrganizationId)).ToList();
            var paidLive = current.Where(c => c.Status is SubscriptionStatus.Active or SubscriptionStatus.GracePeriod && c.Cycle != BillingCycle.Trial
                && s.Orgs.First(o => o.Id == c.OrganizationId).Policy == OrganizationSubscriptionPolicy.Enforced).ToList();
            var plans = await _db.SubscriptionPlans.AsNoTracking().ToDictionaryAsync(p => p.PlanId, ct);
            decimal Monthly(SubRow c)
            {
                var price = c.Price > 0 ? c.Price : (c.PlanId != null && plans.TryGetValue(c.PlanId.Value, out var p) ? (c.Cycle == BillingCycle.Annual ? p.AnnualPrice : p.MonthlyPrice) : 0m);
                return c.Cycle == BillingCycle.Annual ? price / 12m : price;
            }
            var mrr = Math.Round(paidLive.Sum(Monthly), 2);

            // Renewal rate: paid periods that ended in the range (and before now), renewed within 30 days of their end.
            var end = to < now ? to : now;
            var paidPeriods = history.Where(h => h.Action is "Activated" or "Renewed" or "Upgraded" && h.PeriodEnd >= from && h.PeriodEnd < end).ToList();
            var renewed = paidPeriods.Count(p => history.Any(h => h.SubscriptionId == p.SubscriptionId && h.Action is "Renewed" or "Upgraded"
                && h.CreatedAt > p.CreatedAt && h.CreatedAt <= p.PeriodEnd!.Value.AddDays(30)));
            // Churn: subscriptions that expired or were cancelled in the range and were not renewed afterwards,
            // divided by subscriptions that were paid and live at the start of the range.
            var liveAtStart = history.Where(h => h.Action is "Activated" or "Renewed" or "Upgraded" && h.CreatedAt <= from && h.PeriodEnd > from)
                .Select(h => h.SubscriptionId).Distinct().Count();
            var churned = history.Where(h => h.Action is "Expired" or "Cancelled" && h.CreatedAt >= from && h.CreatedAt < to
                    && !history.Any(x => x.SubscriptionId == h.SubscriptionId && x.Action is "Renewed" or "Activated" or "Reactivated" && x.CreatedAt > h.CreatedAt))
                .Select(h => h.SubscriptionId).Distinct().Count();
            // Trial conversion: trials that ended in the range, followed by a paid activation for the same organization.
            var trials = history.Where(h => h.Action == "TrialStarted" && h.PeriodEnd >= from && h.PeriodEnd < end).ToList();
            var converted = trials.Count(t => history.Any(h => h.OrganizationId == t.OrganizationId && h.Action is "Activated" or "Upgraded" or "Renewed" && h.CreatedAt > t.CreatedAt));
            var upcoming = current.Where(c => Live.Contains(c.Status) && c.ExpiryDate >= now && c.ExpiryDate <= now.AddDays(30)).OrderBy(c => c.ExpiryDate).ToList();
            var months = Months(from, to);

            var report = new ReportDto
            {
                Title = "Subscription reports",
                Metrics =
                {
                    M("total", "Subscriptions", subs.Count, note: "All subscription records of organizations in scope"),
                    M("active", "Active", current.Count(c => c.Status == SubscriptionStatus.Active)),
                    M("trial", "Trial", current.Count(c => c.Status == SubscriptionStatus.Trial)),
                    M("grace", "Grace period", current.Count(c => c.Status == SubscriptionStatus.GracePeriod)),
                    M("expired", "Expired", current.Count(c => c.Status == SubscriptionStatus.Expired)),
                    M("cancelled", "Cancelled", current.Count(c => c.Status == SubscriptionStatus.Cancelled)),
                    M("upcoming", "Renewals due in 30 days", upcoming.Count),
                    M("renewalRate", "Renewal rate", paidPeriods.Count == 0 ? null : Pct(renewed, paidPeriods.Count), "percent",
                        paidPeriods.Count == 0 ? "Not enough data: no paid period ended in this range." : $"{renewed} of {paidPeriods.Count} paid periods that ended were renewed"),
                    M("churnRate", "Churn rate", liveAtStart == 0 ? null : Pct(churned, liveAtStart), "percent",
                        liveAtStart == 0 ? "Not enough data: no paid subscription was live at the start of the range." : $"{churned} of {liveAtStart} lapsed without renewal"),
                    M("trialConversion", "Trial conversion", trials.Count == 0 ? null : Pct(converted, trials.Count), "percent",
                        trials.Count == 0 ? "Not enough data: no trial ended in this range." : $"{converted} of {trials.Count} trials converted"),
                    M("mrr", "Estimated monthly recurring revenue", mrr, "currency", "Estimate, not cash received"),
                    M("arr", "Estimated annual recurring revenue", mrr * 12, "currency", "Estimate (MRR × 12), not cash received"),
                },
                Charts =
                {
                    Bars("status", "Current subscription status", current.GroupBy(c => c.Status.ToString()).OrderByDescending(g => g.Count()).Select(g => (g.Key, (decimal)g.Count())), "hbar"),
                    Bars("plans", "Live subscriptions by plan", current.Where(c => Live.Contains(c.Status)).GroupBy(c => c.PlanName).OrderByDescending(g => g.Count()).Select(g => (g.Key, (decimal)g.Count())), "hbar"),
                    new ChartDto
                    {
                        Key = "growth", Title = "Subscription starts per month", Kind = "bar", Series = new() { "Paid activations", "Trials started" },
                        Points = months.Select(m => new ChartPointDto
                        {
                            Label = m.ToString("MMM yyyy"),
                            Values = new() { history.Count(h => h.Action == "Activated" && h.CreatedAt >= m && h.CreatedAt < m.AddMonths(1)),
                                             history.Count(h => h.Action == "TrialStarted" && h.CreatedAt >= m && h.CreatedAt < m.AddMonths(1)) },
                        }).ToList(),
                        Note = "From subscription history (Activated and TrialStarted events).",
                    },
                },
                Tables =
                {
                    new TableDto
                    {
                        Key = "upcoming", Title = "Renewals due in the next 30 days",
                        Columns = { C("organization", "Organization"), C("plan", "Plan"), C("cycle", "Cycle"), C("status", "Status"), C("expiry", "Expires", "date") },
                        Rows = upcoming.Take(100).Select(c => new Dictionary<string, object?>
                        {
                            ["organization"] = s.Orgs.First(o => o.Id == c.OrganizationId).Name, ["plan"] = c.PlanName, ["cycle"] = c.Cycle.ToString(),
                            ["status"] = c.Status.ToString(), ["expiry"] = c.ExpiryDate,
                        }).ToList(),
                    },
                },
                Notes =
                {
                    "Renewal rate = paid periods ending in the range (and before today) that were renewed within 30 days of their end ÷ paid periods ending in the range.",
                    "Churn rate = subscriptions that expired or were cancelled in the range and not renewed or reactivated afterwards ÷ paid subscriptions live at the start of the range.",
                    "Trial conversion = trials ending in the range followed by a paid activation for the same organization ÷ trials ending in the range.",
                    "MRR (estimate) = sum over active or grace-period paid subscriptions of Enforced organizations: monthly price, or annual price ÷ 12. ARR = MRR × 12. Legacy organizations (e.g. KINI) and trials are excluded. Cash actually collected is in the revenue report.",
                },
            };
            return report;
        }

        private async Task<ReportDto> PaymentsAsync(Scope s, ReportFilters f, DateTime from, DateTime to, CancellationToken ct)
        {
            var ids = s.Ids.ToList();
            var q = _db.SubscriptionPayments.AsNoTracking().Where(p => ids.Contains(p.OrganizationId) && p.SubmittedAt >= from && p.SubmittedAt < to);
            if (Enum.TryParse<PlatformPaymentStatus>(f.PaymentStatus, true, out var ps)) q = q.Where(p => p.Status == ps);
            var rows = await q.Select(p => new
            {
                p.PaymentId, p.OrganizationId, OrgName = p.Organization!.OrganizationName, OrderNumber = p.Order!.OrderNumber, PlanName = p.Order.PlanName,
                Kind = p.Order.Kind, p.Amount, p.Status, p.SubmittedAt, p.VerifiedAt,
            }).OrderByDescending(p => p.SubmittedAt).ToListAsync(ct);
            var months = Months(from, to);
            return new ReportDto
            {
                Title = "Platform payment reports",
                Metrics =
                {
                    M("submitted", "Payments submitted", rows.Count),
                    M("verified", "Verified", rows.Count(r => r.Status == PlatformPaymentStatus.Verified)),
                    M("verifiedAmount", "Verified amount", rows.Where(r => r.Status == PlatformPaymentStatus.Verified).Sum(r => r.Amount), "currency"),
                    M("pending", "Pending verification", rows.Count(r => r.Status == PlatformPaymentStatus.PendingVerification)),
                    M("pendingAmount", "Pending amount", rows.Where(r => r.Status == PlatformPaymentStatus.PendingVerification).Sum(r => r.Amount), "currency", "Not counted as collected"),
                    M("rejected", "Rejected", rows.Count(r => r.Status == PlatformPaymentStatus.Rejected)),
                },
                Charts =
                {
                    Bars("status", "Payments by status", rows.GroupBy(r => r.Status.ToString()).Select(g => (g.Key, (decimal)g.Count())), "hbar"),
                    new ChartDto
                    {
                        Key = "monthly", Title = "Payments submitted per month", Series = new() { "Verified", "Pending", "Rejected" },
                        Points = months.Select(m => new ChartPointDto
                        {
                            Label = m.ToString("MMM yyyy"),
                            Values = new()
                            {
                                rows.Count(r => r.Status == PlatformPaymentStatus.Verified && r.SubmittedAt >= m && r.SubmittedAt < m.AddMonths(1)),
                                rows.Count(r => r.Status == PlatformPaymentStatus.PendingVerification && r.SubmittedAt >= m && r.SubmittedAt < m.AddMonths(1)),
                                rows.Count(r => r.Status == PlatformPaymentStatus.Rejected && r.SubmittedAt >= m && r.SubmittedAt < m.AddMonths(1)),
                            },
                        }).ToList(),
                    },
                },
                Tables =
                {
                    new TableDto
                    {
                        Key = "payments", Title = "Payments (latest 100)",
                        Columns = { C("organization", "Organization"), C("order", "Order"), C("plan", "Plan"), C("kind", "Type"), C("amount", "Amount", "currency"),
                            C("status", "Status"), C("submitted", "Submitted", "date"), C("verified", "Verified", "date") },
                        Rows = rows.Take(100).Select(r => new Dictionary<string, object?>
                        {
                            ["organization"] = r.OrgName, ["order"] = r.OrderNumber, ["plan"] = r.PlanName, ["kind"] = r.Kind.ToString(), ["amount"] = r.Amount,
                            ["status"] = r.Status.ToString(), ["submitted"] = r.SubmittedAt, ["verified"] = r.VerifiedAt,
                        }).ToList(),
                    },
                },
                Notes = { "Platform subscription payments only. Student course payments to institutes are never included." },
            };
        }

        private async Task<ReportDto> RevenueAsync(Scope s, DateTime from, DateTime to, CancellationToken ct)
        {
            var ids = s.Ids.ToList();
            var verified = await _db.SubscriptionPayments.AsNoTracking()
                .Where(p => ids.Contains(p.OrganizationId) && p.Status == PlatformPaymentStatus.Verified && p.VerifiedAt != null)
                .Select(p => new { p.OrganizationId, OrgName = p.Organization!.OrganizationName, p.Order!.PlanName, p.Order.Kind, p.Amount, VerifiedAt = p.VerifiedAt!.Value })
                .ToListAsync(ct);
            var inRange = verified.Where(v => v.VerifiedAt >= from && v.VerifiedAt < to).ToList();
            var now = Now;
            var yearStart = new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var all = await _db.SubscriptionPayments.AsNoTracking().Where(p => ids.Contains(p.OrganizationId) && p.SubmittedAt >= from && p.SubmittedAt < to)
                .GroupBy(p => p.Status).Select(g => new { g.Key, N = g.Count(), Sum = g.Sum(p => p.Amount) }).ToListAsync(ct);
            var subReport = await SubscriptionsAsync(s, from, to, ct);
            var months = Months(from, to);
            return new ReportDto
            {
                Title = "Revenue reports",
                Metrics =
                {
                    M("total", "Verified collections (all time)", verified.Sum(v => v.Amount), "currency"),
                    M("range", "Verified collections in range", inRange.Sum(v => v.Amount), "currency"),
                    M("month", "This month", verified.Where(v => v.VerifiedAt >= monthStart).Sum(v => v.Amount), "currency"),
                    M("year", "This year", verified.Where(v => v.VerifiedAt >= yearStart).Sum(v => v.Amount), "currency"),
                    M("new", "New subscription collections (range)", inRange.Where(v => v.Kind is SubscriptionOrderKind.New or SubscriptionOrderKind.Upgrade).Sum(v => v.Amount), "currency"),
                    M("renewal", "Renewal collections (range)", inRange.Where(v => v.Kind == SubscriptionOrderKind.Renewal).Sum(v => v.Amount), "currency"),
                    M("pending", "Pending payments (range)", all.FirstOrDefault(a => a.Key == PlatformPaymentStatus.PendingVerification)?.Sum ?? 0, "currency", "Not collected"),
                    M("rejected", "Rejected payments (range)", all.FirstOrDefault(a => a.Key == PlatformPaymentStatus.Rejected)?.Sum ?? 0, "currency", "Not collected"),
                    M("refunds", "Refunds", null, "currency", "Refunds are not supported, so none are recorded"),
                    M("net", "Net collections (range)", inRange.Sum(v => v.Amount), "currency", "Verified collections minus refunds"),
                    subReport.Metrics.First(m => m.Key == "mrr"),
                    subReport.Metrics.First(m => m.Key == "arr"),
                },
                Charts =
                {
                    new ChartDto
                    {
                        Key = "trend", Title = "Monthly verified collections: new vs renewal", Format = "currency", Series = new() { "New and upgrades", "Renewals" },
                        Points = months.Select(m =>
                        {
                            var x = verified.Where(v => v.VerifiedAt >= m && v.VerifiedAt < m.AddMonths(1)).ToList();
                            return new ChartPointDto
                            {
                                Label = m.ToString("MMM yyyy"),
                                Values = new() { x.Where(v => v.Kind != SubscriptionOrderKind.Renewal).Sum(v => v.Amount), x.Where(v => v.Kind == SubscriptionOrderKind.Renewal).Sum(v => v.Amount) },
                            };
                        }).ToList(),
                    },
                    Bars("byPlan", "Collections by plan (range)", inRange.GroupBy(v => v.PlanName).OrderByDescending(g => g.Sum(v => v.Amount)).Select(g => (g.Key, g.Sum(v => v.Amount))), "hbar", "currency"),
                    Bars("byOrg", "Top organizations by collections (range)", inRange.GroupBy(v => v.OrgName).OrderByDescending(g => g.Sum(v => v.Amount)).Take(10).Select(g => (g.Key, g.Sum(v => v.Amount))), "hbar", "currency"),
                    Bars("status", "Payment amounts by status (range)", all.Select(a => (a.Key.ToString(), a.Sum)), "hbar", "currency"),
                },
                Notes =
                {
                    "Collections are verified Kini EduHub subscription payments (cash received), by verification date. They are not recognized accounting revenue.",
                    "Student course fees paid to institutes are never included. Pending and rejected payments are not counted as collected.",
                    "Recurring revenue figures are estimates from live subscriptions and are kept separate from collections.",
                },
            };
        }

        private async Task<ReportDto> StudentsAsync(Scope s, DateTime from, DateTime to, CancellationToken ct)
        {
            var ids = s.Ids.ToList();
            var counts = await CountsAsync(s, ct);
            var enrollments = await _db.StudentEnrollments.AsNoTracking().Where(e => ids.Contains(e.OrganizationId))
                .Select(e => new { e.OrganizationId, e.IsActive, e.EndedAt, e.EnrolledAt }).ToListAsync(ct);
            var applications = await _db.CourseEnrollments.AsNoTracking().Where(e => ids.Contains(e.OrganizationId) && e.CreatedAt >= from && e.CreatedAt < to)
                .GroupBy(e => e.EnrollmentStatus).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
            var months = Months(from, to);
            return new ReportDto
            {
                Title = "Student analytics",
                Metrics =
                {
                    M("students", "Students", counts.Values.Sum(c => c.Students)),
                    M("active", "Active batch enrollments", enrollments.Count(e => e.IsActive)),
                    M("ended", "Ended batch enrollments", enrollments.Count(e => !e.IsActive || e.EndedAt != null), note: "Course completion isn't tracked; ended enrollments are shown instead."),
                    M("newEnrollments", "Enrollments in range", enrollments.Count(e => e.EnrolledAt >= from && e.EnrolledAt < to)),
                    M("applications", "Enrollment applications in range", applications.Sum(a => a.N), note: "Public enrollment applications (CourseEnrollments)"),
                },
                Charts =
                {
                    Bars("monthly", "Monthly batch enrollments", months.Select(m => (m.ToString("MMM yyyy"), (decimal)enrollments.Count(e => e.EnrolledAt >= m && e.EnrolledAt < m.AddMonths(1)))),
                        note: "By enrollment date (StudentEnrollments.EnrolledAt). Students have no registration date, so this is not a registration count."),
                    Bars("byOrg", "Students by organization", s.Orgs.OrderByDescending(o => counts[o.Id].Students).Take(15).Select(o => (o.Name, (decimal)counts[o.Id].Students)), "hbar"),
                    Bars("applications", "Enrollment application status (range)", applications.Select(a => (a.Key.ToString(), (decimal)a.N)), "hbar"),
                },
                Notes = { "Only counts are shown; no student names, emails or phone numbers appear in platform reports." },
            };
        }

        private async Task<ReportDto> MentorsAsync(Scope s, CancellationToken ct)
        {
            var ids = s.Ids.ToList();
            var counts = await CountsAsync(s, ct);
            var mentorBatches = await _db.Batches.AsNoTracking().Where(b => ids.Contains(b.OrganizationId)).GroupBy(b => b.MentorId).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
            var mentors = counts.Values.Sum(c => c.Mentors);
            return new ReportDto
            {
                Title = "Mentor analytics",
                Metrics =
                {
                    M("mentors", "Mentors", mentors),
                    M("withBatches", "Mentors with at least one batch", mentorBatches.Count),
                    M("avgBatches", "Average batches per mentor with batches", mentorBatches.Count == 0 ? null : Math.Round((decimal)mentorBatches.Average(m => m.N), 1)),
                },
                Charts = { Bars("byOrg", "Mentors by organization", s.Orgs.OrderByDescending(o => counts[o.Id].Mentors).Take(15).Select(o => (o.Name, (decimal)counts[o.Id].Mentors)), "hbar") },
                Tables = { OrgCountTable("mentors", "Mentors per organization", s, counts, c => c.Mentors, "Mentors") },
            };
        }

        private async Task<ReportDto> EmployeesAsync(Scope s, CancellationToken ct)
        {
            var counts = await CountsAsync(s, ct);
            return new ReportDto
            {
                Title = "Employee analytics",
                Metrics = { M("employees", "Employees", counts.Values.Sum(c => c.Employees)), M("orgsWithEmployees", "Organizations with employees", counts.Values.Count(c => c.Employees > 0)) },
                Charts = { Bars("byOrg", "Employees by organization", s.Orgs.OrderByDescending(o => counts[o.Id].Employees).Take(15).Select(o => (o.Name, (decimal)counts[o.Id].Employees)), "hbar") },
                Tables = { OrgCountTable("employees", "Employees per organization", s, counts, c => c.Employees, "Employees") },
            };
        }

        private static TableDto OrgCountTable(string key, string title, Scope s, Dictionary<int, Counts> counts, Func<Counts, int> pick, string label) => new()
        {
            Key = key, Title = title,
            Columns = { C("organization", "Organization"), C("code", "Code"), C("count", label, "number") },
            Rows = s.Orgs.OrderByDescending(o => pick(counts[o.Id])).Take(100)
                .Select(o => new Dictionary<string, object?> { ["organization"] = o.Name, ["code"] = o.Code, ["count"] = pick(counts[o.Id]) }).ToList(),
        };

        private async Task<ReportDto> CoursesAsync(Scope s, CancellationToken ct)
        {
            var ids = s.Ids.ToList();
            var courses = await _db.Courses.AsNoTracking().Where(c => ids.Contains(c.OrganizationId))
                .Select(c => new { c.CourseId, c.CourseName, c.Level, c.Status, c.IsPublic, c.IsArchived, c.OrganizationId }).ToListAsync(ct);
            var enrolled = await _db.StudentEnrollments.AsNoTracking().Where(e => ids.Contains(e.OrganizationId) && e.IsActive)
                .GroupBy(e => e.CourseId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
            return new ReportDto
            {
                Title = "Course analytics",
                Metrics =
                {
                    M("courses", "Courses", courses.Count),
                    M("active", "Active (not archived)", courses.Count(c => c.Status && !c.IsArchived)),
                    M("public", "Public", courses.Count(c => c.IsPublic && !c.IsArchived)),
                    M("archived", "Archived", courses.Count(c => c.IsArchived)),
                },
                Charts =
                {
                    Bars("byLevel", "Courses by level", courses.Where(c => !c.IsArchived).GroupBy(c => string.IsNullOrWhiteSpace(c.Level) ? "Not set" : c.Level).OrderByDescending(g => g.Count()).Select(g => (g.Key, (decimal)g.Count())), "hbar",
                        note: "Courses have no category field; level is shown instead."),
                    Bars("popular", "Most enrolled courses (active enrollments)", courses.Where(c => enrolled.ContainsKey(c.CourseId)).OrderByDescending(c => enrolled[c.CourseId]).Take(10)
                        .Select(c => ($"{c.CourseName} · {s.Orgs.First(o => o.Id == c.OrganizationId).Name}", (decimal)enrolled[c.CourseId])), "hbar"),
                },
            };
        }

        private async Task<ReportDto> BatchesAsync(Scope s, CancellationToken ct)
        {
            var ids = s.Ids.ToList();
            var batches = await _db.Batches.AsNoTracking().Where(b => ids.Contains(b.OrganizationId))
                .Select(b => new { b.BatchId, b.BatchName, b.Capacity, b.Status, b.OrganizationId, CourseName = b.Course.CourseName }).ToListAsync(ct);
            var enrolled = await _db.StudentEnrollments.AsNoTracking().Where(e => ids.Contains(e.OrganizationId) && e.IsActive)
                .GroupBy(e => e.BatchId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
            int E(int id) => enrolled.TryGetValue(id, out var n) ? n : 0;
            var withCapacity = batches.Where(b => b.Capacity > 0).ToList();
            return new ReportDto
            {
                Title = "Batch analytics",
                Metrics =
                {
                    M("batches", "Batches", batches.Count),
                    M("active", "Active", batches.Count(b => b.Status == BatchStatus.Active)),
                    M("upcoming", "Upcoming", batches.Count(b => b.Status == BatchStatus.Upcoming)),
                    M("completed", "Completed", batches.Count(b => b.Status == BatchStatus.Completed)),
                    M("utilization", "Capacity utilization", Pct(withCapacity.Sum(b => E(b.BatchId)), withCapacity.Sum(b => b.Capacity)), "percent",
                        "Active enrollments ÷ capacity, over batches with a capacity set"),
                },
                Charts =
                {
                    Bars("status", "Batches by status", batches.GroupBy(b => b.Status.ToString()).Select(g => (g.Key, (decimal)g.Count())), "hbar"),
                    Bars("utilization", "Batch utilization (top 15, %)", withCapacity.OrderByDescending(b => (decimal)E(b.BatchId) / b.Capacity).Take(15)
                        .Select(b => ($"{b.BatchName} · {s.Orgs.First(o => o.Id == b.OrganizationId).Name}", Math.Round(100m * E(b.BatchId) / b.Capacity, 1))), "hbar", "percent"),
                },
            };
        }

        private async Task<TableDto> LimitsTableAsync(Scope s, int minPercent, string key, string title, CancellationToken ct)
        {
            var table = new TableDto
            {
                Key = key, Title = title,
                Columns = { C("organization", "Organization"), C("resource", "Resource"), C("used", "Used", "number"), C("limit", "Limit", "number"), C("percent", "Used %", "percent") },
            };
            if (_entitlements == null) return table;
            foreach (var org in s.Orgs.Where(o => o.Status == OrganizationStatus.Active))
                foreach (var l in await _entitlements.LimitsAsync(org.Id, withUsage: true, ct))
                    if (l.Limit is > 0 && 100m * l.Used / l.Limit.Value >= minPercent)
                        table.Rows.Add(new() { ["organization"] = org.Name, ["resource"] = l.Resource.ToString(), ["used"] = l.Used, ["limit"] = l.Limit, ["percent"] = Math.Round(100m * l.Used / l.Limit.Value, 1) });
            table.Rows = table.Rows.OrderByDescending(r => (decimal)r["percent"]!).ToList();
            return table;
        }

        private async Task<ReportDto> FeaturesAsync(Scope s, CancellationToken ct)
        {
            var features = await _db.PlatformFeatures.AsNoTracking().OrderBy(f => f.Category).ThenBy(f => f.SortOrder).ToListAsync(ct);
            var ids = s.Ids.ToList();
            var overrides = await _db.OrganizationFeatureOverrides.AsNoTracking().Where(o => ids.Contains(o.OrganizationId)).Include(o => o.Feature).ToListAsync(ct);
            var available = features.ToDictionary(f => f.Code, _ => 0);
            var active = s.Orgs.Where(o => o.Status == OrganizationStatus.Active).ToList();
            if (_entitlements != null)
                foreach (var org in active)
                    foreach (var code in (await _entitlements.GetAsync(org.Id, ct)).EnabledCodes)
                        if (available.ContainsKey(code)) available[code]++;
            var near = await LimitsTableAsync(s, 80, "near", "Organizations near or at usage limits (80% or more)", ct);
            var report = new ReportDto
            {
                Title = "Feature availability and usage limits",
                Metrics =
                {
                    M("features", "Features in catalogue", features.Count),
                    M("enabledGlobally", "Globally enabled features", features.Count(f => f.IsActive)),
                    M("disabledGlobally", "Globally disabled features", features.Count(f => !f.IsActive)),
                    M("overrides", "Organization overrides", overrides.Count),
                    M("nearLimit", "Limits at 80–99%", near.Rows.Count(r => (decimal)r["percent"]! < 100)),
                    M("atLimit", "Limits reached (100%+)", near.Rows.Count(r => (decimal)r["percent"]! >= 100)),
                },
                Tables =
                {
                    new TableDto
                    {
                        Key = "availability", Title = "Feature availability across active organizations",
                        Columns = { C("feature", "Feature"), C("category", "Category"), C("global", "Global switch"), C("organizations", "Organizations with access", "number"), C("percent", "Share of active organizations", "percent") },
                        Rows = features.Select(f => new Dictionary<string, object?>
                        {
                            ["feature"] = f.Name, ["category"] = f.Category.ToString(), ["global"] = f.IsActive ? "On" : "Off",
                            ["organizations"] = available[f.Code], ["percent"] = Pct(available[f.Code], active.Count),
                        }).ToList(),
                        Note = "Availability means the feature is enabled for the organization (plan, override or legacy). Actual use of each feature is not tracked, so this is not a usage metric.",
                    },
                    new TableDto
                    {
                        Key = "overrides", Title = "Organization feature overrides",
                        Columns = { C("organization", "Organization"), C("feature", "Feature"), C("mode", "Override"), C("expires", "Expires", "date"), C("reason", "Reason") },
                        Rows = overrides.Select(o => new Dictionary<string, object?>
                        {
                            ["organization"] = s.Orgs.FirstOrDefault(x => x.Id == o.OrganizationId)?.Name, ["feature"] = o.Feature?.Name, ["mode"] = o.Mode.ToString(),
                            ["expires"] = o.ExpiresAt, ["reason"] = o.Reason,
                        }).ToList(),
                    },
                    near,
                },
            };
            return report;
        }

        private async Task<ReportDto> SupportAsync(Scope s, DateTime from, DateTime to, CancellationToken ct)
        {
            var ids = s.Ids.ToList();
            var tickets = await _db.PlatformSupportTickets.AsNoTracking().Where(t => ids.Contains(t.OrganizationId) && t.CreatedAt >= from && t.CreatedAt < to).ToListAsync(ct);
            var now = Now;
            var responded = tickets.Where(t => t.FirstResponseAt != null && t.FirstResponseDueAt != null).ToList();
            var resolved = tickets.Where(t => t.ResolvedAt != null).ToList();
            var months = Months(from, to);
            return new ReportDto
            {
                Title = "Support ticket reports",
                Metrics =
                {
                    M("created", "Tickets created in range", tickets.Count),
                    M("open", "Still open", tickets.Count(t => SupportTicketService.IsActive(t.Status))),
                    M("resolved", "Resolved or closed", tickets.Count(t => t.Status is SupportTicketStatus.Resolved or SupportTicketStatus.Closed)),
                    M("overdue", "Overdue now", tickets.Count(t => SupportTicketService.IsOverdue(t, now))),
                    M("avgFirst", "Average first response", responded.Count == 0 ? null : (decimal)Math.Round(responded.Average(t => (t.FirstResponseAt!.Value - t.CreatedAt).TotalMinutes), 1), "minutes", "Wall-clock time from creation"),
                    M("avgResolution", "Average resolution time", resolved.Count == 0 ? null : (decimal)Math.Round(resolved.Average(t => (t.ResolvedAt!.Value - t.CreatedAt).TotalMinutes), 1), "minutes", "Wall-clock time from creation"),
                    M("slaFirst", "First responses within SLA", responded.Count == 0 ? null : Pct(responded.Count(t => t.FirstResponseAt <= t.FirstResponseDueAt), responded.Count), "percent",
                        responded.Count == 0 ? "No responded tickets in range" : $"Calculated from {responded.Count} responded tickets' timestamps"),
                    M("slaResolution", "Resolutions within SLA", resolved.Count(t => t.ResolutionDueAt != null) == 0 ? null
                        : Pct(resolved.Count(t => t.ResolutionDueAt != null && t.ResolvedAt <= t.ResolutionDueAt), resolved.Count(t => t.ResolutionDueAt != null)), "percent"),
                },
                Charts =
                {
                    Bars("monthly", "Tickets created per month", months.Select(m => (m.ToString("MMM yyyy"), (decimal)tickets.Count(t => t.CreatedAt >= m && t.CreatedAt < m.AddMonths(1))))),
                    Bars("status", "Tickets by status", tickets.GroupBy(t => t.Status.ToString()).Select(g => (g.Key, (decimal)g.Count())), "hbar"),
                    Bars("priority", "Tickets by priority", tickets.GroupBy(t => t.Priority.ToString()).Select(g => (g.Key, (decimal)g.Count())), "hbar"),
                    Bars("category", "Tickets by category", tickets.GroupBy(t => t.Category).OrderByDescending(g => g.Count()).Select(g => (g.Key, (decimal)g.Count())), "hbar"),
                },
                Tables =
                {
                    new TableDto
                    {
                        Key = "byOrg", Title = "Tickets by organization",
                        Columns = { C("organization", "Organization"), C("total", "Tickets", "number"), C("open", "Open", "number"), C("critical", "Critical", "number") },
                        Rows = tickets.GroupBy(t => t.OrganizationId).OrderByDescending(g => g.Count()).Take(50).Select(g => new Dictionary<string, object?>
                        {
                            ["organization"] = s.Orgs.FirstOrDefault(o => o.Id == g.Key)?.Name, ["total"] = g.Count(),
                            ["open"] = g.Count(t => SupportTicketService.IsActive(t.Status)), ["critical"] = g.Count(t => t.Priority == SupportTicketPriority.Critical),
                        }).ToList(),
                    },
                },
                Notes = { "SLA figures are computed only from stored ticket timestamps and the configured SLA targets; they are not a service commitment." },
            };
        }

        private async Task<ReportDto> MonitoringAsync(Scope s, CancellationToken ct)
        {
            var now = Now;
            var ids = s.Ids.ToList();
            var counts = await CountsAsync(s, ct);
            var idStrings = ids.Select(i => i.ToString()).ToList();
            var lastAudit = await _db.PlatformAuditLogs.AsNoTracking().Where(l => l.TargetType == "Organization" && l.TargetId != null && idStrings.Contains(l.TargetId))
                .GroupBy(l => l.TargetId).Select(g => new { g.Key, At = g.Max(l => l.CreatedAt) }).ToListAsync(ct);
            var lastEnrollment = await _db.StudentEnrollments.AsNoTracking().Where(e => ids.Contains(e.OrganizationId))
                .GroupBy(e => e.OrganizationId).Select(g => new { g.Key, At = g.Max(e => e.EnrolledAt) }).ToListAsync(ct);
            var lastApplication = await _db.CourseEnrollments.AsNoTracking().Where(e => ids.Contains(e.OrganizationId))
                .GroupBy(e => e.OrganizationId).Select(g => new { g.Key, At = g.Max(e => e.CreatedAt) }).ToListAsync(ct);
            var lastBatch = await _db.Batches.AsNoTracking().Where(b => ids.Contains(b.OrganizationId))
                .GroupBy(b => b.OrganizationId).Select(g => new { g.Key, At = g.Max(b => b.CreatedDate) }).ToListAsync(ct);
            var tickets = await _db.PlatformSupportTickets.AsNoTracking().Where(t => ids.Contains(t.OrganizationId))
                .Select(t => new { t.OrganizationId, t.Status, t.Priority, t.LastActivityAt }).ToListAsync(ct);
            var failed = await _db.SubscriptionPayments.AsNoTracking().Where(p => ids.Contains(p.OrganizationId) && p.Status == PlatformPaymentStatus.Rejected && p.UpdatedAt >= now.AddDays(-90))
                .GroupBy(p => p.OrganizationId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
            var usage = new Dictionary<int, decimal>();
            if (_entitlements != null)
                foreach (var org in s.Orgs.Where(o => o.Status == OrganizationStatus.Active))
                {
                    var limits = await _entitlements.LimitsAsync(org.Id, withUsage: true, ct);
                    var pct = limits.Where(l => l.Limit is > 0).Select(l => 100m * l.Used / l.Limit!.Value).DefaultIfEmpty(0).Max();
                    usage[org.Id] = Math.Round(pct, 1);
                }

            DateTime? Last(int id)
            {
                var candidates = new List<DateTime?>
                {
                    lastAudit.FirstOrDefault(x => x.Key == id.ToString())?.At, lastEnrollment.FirstOrDefault(x => x.Key == id)?.At,
                    lastApplication.FirstOrDefault(x => x.Key == id)?.At, lastBatch.FirstOrDefault(x => x.Key == id)?.At,
                    tickets.Where(t => t.OrganizationId == id).Select(t => (DateTime?)t.LastActivityAt).DefaultIfEmpty(null).Max(),
                };
                return candidates.Where(c => c != null).DefaultIfEmpty(null).Max();
            }

            var rows = s.Orgs.Where(o => o.Status != OrganizationStatus.Archived).Select(o =>
            {
                s.Current.TryGetValue(o.Id, out var sub);
                var last = Last(o.Id);
                var expiry = sub != null && Live.Contains(sub.Status) ? sub.ExpiryDate : (DateTime?)null;
                var openTickets = tickets.Count(t => t.OrganizationId == o.Id && SupportTicketService.IsActive(t.Status));
                var critical = tickets.Count(t => t.OrganizationId == o.Id && SupportTicketService.IsActive(t.Status) && t.Priority == SupportTicketPriority.Critical);
                var usePct = usage.TryGetValue(o.Id, out var u) ? u : (decimal?)null;
                var flags = new List<string>();
                if (o.Status == OrganizationStatus.Active && (last == null || last < now.AddDays(-30))) flags.Add("Inactive 30+ days");
                if (expiry != null && expiry <= now.AddDays(14)) flags.Add("Expires within 14 days");
                if (critical > 0) flags.Add("Open critical ticket");
                if (usePct >= 80) flags.Add("Near usage limit");
                if (failed.ContainsKey(o.Id)) flags.Add("Rejected payment (90 days)");
                return new Dictionary<string, object?>
                {
                    ["organization"] = o.Name, ["code"] = o.Code, ["status"] = o.Status.ToString(),
                    ["subscription"] = o.Policy == OrganizationSubscriptionPolicy.Legacy ? "Legacy" : sub?.Status.ToString() ?? "None",
                    ["lastActivity"] = last, ["students"] = counts[o.Id].Students, ["mentors"] = counts[o.Id].Mentors, ["employees"] = counts[o.Id].Employees,
                    ["courses"] = counts[o.Id].Courses, ["batches"] = counts[o.Id].Batches, ["usage"] = usePct, ["openTickets"] = openTickets,
                    ["expiry"] = expiry, ["flags"] = string.Join(", ", flags),
                };
            }).OrderByDescending(r => ((string)r["flags"]!).Length).ThenBy(r => r["organization"]).ToList();

            int Flag(string text) => rows.Count(r => ((string)r["flags"]!).Contains(text));
            return new ReportDto
            {
                Title = "Organization activity monitoring",
                Metrics =
                {
                    M("inactive", "Inactive 30+ days", Flag("Inactive")),
                    M("nearExpiry", "Expiring within 14 days", Flag("Expires")),
                    M("critical", "With open critical tickets", Flag("critical")),
                    M("nearLimit", "Near usage limits", Flag("Near usage")),
                    M("failedPayments", "Rejected payments (90 days)", Flag("Rejected payment")),
                },
                Tables =
                {
                    new TableDto
                    {
                        Key = "organizations", Title = "Organizations",
                        Columns =
                        {
                            C("organization", "Organization"), C("code", "Code"), C("status", "Status"), C("subscription", "Subscription"), C("lastActivity", "Last recorded activity", "date"),
                            C("students", "Students", "number"), C("mentors", "Mentors", "number"), C("employees", "Employees", "number"), C("courses", "Courses", "number"),
                            C("batches", "Batches", "number"), C("usage", "Highest limit use", "percent"), C("openTickets", "Open tickets", "number"), C("expiry", "Subscription expiry", "date"),
                            C("flags", "Attention"),
                        },
                        Rows = rows,
                        Note = "Last recorded activity = the latest of: platform audit entries about the organization, batch enrollments, enrollment applications, batch creation and support ticket activity. Sign-in activity is not tracked.",
                    },
                },
            };
        }
    }
}
