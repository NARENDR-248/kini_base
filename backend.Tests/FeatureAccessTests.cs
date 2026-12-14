using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Super Admin Phase 5. Organization A (1) is on Basic, organization B (2) on Professional.
    /// Covers the entitlement order, the API feature gate, usage limits (incl. concurrency),
    /// platform roles/permissions, privilege escalation and the last-Super-Admin rule.
    /// </summary>
    public class FeatureAccessTests
    {
        private sealed class World : IDisposable
        {
            public string Name { get; } = Guid.NewGuid().ToString("N");
            public DbContextOptions<ApplicationDbContext> Options { get; }
            public MemoryCache Cache { get; } = new(new MemoryCacheOptions());
            public ServiceProvider Services { get; }

            public World(bool withLimitInterceptor = false)
            {
                var builder = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Name)
                    .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning));
                if (withLimitInterceptor) builder.AddInterceptors(new UsageLimitInterceptor());
                Options = builder.Options;
                var services = new ServiceCollection();
                services.AddScoped(_ => Db());
                Services = services.BuildServiceProvider();
                Seed();
            }

            public ApplicationDbContext Db() => new(Options);
            public IServiceScopeFactory Scopes => Services.GetRequiredService<IServiceScopeFactory>();
            public EntitlementService Entitlements() => new(Scopes, Cache);
            public PlatformPermissionService Permissions() => new(Scopes, Cache);

            private void Seed()
            {
                using var db = Db();
                db.Organizations.AddRange(
                    new Organization { OrganizationId = 1, OrganizationName = "Basic Academy", Email = "a@test", Phone = "1", Industry = "Edu", Country = "IN", Website = "", SubscriptionPolicy = OrganizationSubscriptionPolicy.Enforced },
                    new Organization { OrganizationId = 2, OrganizationName = "Pro Academy", Email = "b@test", Phone = "2", Industry = "Edu", Country = "IN", Website = "", SubscriptionPolicy = OrganizationSubscriptionPolicy.Enforced },
                    new Organization { OrganizationId = 3, OrganizationName = "KINI", Email = "k@test", Phone = "3", Industry = "Edu", Country = "IN", Website = "", SubscriptionPolicy = OrganizationSubscriptionPolicy.Legacy },
                    new Organization { OrganizationId = 4, OrganizationName = "No Plan", Email = "n@test", Phone = "4", Industry = "Edu", Country = "IN", Website = "", SubscriptionPolicy = OrganizationSubscriptionPolicy.Enforced });
                db.PlatformFeatures.AddRange(
                    new PlatformFeature { FeatureId = 1, Code = "admin.dashboard", Name = "Dashboard", Category = FeatureCategory.Administration, IsCore = true },
                    new PlatformFeature { FeatureId = 2, Code = "academic.courses", Name = "Courses", Category = FeatureCategory.Academic },
                    new PlatformFeature { FeatureId = 3, Code = "hr.leave", Name = "Leave Management", Category = FeatureCategory.HR },
                    new PlatformFeature { FeatureId = 4, Code = "hr.payroll", Name = "Payroll", Category = FeatureCategory.HR },
                    new PlatformFeature { FeatureId = 5, Code = "adv.ai-career-coach", Name = "AI Career Coach", Category = FeatureCategory.Advanced });
                db.SubscriptionPlans.AddRange(
                    new SubscriptionPlan { PlanId = 1, Code = "BASIC", Name = "Basic", MonthlyPrice = 1999, MaxStudents = 2, MaxMentors = 1 },
                    new SubscriptionPlan { PlanId = 2, Code = "PRO", Name = "Professional", MonthlyPrice = 4999, MaxStudents = 500 });
                db.PlanFeatures.AddRange(
                    new PlanFeature { PlanId = 1, FeatureId = 2 },
                    new PlanFeature { PlanId = 2, FeatureId = 2 }, new PlanFeature { PlanId = 2, FeatureId = 3 }, new PlanFeature { PlanId = 2, FeatureId = 4 });
                var now = DateTime.UtcNow;
                db.Subscriptions.AddRange(
                    new Subscription { OrganizationId = 1, PlanId = 1, PlanName = "Basic", Status = SubscriptionStatus.Active, StartDate = now.AddDays(-1), ExpiryDate = now.AddMonths(1), IsActive = true },
                    new Subscription { OrganizationId = 2, PlanId = 2, PlanName = "Professional", Status = SubscriptionStatus.Active, StartDate = now.AddDays(-1), ExpiryDate = now.AddMonths(1), IsActive = true });

                var perms = new[] { "payments.view", "payments.verify", "payments.reject", "settings.view", "settings.manage", "roles.view", "roles.manage",
                    "organizations.view", "audit.view", "platform-users.view", "platform-users.manage", "features.manage" };
                for (var i = 0; i < perms.Length; i++)
                    db.PlatformPermissions.Add(new PlatformPermission { PermissionId = i + 1, Code = perms[i], Module = perms[i].Split('.')[0], Action = perms[i].Split('.')[1] });
                db.PlatformRoles.AddRange(
                    new PlatformRole { RoleId = 1, Code = "SUPER_ADMIN", Name = "Super Admin", IsSystem = true },
                    new PlatformRole { RoleId = 2, Code = "PLATFORM_FINANCE", Name = "Platform Finance", IsSystem = true },
                    new PlatformRole { RoleId = 3, Code = "PLATFORM_SUPPORT", Name = "Platform Support", IsSystem = true },
                    new PlatformRole { RoleId = 4, Code = "PLATFORM_AUDITOR", Name = "Platform Auditor", IsSystem = true });
                int P(string code) => Array.IndexOf(perms, code) + 1;
                foreach (var c in new[] { "payments.view", "payments.verify", "payments.reject", "roles.view", "roles.manage" })
                    db.PlatformRolePermissions.Add(new PlatformRolePermission { RoleId = 2, PermissionId = P(c) });
                db.PlatformRolePermissions.Add(new PlatformRolePermission { RoleId = 3, PermissionId = P("organizations.view") });
                foreach (var c in new[] { "audit.view", "payments.view", "organizations.view" })
                    db.PlatformRolePermissions.Add(new PlatformRolePermission { RoleId = 4, PermissionId = P(c) });
                db.SuperAdmins.AddRange(
                    new SuperAdmin { SuperAdminId = 1, Email = "owner@kini.test", PasswordHash = "x", IsActive = true },
                    new SuperAdmin { SuperAdminId = 2, Email = "finance@kini.test", PasswordHash = "x", IsActive = true },
                    new SuperAdmin { SuperAdminId = 3, Email = "support@kini.test", PasswordHash = "x", IsActive = true },
                    new SuperAdmin { SuperAdminId = 4, Email = "auditor@kini.test", PasswordHash = "x", IsActive = true });
                db.PlatformUserRoles.AddRange(
                    new PlatformUserRole { SuperAdminId = 1, RoleId = 1 }, new PlatformUserRole { SuperAdminId = 2, RoleId = 2 },
                    new PlatformUserRole { SuperAdminId = 3, RoleId = 3 }, new PlatformUserRole { SuperAdminId = 4, RoleId = 4 });
                db.SaveChanges();
            }

            public void Dispose()
            {
                Cache.Dispose();
                Services.Dispose();
            }
        }

        private static ClaimsPrincipal OrgUser(int org, string role = "OrganizationAdmin") => new(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Role, role), new Claim(ClaimTypes.NameIdentifier, "50"), new Claim("OrganizationId", org.ToString()),
        }, "test"));

        private static ClaimsPrincipal Platform(int id) => new(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Role, "SuperAdmin"), new Claim(ClaimTypes.NameIdentifier, id.ToString()),
        }, "test"));

        // ---------------- Entitlements ----------------

        [Fact]
        public async Task Basic_and_professional_organizations_get_their_plan_features()
        {
            using var w = new World();
            var e = w.Entitlements();
            var basic = await e.GetAsync(1);
            var pro = await e.GetAsync(2);

            Assert.False(basic.IsEnabled("hr.payroll"));
            Assert.False(basic.IsEnabled("hr.leave"));
            Assert.True(basic.IsEnabled("academic.courses"));
            Assert.True(basic.IsEnabled("admin.dashboard"));   // core
            Assert.True(pro.IsEnabled("hr.payroll"));
            Assert.True(pro.IsEnabled("hr.leave"));
            Assert.False(pro.IsEnabled("adv.ai-career-coach"));

            Assert.True((await e.GetAsync(3)).EnabledCodes.Count() == 5);   // KINI: Legacy keeps everything
            Assert.Equal(FeatureSource.NoPlan, (await e.GetAsync(4)).Features["hr.payroll"].Source);   // D7
            Assert.True((await e.GetAsync(4)).IsEnabled("hr.payroll"));
        }

        [Fact]
        public async Task Overrides_enable_or_disable_one_organization_and_expire()
        {
            using var w = new World();
            using (var db = w.Db())
            {
                db.OrganizationFeatureOverrides.AddRange(
                    new OrganizationFeatureOverride { OrganizationId = 1, FeatureId = 3, Mode = FeatureOverrideMode.Enable, Reason = "pilot" },
                    new OrganizationFeatureOverride { OrganizationId = 1, FeatureId = 4, Mode = FeatureOverrideMode.Enable, Reason = "old", ExpiresAt = DateTime.UtcNow.AddDays(-1) },
                    new OrganizationFeatureOverride { OrganizationId = 2, FeatureId = 4, Mode = FeatureOverrideMode.Disable, Reason = "not needed" },
                    new OrganizationFeatureOverride { OrganizationId = 3, FeatureId = 5, Mode = FeatureOverrideMode.Disable, Reason = "legacy opt-out" });
                db.SaveChanges();
            }
            var e = w.Entitlements();
            Assert.True((await e.GetAsync(1)).IsEnabled("hr.leave"));       // enabled for A only
            Assert.False((await e.GetAsync(1)).IsEnabled("hr.payroll"));    // expired override ignored
            Assert.False((await e.GetAsync(2)).IsEnabled("hr.payroll"));    // explicitly disabled for B
            Assert.False((await e.GetAsync(3)).IsEnabled("adv.ai-career-coach"));
        }

        [Fact]
        public async Task Removed_plan_feature_stays_until_renewal_and_global_switch_turns_features_off()
        {
            using var w = new World();
            using (var db = w.Db())
            {
                var sub = db.Subscriptions.Single(s => s.OrganizationId == 2);
                sub.EntitledFeaturesJson = "[\"academic.courses\",\"hr.leave\",\"hr.payroll\"]";   // copied at activation
                db.PlanFeatures.Remove(db.PlanFeatures.Single(p => p.PlanId == 2 && p.FeatureId == 4));
                db.SaveChanges();
            }
            var pro = await w.Entitlements().GetAsync(2);
            Assert.True(pro.IsEnabled("hr.payroll"));
            Assert.Equal(FeatureSource.KeptUntilRenewal, pro.Features["hr.payroll"].Source);   // D6

            using (var db = w.Db())
            {
                db.PlatformFeatures.Single(f => f.Code == "hr.leave").IsActive = false;
                db.PlatformFeatures.Single(f => f.Code == "admin.dashboard").IsActive = false;
                db.SaveChanges();
            }
            var fresh = w.Entitlements();
            Assert.False((await fresh.GetAsync(3)).IsEnabled("hr.leave"));        // even Legacy
            Assert.True((await fresh.GetAsync(3)).IsEnabled("admin.dashboard"));  // core stays on
        }

        // ---------------- API feature gate ----------------

        private static async Task<IActionResult?> Gate(World w, ClaimsPrincipal user, string path)
        {
            var services = new ServiceCollection();
            services.AddSingleton<IEntitlementService>(w.Entitlements());
            var http = new DefaultHttpContext { User = user, RequestServices = services.BuildServiceProvider() };
            http.Request.Path = path;
            var ctx = new ActionExecutingContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>(), new Dictionary<string, object?>(), new object());
            var ran = false;
            await new FeatureGateFilter().OnActionExecutionAsync(ctx, () => { ran = true; return Task.FromResult(new ActionExecutedContext(ctx, new List<IFilterMetadata>(), new object())); });
            return ran ? null : ctx.Result;
        }

        [Theory]
        [InlineData(1, "/api/hr/leave/requests", true)]          // Basic: no leave management
        [InlineData(1, "/api/v1/leave-requests", true)]
        [InlineData(1, "/api/hr/employees", true)]               // HR module (hr.dashboard): not in Basic → blocked (unknown codes fail closed)
        [InlineData(1, "/api/v1/courses/12", false)]
        [InlineData(2, "/api/hr/leave/requests", false)]         // Professional has it
        [InlineData(3, "/api/hr/leave/requests", false)]         // KINI (Legacy)
        public async Task Direct_api_calls_cannot_bypass_disabled_features(int org, string path, bool blocked)
        {
            using var w = new World();
            var result = await Gate(w, OrgUser(org, "Employee"), path);
            if (blocked)
            {
                var obj = Assert.IsType<ObjectResult>(result);
                Assert.Equal(403, obj.StatusCode);
                Assert.Contains("FEATURE_DISABLED", System.Text.Json.JsonSerializer.Serialize(obj.Value));
            }
            else Assert.Null(result);
        }

        [Fact]
        public async Task Super_admin_and_anonymous_calls_are_not_feature_gated()
        {
            using var w = new World();
            Assert.Null(await Gate(w, Platform(1), "/api/hr/leave"));
            Assert.Null(await Gate(w, new ClaimsPrincipal(new ClaimsIdentity()), "/api/hr/leave"));
        }

        // ---------------- Usage limits ----------------

        private static Student NewStudent(int id, int org) => new()
        {
            StudentId = id, OrganizationId = org, FirstName = "S", LastName = id.ToString(), Email = $"s{id}@t", Phone = "1",
            CourseId = 10, BatchId = 100, Status = "Active", PasswordHash = "x",
        };

        [Fact]
        public async Task Student_and_mentor_limits_are_enforced_on_every_save_and_existing_records_stay()
        {
            using var w = new World(withLimitInterceptor: true);
            using (var db = w.Db())
            {
                db.Students.AddRange(NewStudent(1, 1), NewStudent(2, 1));   // Basic allows 2
                await db.SaveChangesAsync();
            }
            using (var db = w.Db())
            {
                db.Students.Add(NewStudent(3, 1));
                var ex = await Assert.ThrowsAsync<UsageLimitExceededException>(() => db.SaveChangesAsync());
                Assert.Equal((LimitedResource.Students, 2, 2), (ex.Resource, ex.Limit, ex.Used));
            }
            using (var db = w.Db())
            {
                db.Mentors.AddRange(new Mentor { MentorId = 1, OrganizationId = 1, EmployeeId = 1, FirstName = "M", LastName = "1", Email = "m1@t", Phone = "1", PasswordHash = "x" },
                    new Mentor { MentorId = 2, OrganizationId = 1, EmployeeId = 2, FirstName = "M", LastName = "2", Email = "m2@t", Phone = "1", PasswordHash = "x" });
                await Assert.ThrowsAsync<UsageLimitExceededException>(() => db.SaveChangesAsync());   // Basic allows 1 mentor
            }
            using (var db = w.Db())
            {
                for (var i = 10; i < 15; i++) db.Students.Add(NewStudent(i, 3));   // Legacy: no limits
                for (var i = 20; i < 25; i++) db.Students.Add(NewStudent(i, 4));   // no plan (D7): no limits
                await db.SaveChangesAsync();
                Assert.Equal(2, await db.Students.CountAsync(s => s.OrganizationId == 1));   // nothing deleted
            }

            // An organization override raises the limit; -1 = unlimited.
            using (var db = w.Db())
            {
                db.OrganizationUsageLimits.Add(new OrganizationUsageLimit { OrganizationId = 1, MaxStudents = 3 });
                await db.SaveChangesAsync();
                db.Students.Add(NewStudent(3, 1));
                await db.SaveChangesAsync();
                db.OrganizationUsageLimits.Single().MaxStudents = OrganizationUsageLimit.Unlimited;
                await db.SaveChangesAsync();
                for (var i = 30; i < 40; i++) db.Students.Add(NewStudent(i, 1));
                await db.SaveChangesAsync();   // -1 = unlimited
            }
        }

        [Fact]
        public async Task Concurrent_creation_cannot_exceed_the_limit()
        {
            using var w = new World(withLimitInterceptor: true);
            using (var db = w.Db())
            {
                db.Students.Add(NewStudent(1, 1));   // one slot left
                await db.SaveChangesAsync();
            }
            async Task<bool> Try(int id)
            {
                using var db = w.Db();
                db.Students.Add(NewStudent(id, 1));
                try { await db.SaveChangesAsync(); return true; }
                catch (UsageLimitExceededException) { return false; }
            }
            var results = await Task.WhenAll(Enumerable.Range(100, 6).Select(Try));
            Assert.Equal(1, results.Count(ok => ok));
            using var check = w.Db();
            Assert.Equal(2, await check.Students.CountAsync(s => s.OrganizationId == 1));
        }

        // ---------------- Platform permissions ----------------

        private static async Task<IActionResult?> Require(World w, int adminId, string permission)
        {
            var services = new ServiceCollection();
            services.AddSingleton<IPlatformPermissionService>(w.Permissions());
            var http = new DefaultHttpContext { User = Platform(adminId), RequestServices = services.BuildServiceProvider() };
            var ctx = new AuthorizationFilterContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>());
            await new PlatformPermissionAttribute(permission).OnAuthorizationAsync(ctx);
            return ctx.Result;
        }

        [Theory]
        [InlineData(1, "settings.manage", null)]   // Super Admin: everything
        [InlineData(2, "payments.verify", null)]   // Finance verifies payments
        [InlineData(2, "settings.manage", 403)]    // ... but can't manage settings
        [InlineData(3, "payments.verify", 403)]    // Support can't verify payments
        [InlineData(3, "organizations.view", null)]
        [InlineData(4, "audit.view", null)]        // Auditor reads audit logs
        [InlineData(4, "payments.reject", 403)]    // ... and changes nothing
        [InlineData(4, "settings.manage", 403)]
        public async Task Platform_roles_only_reach_their_permissions(int adminId, string permission, int? expected)
        {
            using var w = new World();
            var result = await Require(w, adminId, permission);
            if (expected == null) Assert.Null(result);
            else Assert.Equal(expected, Assert.IsAssignableFrom<ObjectResult>(result).StatusCode);
        }

        [Fact]
        public async Task Revoked_permissions_and_deactivation_apply_to_signed_in_sessions()
        {
            using var w = new World();
            var service = w.Permissions();
            Assert.True((await service.GetAsync(2)).Has("payments.verify"));

            using (var db = w.Db())
            {
                db.PlatformRolePermissions.Remove(db.PlatformRolePermissions.Single(rp => rp.RoleId == 2 && rp.PermissionId == 2));
                db.SaveChanges();
            }
            service.InvalidateAll();   // what PlatformRoleService does after every change
            Assert.False((await service.GetAsync(2)).Has("payments.verify"));

            using (var db = w.Db())
            {
                db.SuperAdmins.Single(a => a.SuperAdminId == 3).IsActive = false;
                db.SaveChanges();
            }
            service.Invalidate(3);
            Assert.False((await service.GetAsync(3)).Has("organizations.view"));
        }

        private static PlatformRoleService Roles(World w, ApplicationDbContext db) =>
            new(db, new PlatformAuditLogger(db, new HttpContextAccessor()), w.Permissions());

        [Fact]
        public async Task Administrators_cannot_grant_permissions_they_do_not_have()
        {
            using var w = new World();
            using var db = w.Db();
            // Finance holds roles.manage but not settings.manage.
            var e = await Assert.ThrowsAsync<BillingException>(() => Roles(w, db).SetPermissionsAsync(3, new() { "organizations.view", "settings.manage" }, me: 2));
            Assert.Equal("ESCALATION_BLOCKED", e.Code);
            Assert.True(await db.PlatformAuditLogs.AnyAsync(l => l.Action == "PrivilegeEscalation.Blocked"));

            // Only a Super Admin can hand out SUPER_ADMIN.
            Assert.Equal("ESCALATION_BLOCKED", (await Assert.ThrowsAsync<BillingException>(() =>
                Roles(w, db).SetUserRolesAsync(3, new PlatformUserRolesInputDto { Roles = new() { "SUPER_ADMIN" } }, me: 2))).Code);

            // The Super Admin role itself can't be edited.
            Assert.Equal("SYSTEM_ROLE", (await Assert.ThrowsAsync<BillingException>(() => Roles(w, db).SetPermissionsAsync(1, new(), me: 1))).Code);

            // Within one's own permissions it works.
            var ok = await Roles(w, db).SetPermissionsAsync(3, new() { "organizations.view", "payments.view" }, me: 2);
            Assert.Contains("payments.view", ok.Permissions);
        }

        [Fact]
        public async Task The_last_active_super_admin_is_protected()
        {
            using var w = new World();
            using var db = w.Db();
            Assert.Equal("SELF_DEACTIVATION", (await Assert.ThrowsAsync<BillingException>(() => Roles(w, db).SetUserActiveAsync(1, false, me: 1))).Code);
            Assert.Equal("LAST_SUPER_ADMIN", (await Assert.ThrowsAsync<BillingException>(() =>
                Roles(w, db).SetUserRolesAsync(1, new PlatformUserRolesInputDto { Roles = new() { "PLATFORM_FINANCE" } }, me: 1))).Code);

            // With a second Super Admin, the first can be changed.
            await Roles(w, db).SetUserRolesAsync(4, new PlatformUserRolesInputDto { Roles = new() { "SUPER_ADMIN" } }, me: 1);
            await Roles(w, db).SetUserRolesAsync(1, new PlatformUserRolesInputDto { Roles = new() { "PLATFORM_FINANCE" } }, me: 4);
            Assert.Equal(new[] { "PLATFORM_FINANCE" }, (await Roles(w, db).UsersAsync(4)).Single(u => u.SuperAdminId == 1).Roles);
        }

        // ---------------- Organization side ----------------

        [Fact]
        public async Task Organization_admin_cannot_manage_platform_roles_or_grant_disabled_modules()
        {
            using var w = new World();
            using var db = w.Db();
            db.Permissions.AddRange(new Permission { PermissionId = 1, Module = "Courses", IsActive = true }, new Permission { PermissionId = 2, Module = "Leave Management", IsActive = true });
            db.SaveChanges();
            var repo = new Mock<TalentSphereAPI.Interfaces.IPermissionRepository>();
            repo.Setup(r => r.UpdateRolePermissionsAsync(It.IsAny<UserRole>(), It.IsAny<int>(), It.IsAny<List<TalentSphereAPI.DTOs.Permissions.UpdateRolePermissionDto>>())).ReturnsAsync(true);
            var controller = new TalentSphereAPI.Controllers.PermissionController(repo.Object, Mock.Of<INotificationService>(), db, w.Entitlements())
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = OrgUser(1) } },
            };

            var platform = await controller.UpdateRolePermissions(UserRole.SuperAdmin, new());
            Assert.Equal(403, Assert.IsType<ObjectResult>(platform).StatusCode);

            var leave = await controller.UpdateRolePermissions(UserRole.HR, new() { new() { PermissionId = 2, CanView = true } });
            Assert.Equal(403, Assert.IsType<ObjectResult>(leave).StatusCode);   // Basic has no Leave Management

            Assert.IsType<OkObjectResult>(await controller.UpdateRolePermissions(UserRole.HR, new() { new() { PermissionId = 1, CanView = true } }));
            repo.Verify(r => r.UpdateRolePermissionsAsync(UserRole.SuperAdmin, It.IsAny<int>(), It.IsAny<List<TalentSphereAPI.DTOs.Permissions.UpdateRolePermissionDto>>()), Times.Never);
        }

        [Fact]
        public void Employee_permission_changes_are_limited_to_admins_and_hr()
        {
            var method = typeof(TalentSphereAPI.Controllers.PermissionController).GetMethod(nameof(TalentSphereAPI.Controllers.PermissionController.UpdateEmployeePermissions))!;
            var roles = method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
                .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Select(a => a.Roles).Single();
            Assert.DoesNotContain("Student", roles);
            Assert.DoesNotContain("Employee", roles!.Split(','));
            Assert.Contains("OrganizationAdmin", roles);
        }

        [Fact]
        public void Route_map_sends_hr_leave_to_its_own_feature_before_the_hr_module()
        {
            Assert.Equal("hr.leave", FeatureRouteMap.FeatureFor("/api/hr/leave/requests"));
            Assert.Equal("hr.dashboard", FeatureRouteMap.FeatureFor("/api/hr/employees"));
            Assert.Equal("hr.appraisals", FeatureRouteMap.FeatureFor("/api/Role/5"));
            Assert.Null(FeatureRouteMap.FeatureFor("/api/v1/organization/students"));   // core: student portal
            Assert.Null(FeatureRouteMap.FeatureFor("/api/RoleCompetencyX"));
        }
    }
}
