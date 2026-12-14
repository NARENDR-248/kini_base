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
    /// GET /api/Permission/employees/{id} must report what the backend actually allows: the employee's own row, else the
    /// institute's row for the employee's role, else the global role default. It used to return all-false for modules
    /// without an employee row, so the frontend refused pages (e.g. a mentor's own attendance) that the API allows.
    /// </summary>
    public class EffectiveEmployeePermissionTests
    {
        private const int Org = 1;
        private const int OtherOrg = 2;
        private const int MentorUser = 70, MentorEmp = 170;
        private const int HrUser = 71, HrEmp = 171;
        private const int Orphan = 172; // employee without a user account
        private const int OtherEmp = 270;

        private static (ApplicationDbContext db, Dictionary<string, int> ids) Db()
        {
            var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase("effective-perm-" + Guid.NewGuid()).Options);
            db.Users.Add(new User { UserId = MentorUser, OrganizationId = Org, FirstName = "M", LastName = "Q", Email = "m@t", Phone = "9000000070", Role = UserRole.Mentor, PasswordHash = "x" });
            db.Users.Add(new User { UserId = HrUser, OrganizationId = Org, FirstName = "H", LastName = "Q", Email = "h@t", Phone = "9000000071", Role = UserRole.HR, PasswordHash = "x" });
            db.Employees.Add(new Employee { EmployeeId = MentorEmp, OrganizationId = Org, UserId = MentorUser, FirstName = "M", LastName = "Q", Email = "m@t", Phone = "9", Role = "Mentor", Status = "Active" });
            db.Employees.Add(new Employee { EmployeeId = HrEmp, OrganizationId = Org, UserId = HrUser, FirstName = "H", LastName = "Q", Email = "h@t", Phone = "9", Role = "HR", Status = "Active" });
            db.Employees.Add(new Employee { EmployeeId = Orphan, OrganizationId = Org, FirstName = "O", LastName = "Q", Email = "o@t", Phone = "9", Role = "Employee", Status = "Active" });
            db.Employees.Add(new Employee { EmployeeId = OtherEmp, OrganizationId = OtherOrg, FirstName = "X", LastName = "Q", Email = "x@t", Phone = "9", Role = "Mentor", Status = "Active" });
            var mods = new[] { "Attendance", "Courses", "Employees", "Payroll" }.Select(m => new Permission { Module = m, IsActive = true }).ToList();
            db.Permissions.AddRange(mods);
            db.Permissions.Add(new Permission { Module = "Retired", IsActive = false });
            db.SaveChanges();
            var ids = mods.ToDictionary(m => m.Module, m => m.PermissionId);

            // Global defaults: mentors and HR get Attendance; mentors get Courses (view only).
            db.RolePermissions.Add(new RolePermission { Role = UserRole.Mentor, OrganizationId = null, PermissionId = ids["Attendance"], CanView = true, CanAccess = true });
            db.RolePermissions.Add(new RolePermission { Role = UserRole.Mentor, OrganizationId = null, PermissionId = ids["Courses"], CanView = true, CanAccess = true });
            db.RolePermissions.Add(new RolePermission { Role = UserRole.HR, OrganizationId = null, PermissionId = ids["Attendance"], CanView = true, CanEdit = true, CanAccess = true });
            db.RolePermissions.Add(new RolePermission { Role = UserRole.HR, OrganizationId = null, PermissionId = ids["Employees"], CanView = true, CanAccess = true });
            // This institute narrows HR's Employees access; another institute's row must be ignored.
            db.RolePermissions.Add(new RolePermission { Role = UserRole.HR, OrganizationId = Org, PermissionId = ids["Employees"], CanView = false, CanAccess = false });
            db.RolePermissions.Add(new RolePermission { Role = UserRole.Mentor, OrganizationId = OtherOrg, PermissionId = ids["Payroll"], CanView = true, CanAccess = true });
            // HR's Attendance is switched off for this employee explicitly.
            db.EmployeePermissions.Add(new EmployeePermission { EmployeeId = HrEmp, PermissionId = ids["Attendance"], CanAccess = false });
            db.SaveChanges();
            return (db, ids);
        }

        private static ClaimsPrincipal Principal(int userId, string role) =>
            new(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, role),
                new Claim("OrganizationId", Org.ToString()),
            }, "Test"));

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

        private static EmployeePermissionDto Row(List<EmployeePermissionDto> rows, string module) => rows.Single(r => r.Module == module);

        [Fact]
        public async Task MentorWithoutRows_GetsRoleDefaults()
        {
            var (db, _) = Db();
            var rows = await new PermissionRepository(db).GetEmployeePermissionsAsync(MentorEmp, Org);

            Assert.Equal(4, rows.Count); // inactive modules are not listed
            var att = Row(rows, "Attendance");
            Assert.True(att.CanAccess && att.CanView);
            Assert.False(att.CanEdit);
            Assert.Equal(EmployeePermissionSources.RoleDefault, att.Source);
            Assert.Equal(EmployeePermissionSources.RoleDefault, Row(rows, "Courses").Source);
            var emp = Row(rows, "Employees");
            Assert.False(emp.CanAccess || emp.CanView);
            Assert.Equal(EmployeePermissionSources.None, emp.Source);
            // Another institute's Mentor row does not leak in.
            Assert.False(Row(rows, "Payroll").CanAccess);
            Assert.Equal(EmployeePermissionSources.None, Row(rows, "Payroll").Source);
        }

        [Fact]
        public async Task EmployeeRowWins_ThenInstituteRole_ThenDefault()
        {
            var (db, _) = Db();
            var rows = await new PermissionRepository(db).GetEmployeePermissionsAsync(HrEmp, Org);

            var att = Row(rows, "Attendance");
            Assert.False(att.CanAccess || att.CanView || att.CanEdit); // explicit "off" beats the HR default
            Assert.Equal(EmployeePermissionSources.Employee, att.Source);
            var emp = Row(rows, "Employees");
            Assert.False(emp.CanAccess); // institute row beats the global default
            Assert.Equal(EmployeePermissionSources.InstituteRole, emp.Source);
        }

        [Fact]
        public async Task OtherInstituteEmployee_NotFound_AndOrphanGetsNothing()
        {
            var (db, ids) = Db();
            var repo = new PermissionRepository(db);
            Assert.Empty(await repo.GetEmployeePermissionsAsync(OtherEmp, Org));
            Assert.Null(await repo.GetEmployeePermissionAsync(OtherEmp, ids["Attendance"], Org));

            var orphan = await repo.GetEmployeePermissionsAsync(Orphan, Org);
            Assert.All(orphan, r => Assert.False(r.CanAccess || r.CanView || r.CanAdd || r.CanEdit || r.CanDelete));
            Assert.All(orphan, r => Assert.Equal(EmployeePermissionSources.None, r.Source));
        }

        [Fact]
        public async Task SingleModule_MatchesList()
        {
            var (db, ids) = Db();
            var repo = new PermissionRepository(db);
            var one = await repo.GetEmployeePermissionAsync(MentorEmp, ids["Attendance"], Org);
            Assert.NotNull(one);
            Assert.True(one!.CanAccess);
            Assert.Equal(EmployeePermissionSources.RoleDefault, one.Source);
            var inactive = await db.Permissions.SingleAsync(p => p.Module == "Retired");
            Assert.Null(await repo.GetEmployeePermissionAsync(MentorEmp, inactive.PermissionId, Org));
        }

        [Theory]
        [InlineData(MentorUser, MentorEmp, "Mentor")]
        [InlineData(HrUser, HrEmp, "HR")]
        public async Task Endpoint_AgreesWithAuthorizationHandler_ForEveryModuleAndAction(int userId, int employeeId, string role)
        {
            var (db, _) = Db();
            var rows = await new PermissionRepository(db).GetEmployeePermissionsAsync(employeeId, Org);
            var authz = Authz(db);
            var user = Principal(userId, role);

            foreach (var r in rows)
            {
                foreach (var (action, flag) in new[] { ("View", r.CanView), ("Add", r.CanAdd), ("Edit", r.CanEdit), ("Delete", r.CanDelete) })
                {
                    var expected = r.CanAccess && flag;
                    var actual = (await authz.AuthorizeAsync(user, null, $"Permission:{r.Module}:{action}")).Succeeded;
                    Assert.True(expected == actual, $"{role} {r.Module}:{action}: endpoint says {expected}, handler says {actual}");
                }
            }
        }
    }
}
