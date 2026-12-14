using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Security
{
    public class StudentSessionRowDto
    {
        public long Id { get; set; }
        public int StudentUserId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string? Email { get; set; }
        /// <summary>Short, stable label for the device ("Device 3f9a1c"): the same browser keeps the same label.</summary>
        public string Device { get; set; } = string.Empty;
        public string DeviceType { get; set; } = string.Empty;
        public string? Browser { get; set; }
        public string? OperatingSystem { get; set; }
        public string? IpAddress { get; set; }
        public DateTime SignedInAt { get; set; }
        public DateTime LastActivityAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public string? EndReason { get; set; }
        public string? EndedBy { get; set; }
        public bool Active { get; set; }
    }

    public class StudentLoginEventDto
    {
        public long Id { get; set; }
        public int StudentUserId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string Outcome { get; set; } = string.Empty;
        public string? Detail { get; set; }
        public bool Suspicious { get; set; }
        public string? SuspiciousReason { get; set; }
        public string? Device { get; set; }
        public string DeviceType { get; set; } = string.Empty;
        public string? Browser { get; set; }
        public string? OperatingSystem { get; set; }
        public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class StudentSecurityPage<T>
    {
        public List<T> Items { get; set; } = new();
        public int Total { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public class StudentSecuritySummaryDto
    {
        public int ActiveSessions { get; set; }
        public int SignInsLast24Hours { get; set; }
        public int FailedLast24Hours { get; set; }
        public int SuspiciousLast7Days { get; set; }
        public int IdleTimeoutMinutes { get; set; }
    }

    /// <summary>
    /// Phase 7I: an institute's view of its own students' sign-ins: active sessions, device and sign-in history,
    /// flagged activity, and force logout. Every query is filtered by the caller's institute (resolved from the
    /// database by OrganizationActorResolver), so no institute sees or ends another's student sessions.
    /// </summary>
    public class StudentSecurityAdminService
    {
        private readonly ApplicationDbContext _db;
        private readonly IStudentSessionService _sessions;
        private readonly StudentSessionOptions _options;
        private readonly TimeProvider _clock;

        public StudentSecurityAdminService(ApplicationDbContext db, IStudentSessionService sessions, IOptions<StudentSessionOptions>? options = null, TimeProvider? clock = null)
        {
            _db = db;
            _sessions = sessions;
            _options = options?.Value ?? new StudentSessionOptions();
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;
        private static string Label(string? hash) => string.IsNullOrEmpty(hash) ? "Unknown device" : $"Device {hash[..6]}";

        private IQueryable<User> Students(int orgId) => _db.Users.AsNoTracking().Where(u => u.OrganizationId == orgId && u.Role == UserRole.Student);

        public async Task<StudentSecuritySummaryDto> SummaryAsync(int orgId, CancellationToken ct = default)
        {
            var now = Now;
            var idleCutoff = now.AddMinutes(-_options.IdleTimeoutMinutes);
            var day = now.AddHours(-24);
            var week = now.AddDays(-7);
            var events = _db.StudentLoginEvents.AsNoTracking().Where(e => e.OrganizationId == orgId);
            return new StudentSecuritySummaryDto
            {
                ActiveSessions = await ActiveQuery(orgId, idleCutoff).CountAsync(ct),
                SignInsLast24Hours = await events.CountAsync(e => e.Outcome == "Success" && e.CreatedAt >= day, ct),
                FailedLast24Hours = await events.CountAsync(e => e.Outcome == "Failed" && e.CreatedAt >= day, ct),
                SuspiciousLast7Days = await events.CountAsync(e => e.Suspicious && e.CreatedAt >= week, ct),
                IdleTimeoutMinutes = _options.IdleTimeoutMinutes,
            };
        }

        private IQueryable<StudentSession> ActiveQuery(int orgId, DateTime idleCutoff) =>
            from s in _db.StudentSessions.AsNoTracking()
            join u in Students(orgId) on s.UserId equals u.UserId
            where s.OrganizationId == orgId && s.EndedAt == null && u.ActiveStudentSessionId == s.SessionId && !u.IsDeleted && s.LastActivityAt >= idleCutoff
            select s;

        /// <summary>view "active" = sessions in use now; "history" = every session, newest first. Optional student filter.</summary>
        public async Task<StudentSecurityPage<StudentSessionRowDto>> SessionsAsync(int orgId, string? view, string? search, int? studentUserId, int page, int pageSize, CancellationToken ct = default)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 5, 100);
            var idleCutoff = Now.AddMinutes(-_options.IdleTimeoutMinutes);
            var q = from s in _db.StudentSessions.AsNoTracking()
                    join u in Students(orgId) on s.UserId equals u.UserId
                    where s.OrganizationId == orgId
                    select new { s, u };
            if (view == "active") q = q.Where(x => x.s.EndedAt == null && x.u.ActiveStudentSessionId == x.s.SessionId && !x.u.IsDeleted && x.s.LastActivityAt >= idleCutoff);
            if (studentUserId is int sid) q = q.Where(x => x.u.UserId == sid);
            var term = (search ?? string.Empty).Trim();
            if (term.Length > 0) q = q.Where(x => (x.u.FirstName + " " + x.u.LastName).Contains(term) || (x.u.Email ?? "").Contains(term) || (x.s.IpAddress ?? "").Contains(term));

            var total = await q.CountAsync(ct);
            var rows = await q.OrderByDescending(x => view == "active" ? x.s.LastActivityAt : x.s.CreatedAt).ThenByDescending(x => x.s.Id)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return new StudentSecurityPage<StudentSessionRowDto>
            {
                Total = total, Page = page, PageSize = pageSize,
                Items = rows.Select(x => new StudentSessionRowDto
                {
                    Id = x.s.Id, StudentUserId = x.u.UserId, StudentName = $"{x.u.FirstName} {x.u.LastName}".Trim(), Email = x.u.Email,
                    Device = Label(x.s.DeviceIdHash), DeviceType = x.s.DeviceType, Browser = x.s.Browser, OperatingSystem = x.s.OperatingSystem,
                    IpAddress = x.s.IpAddress, SignedInAt = x.s.CreatedAt, LastActivityAt = x.s.LastActivityAt, EndedAt = x.s.EndedAt,
                    EndReason = x.s.EndReason, EndedBy = x.s.EndedBy,
                    Active = x.s.EndedAt == null && x.u.ActiveStudentSessionId == x.s.SessionId && !x.u.IsDeleted && x.s.LastActivityAt >= idleCutoff,
                }).ToList(),
            };
        }

        /// <summary>Sign-in attempts (successful and failed). suspiciousOnly limits it to flagged ones.</summary>
        public async Task<StudentSecurityPage<StudentLoginEventDto>> EventsAsync(int orgId, bool suspiciousOnly, string? outcome, string? search, int? studentUserId, int page, int pageSize, CancellationToken ct = default)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 5, 100);
            var q = from e in _db.StudentLoginEvents.AsNoTracking()
                    join u in Students(orgId) on e.UserId equals u.UserId
                    where e.OrganizationId == orgId
                    select new { e, u };
            if (suspiciousOnly) q = q.Where(x => x.e.Suspicious);
            if (outcome is "Success" or "Failed") q = q.Where(x => x.e.Outcome == outcome);
            if (studentUserId is int sid) q = q.Where(x => x.u.UserId == sid);
            var term = (search ?? string.Empty).Trim();
            if (term.Length > 0) q = q.Where(x => (x.u.FirstName + " " + x.u.LastName).Contains(term) || (x.u.Email ?? "").Contains(term) || (x.e.IpAddress ?? "").Contains(term));

            var total = await q.CountAsync(ct);
            var rows = await q.OrderByDescending(x => x.e.CreatedAt).ThenByDescending(x => x.e.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
            return new StudentSecurityPage<StudentLoginEventDto>
            {
                Total = total, Page = page, PageSize = pageSize,
                Items = rows.Select(x => new StudentLoginEventDto
                {
                    Id = x.e.Id, StudentUserId = x.u.UserId, StudentName = $"{x.u.FirstName} {x.u.LastName}".Trim(), Email = x.u.Email,
                    Outcome = x.e.Outcome, Detail = x.e.Detail, Suspicious = x.e.Suspicious, SuspiciousReason = x.e.SuspiciousReason,
                    Device = x.e.DeviceIdHash == null ? null : Label(x.e.DeviceIdHash), DeviceType = x.e.DeviceType, Browser = x.e.Browser,
                    OperatingSystem = x.e.OperatingSystem, IpAddress = x.e.IpAddress, CreatedAt = x.e.CreatedAt,
                }).ToList(),
            };
        }

        /// <summary>Force logout. A session of another institute's student is "not found".</summary>
        public async Task<bool> RevokeAsync(int orgId, long id, string actor, CancellationToken ct = default)
        {
            var sessionId = await (from s in _db.StudentSessions.AsNoTracking()
                                   join u in Students(orgId) on s.UserId equals u.UserId
                                   where s.Id == id && s.OrganizationId == orgId
                                   select s.SessionId).FirstOrDefaultAsync(ct);
            if (sessionId == null) return false;
            await _sessions.EndAsync(sessionId, StudentSessionEndReasons.ForcedByAdmin, actor, ct);
            return true;
        }
    }
}
