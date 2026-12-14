using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Services.Security;
using TalentSphereAPI.Services.Staff;

namespace TalentSphereAPI.Services.StaffAttendance
{
    /// <summary>HRMS Phase 1 (D8): an institute's three staff security switches. All off until the admin turns them on.</summary>
    public sealed record StaffSecuritySettings(bool SingleStaffSession, bool RequireApprovedDevice, IReadOnlyList<string> IpAllowList)
    {
        public static readonly StaffSecuritySettings Off = new(false, false, Array.Empty<string>());
    }

    /// <summary>Refusal codes check-in and check-out return (D8).</summary>
    public static class StaffSecurityCodes
    {
        public const string DeviceNotApproved = "DEVICE_NOT_APPROVED";
        public const string DeviceLimit = "DEVICE_LIMIT";
        public const string NetworkNotAllowed = "NETWORK_NOT_ALLOWED";
    }

    /// <summary>Why a staff token was refused; sent in X-Session-Status, like the student values.</summary>
    public static class StaffSessionStatus
    {
        public const string Replaced = "replaced";
        public const string Ended = "ended";
    }

    public static class StaffSessionEndReasons
    {
        public const string Replaced = "Replaced";
        public const string Logout = "Logout";
    }

    /// <summary>Office IP allow-list entries: single addresses or CIDR ranges, IPv4 or IPv6.</summary>
    public static class IpAllowList
    {
        public const int MaxEntries = 50;

        /// <summary>Canonical text for a valid entry ("10.0.0.0/24", "203.0.113.7"); false when it is not an address or range.</summary>
        public static bool TryNormalize(string? entry, out string normalized)
        {
            normalized = string.Empty;
            var text = (entry ?? string.Empty).Trim();
            if (text.Length is 0 or > 50) return false;
            if (text.Contains('/'))
            {
                if (!System.Net.IPNetwork.TryParse(text, out var network)) return false;
                normalized = network.ToString();
                return true;
            }
            if (!IPAddress.TryParse(text, out var address)) return false;
            normalized = Normalize(address).ToString();
            return true;
        }

        public static IPAddress Normalize(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

        /// <summary>True when the list is empty (no restriction) or the address matches an entry.</summary>
        public static bool Allows(IReadOnlyList<string> list, IPAddress? remote)
        {
            if (list.Count == 0) return true;
            if (remote == null) return false;
            var ip = Normalize(remote);
            foreach (var entry in list)
            {
                if (entry.Contains('/'))
                {
                    if (System.Net.IPNetwork.TryParse(entry, out var network) && network.Contains(ip)) return true;
                }
                else if (IPAddress.TryParse(entry, out var single) && Normalize(single).Equals(ip)) return true;
            }
            return false;
        }

        public static List<string> Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new();
            try { return JsonSerializer.Deserialize<List<string>>(json) ?? new(); }
            catch (JsonException) { return new(); }
        }
    }

    public interface IStaffSecuritySettingsProvider
    {
        Task<StaffSecuritySettings> GetAsync(int organizationId, CancellationToken ct = default);
    }

    /// <summary>Reads the switches from AttendancePolicies, cached briefly; saving the policy clears the cache in this process.</summary>
    public class StaffSecuritySettingsProvider : IStaffSecuritySettingsProvider
    {
        private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);
        private readonly ApplicationDbContext _db;
        private readonly IMemoryCache _cache;

