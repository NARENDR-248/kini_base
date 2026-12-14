using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services
{
    /// <summary>Raised when a sign-in belongs to an organization that may not be used right now.</summary>
    public class OrganizationAccessException : UnauthorizedAccessException
    {
        public OrganizationStatus Status { get; }

        public OrganizationAccessException(OrganizationStatus status)
            : base(OrganizationAccessGuard.MessageFor(status))
        {
            Status = status;
        }
    }

    public interface IOrganizationAccessGuard
    {
        /// <summary>The organization's status (cached briefly); null when it doesn't exist.</summary>
        Task<OrganizationStatus?> GetStatusAsync(int organizationId, CancellationToken ct = default);

        /// <summary>Throws OrganizationAccessException unless the organization is Active.</summary>
        Task EnsureActiveAsync(int? organizationId, CancellationToken ct = default);

        /// <summary>Call after a status change so it applies at once.</summary>
        void Invalidate(int organizationId);
    }

    /// <summary>
    /// Only Active organizations may be used. Checked at sign-in (with a clear
    /// message) and on every authenticated request (Program.cs), so people
    /// already signed in to a suspended organization lose access within the
    /// cache period. Data is never touched.
    /// </summary>
    public class OrganizationAccessGuard : IOrganizationAccessGuard
    {
        public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(60);

        private readonly IServiceScopeFactory _scopes;
        private readonly IMemoryCache _cache;

        public OrganizationAccessGuard(IServiceScopeFactory scopes, IMemoryCache cache)
        {
            _scopes = scopes;
            _cache = cache;
        }

        private static string Key(int id) => $"org-status:{id}";

        public async Task<OrganizationStatus?> GetStatusAsync(int organizationId, CancellationToken ct = default)
        {
            if (_cache.TryGetValue(Key(organizationId), out OrganizationStatus? cached))
                return cached;

            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var status = await db.Organizations.AsNoTracking()
                .Where(o => o.OrganizationId == organizationId)
                .Select(o => (OrganizationStatus?)o.Status)
                .FirstOrDefaultAsync(ct);

            _cache.Set(Key(organizationId), status, CacheFor);
            return status;
        }

        public async Task EnsureActiveAsync(int? organizationId, CancellationToken ct = default)
        {
            if (organizationId is not > 0) return; // accounts not tied to an organization
            var status = await GetStatusAsync(organizationId.Value, ct);
            if (status is { } s && s != OrganizationStatus.Active)
                throw new OrganizationAccessException(s);
        }

        public void Invalidate(int organizationId) => _cache.Remove(Key(organizationId));

        public static string MessageFor(OrganizationStatus status) => status switch
        {
            OrganizationStatus.PendingApproval => "Your institute's registration is waiting for approval. You'll get an email once it is approved.",
            OrganizationStatus.Suspended => "This institute's account is suspended. Please contact Kini EduHub support.",
            OrganizationStatus.Rejected => "This institute's registration was not approved. Please contact Kini EduHub support.",
            OrganizationStatus.Archived => "This institute's account is closed. Please contact Kini EduHub support.",
            _ => "This institute's account is not available."
        };
    }
}
