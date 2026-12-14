using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Staff
{
    /// <summary>
    /// Employment status of an HR or Mentor employee (Employees.Status). One vocabulary for every writer;
    /// older spellings ("Active", "Inactive", "Resigned", "On Leave") are read case-insensitively, so stored
    /// rows never need rewriting. ON_LEAVE is an employment state and never blocks sign-in; approved leave is
    /// a separate concern (LeaveRequests) handled in a later phase.
    /// </summary>
    public static class StaffStatus
    {
        public const string Active = "ACTIVE";
        public const string OnLeave = "ON_LEAVE";
        public const string Inactive = "INACTIVE";
        public const string Resigned = "RESIGNED";

        public static readonly string[] All = { Active, OnLeave, Inactive, Resigned };

        /// <summary>The canonical value, or null when the text is not a known status.</summary>
        public static string? Normalize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var key = value.Trim().Replace("-", "_").Replace(" ", "_").ToUpperInvariant();
            return key switch
            {
                "ACTIVE" => Active,
                "ON_LEAVE" or "ONLEAVE" => OnLeave,
                "INACTIVE" or "DEACTIVATED" or "DISABLED" => Inactive,
                "RESIGNED" or "TERMINATED" or "EXITED" or "RELIEVED" => Resigned,
                _ => null,
            };
        }

        /// <summary>Canonical value for storage; unknown or empty text is treated as Active (the historic default).</summary>
        public static string NormalizeOrActive(string? value) => Normalize(value) ?? Active;

        /// <summary>Resigned or deactivated: may not sign in, keep a session, or start attendance or teaching.</summary>
        public static bool IsBlocked(string? value) => Normalize(value) is Inactive or Resigned;

        /// <summary>The bool flag kept on Mentors.Status mirrors the employee's employment status.</summary>
        public static bool MentorFlag(string? value) => !IsBlocked(value);

        public const string BlockedMessage =
            "This staff account is no longer active. Please contact your institute administrator.";
    }

    /// <summary>Raised when a resigned or deactivated employee tries to use the system.</summary>
    public class StaffAccessException : UnauthorizedAccessException
    {
        public StaffAccessException() : base(StaffStatus.BlockedMessage) { }
    }

    public interface IStaffAccessGuard
    {
        /// <summary>True when the login belongs to a resigned or deactivated employee (cached briefly).</summary>
        Task<bool> IsBlockedAsync(int userId, CancellationToken ct = default);

        /// <summary>Call after an employment-status change so it applies to the very next request.</summary>
        void Invalidate(int userId);
    }

    /// <summary>
    /// Mirrors OrganizationAccessGuard for individual staff. Checked at sign-in and on every authenticated
    /// request from an employee role (Program.cs), so a resigned employee's existing 8-hour token stops working
    /// on the next request after the change (immediately on this server, because status changes invalidate the
    /// cache entry; at most <see cref="CacheFor"/> on another server instance). Nothing is deleted.
    /// </summary>
    public class StaffAccessGuard : IStaffAccessGuard
    {
        public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(60);

        /// <summary>Login roles that belong to an Employees row.</summary>
        public static readonly string[] EmployeeRoles =
        {
            nameof(UserRole.Employee), nameof(UserRole.Mentor), nameof(UserRole.HR),
            nameof(UserRole.HRRecruiter), nameof(UserRole.HRExecutive), nameof(UserRole.OperationAssociate),
        };

        private readonly IServiceScopeFactory _scopes;
        private readonly IMemoryCache _cache;

        public StaffAccessGuard(IServiceScopeFactory scopes, IMemoryCache cache)
        {
            _scopes = scopes;
            _cache = cache;
        }

        private static string Key(int userId) => $"staff-blocked:{userId}";

        public static bool IsEmployeeRole(string? role) =>
            role != null && EmployeeRoles.Any(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase));

        public async Task<bool> IsBlockedAsync(int userId, CancellationToken ct = default)
        {
            if (_cache.TryGetValue(Key(userId), out bool cached))
                return cached;

            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var blocked = await IsBlockedAsync(db, userId, ct);
            _cache.Set(Key(userId), blocked, CacheFor);
            return blocked;
        }

        /// <summary>Uncached check against a given context (sign-in, tests).</summary>
        public static async Task<bool> IsBlockedAsync(ApplicationDbContext db, int userId, CancellationToken ct = default)
        {
            // A deleted staff login is blocked outright.
            if (await db.Users.AsNoTracking().AnyAsync(u => u.UserId == userId && u.IsDeleted, ct))
                return true;

            var rows = await db.Employees.AsNoTracking()
                .Where(e => e.UserId == userId)
                .Select(e => new { e.Status, e.IsDeleted })
                .ToListAsync(ct);
            // No employee row (organization admins, students): not this guard's concern. A removed
            // (soft-deleted) employee record counts as blocked too.
            return rows.Count > 0 && rows.All(r => r.IsDeleted || StaffStatus.IsBlocked(r.Status));
        }

        public void Invalidate(int userId) => _cache.Remove(Key(userId));
    }
}
