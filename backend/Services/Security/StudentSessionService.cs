using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Security
{
    /// <summary>appsettings "StudentSessions". Defaults are the agreed Phase 7I values.</summary>
    public class StudentSessionOptions
    {
        /// <summary>A session with no request for this long is ended as Idle.</summary>
        public int IdleTimeoutMinutes { get; set; } = 120;
        /// <summary>This many different devices within the window flags the sign-in for review (nothing is blocked).</summary>
        public int SuspiciousDeviceCount { get; set; } = 3;
        public int SuspiciousWindowHours { get; set; } = 24;
        /// <summary>This many failed sign-ins within the window flags the next one.</summary>
        public int SuspiciousFailedCount { get; set; } = 5;
    }

    public sealed record StudentSessionStart(string SessionId, string DeviceId, bool PreviousSessionEnded);

    /// <summary>Why a student token was refused; sent to the browser in the X-Session-Status header.</summary>
    public static class StudentSessionStatus
    {
        public const string Replaced = "replaced";       // signed in on another device
        public const string Expired = "expired";         // idle too long
        public const string Ended = "ended";             // signed out, or ended by the institute
        public const string PasswordChanged = "password-changed";
        public const string AccountClosed = "account-closed";
    }

    public interface IStudentSessionService
    {
        /// <summary>Starts the one active session for a student who just proved who they are; ends any previous one.</summary>
        Task<StudentSessionStart> StartAsync(User user, CancellationToken ct = default);
        /// <summary>Failed sign-in for an existing student account (wrong password and similar).</summary>
        Task RecordFailedAsync(User user, string detail, CancellationToken ct = default);
        /// <summary>Null when the token's session may be used; otherwise a <see cref="StudentSessionStatus"/> value.</summary>
        Task<string?> CheckAsync(int userId, string? sessionId, CancellationToken ct = default);
        /// <summary>Ends a session (logout, force logout…). Returns false when it wasn't active.</summary>
        Task<bool> EndAsync(string sessionId, string reason, string endedBy, CancellationToken ct = default);
    }

    /// <summary>
    /// Phase 7I: ONE student account = ONE active session = ONE device. Users.ActiveStudentSessionId names the only
    /// session that may be used; every student request is checked against it (Program.cs, OnTokenValidated).
    /// A short cache keeps that check cheap; ending a session clears it immediately in this process.
    /// Mentors, employees, institutes and Super Admin never come through here.
    /// </summary>
    public class StudentSessionService : IStudentSessionService
    {
        public const string DeviceHeader = "X-Device-Id";
        private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan TouchEvery = TimeSpan.FromSeconds(60);
        private static readonly Regex DeviceIdShape = new("^[a-f0-9]{32}$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _db;
        private readonly IMemoryCache _cache;
        private readonly IHttpContextAccessor? _http;
        private readonly StudentSessionOptions _options;
        private readonly TimeProvider _clock;

        public StudentSessionService(ApplicationDbContext db, IMemoryCache cache, IOptions<StudentSessionOptions>? options = null,
            IHttpContextAccessor? http = null, TimeProvider? clock = null)
        {
            _db = db;
            _cache = cache;
            _http = http;
            _options = options?.Value ?? new StudentSessionOptions();
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;
        private static string CacheKey(int userId) => $"student-session:{userId}";
        public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
        /// <summary>Changes whenever the password hash changes; the hash itself is never stored here.</summary>
        public static string PasswordStamp(string passwordHash) => Hash("pw:" + passwordHash)[..16];

        private sealed record Snapshot(string? ActiveSessionId, bool Deleted, string PasswordStamp, string? SessionStamp, DateTime? LastActivityAt);

        // ---------------- Sign-in ----------------

        public async Task<StudentSessionStart> StartAsync(User user, CancellationToken ct = default)
        {
            var device = DeviceInfo.From(_http?.HttpContext);
            var deviceId = device.DeviceId is { } given && DeviceIdShape.IsMatch(given) ? given : Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            var deviceHash = Hash("device:" + deviceId);
            var sessionId = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            var now = Now;
            var relational = _db.Database.IsRelational();

            await using var tx = relational ? await _db.Database.BeginTransactionAsync(ct) : null;
            // Two sign-ins at the same moment queue here on the user's row, so exactly one session ends up active.
            if (relational) await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT `UserId` FROM `Users` WHERE `UserId` = {user.UserId} FOR UPDATE", ct);

            var open = await _db.StudentSessions.Where(s => s.UserId == user.UserId && s.EndedAt == null).ToListAsync(ct);
            foreach (var s in open)
            {
                s.EndedAt = now;
                s.EndReason = StudentSessionEndReasons.Replaced;
                s.EndedBy = "Student";
            }

            _db.StudentSessions.Add(new StudentSession
            {
                SessionId = sessionId,
                UserId = user.UserId,
                OrganizationId = user.OrganizationId,
                DeviceIdHash = deviceHash,
                DeviceType = device.DeviceType,
                Browser = device.Browser,
                OperatingSystem = device.OperatingSystem,
                UserAgent = device.UserAgent,
                IpAddress = device.IpAddress,
                PasswordStamp = PasswordStamp(user.PasswordHash ?? string.Empty),
                CreatedAt = now,
                LastActivityAt = now,
            });

            var since = now.AddHours(-_options.SuspiciousWindowHours);
            var recentDevices = await _db.StudentSessions.Where(s => s.UserId == user.UserId && s.CreatedAt >= since)
                .Select(s => s.DeviceIdHash).Distinct().ToListAsync(ct);
            var deviceCount = recentDevices.Contains(deviceHash) ? recentDevices.Count : recentDevices.Count + 1;
            var replacedOther = open.Any(s => s.DeviceIdHash != deviceHash);
            var suspicious = deviceCount >= _options.SuspiciousDeviceCount;
            _db.StudentLoginEvents.Add(new StudentLoginEvent
            {
                UserId = user.UserId,
                OrganizationId = user.OrganizationId,
                Outcome = "Success",
                Detail = replacedOther ? "ReplacedOtherDevice" : null,
                Suspicious = suspicious,
                SuspiciousReason = suspicious ? $"{deviceCount} different devices in {_options.SuspiciousWindowHours} hours" : null,
                DeviceIdHash = deviceHash,
                DeviceType = device.DeviceType,
                Browser = device.Browser,
                OperatingSystem = device.OperatingSystem,
                IpAddress = device.IpAddress,
                CreatedAt = now,
            });

            await _db.SaveChangesAsync(ct);
            if (relational)
                await _db.Database.ExecuteSqlInterpolatedAsync($"UPDATE `Users` SET `ActiveStudentSessionId` = {sessionId} WHERE `UserId` = {user.UserId}", ct);
            else
            {
                var tracked = await _db.Users.FirstAsync(u => u.UserId == user.UserId, ct);
                tracked.ActiveStudentSessionId = sessionId;
                await _db.SaveChangesAsync(ct);
            }
            if (tx != null) await tx.CommitAsync(ct);

            _cache.Remove(CacheKey(user.UserId));
            return new StudentSessionStart(sessionId, deviceId, replacedOther);
        }

        public async Task RecordFailedAsync(User user, string detail, CancellationToken ct = default)
        {
            var device = DeviceInfo.From(_http?.HttpContext);
            var now = Now;
            var since = now.AddHours(-_options.SuspiciousWindowHours);
            var failures = await _db.StudentLoginEvents.CountAsync(e => e.UserId == user.UserId && e.Outcome == "Failed" && e.CreatedAt >= since, ct) + 1;
            var suspicious = failures >= _options.SuspiciousFailedCount;
            _db.StudentLoginEvents.Add(new StudentLoginEvent
            {
                UserId = user.UserId,
                OrganizationId = user.OrganizationId,
                Outcome = "Failed",
                Detail = detail.Length > 40 ? detail[..40] : detail,
                Suspicious = suspicious,
                SuspiciousReason = suspicious ? $"{failures} failed sign-ins in {_options.SuspiciousWindowHours} hours" : null,
                DeviceIdHash = device.DeviceId is { } d && DeviceIdShape.IsMatch(d) ? Hash("device:" + d) : null,
                DeviceType = device.DeviceType,
                Browser = device.Browser,
                OperatingSystem = device.OperatingSystem,
                IpAddress = device.IpAddress,
                CreatedAt = now,
            });
            await _db.SaveChangesAsync(ct);
        }

        // ---------------- Every student request ----------------

        public async Task<string?> CheckAsync(int userId, string? sessionId, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(sessionId)) return StudentSessionStatus.Ended;   // token from before Phase 7I

            var snap = await _cache.GetOrCreateAsync(CacheKey(userId), async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheFor;
                var u = await _db.Users.AsNoTracking().Where(x => x.UserId == userId)
                    .Select(x => new { x.ActiveStudentSessionId, x.IsDeleted, x.PasswordHash }).FirstOrDefaultAsync(ct);
                if (u == null) return new Snapshot(null, true, string.Empty, null, null);
                var s = u.ActiveStudentSessionId == null ? null : await _db.StudentSessions.AsNoTracking()
                    .Where(x => x.SessionId == u.ActiveStudentSessionId && x.EndedAt == null)
                    .Select(x => new { x.PasswordStamp, x.LastActivityAt }).FirstOrDefaultAsync(ct);
                return new Snapshot(s == null ? null : u.ActiveStudentSessionId, u.IsDeleted, PasswordStamp(u.PasswordHash ?? string.Empty), s?.PasswordStamp, s?.LastActivityAt);
            });

            if (snap!.ActiveSessionId != sessionId)
            {
                if (snap.Deleted) return StudentSessionStatus.AccountClosed;
                var ended = await _db.StudentSessions.AsNoTracking().Where(x => x.SessionId == sessionId && x.UserId == userId)
                    .Select(x => x.EndReason).FirstOrDefaultAsync(ct);
                return ended switch
                {
                    StudentSessionEndReasons.Replaced => StudentSessionStatus.Replaced,
                    StudentSessionEndReasons.Idle => StudentSessionStatus.Expired,
                    StudentSessionEndReasons.PasswordChanged => StudentSessionStatus.PasswordChanged,
                    StudentSessionEndReasons.AccountDeleted => StudentSessionStatus.AccountClosed,
                    _ => StudentSessionStatus.Ended,
                };
            }

            if (snap.Deleted)
            {
                await EndAsync(sessionId, StudentSessionEndReasons.AccountDeleted, "System", ct);
                return StudentSessionStatus.AccountClosed;
            }
            if (snap.SessionStamp != snap.PasswordStamp)
            {
                await EndAsync(sessionId, StudentSessionEndReasons.PasswordChanged, "System", ct);
                return StudentSessionStatus.PasswordChanged;
            }

            var now = Now;
            if (snap.LastActivityAt is { } last && now - last > TimeSpan.FromMinutes(_options.IdleTimeoutMinutes))
            {
                await EndAsync(sessionId, StudentSessionEndReasons.Idle, "System", ct);
                return StudentSessionStatus.Expired;
            }
            if (snap.LastActivityAt is { } seen && now - seen > TouchEvery)
            {
                if (_db.Database.IsRelational())
                    await _db.StudentSessions.Where(x => x.SessionId == sessionId && x.EndedAt == null)
                        .ExecuteUpdateAsync(u => u.SetProperty(x => x.LastActivityAt, now), ct);
                else if (await _db.StudentSessions.FirstOrDefaultAsync(x => x.SessionId == sessionId && x.EndedAt == null, ct) is { } live)
                {
                    live.LastActivityAt = now;
                    await _db.SaveChangesAsync(ct);
                }
                _cache.Set(CacheKey(userId), snap with { LastActivityAt = now }, CacheFor);
            }
            return null;
        }

        public async Task<bool> EndAsync(string sessionId, string reason, string endedBy, CancellationToken ct = default)
        {
            var s = await _db.StudentSessions.FirstOrDefaultAsync(x => x.SessionId == sessionId, ct);
            if (s == null || s.EndedAt != null) return false;
            s.EndedAt = Now;
            s.EndReason = reason;
            s.EndedBy = endedBy.Length > 60 ? endedBy[..60] : endedBy;
            await _db.SaveChangesAsync(ct);
            if (_db.Database.IsRelational())
                await _db.Users.Where(u => u.UserId == s.UserId && u.ActiveStudentSessionId == sessionId)
                    .ExecuteUpdateAsync(u => u.SetProperty(x => x.ActiveStudentSessionId, (string?)null), ct);
            else if (await _db.Users.FirstOrDefaultAsync(u => u.UserId == s.UserId && u.ActiveStudentSessionId == sessionId, ct) is { } owner)
            {
                owner.ActiveStudentSessionId = null;
                await _db.SaveChangesAsync(ct);
            }
            _cache.Remove(CacheKey(s.UserId));
            return true;
        }
    }

    /// <summary>Plain description of the signing-in device, from request headers. Display only; never trusted for security.</summary>
    public sealed record DeviceInfo(string? DeviceId, string DeviceType, string? Browser, string? OperatingSystem, string? UserAgent, string? IpAddress)
    {
        public static DeviceInfo From(HttpContext? http)
        {
            var ua = http?.Request.Headers.UserAgent.ToString() ?? string.Empty;
            var deviceId = http?.Request.Headers[StudentSessionService.DeviceHeader].ToString().Trim().ToLowerInvariant();
            var ip = http?.Connection.RemoteIpAddress?.ToString();
            return new DeviceInfo(string.IsNullOrEmpty(deviceId) ? null : deviceId, TypeOf(ua), BrowserOf(ua), OsOf(ua),
                ua.Length == 0 ? null : ua.Length > 300 ? ua[..300] : ua, ip is { Length: > 45 } ? ip[..45] : ip);
        }

        private static string TypeOf(string ua) =>
            ua.Length == 0 ? "Unknown"
            : Regex.IsMatch(ua, "iPad|Tablet|Android(?!.*Mobile)", RegexOptions.IgnoreCase) ? "Tablet"
            : Regex.IsMatch(ua, "Mobi|iPhone|Android", RegexOptions.IgnoreCase) ? "Mobile"
            : "Desktop";

        private static string? BrowserOf(string ua) =>
            ua.Contains("Edg/") ? "Edge" : ua.Contains("OPR/") ? "Opera" : ua.Contains("Firefox/") ? "Firefox"
            : ua.Contains("Chrome/") ? "Chrome" : ua.Contains("Safari/") ? "Safari" : ua.Length == 0 ? null : "Other";

        private static string? OsOf(string ua) =>
            ua.Contains("Windows") ? "Windows" : ua.Contains("Android") ? "Android" : Regex.IsMatch(ua, "iPhone|iPad|iOS") ? "iOS"
            : ua.Contains("Mac OS") ? "macOS" : ua.Contains("Linux") ? "Linux" : ua.Length == 0 ? null : "Other";
    }
}
