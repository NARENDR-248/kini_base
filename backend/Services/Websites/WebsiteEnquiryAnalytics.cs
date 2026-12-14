using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Websites
{
    public class EnquiryAnalyticsDto
    {
        /// <summary>all | 30d | 90d | 12m. Figures cover enquiries received in the range (their current state).</summary>
        public string Range { get; set; } = "all";
        public DateTime? From { get; set; }
        public int Total { get; set; }
        public int New { get; set; }
        public int InProgress { get; set; }
        public int Resolved { get; set; }
        public int Converted { get; set; }
        public int InAdmission { get; set; }
        /// <summary>Converted / Total as a percentage with one decimal; null when there are no enquiries.</summary>
        public decimal? ConversionRate { get; set; }
        public int Unassigned { get; set; }
        /// <summary>Pending follow-ups past due right now (not limited to the range).</summary>
        public int OverdueFollowUps { get; set; }
        /// <summary>Per assignee; only for callers who see every enquiry (institute admin).</summary>
        public List<EnquiryAssigneeStatDto>? ByAssignee { get; set; }
    }

    public class EnquiryAssigneeStatDto
    {
        public int? EmployeeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Assigned { get; set; }
        public int Open { get; set; }
        public int Resolved { get; set; }
        public int Converted { get; set; }
        public decimal? ConversionRate { get; set; }
    }

    /// <summary>Phase 7H: enquiry analytics, computed from the enquiries the caller can see.</summary>
    public partial class WebsiteEnquiryWorkService
    {
        public static readonly string[] AnalyticsRanges = { "all", "30d", "90d", "12m" };

        private static decimal? Rate(int part, int whole) => whole == 0 ? null : Math.Round(part * 100m / whole, 1);

        public async Task<EnquiryAnalyticsDto> AnalyticsAsync(EnquiryActor actor, string? range, CancellationToken ct = default)
        {
            await SyncConversionsAsync(actor.OrganizationId, ct);
            range = AnalyticsRanges.Contains(range) ? range! : "all";
            var now = Now;
            DateTime? from = range switch { "30d" => now.AddDays(-30), "90d" => now.AddDays(-90), "12m" => now.AddMonths(-12), _ => null };

            var visible = Visible(actor).AsNoTracking();
            var q = from is DateTime f ? visible.Where(e => e.CreatedDate >= f) : visible;
            var rows = await q.Select(e => new { e.Status, e.AssignedEmployeeId, Converted = e.ConvertedAt != null,
                    Started = e.ConvertedAt == null && (e.ConversionStartedAt != null || e.CourseEnrollmentId != null) })
                .ToListAsync(ct);

            var dto = new EnquiryAnalyticsDto
            {
                Range = range,
                From = from,
                Total = rows.Count,
                New = rows.Count(r => r.Status == EnquiryStatuses.New),
                InProgress = rows.Count(r => r.Status == EnquiryStatuses.InProgress),
                Resolved = rows.Count(r => r.Status == EnquiryStatuses.Resolved),
                Converted = rows.Count(r => r.Converted),
                InAdmission = rows.Count(r => r.Started),
                Unassigned = rows.Count(r => r.AssignedEmployeeId == null),
                OverdueFollowUps = await visible.CountAsync(e => e.NextFollowUpAt != null && e.NextFollowUpAt < now, ct),
            };
            dto.ConversionRate = Rate(dto.Converted, dto.Total);

            if (actor.SeesAll)
            {
                var names = await EmployeeNamesAsync(rows.Select(r => r.AssignedEmployeeId), ct);
                dto.ByAssignee = rows.GroupBy(r => r.AssignedEmployeeId)
                    .Select(g =>
                    {
                        var converted = g.Count(r => r.Converted);
                        return new EnquiryAssigneeStatDto
                        {
                            EmployeeId = g.Key,
                            Name = g.Key is int id ? (names.TryGetValue(id, out var n) && n.Length > 0 ? n : $"Employee #{id}") : "Unassigned",
                            Assigned = g.Count(),
                            Open = g.Count(r => r.Status != EnquiryStatuses.Resolved),
                            Resolved = g.Count(r => r.Status == EnquiryStatuses.Resolved),
                            Converted = converted,
                            ConversionRate = Rate(converted, g.Count()),
                        };
                    })
                    .OrderBy(s => s.EmployeeId == null).ThenByDescending(s => s.Assigned).ThenBy(s => s.Name)
                    .ToList();
            }
            return dto;
        }
    }
}
