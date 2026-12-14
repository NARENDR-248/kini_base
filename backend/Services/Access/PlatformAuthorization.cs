using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Access
{
    public sealed record PlatformAccess(int SuperAdminId, bool IsActive, IReadOnlySet<string> Permissions, IReadOnlyList<string> Roles)
    {
        public bool Has(string permission) => IsActive && Permissions.Contains(permission);
        public bool IsSuperAdmin => IsActive && Roles.Contains(PlatformRole.SuperAdminCode);
    }

    public interface IPlatformPermissionService
    {
        Task<PlatformAccess> GetAsync(int superAdminId, CancellationToken ct = default);
        void Invalidate(int superAdminId);
        void InvalidateAll();
    }

    /// <summary>
    /// Permissions of a platform user, from the database (never from the token or the browser),
    /// cached 60 seconds and cleared on every role change, so revoking a permission or
    /// deactivating a user applies to sessions that are already signed in.
    /// SUPER_ADMIN always has every permission.
    /// </summary>
    public class PlatformPermissionService : IPlatformPermissionService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly IMemoryCache _cache;
        private int _generation;

        public PlatformPermissionService(IServiceScopeFactory scopes, IMemoryCache cache)
        {
            _scopes = scopes;
            _cache = cache;
        }

        private string Key(int id) => $"platform-access:{_generation}:{id}";
        public void Invalidate(int superAdminId) => _cache.Remove(Key(superAdminId));
        public void InvalidateAll() => Interlocked.Increment(ref _generation);

        public async Task<PlatformAccess> GetAsync(int superAdminId, CancellationToken ct = default)
        {
            if (_cache.TryGetValue(Key(superAdminId), out PlatformAccess? cached) && cached != null) return cached;
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var access = await LoadAsync(db, superAdminId, ct);
            _cache.Set(Key(superAdminId), access, TimeSpan.FromSeconds(60));
            return access;
        }

        public static async Task<PlatformAccess> LoadAsync(ApplicationDbContext db, int superAdminId, CancellationToken ct = default)
        {
            var active = await db.SuperAdmins.AsNoTracking().Where(a => a.SuperAdminId == superAdminId).Select(a => (bool?)a.IsActive).FirstOrDefaultAsync(ct) ?? false;
            var roles = await db.PlatformUserRoles.AsNoTracking()
                .Where(r => r.SuperAdminId == superAdminId && r.Role!.IsActive).Select(r => new { r.RoleId, r.Role!.Code }).ToListAsync(ct);
            HashSet<string> permissions;
            if (roles.Any(r => r.Code == PlatformRole.SuperAdminCode))
                permissions = (await db.PlatformPermissions.AsNoTracking().Select(p => p.Code).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            else
            {
                var roleIds = roles.Select(r => r.RoleId).ToList();
                permissions = (await db.PlatformRolePermissions.AsNoTracking().Where(rp => roleIds.Contains(rp.RoleId))
                    .Select(rp => rp.Permission!.Code).Distinct().ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            }
            return new PlatformAccess(superAdminId, active, permissions, roles.Select(r => r.Code).ToList());
        }
    }

    /// <summary>
    /// Requires a platform permission on a Super Admin endpoint. 401 when the platform user is
    /// deactivated, 403 PERMISSION_DENIED when the permission is missing. Only applies to
    /// platform users (the controller's [Authorize(Roles = SuperAdmin)] handles everyone else).
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class PlatformPermissionAttribute : Attribute, IAsyncAuthorizationFilter
    {
        public string Permission { get; }
        public PlatformPermissionAttribute(string permission) => Permission = permission;

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var user = context.HttpContext.User;
            if (user.Identity?.IsAuthenticated != true || !Caller.IsSuperAdmin(user)) return;   // [Authorize] decides
            if (!int.TryParse(user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var id))
            {
                context.Result = new UnauthorizedResult();
                return;
            }
            var access = await context.HttpContext.RequestServices.GetRequiredService<IPlatformPermissionService>().GetAsync(id, context.HttpContext.RequestAborted);
            if (!access.IsActive)
            {
                context.Result = new ObjectResult(new { success = false, code = "ACCOUNT_INACTIVE", message = "Your platform account is deactivated." }) { StatusCode = 401 };
                return;
            }
            if (!access.Has(Permission))
                context.Result = new ObjectResult(new
                {
                    success = false, code = "PERMISSION_DENIED", permission = Permission,
                    message = "You don't have permission to do this. Ask a Super Admin for access."
                }) { StatusCode = 403 };
        }
    }

    /// <summary>
    /// Global filter: an organization user (staff or student) can only reach an API whose feature
    /// is enabled for their organization (403 FEATURE_DISABLED). Super Admin, anonymous and
    /// public calls, and routes not in FeatureRouteMap are not feature-gated.
    /// </summary>
    public sealed class FeatureGateFilter : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var http = context.HttpContext;
            var user = http.User;
            if (user.Identity?.IsAuthenticated == true && !Caller.IsSuperAdmin(user) && Caller.OrganizationId(user) is int organizationId
                && FeatureRouteMap.FeatureFor(http.Request.Path) is { } feature)
            {
                var entitlements = await http.RequestServices.GetRequiredService<IEntitlementService>().GetAsync(organizationId, http.RequestAborted);
                if (!entitlements.IsEnabled(feature))
                {
                    var name = entitlements.Features.TryGetValue(feature, out var f) ? f.Name : feature;
                    context.Result = new ObjectResult(new
                    {
                        success = false, code = "FEATURE_DISABLED", feature, featureName = name,
                        message = $"{name} isn't included in your institute's plan. Upgrade from My Subscription or contact Kini EduHub."
                    }) { StatusCode = 403 };
                    return;
                }
            }
            await next();
        }
    }
}