        public StaffSecuritySettingsProvider(ApplicationDbContext db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        public static string CacheKey(int organizationId) => $"staff-security:{organizationId}";
        public static void Invalidate(IMemoryCache? cache, int organizationId) => cache?.Remove(CacheKey(organizationId));

        public async Task<StaffSecuritySettings> GetAsync(int organizationId, CancellationToken ct = default) =>
            (await _cache.GetOrCreateAsync(CacheKey(organizationId), async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheFor;
                var p = await _db.AttendancePolicies.AsNoTracking().Where(x => x.OrganizationId == organizationId)
                    .Select(x => new { x.SingleStaffSession, x.RequireApprovedDevice, x.CheckInIpAllowListJson }).FirstOrDefaultAsync(ct);
                return p == null ? StaffSecuritySettings.Off
                    : new StaffSecuritySettings(p.SingleStaffSession, p.RequireApprovedDevice, IpAllowList.Parse(p.CheckInIpAllowListJson));
            }))!;
    }

    // ====================================================================== single staff session

    public sealed record StaffSessionStart(string SessionId, string DeviceId, bool PreviousSessionEnded);

    public interface IStaffSessionService
    {
        /// <summary>Records a staff sign-in. With the institute's single-session switch on, it ends every other session.</summary>
        Task<StaffSessionStart> StartAsync(User user, CancellationToken ct = default);
        /// <summary>Null when the token may be used; otherwise a <see cref="StaffSessionStatus"/> value.</summary>
        Task<string?> CheckAsync(int userId, string? sessionId, CancellationToken ct = default);
        Task<bool> EndAsync(string sessionId, string reason, CancellationToken ct = default);
    }

    /// <summary>
    /// D8 switch 1. Every staff sign-in gets a session and becomes the user's newest (Users.ActiveStaffSessionId). Only
    /// when the institute turns the switch on is that enforced: a token whose session is not the newest is refused on the
    /// next request, with X-Session-Status. With the switch off, staff behave exactly as before.
    /// </summary>
    public class StaffSessionService : IStaffSessionService
    {
        private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);
        private static readonly Regex DeviceIdShape = new("^[a-f0-9]{32}$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _db;
        private readonly IMemoryCache _cache;
        private readonly IStaffSecuritySettingsProvider _settings;
        private readonly IHttpContextAccessor? _http;
        private readonly TimeProvider _clock;

        public StaffSessionService(ApplicationDbContext db, IMemoryCache cache, IStaffSecuritySettingsProvider settings,
            IHttpContextAccessor? http = null, TimeProvider? clock = null)
        {
            _db = db;
            _cache = cache;
            _settings = settings;
            _http = http;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;
        private static string CacheKey(int userId) => $"staff-session:{userId}";
        private sealed record Snapshot(string? ActiveSessionId, int? OrganizationId);

        public async Task<StaffSessionStart> StartAsync(User user, CancellationToken ct = default)
        {
            var device = DeviceInfo.From(_http?.HttpContext);
            var deviceId = device.DeviceId is { } given && DeviceIdShape.IsMatch(given) ? given : NewId();
            var deviceHash = StudentSessionService.Hash("device:" + deviceId);
            var sessionId = NewId();
            var now = Now;
            var single = user.OrganizationId is int org && (await _settings.GetAsync(org, ct)).SingleStaffSession;
            var relational = _db.Database.IsRelational();

            await using var tx = relational ? await _db.Database.BeginTransactionAsync(ct) : null;
            // Two sign-ins at the same moment queue on the user's row, so exactly one becomes the newest.
            if (relational) await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT `UserId` FROM `Users` WHERE `UserId` = {user.UserId} FOR UPDATE", ct);

            var replacedOther = false;
            if (single)
            {
                var open = await _db.StaffSessions.Where(s => s.UserId == user.UserId && s.EndedAt == null).ToListAsync(ct);
                foreach (var s in open)
                {
                    s.EndedAt = now;
                    s.EndReason = StaffSessionEndReasons.Replaced;
                }
                replacedOther = open.Any(s => s.DeviceIdHash != deviceHash);
            }

            _db.StaffSessions.Add(new StaffSession
            {
                SessionId = sessionId,
                UserId = user.UserId,
                OrganizationId = user.OrganizationId ?? 0,
                DeviceIdHash = deviceHash,
                UserAgent = device.UserAgent,
                IpAddress = device.IpAddress,
                CreatedAt = now,
                LastActivityAt = now,
            });
            await _db.SaveChangesAsync(ct);

            if (relational)
                await _db.Database.ExecuteSqlInterpolatedAsync($"UPDATE `Users` SET `ActiveStaffSessionId` = {sessionId} WHERE `UserId` = {user.UserId}", ct);
            else
            {
                var tracked = await _db.Users.FirstAsync(u => u.UserId == user.UserId, ct);
                tracked.ActiveStaffSessionId = sessionId;
                await _db.SaveChangesAsync(ct);
            }
            if (tx != null) await tx.CommitAsync(ct);

            _cache.Remove(CacheKey(user.UserId));
            return new StaffSessionStart(sessionId, deviceId, replacedOther);
        }

        public async Task<string?> CheckAsync(int userId, string? sessionId, CancellationToken ct = default)
        {
            var snap = (await _cache.GetOrCreateAsync(CacheKey(userId), async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheFor;
                var u = await _db.Users.AsNoTracking().Where(x => x.UserId == userId)
                    .Select(x => new { x.ActiveStaffSessionId, x.OrganizationId }).FirstOrDefaultAsync(ct);
                return new Snapshot(u?.ActiveStaffSessionId, u?.OrganizationId);
            }))!;

            if (snap.OrganizationId is not int org || !(await _settings.GetAsync(org, ct)).SingleStaffSession) return null;
            if (string.IsNullOrEmpty(sessionId)) return StaffSessionStatus.Ended;        // signed in before sessions were recorded
            if (snap.ActiveSessionId == sessionId) return null;

            var reason = await _db.StaffSessions.AsNoTracking().Where(x => x.SessionId == sessionId && x.UserId == userId)
                .Select(x => new { x.EndedAt, x.EndReason }).FirstOrDefaultAsync(ct);
            // A session that is still open but no longer the newest was replaced while the switch was off.
            return reason == null || (reason.EndedAt != null && reason.EndReason != StaffSessionEndReasons.Replaced)
                ? StaffSessionStatus.Ended : StaffSessionStatus.Replaced;
        }

        public async Task<bool> EndAsync(string sessionId, string reason, CancellationToken ct = default)
        {
            var s = await _db.StaffSessions.FirstOrDefaultAsync(x => x.SessionId == sessionId, ct);
            if (s == null || s.EndedAt != null) return false;
            s.EndedAt = Now;
            s.EndReason = reason;
            await _db.SaveChangesAsync(ct);
            if (_db.Database.IsRelational())
                await _db.Users.Where(u => u.UserId == s.UserId && u.ActiveStaffSessionId == sessionId)
                    .ExecuteUpdateAsync(u => u.SetProperty(x => x.ActiveStaffSessionId, (string?)null), ct);
            else if (await _db.Users.FirstOrDefaultAsync(u => u.UserId == s.UserId && u.ActiveStaffSessionId == sessionId, ct) is { } owner)
            {
                owner.ActiveStaffSessionId = null;
                await _db.SaveChangesAsync(ct);
            }
            _cache.Remove(CacheKey(s.UserId));
            return true;
        }

        private static string NewId() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    }

    // ====================================================================== check-in and check-out guard

    /// <summary>What a punch records besides the time: the shift in effect, the approved device and the network address.</summary>
    public sealed record PunchContext(int? ShiftId, int? StaffDeviceId, string? IpAddress);

    public sealed record MyDeviceState(string Status, string? Label, string? DeviceId);

    public interface IStaffPunchGuard
    {
        /// <summary>
        /// Runs before a check-in or check-out is saved. Refuses (403) when the institute's network list or approved-device
        /// rule is not met; the first use of a new device registers it as Pending for HR.
        /// </summary>
        Task<PunchContext> CheckAsync(int organizationId, int employeeId, DateOnly date, bool isCheckIn, CancellationToken ct = default);
        /// <summary>This browser's device for the signed-in staff member; <paramref name="register"/> sends it for approval.</summary>
        Task<MyDeviceState> GetDeviceAsync(int organizationId, int employeeId, bool register, CancellationToken ct = default);
    }

    public static class StaffDeviceStates
    {
        public const string NotRegistered = "NotRegistered";
    }

    public class StaffPunchGuard : IStaffPunchGuard
    {
        /// <summary>A staff member can have this many devices waiting for approval; more is refused until HR decides.</summary>
        public const int MaxPendingDevices = 3;
        private static readonly Regex DeviceIdShape = new("^[a-f0-9]{32}$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _db;
        private readonly IStaffSecuritySettingsProvider _settings;
        private readonly IWorkCalendarService _calendar;
        private readonly IHttpContextAccessor? _http;

        public StaffPunchGuard(ApplicationDbContext db, IStaffSecuritySettingsProvider settings, IWorkCalendarService calendar, IHttpContextAccessor? http = null)
        {
            _db = db;
            _settings = settings;
            _calendar = calendar;
            _http = http;
        }

        public async Task<PunchContext> CheckAsync(int organizationId, int employeeId, DateOnly date, bool isCheckIn, CancellationToken ct = default)
        {
            var settings = await _settings.GetAsync(organizationId, ct);
            var remote = _http?.HttpContext?.Connection.RemoteIpAddress;
            var ipText = remote == null ? null : IpAllowList.Normalize(remote).ToString();
            if (ipText is { Length: > 45 }) ipText = ipText[..45];

            // Switch 3: office networks only, for check-in (check-out is recorded wherever it happens).
            if (isCheckIn && !IpAllowList.Allows(settings.IpAllowList, remote))
                throw new StaffAttendanceException(403, StaffSecurityCodes.NetworkNotAllowed,
                    "Check-in is allowed only from your institute's network. Connect to the office network and try again.");

            // Switch 2: approved devices only, for both punches.
            int? deviceRowId = null;
            if (settings.RequireApprovedDevice)
            {
                var (device, issued) = await FindOrRegisterAsync(organizationId, employeeId, register: true, ct);
                if (device!.Status != StaffDeviceStatuses.Approved)
                    throw DeviceRefusal(device.Status, issued);
                device.LastSeenAtUtc = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
                deviceRowId = device.StaffDeviceId;
            }
            else if (HeaderDeviceId() is { } known)
            {
                var hash = StudentSessionService.Hash("device:" + known);
                deviceRowId = await _db.StaffDevices.AsNoTracking()
                    .Where(d => d.OrganizationId == organizationId && d.EmployeeId == employeeId && d.DeviceIdHash == hash && d.Status == StaffDeviceStatuses.Approved)
                    .Select(d => (int?)d.StaffDeviceId).FirstOrDefaultAsync(ct);
            }

            int? shiftId = null;
            if (isCheckIn)
            {
                var days = await _calendar.ResolveAsync(organizationId, new[] { employeeId }, date, date, ct);
                if (days.TryGetValue(employeeId, out var list) && list.Count == 1) shiftId = list[0].Shift?.ShiftId;
            }
            return new PunchContext(shiftId, deviceRowId, ipText);
        }

        public async Task<MyDeviceState> GetDeviceAsync(int organizationId, int employeeId, bool register, CancellationToken ct = default)
        {
            if (!register && HeaderDeviceId() == null) return new MyDeviceState(StaffDeviceStates.NotRegistered, null, null);
            var (device, issued) = await FindOrRegisterAsync(organizationId, employeeId, register, ct);
            return device == null
                ? new MyDeviceState(StaffDeviceStates.NotRegistered, null, issued)
                : new MyDeviceState(device.Status, device.Label, issued);
        }

        private string? HeaderDeviceId()
        {
            var id = _http?.HttpContext?.Request.Headers[StudentSessionService.DeviceHeader].ToString().Trim().ToLowerInvariant();
            return id != null && DeviceIdShape.IsMatch(id) ? id : null;
        }

        /// <summary>The caller's device row. A browser without a device id is given one (returned as <c>issued</c>).</summary>
        private async Task<(StaffDevice? Device, string? Issued)> FindOrRegisterAsync(int organizationId, int employeeId, bool register, CancellationToken ct)
        {
            var id = HeaderDeviceId();
            string? issued = null;
            if (id == null)
            {
                if (!register) return (null, null);
                id = issued = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            }
            var hash = StudentSessionService.Hash("device:" + id);
            var device = await _db.StaffDevices.FirstOrDefaultAsync(d => d.EmployeeId == employeeId && d.DeviceIdHash == hash, ct);
            if (device != null && device.OrganizationId != organizationId) device = null;   // never another institute's row
            if (device != null || !register) return (device, issued);

            var pending = await _db.StaffDevices.CountAsync(d => d.OrganizationId == organizationId && d.EmployeeId == employeeId && d.Status == StaffDeviceStatuses.Pending, ct);
            if (pending >= MaxPendingDevices)
                throw new StaffAttendanceException(403, StaffSecurityCodes.DeviceLimit,
                    $"You already have {pending} devices waiting for approval. Ask HR to approve or remove them first.");

            var info = DeviceInfo.From(_http?.HttpContext);
            device = new StaffDevice
            {
                OrganizationId = organizationId,
                EmployeeId = employeeId,
                DeviceIdHash = hash,
                Label = $"{info.Browser ?? "Browser"} on {info.OperatingSystem ?? "unknown system"} ({info.DeviceType})",
                UserAgent = info.UserAgent,
                Status = StaffDeviceStatuses.Pending,
                RegisteredAtUtc = DateTime.UtcNow,
            };
            _db.StaffDevices.Add(device);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // The same browser registered at the same moment (double click): use the row that won.
                _db.Entry(device).State = EntityState.Detached;
                device = await _db.StaffDevices.FirstAsync(d => d.EmployeeId == employeeId && d.DeviceIdHash == hash, ct);
            }
            return (device, issued);
        }

        private static StaffAttendanceException DeviceRefusal(string status, string? issued) => new(403, StaffSecurityCodes.DeviceNotApproved,
            status == StaffDeviceStatuses.Revoked
                ? "This device is no longer allowed for attendance. Use an approved device, or ask HR to approve this one again."
                : "This device is waiting for HR approval. You can check in from it once HR approves it.",
            new { status, deviceId = issued });
    }
}
