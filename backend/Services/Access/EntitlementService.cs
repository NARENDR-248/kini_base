using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Access
{
    /// <summary>Why a feature is on or off for an organization (shown in the Super Admin UI).</summary>
    public enum FeatureSource { Core, GloballyDisabled, OverrideEnabled, OverrideDisabled, Legacy, NoPlan, Plan, KeptUntilRenewal, NotInPlan }

    public sealed record FeatureState(string Code, string Name, FeatureCategory Category, bool Enabled, FeatureSource Source, DateTime? OverrideExpiresAt);

    public sealed record LimitState(LimitedResource Resource, int? Limit, int Used, string Source);

    public sealed class OrganizationEntitlements
    {
        public int OrganizationId { get; init; }
        public OrganizationSubscriptionPolicy Policy { get; init; }
        public int? PlanId { get; init; }
        public string? PlanName { get; init; }
        public IReadOnlyDictionary<string, FeatureState> Features { get; init; } = new Dictionary<string, FeatureState>();
        public bool IsEnabled(string code) => Features.TryGetValue(code, out var f) && f.Enabled;
        public IEnumerable<string> EnabledCodes => Features.Values.Where(f => f.Enabled).Select(f => f.Code);
    }

    public interface IEntitlementService
    {
        Task<OrganizationEntitlements> GetAsync(int organizationId, CancellationToken ct = default);
        Task<bool> IsEnabledAsync(int organizationId, string featureCode, CancellationToken ct = default);
        Task<IReadOnlyList<LimitState>> LimitsAsync(int organizationId, bool withUsage, CancellationToken ct = default);
        void Invalidate(int organizationId);
        void InvalidateAll();
    }

    /// <summary>
    /// The single entitlement evaluator (API gate, sidebar, guards and the Super Admin UI all use it).
    /// Order (approved Phase 5 design):
    ///   1. Global switch off → off (core features are always on).
    ///   2. Organization override (not expired): Disable → off, Enable → on.
    ///   3. Legacy organization (pre-subscription, e.g. KINI) → on.
    ///   4. Enforced organization without a subscription → on (decision D7).
    ///   5. Plan: current plan features ∪ the features copied at activation/renewal (decision D6).
    /// Suspension, read-only subscription status, user permissions and tenant isolation are
    /// separate checks that overrides never bypass.
    /// </summary>
    public class EntitlementService : IEntitlementService
    {
        private const string Prefix = "entitlements:";
        private readonly IServiceScopeFactory _scopes;
        private readonly IMemoryCache _cache;
        private readonly TimeProvider _clock;
        private int _generation;

        public EntitlementService(IServiceScopeFactory scopes, IMemoryCache cache, TimeProvider? clock = null)
        {
            _scopes = scopes;
            _cache = cache;
            _clock = clock ?? TimeProvider.System;
        }

        private string Key(int organizationId) => $"{Prefix}{_generation}:{organizationId}";

        public void Invalidate(int organizationId) => _cache.Remove(Key(organizationId));

        /// <summary>Plan or catalogue changes affect many organizations: start a new cache generation.</summary>
        public void InvalidateAll() => Interlocked.Increment(ref _generation);

        public async Task<bool> IsEnabledAsync(int organizationId, string featureCode, CancellationToken ct = default) =>
            (await GetAsync(organizationId, ct)).IsEnabled(featureCode);

        public async Task<OrganizationEntitlements> GetAsync(int organizationId, CancellationToken ct = default)
        {
            if (_cache.TryGetValue(Key(organizationId), out OrganizationEntitlements? cached) && cached != null) return cached;
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var result = await EvaluateAsync(db, organizationId, _clock.GetUtcNow().UtcDateTime, ct);
            _cache.Set(Key(organizationId), result, TimeSpan.FromSeconds(60));
            return result;
        }

        public static async Task<OrganizationEntitlements> EvaluateAsync(ApplicationDbContext db, int organizationId, DateTime now, CancellationToken ct = default)
        {
            var policy = await db.Organizations.AsNoTracking().Where(o => o.OrganizationId == organizationId)
                .Select(o => (OrganizationSubscriptionPolicy?)o.SubscriptionPolicy).FirstOrDefaultAsync(ct) ?? OrganizationSubscriptionPolicy.Enforced;
            var sub = await db.Subscriptions.AsNoTracking().Where(s => s.OrganizationId == organizationId)
                .OrderByDescending(s => s.SubscriptionId).FirstOrDefaultAsync(ct);
            var planCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (sub?.PlanId is int planId)
                planCodes.UnionWith(await db.PlanFeatures.AsNoTracking().Where(p => p.PlanId == planId).Select(p => p.Feature!.Code).ToListAsync(ct));
            var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(sub?.EntitledFeaturesJson))
                try { kept.UnionWith(JsonSerializer.Deserialize<List<string>>(sub.EntitledFeaturesJson) ?? new()); } catch (JsonException) { }

            var overrides = await db.OrganizationFeatureOverrides.AsNoTracking()
                .Where(o => o.OrganizationId == organizationId && (o.ExpiresAt == null || o.ExpiresAt > now))
                .ToDictionaryAsync(o => o.FeatureId, ct);
            var features = await db.PlatformFeatures.AsNoTracking().OrderBy(f => f.SortOrder).ToListAsync(ct);
            var noPlan = sub == null || sub.PlanId == null;

            var states = new Dictionary<string, FeatureState>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in features)
            {
                overrides.TryGetValue(f.FeatureId, out var ov);
                (bool on, FeatureSource src) = true switch
                {
                    _ when f.IsCore => (true, FeatureSource.Core),
                    _ when !f.IsActive => (false, FeatureSource.GloballyDisabled),
                    _ when ov?.Mode == FeatureOverrideMode.Disable => (false, FeatureSource.OverrideDisabled),
                    _ when ov?.Mode == FeatureOverrideMode.Enable => (true, FeatureSource.OverrideEnabled),
                    _ when policy == OrganizationSubscriptionPolicy.Legacy => (true, FeatureSource.Legacy),
                    _ when noPlan => (true, FeatureSource.NoPlan),
                    _ when planCodes.Contains(f.Code) => (true, FeatureSource.Plan),
                    _ when kept.Contains(f.Code) => (true, FeatureSource.KeptUntilRenewal),
                    _ => (false, FeatureSource.NotInPlan),
                };
                states[f.Code] = new FeatureState(f.Code, f.Name, f.Category, on, src, ov?.ExpiresAt);
            }
            return new OrganizationEntitlements
            {
                OrganizationId = organizationId, Policy = policy, PlanId = sub?.PlanId, PlanName = sub?.PlanName, Features = states,
            };
        }

        public async Task<IReadOnlyList<LimitState>> LimitsAsync(int organizationId, bool withUsage, CancellationToken ct = default)
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return await UsageLimitRules.EvaluateAsync(db, organizationId, withUsage, ct);
        }
    }

    // =====================================================================
    // Usage limits
    // =====================================================================

    public sealed class UsageLimitExceededException : Exception
    {
        public LimitedResource Resource { get; }
        public int Limit { get; }
        public int Used { get; }

        public UsageLimitExceededException(LimitedResource resource, int limit, int used)
            : base($"Your plan allows {limit} {resource.ToString().ToLowerInvariant()}; {used} are already in use. Upgrade your plan or ask Kini EduHub to raise the limit. Existing records are not affected.")
        {
            Resource = resource;
            Limit = limit;
            Used = used;
        }
    }

    public static class UsageLimitRules
    {
        /// <summary>
        /// Effective limit = organization override (−1 = unlimited) → plan limit → unlimited.
        /// Legacy organizations and organizations without a plan (decision D7) have no limits.
        /// </summary>
        public static async Task<IReadOnlyList<LimitState>> EvaluateAsync(ApplicationDbContext db, int organizationId, bool withUsage, CancellationToken ct = default)
        {
            var org = await db.Organizations.AsNoTracking().Where(o => o.OrganizationId == organizationId)
                .Select(o => new { o.SubscriptionPolicy }).FirstOrDefaultAsync(ct);
            var sub = await db.Subscriptions.AsNoTracking().Where(s => s.OrganizationId == organizationId)
                .OrderByDescending(s => s.SubscriptionId).Select(s => new { s.PlanId }).FirstOrDefaultAsync(ct);
            var plan = sub?.PlanId is int pid ? await db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == pid, ct) : null;
            var ov = await db.OrganizationUsageLimits.AsNoTracking().FirstOrDefaultAsync(l => l.OrganizationId == organizationId, ct);
            var exempt = org == null || org.SubscriptionPolicy == OrganizationSubscriptionPolicy.Legacy || plan == null;

            var result = new List<LimitState>();
            foreach (var r in Enum.GetValues<LimitedResource>())
            {
                var (overrideValue, planValue) = r switch
                {
                    LimitedResource.Students => (ov?.MaxStudents, plan?.MaxStudents),
                    LimitedResource.Mentors => (ov?.MaxMentors, plan?.MaxMentors),
                    LimitedResource.Employees => (ov?.MaxEmployees, plan?.MaxEmployees),
                    LimitedResource.Branches => (ov?.MaxBranches, plan?.MaxBranches),
                    LimitedResource.Courses => (ov?.MaxCourses, plan?.MaxCourses),
                    _ => (ov?.MaxBatches, plan?.MaxBatches),
                };
                int? limit;
                string source;
                if (overrideValue is int o) { limit = o == OrganizationUsageLimit.Unlimited ? null : o; source = "Organization override"; }
                else if (exempt) { limit = null; source = org?.SubscriptionPolicy == OrganizationSubscriptionPolicy.Legacy ? "Legacy (no limits)" : "No plan (no limits)"; }
                else { limit = planValue; source = planValue == null ? "Plan (unlimited)" : "Plan"; }
                result.Add(new LimitState(r, limit, withUsage ? await CountAsync(db, organizationId, r, ct) : 0, source));
            }
            return result;
        }

        public static Task<int> CountAsync(ApplicationDbContext db, int organizationId, LimitedResource r, CancellationToken ct) => r switch
        {
            LimitedResource.Students => db.Students.CountAsync(s => s.OrganizationId == organizationId, ct),
            LimitedResource.Mentors => db.Mentors.CountAsync(m => m.OrganizationId == organizationId, ct),
            LimitedResource.Employees => db.Employees.CountAsync(e => e.OrganizationId == organizationId, ct),
            LimitedResource.Branches => db.Branches.CountAsync(b => b.OrganizationId == organizationId, ct),
            LimitedResource.Courses => db.Courses.CountAsync(c => c.OrganizationId == organizationId && !c.IsArchived, ct),
            _ => db.Batches.CountAsync(b => b.OrganizationId == organizationId, ct),
        };
    }
}
