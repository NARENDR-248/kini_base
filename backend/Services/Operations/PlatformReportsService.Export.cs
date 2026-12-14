using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Operations
{
    public sealed record ExportColumn(string Header, string Format = "text");

    public sealed class ExportDefinition
    {
        public string Type { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public List<ExportColumn> Columns { get; init; } = new();
        public Dictionary<string, string> Filters { get; init; } = new();
        public DateTime GeneratedAt { get; init; }
        public string PlatformName { get; set; } = "Kini EduHub";
        public string PrimaryColor { get; set; } = "#0B2A5B";
        public string AccentColor { get; set; } = "#F97316";
        public byte[]? Logo { get; set; }
        public Func<CancellationToken, IAsyncEnumerable<object?[]>> Rows { get; init; } = _ => PlatformReportsService.Async(Array.Empty<object?[]>());
    }

    public partial class PlatformReportsService
    {
        public const int ExcelRowLimit = 50_000;
        public const int PdfRowLimit = 5_000;
        private const int PageSize = 1000;

        /// <summary>Export types and the report section whose permissions they follow.</summary>
        public static readonly Dictionary<string, string> ExportTypes = new()
        {
            ["organizations"] = "organizations", ["subscriptions"] = "subscriptions", ["payments"] = "payments", ["revenue"] = "revenue",
            ["students"] = "students", ["mentors"] = "mentors", ["employees"] = "employees", ["courses"] = "courses", ["batches"] = "batches",
            ["support"] = "support", ["features"] = "features", ["monitoring"] = "monitoring",
        };

        public async Task<ExportDefinition> ExportAsync(string type, ReportFilters f, CancellationToken ct = default)
        {
            var (from, to) = Range(f);
            var scope = await ScopeAsync(f, ct);
            var filters = await DescribeAsync(f, from, to, ct);
            var ids = scope.Ids.ToList();
            var now = Now;
            var general = await _settings.GetSectionAsync<GeneralSettings>("general", ct);
            var branding = await _settings.GetSectionAsync<BrandingSettings>("branding", ct);
            byte[]? logo = null;
            if (branding.LogoPath != null && _files?.OpenRead(branding.LogoPath) is { } stream)
                await using (stream)
                {
                    if (stream.Length <= 2 * 1024 * 1024)
                    {
                        using var ms = new MemoryStream();
                        await stream.CopyToAsync(ms, ct);
                        logo = ms.ToArray();
                    }
                }
            ExportDefinition Def(string title, IEnumerable<ExportColumn> cols, Func<CancellationToken, IAsyncEnumerable<object?[]>> rows) =>
                new()
                {
                    Type = type, Title = title, Columns = cols.ToList(), Filters = filters, GeneratedAt = now, Rows = rows,
                    PlatformName = string.IsNullOrWhiteSpace(general.PlatformName) ? "Kini EduHub" : general.PlatformName,
                    PrimaryColor = branding.PrimaryColor, AccentColor = branding.SecondaryColor, Logo = logo,
                };

            switch (type)
            {
                case "organizations":
                {
                    var counts = await CountsAsync(scope, ct);
                    return Def("Organization report", new[]
                    {
                        new ExportColumn("Code"), new("Organization"), new("Type"), new("City"), new("State"), new("Status"), new("Plan"),
                        new("Subscription status"), new("Subscription expiry", "date"), new("Students", "number"), new("Mentors", "number"),
                        new("Employees", "number"), new("Courses", "number"), new("Batches", "number"), new("Registered", "date"),
                    }, _ => Async(scope.Orgs.OrderBy(o => o.Code).Select(o =>
                    {
                        scope.Current.TryGetValue(o.Id, out var sub);
                        var c = counts[o.Id];
                        return new object?[]
                        {
                            o.Code, o.Name, o.Type, o.City, o.State, o.Status.ToString(), PlanLabel(scope, o.Id),
                            o.Policy == OrganizationSubscriptionPolicy.Legacy ? "Legacy" : sub?.Status.ToString(), sub?.ExpiryDate,
                            c.Students, c.Mentors, c.Employees, c.Courses, c.Batches, o.CreatedDate,
                        };
                    })));
                }
                case "subscriptions":
                    return Def("Subscription report", new[]
                    {
                        new ExportColumn("Organization"), new("Code"), new("Plan"), new("Cycle"), new("Status"), new("Start", "date"), new("Expiry", "date"),
                        new("Price", "currency"), new("Currency"), new("Cancelled", "date"),
                    }, c => Paged(_db.Subscriptions.AsNoTracking().Where(s => ids.Contains(s.OrganizationId)).OrderBy(s => s.SubscriptionId)
                        .Select(s => new object?[]
                        {
                            s.Organization!.OrganizationName, s.Organization.OrganizationCode, s.Plan != null ? s.Plan.Name : s.PlanName, s.BillingCycle.ToString(),
                            s.Status.ToString(), s.StartDate, s.ExpiryDate, s.Price, s.Currency, s.CancelledAt,
                        }), c));
                case "payments":
                {
                    var q = _db.SubscriptionPayments.AsNoTracking().Where(p => ids.Contains(p.OrganizationId) && p.SubmittedAt >= from && p.SubmittedAt < to);
                    if (Enum.TryParse<PlatformPaymentStatus>(f.PaymentStatus, true, out var ps)) q = q.Where(p => p.Status == ps);
                    return Def("Platform payment report", new[]
                    {
                        new ExportColumn("Organization"), new("Order"), new("Plan"), new("Type"), new("Amount", "currency"), new("UTR (last 4)"),
                        new("Status"), new("Submitted", "date"), new("Verified", "date"), new("Rejection reason"),
                    }, c => Paged(q.OrderBy(p => p.PaymentId).Select(p => new object?[]
                    {
                        p.Organization!.OrganizationName, p.Order!.OrderNumber, p.Order.PlanName, p.Order.Kind.ToString(), p.Amount,
                        p.Utr.Length > 4 ? "…" + p.Utr.Substring(p.Utr.Length - 4) : p.Utr,
                        p.Status.ToString(), p.SubmittedAt, p.VerifiedAt, p.RejectionReason,
                    }), c));
                }
                case "revenue":
                {
                    var verified = await _db.SubscriptionPayments.AsNoTracking()
                        .Where(p => ids.Contains(p.OrganizationId) && p.Status == PlatformPaymentStatus.Verified && p.VerifiedAt >= from && p.VerifiedAt < to)
                        .Select(p => new { p.Amount, p.Order!.Kind, VerifiedAt = p.VerifiedAt!.Value }).ToListAsync(ct);
                    return Def("Revenue report (verified collections)", new[]
                    {
                        new ExportColumn("Month"), new("Verified collections", "currency"), new("New and upgrades", "currency"), new("Renewals", "currency"), new("Payments", "number"),
                    }, _ => Async(Months(from, to).Select(m =>
                    {
                        var x = verified.Where(v => v.VerifiedAt >= m && v.VerifiedAt < m.AddMonths(1)).ToList();
                        return new object?[]
                        {
                            m.ToString("yyyy-MM"), x.Sum(v => v.Amount), x.Where(v => v.Kind != SubscriptionOrderKind.Renewal).Sum(v => v.Amount),
                            x.Where(v => v.Kind == SubscriptionOrderKind.Renewal).Sum(v => v.Amount), x.Count,
                        };
                    })));
                }
                case "students":
                {
                    var counts = await CountsAsync(scope, ct);
                    var ended = await _db.StudentEnrollments.AsNoTracking().Where(e => ids.Contains(e.OrganizationId) && (!e.IsActive || e.EndedAt != null))
                        .GroupBy(e => e.OrganizationId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
                    return Def("Student summary report", new[]
                    {
                        new ExportColumn("Organization"), new("Code"), new("Students", "number"), new("Active enrollments", "number"), new("Ended enrollments", "number"),
                    }, _ => Async(scope.Orgs.OrderBy(o => o.Code).Select(o => new object?[]
                        { o.Name, o.Code, counts[o.Id].Students, counts[o.Id].ActiveEnrollments, ended.GetValueOrDefault(o.Id) })));
                }
                case "mentors":
                case "employees":
                {
                    var counts = await CountsAsync(scope, ct);
                    var mentors = type == "mentors";
                    return Def(mentors ? "Mentor summary report" : "Employee summary report", new[]
                    {
                        new ExportColumn("Organization"), new("Code"), new(mentors ? "Mentors" : "Employees", "number"), new("Batches", "number"),
                    }, _ => Async(scope.Orgs.OrderBy(o => o.Code).Select(o => new object?[]
                        { o.Name, o.Code, mentors ? counts[o.Id].Mentors : counts[o.Id].Employees, counts[o.Id].Batches })));
                }
                case "courses":
                    return Def("Course report", new[]
                    {
                        new ExportColumn("Organization"), new("Course code"), new("Course"), new("Level"), new("Active"), new("Public"), new("Archived"),
                        new("Price", "currency"), new("Batches", "number"), new("Active enrollments", "number"),
                    }, c => Paged(_db.Courses.AsNoTracking().Where(x => ids.Contains(x.OrganizationId)).OrderBy(x => x.CourseId).Select(x => new object?[]
                    {
                        x.Organization.OrganizationName, x.CourseCode, x.CourseName, x.Level, x.Status ? "Yes" : "No", x.IsPublic ? "Yes" : "No", x.IsArchived ? "Yes" : "No",
                        x.Price, x.Batches.Count, _db.StudentEnrollments.Count(e => e.CourseId == x.CourseId && e.IsActive),
                    }), c));
                case "batches":
                    return Def("Batch report", new[]
                    {
                        new ExportColumn("Organization"), new("Batch"), new("Course"), new("Status"), new("Start", "date"), new("End", "date"),
                        new("Capacity", "number"), new("Active enrollments", "number"),
                    }, c => Paged(_db.Batches.AsNoTracking().Where(x => ids.Contains(x.OrganizationId)).OrderBy(x => x.BatchId).Select(x => new object?[]
                    {
                        x.Organization.OrganizationName, x.BatchName, x.Course.CourseName, x.Status.ToString(), x.StartDate, x.EndDate, x.Capacity,
                        _db.StudentEnrollments.Count(e => e.BatchId == x.BatchId && e.IsActive),
                    }), c));
                case "support":
                {
                    var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
                    var q = _db.PlatformSupportTickets.AsNoTracking().Where(t => ids.Contains(t.OrganizationId) && t.CreatedAt >= from && t.CreatedAt < to);
                    return Def("Support ticket report", new[]
                    {
                        new ExportColumn("Ticket"), new("Organization"), new("Code"), new("Subject"), new("Category"), new("Priority"), new("Status"),
                        new("Assigned to"), new("Created", "date"), new("First response", "date"), new("Resolved", "date"), new("SLA"),
                    }, c => PagedTickets(q, support, c));
                }
                case "features":
                {
                    var report = await FeaturesAsync(scope, ct);
                    var table = report.Tables.First(t => t.Key == "availability");
                    return Def("Feature availability report", table.Columns.Select(x => new ExportColumn(x.Label, x.Format)),
                        _ => Async(table.Rows.Select(r => table.Columns.Select(x => r.GetValueOrDefault(x.Key)).ToArray())));
                }
                case "monitoring":
                {
                    var report = await MonitoringAsync(scope, ct);
                    var table = report.Tables[0];
                    return Def("Organization activity report", table.Columns.Select(x => new ExportColumn(x.Label, x.Format)),
                        _ => Async(table.Rows.Select(r => table.Columns.Select(x => r.GetValueOrDefault(x.Key)).ToArray())));
                }
                default:
                    throw BillingException.Invalid("type", "Unknown report type.");
            }
        }

        public static async IAsyncEnumerable<object?[]> Async(IEnumerable<object?[]> rows)
        {
            foreach (var r in rows) yield return r;
            await Task.CompletedTask;
        }

        private static async IAsyncEnumerable<object?[]> Paged(IQueryable<object?[]> query, [EnumeratorCancellation] CancellationToken ct)
        {
            for (var page = 0; ; page++)
            {
                var rows = await query.Skip(page * PageSize).Take(PageSize).ToListAsync(ct);
                foreach (var r in rows) yield return r;
                if (rows.Count < PageSize) yield break;
            }
        }

        private async IAsyncEnumerable<object?[]> PagedTickets(IQueryable<PlatformSupportTicket> query, SupportSettings support, [EnumeratorCancellation] CancellationToken ct)
        {
            var ordered = query.OrderBy(t => t.TicketId);
            var now = Now;
            for (var page = 0; ; page++)
            {
                var rows = await ordered.Skip(page * PageSize).Take(PageSize).Select(t => new
                {
                    Ticket = t, t.Organization!.OrganizationName, t.Organization.OrganizationCode,
                    Assignee = t.AssignedTo == null ? null : (t.AssignedTo.FullName ?? t.AssignedTo.Email),
                }).ToListAsync(ct);
                foreach (var r in rows)
                {
                    var t = r.Ticket;
                    yield return new object?[]
                    {
                        t.TicketNumber, r.OrganizationName, r.OrganizationCode, t.Subject, t.Category, t.Priority.ToString(), t.Status.ToString(),
                        r.Assignee, t.CreatedAt, t.FirstResponseAt, t.ResolvedAt, SupportTicketService.Sla(t, now, support.Escalation.WarnBeforeDueMinutes).Overall,
                    };
                }
                if (rows.Count < PageSize) yield break;
            }
        }

        // ---------------- Writers ----------------

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static string Text(object? v, string format) => v switch
        {
            null => string.Empty,
            DateTime d => d.ToString(format == "date" ? "yyyy-MM-dd HH:mm" : "u", Inv),
            decimal m => m.ToString(format == "percent" ? "0.0" : "0.##", Inv),
            double x => x.ToString("0.##", Inv),
            float x => x.ToString("0.##", Inv),
            IFormattable i => i.ToString(null, Inv),
            _ => v.ToString() ?? string.Empty,
        };

        /// <summary>Spreadsheet formula-injection guard for text cells.</summary>
        public static string SafeCell(string s) => s.Length > 0 && "=+-@\t\r".Contains(s[0]) ? "'" + s : s;

        /// <summary>Streams CSV: title, generation time and filters first, then the header and rows.</summary>
        public static async Task WriteCsvAsync(ExportDefinition def, Stream output, CancellationToken ct)
        {
            await using var w = new StreamWriter(output, new UTF8Encoding(true), 64 * 1024, leaveOpen: true);
            static string Q(string s) => OrganizationLifecycleService.Csv(s);
            await w.WriteLineAsync($"{Q("Report")},{Q(def.Title)}");
            await w.WriteLineAsync($"{Q("Generated (UTC)")},{Q(def.GeneratedAt.ToString("yyyy-MM-dd HH:mm", Inv))}");
            foreach (var (k, v) in def.Filters) await w.WriteLineAsync($"{Q("Filter: " + k)},{Q(v)}");
            await w.WriteLineAsync();
            await w.WriteLineAsync(string.Join(",", def.Columns.Select(c => Q(c.Header))));
            var n = 0;
            await foreach (var row in def.Rows(ct).WithCancellation(ct))
            {
                await w.WriteLineAsync(string.Join(",", row.Select((v, i) => v is null ? "" : v is decimal or int or long or double
                    ? Text(v, def.Columns[i].Format) : Q(Text(v, def.Columns[i].Format)))));
                if (++n % 1000 == 0) await w.FlushAsync(ct);
            }
            await w.FlushAsync(ct);
        }

        public static async Task<byte[]> ExcelAsync(ExportDefinition def, CancellationToken ct)
        {
            var rows = await CollectAsync(def, ExcelRowLimit, ct);
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Report");
            ws.Cell(1, 1).Value = SafeCell(def.Title);
            ws.Cell(1, 1).Style.Font.Bold = true;
            ws.Cell(1, 1).Style.Font.FontSize = 14;
            ws.Cell(2, 1).Value = "Generated (UTC)";
            ws.Cell(2, 2).Value = def.GeneratedAt.ToString("yyyy-MM-dd HH:mm", Inv);
            var r = 3;
            foreach (var (k, v) in def.Filters) { ws.Cell(r, 1).Value = SafeCell("Filter: " + k); ws.Cell(r, 2).Value = SafeCell(v); r++; }
            r++;
            var header = r;
            for (var c = 0; c < def.Columns.Count; c++)
            {
                var cell = ws.Cell(header, c + 1);
                cell.Value = SafeCell(def.Columns[c].Header);
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8EEF9");
            }
            foreach (var row in rows)
            {
                r++;
                for (var c = 0; c < row.Length; c++)
                {
                    var cell = ws.Cell(r, c + 1);
                    switch (row[c])
                    {
                        case null: break;
                        case decimal m: cell.Value = m; if (def.Columns[c].Format == "currency") cell.Style.NumberFormat.Format = "#,##0.00"; break;
                        case int i: cell.Value = i; break;
                        case long l: cell.Value = l; break;
                        case double d: cell.Value = d; break;
                        case DateTime dt: cell.Value = dt; cell.Style.DateFormat.Format = "yyyy-mm-dd hh:mm"; break;
                        default: cell.Value = SafeCell(Text(row[c], def.Columns[c].Format)); break;
                    }
                }
            }
            ws.SheetView.FreezeRows(header);
            ws.Columns().AdjustToContents(header, Math.Min(r, header + 500), 8, 60);
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        public static async Task<byte[]> PdfAsync(ExportDefinition def, CancellationToken ct)
        {
            var rows = await CollectAsync(def, PdfRowLimit, ct);
            QuestPDF.Settings.License = LicenseType.Community;
            var navy = def.PrimaryColor;
            const string muted = "#64748B";
            return Document.Create(doc => doc.Page(page =>
            {
                page.Size(def.Columns.Count > 6 ? PageSizes.A4.Landscape() : PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontFamily("Arial").FontSize(def.Columns.Count > 10 ? 6.5f : 8).FontColor(navy));
                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        if (def.Logo != null) row.ConstantItem(40).Height(28).Image(def.Logo).FitArea();
                        row.RelativeItem().AlignMiddle().PaddingLeft(def.Logo != null ? 6 : 0).Text($"{def.PlatformName} · {def.Title}").FontSize(14).Bold();
                    });
                    col.Item().Text($"Generated {def.GeneratedAt:yyyy-MM-dd HH:mm} UTC").FontColor(muted);
                    foreach (var (k, v) in def.Filters) col.Item().Text($"{k}: {v}").FontColor(muted);
                    col.Item().PaddingTop(4).LineHorizontal(1).LineColor(def.AccentColor);
                });
                page.Content().PaddingTop(8).Table(t =>
                {
                    t.ColumnsDefinition(c => { foreach (var _ in def.Columns) c.RelativeColumn(); });
                    t.Header(h =>
                    {
                        foreach (var c in def.Columns)
                            h.Cell().Background("#E8EEF9").Padding(3).Text(c.Header).Bold();
                    });
                    foreach (var row in rows)
                        for (var i = 0; i < def.Columns.Count; i++)
                            t.Cell().BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(3).Text(Text(i < row.Length ? row[i] : null, def.Columns[i].Format));
                    if (rows.Count == 0)
                        t.Cell().ColumnSpan((uint)def.Columns.Count).Padding(6).Text("No records match these filters.").FontColor(muted);
                });
                page.Footer().AlignRight().Text(x => { x.CurrentPageNumber(); x.Span(" / "); x.TotalPages(); });
            })).GeneratePdf();
        }

        private static async Task<List<object?[]>> CollectAsync(ExportDefinition def, int limit, CancellationToken ct)
        {
            var list = new List<object?[]>();
            await foreach (var row in def.Rows(ct).WithCancellation(ct))
            {
                if (list.Count >= limit)
                    throw new BillingException(413, "EXPORT_TOO_LARGE", $"This export has more than {limit:N0} rows. Narrow the filters or export CSV.");
                list.Add(row);
            }
            return list;
        }
    }
}
