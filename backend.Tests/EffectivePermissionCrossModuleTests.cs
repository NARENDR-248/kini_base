using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.Permissions;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Regression for the role-default permission fix across every module, using the real seeded permission catalogue and
    /// role defaults (ApplicationDbContext HasData). For each staff role, and for staff with no saved rows, partial rows and
    /// an institute override, GET /api/Permission/employees/{id} must agree with PermissionAuthorizationHandler on every
    /// module and action.
    /// </summary>
    public class EffectivePermissionCrossModuleTests
    {
        private const int Org = 1;
        private static readonly string[] Actions = { "View", "Add", "Edit", "Delete" };
        private static readonly UserRole[] StaffRoles =
            { UserRole.Mentor, UserRole.HR, UserRole.Employee, UserRole.HRExecutive, UserRole.HRRecruiter, UserRole.OperationAssociate };

        private static ApplicationDbContext SeededDb()
        {
            var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase("perm-cross-" + Guid.NewGuid()).Options);
            db.Database.EnsureCreated(); // applies HasData: the real modules and role defaults
            var i = 0;
            foreach (var role in StaffRoles)
            {
                i++;
                db.Users.Add(new User { UserId = 900 + i, OrganizationId = Org, FirstName = role.ToString(), LastName = "T", Email = $"{role}@t", Phone = $"90000009{i:00}", Role = role, PasswordHash = "x" });
                db.Employees.Add(new Employee { EmployeeId = 900 + i, OrganizationId = Org, UserId = 900 + i, FirstName = role.ToString(), LastName = "T", Email = $"{role}@t", Phone = "9", Role = role.ToString(), Status = "Active" });
            }
            db.SaveChanges();
            return db;
        }

        private static int EmployeeFor(UserRole role) => 900 + Array.IndexOf(StaffRoles, role) + 1;

        private static IAuthorizationService Authz(ApplicationDbContext db)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAuthorization();
            services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
            services.AddScoped(_ => db);
            services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
            return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<IAuthorizationService>();
        }

        private static ClaimsPrincipal Principal(int userId, UserRole role) =>
            new(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, role.ToString()),
                new Claim("OrganizationId", Org.ToString()),
            }, "Test"));

        private static async Task AssertParity(ApplicationDbContext db, UserRole role)
        {
            var emp = EmployeeFor(role);
            var rows = await new PermissionRepository(db).GetEmployeePermissionsAsync(emp, Org);
            Assert.Equal(await db.Permissions.CountAsync(p => p.IsActive), rows.Count);
            var authz = Authz(db);
            var user = Principal(emp, role);
            var mismatches = new List<string>();
            foreach (var r in rows)
            {
                var flags = new[] { r.CanView, r.CanAdd, r.CanEdit, r.CanDelete };
                for (var a = 0; a < Actions.Length; a++)
                {
                    var expected = r.CanAccess && flags[a];
                    var actual = (await authz.AuthorizeAsync(user, null, $"Permission:{r.Module}:{Actions[a]}")).Succeeded;
                    if (expected != actual) mismatches.Add($"{r.Module}:{Actions[a]} endpoint={expected} handler={actual} ({r.Source})");
                }
            }
            Assert.True(mismatches.Count == 0, $"{role}: " + string.Join("; ", mismatches));
        }

        [Fact]
        public async Task EveryStaffRole_NoSavedRows_EndpointMatchesHandler_OnEveryModule()
        {
            var db = SeededDb();
            foreach (var role in StaffRoles) await AssertParity(db, role);
        }

        [Fact]
        public async Task NoSavedRows_ReportsTheSeededRoleDefaults()
        {
            var db = SeededDb();
            var repo = new PermissionRepository(db);
            async Task<string[]> Granted(UserRole role) =>
                (await repo.GetEmployeePermissionsAsync(EmployeeFor(role), Org)).Where(r => r.CanAccess).Select(r => r.Module).OrderBy(m => m).ToArray();

            Assert.Equal(new[] { "Assessments", "Attendance", "Batches", "Courses", "Dashboard", "EmployeeProfile", "LiveClass", "Reports", "Students" },
                await Granted(UserRole.Mentor));
            Assert.Equal(new[] { "Assessments", "Attendance", "Batches", "Courses", "Dashboard", "EmployeeProfile", "LiveClass" },
                await Granted(UserRole.Employee));
            var hr = await Granted(UserRole.HR);
            Assert.Contains("Attendance", hr);
            Assert.Contains("Leave Management", hr);
            Assert.DoesNotContain("Shifts", hr); // Organization-only default
            Assert.DoesNotContain("OrganizationPaymentSettings", hr);
            var all = await repo.GetEmployeePermissionsAsync(EmployeeFor(UserRole.Mentor), Org);
            Assert.All(all, r => Assert.Contains(r.Source, new[] { EmployeePermissionSources.RoleDefault, EmployeePermissionSources.None }));
        }

        [Fact]
        public async Task PartialSavedRows_AndInstituteOverride_StillMatchHandler()
        {
            var db = SeededDb();
            var att = await db.Permissions.SingleAsync(p => p.Module == "Attendance");
            var live = await db.Permissions.SingleAsync(p => p.Module == "LiveClass");
            var emps = await db.Permissions.SingleAsync(p => p.Module == "Employees");
            // Mentor: Attendance switched off for this person; everything else from defaults.
            db.EmployeePermissions.Add(new EmployeePermission { EmployeeId = EmployeeFor(UserRole.Mentor), PermissionId = att.PermissionId, CanAccess = false });
            // HR: extra Delete on Employees saved for this person.
            db.EmployeePermissions.Add(new EmployeePermission { EmployeeId = EmployeeFor(UserRole.HR), PermissionId = emps.PermissionId, CanAccess = true, CanView = true, CanEdit = true, CanDelete = true });
            // This institute narrows the Employee role's LiveClass to nothing.
            db.RolePermissions.Add(new RolePermission { Role = UserRole.Employee, OrganizationId = Org, PermissionId = live.PermissionId });
            await db.SaveChangesAsync();

            foreach (var role in StaffRoles) await AssertParity(db, role);

            var repo = new PermissionRepository(db);
            var mentorAtt = (await repo.GetEmployeePermissionsAsync(EmployeeFor(UserRole.Mentor), Org)).Single(r => r.Module == "Attendance");
            Assert.False(mentorAtt.CanAccess);
            Assert.Equal(EmployeePermissionSources.Employee, mentorAtt.Source);
            var empLive = (await repo.GetEmployeePermissionsAsync(EmployeeFor(UserRole.Employee), Org)).Single(r => r.Module == "LiveClass");
            Assert.False(empLive.CanAccess);
            Assert.Equal(EmployeePermissionSources.InstituteRole, empLive.Source);
            var hrEmps = (await repo.GetEmployeePermissionsAsync(EmployeeFor(UserRole.HR), Org)).Single(r => r.Module == "Employees");
            Assert.True(hrEmps.CanDelete);
        }

        [Fact]
        public async Task SavingWhatTheEditorShows_KeepsAccessUnchanged()
        {
            // The admin's permission editor reads this endpoint and PUTs every row back. Round-tripping a role-default
            // employee must not change any decision (before the fix it revoked every default).
            var db = SeededDb();
            var repo = new PermissionRepository(db);
            var emp = EmployeeFor(UserRole.Mentor);
            var before = await repo.GetEmployeePermissionsAsync(emp, Org);
            var ok = await repo.UpdateEmployeePermissionsAsync(emp, Org, before.Select(r => new UpdateEmployeePermissionDto
            {
                PermissionId = r.PermissionId, CanView = r.CanView, CanAdd = r.CanAdd, CanEdit = r.CanEdit, CanDelete = r.CanDelete, CanAccess = r.CanAccess,
            }).ToList());
            Assert.True(ok);
            var after = await repo.GetEmployeePermissionsAsync(emp, Org);
            Assert.Equal(before.Select(r => (r.Module, r.CanAccess, r.CanView, r.CanAdd, r.CanEdit, r.CanDelete)),
                         after.Select(r => (r.Module, r.CanAccess, r.CanView, r.CanAdd, r.CanEdit, r.CanDelete)));
            Assert.All(after, r => Assert.Equal(EmployeePermissionSources.Employee, r.Source));
            await AssertParity(db, UserRole.Mentor);
        }
    }
}
