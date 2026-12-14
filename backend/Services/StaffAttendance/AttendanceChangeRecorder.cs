using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.StaffAttendance;

namespace TalentSphereAPI.Services.StaffAttendance
{
    /// <summary>
    /// HRMS Phase 2 (D5): every change HR makes to a staff member's day goes through here, so the change, the day's new
    /// decided status and the change-log entry are saved together. The caller holds the month gate and has checked the
    /// lock.
    /// </summary>
    public interface IAttendanceChangeRecorder
    {
        Task<T> RunAsync<T>(OrganizationActor actor, int employeeId, DateOnly date, string source, string reason,
            Func<Task<T>> change, CancellationToken ct = default);
    }

    public class AttendanceChangeRecorder : IAttendanceChangeRecorder
    {
        public const int MinReason = 3;
        public const int MaxReason = 500;

        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        private readonly ApplicationDbContext _db;
        private readonly IAttendanceSummaryService _summaries;

        public AttendanceChangeRecorder(ApplicationDbContext db, IAttendanceSummaryService summaries)
        {
            _db = db;
            _summaries = summaries;
        }

        /// <summary>The reason HR must give for a direct change: 3–500 characters.</summary>
        public static string RequireReason(string? reason)
        {
            var text = reason?.Trim() ?? string.Empty;
            if (text.Length < MinReason)
                throw StaffAttendanceException.Invalid("REASON_REQUIRED", "Enter a reason for the change (at least 3 characters).",
                    new Dictionary<string, string> { ["reason"] = "Enter a reason (at least 3 characters)." });
            if (text.Length > MaxReason)
                throw StaffAttendanceException.Invalid("REASON_REQUIRED", "Keep the reason under 500 characters.",
                    new Dictionary<string, string> { ["reason"] = "Keep the reason under 500 characters." });
            return text;
        }

        public async Task<T> RunAsync<T>(OrganizationActor actor, int employeeId, DateOnly date, string source, string reason,
            Func<Task<T>> change, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var before = await SnapshotAsync(_db, org, employeeId, date, ct);
            await using var tx = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;
            var result = await change();
            // The day is decided again from the new punches (HR overrides are kept, as in every recompute).
            await _summaries.RecomputeDayInGateAsync(org, employeeId, date, ct);
            var after = await SnapshotAsync(_db, org, employeeId, date, ct);
            if (after != before)
            {
                _db.AttendanceChangeLogs.Add(Entry(actor, employeeId, date, source, null, before, after, reason));
                await _db.SaveChangesAsync(ct);
            }
            if (tx != null) await tx.CommitAsync(ct);
            return result;
        }

        public static AttendanceChangeLog Entry(OrganizationActor actor, int employeeId, DateOnly date, string source, int? requestId,
            string before, string after, string reason, DateTime? atUtc = null) => new()
        {
            OrganizationId = actor.OrganizationId,
            EmployeeId = employeeId,
            Date = date,
            Source = source,
            CorrectionRequestId = requestId,
            BeforeJson = before,
            AfterJson = after,
            Reason = Trim(reason, MaxReason),
            ActorUserId = actor.UserId,
            Actor = Trim(actor.Actor, 100),
            AtUtc = atUtc ?? DateTime.UtcNow,
        };

        /// <summary>The day as saved now: the raw punches and the decided status.</summary>
        public static async Task<string> SnapshotAsync(ApplicationDbContext db, int org, int employeeId, DateOnly date, CancellationToken ct)
        {
            var raw = await db.EmployeeAttendances.AsNoTracking()
                .FirstOrDefaultAsync(a => a.OrganizationId == org && a.EmployeeId == employeeId && a.AttendanceDate == date && !a.IsDeleted, ct);
            var day = await db.AttendanceDaySummaries.AsNoTracking()
                .FirstOrDefaultAsync(s => s.OrganizationId == org && s.EmployeeId == employeeId && s.Date == date, ct);
            return Snapshot(raw?.CheckIn, raw?.CheckOut, raw?.Status, day);
        }

        public static string Snapshot(DateTime? checkIn, DateTime? checkOut, string? status, AttendanceDaySummary? day) =>
            Snapshot(checkIn, checkOut, status, day?.Status, day?.PayableFraction, day?.IsFinal, day?.Source);

        public static string Snapshot(DateTime? checkIn, DateTime? checkOut, string? status, string? dayStatus, decimal? payable, bool? final, string? daySource) =>
            JsonSerializer.Serialize(new
            {
                checkIn = checkIn?.ToString("yyyy-MM-ddTHH:mm"),
                checkOut = checkOut?.ToString("yyyy-MM-ddTHH:mm"),
                status,
                dayStatus,
                payableFraction = payable,
                dayFinal = final,
                daySource,
            }, Json);

        private static string Trim(string text, int max) => text.Length <= max ? text : text[..max];
    }
}
