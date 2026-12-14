using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.HR;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.StaffAttendance;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// HRMS Phase 1, Step 5 security fix: every /api/hr/attendance endpoint is for the institute admin and HR of the
    /// same institute only (on top of the Attendance permission); nobody creates or changes their own record there;
    /// every read and write stays inside the caller's institute; self-service and student attendance are unchanged.
    /// </summary>
    public class HrmsPhase1StaffAttendanceAccessTests
    {
        private const int Org = 1;
        private const int OtherOrg = 2;

        // Users: 50 HR (employee 106), 51 HR Recruiter, 52 HR Executive, 60 Mentor (employee 107), 61 Employee,
        // 62 Operation Associate, 63 Student, 64 Organization-role admin, 65 deleted HR, 70 HR of the other institute (employee 201).
        private static ApplicationDbContext NewDb()
        {
            var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase("hrms-p1-staff-access-" + Guid.NewGuid()).Options);
            db.Organizations.Add(new Organization { OrganizationId = Org, OrganizationName = "Kini", Email = "k@t", Phone = "9" });
            db.Organizations.Add(new Organization { OrganizationId = OtherOrg, OrganizationName = "Other", Email = "o@t", Phone = "9" });
            User(db, 50, Org, UserRole.HR);
            User(db, 51, Org, UserRole.HRRecruiter);
            User(db, 52, Org, UserRole.HRExecutive);
            User(db, 60, Org, UserRole.Mentor);
            User(db, 61, Org, UserRole.Employee);
            User(db, 62, Org, UserRole.OperationAssociate);
            User(db, 63, Org, UserRole.Student);
            User(db, 64, Org, UserRole.Organization);
            User(db, 65, Org, UserRole.HR, deleted: true);
            User(db, 70, OtherOrg, UserRole.HR);
            Emp(db, 101, Org, "Asha");
            Emp(db, 102, Org, "Bala");
            Emp(db, 106, Org, "Hari", userId: 50);
            Emp(db, 107, Org, "Mani", userId: 60);
            Emp(db, 201, OtherOrg, "Other", userId: 70);
            Att(db, 1001, Org, 101, new DateOnly(2027, 3, 1));
            Att(db, 1002, Org, 106, new DateOnly(2027, 3, 1));
            Att(db, 2001, OtherOrg, 201, new DateOnly(2027, 3, 1));
            db.SaveChanges();
            return db;
        }

        private static void User(ApplicationDbContext db, int id, int org, UserRole role, bool deleted = false) =>
            db.Users.Add(new User { UserId = id, OrganizationId = org, FirstName = "U" + id, LastName = "T", Email = $"u{id}@t", Phone = "9", Role = role, PasswordHash = "x", IsDeleted = deleted });

        private static void Emp(ApplicationDbContext db, int id, int org, string name, int? userId = null) =>
            db.Employees.Add(new Employee { EmployeeId = id, OrganizationId = org, UserId = userId, FirstName = name, LastName = "T", Email = $"{id}@t", Phone = "9", Role = "Mentor", Status = "Active" });

        private static void Att(ApplicationDbContext db, int id, int org, int emp, DateOnly d) =>
            db.EmployeeAttendances.Add(new EmployeeAttendance
            {
                EmployeeAttendanceId = id, OrganizationId = org, EmployeeId = emp, AttendanceDate = d, Status = "PRESENT",
                CheckIn = d.ToDateTime(new TimeOnly(9, 30)), CheckOut = d.ToDateTime(new TimeOnly(18, 30)), WorkingHours = 9,
            });

        private static ClaimsPrincipal Token(int subject, string role, int? orgClaim)
        {
            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, subject.ToString()), new(ClaimTypes.Role, role) };
            if (orgClaim is int o) claims.Add(new Claim("OrganizationId", o.ToString()));
            return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        }

        private static ClaimsPrincipal UserToken(int userId, UserRole role, int org) => Token(userId, role.ToString(), org);
        private static ClaimsPrincipal AdminToken(int org = Org) => Token(org, "OrganizationAdmin", org);

        private sealed class Tenant : ITenantContext
        {
            public int OrganizationId { get; init; }
        }

        // ------------------------------------------------------------------ the 10 endpoints

        public static IEnumerable<object[]> Endpoints() => new[]
        {
            new object[] { nameof(HrAttendanceController.GetSummary), "GET", "summary", "view" },
            new object[] { nameof(HrAttendanceController.GetOverview), "GET", "overview", "view" },
            new object[] { nameof(HrAttendanceController.GetDistribution), "GET", "distribution", "view" },
            new object[] { nameof(HrAttendanceController.GetAttendance), "GET", "", "view" },
            new object[] { nameof(HrAttendanceController.GetById), "GET", "{attendanceId:int}", "view" },
            new object[] { nameof(HrAttendanceController.MarkAttendance), "POST", "mark", "edit" },
            new object[] { nameof(HrAttendanceController.UpdateAttendance), "PUT", "{attendanceId:int}", "edit" },
            new object[] { nameof(HrAttendanceController.GetEmployeeHistory), "GET", "employee/{employeeId}", "view" },
            new object[] { nameof(HrAttendanceController.Export), "GET", "export", "view" },
            new object[] { nameof(HrAttendanceController.GetFilters), "GET", "filters", "view" },
        };

        [Theory]
        [MemberData(nameof(Endpoints))]
        public void EachEndpoint_KeepsItsAttendancePermission_AndHasNoAnonymousAccess(string action, string verb, string template, string permission)
        {
            var method = typeof(HrAttendanceController).GetMethod(action)!;
            var http = method.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>().Single();
            Assert.Contains(verb, http.HttpMethods);
            Assert.Equal(template, http.Template ?? "");
            var perm = Assert.Single(method.GetCustomAttributes<HasPermissionAttribute>());
            Assert.Equal($"Permission:Attendance:{permission}", perm.Policy, ignoreCase: true);
            Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());
        }

        [Fact]
        public void Controller_HasExactlyTenEndpoints_AllBehindAuthorizeAndTheStaffAccessCheck()
        {
            var type = typeof(HrAttendanceController);
            Assert.Equal("api/hr/attendance", type.GetCustomAttribute<RouteAttribute>()!.Template);
            Assert.NotNull(type.GetCustomAttribute<AuthorizeAttribute>());
            Assert.NotNull(type.GetCustomAttribute<StaffAttendanceAccessAttribute>());
            Assert.Null(type.GetCustomAttribute<AllowAnonymousAttribute>());
            var actions = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>().Any()).ToList();
            Assert.Equal(10, actions.Count);
        }

        // ------------------------------------------------------------------ who passes the check

        [Theory]
        [InlineData(50)] // HR
        [InlineData(51)] // HR Recruiter
        [InlineData(52)] // HR Executive
        [InlineData(64)] // Organization-role admin user
        public async Task AdminAndHrRoles_Pass(int userId)
        {
            using var db = NewDb();
            var role = db.Users.Single(u => u.UserId == userId).Role;
            var caller = await new StaffAttendanceAccess(db).RequireAsync(UserToken(userId, role, Org));
            Assert.Equal(Org, caller.Actor.OrganizationId);
        }

        [Fact]
        public async Task InstituteOwnerLogin_Passes_WithNoStaffRecordOfItsOwn()
        {
            using var db = NewDb();
            var caller = await new StaffAttendanceAccess(db).RequireAsync(AdminToken());
            Assert.True(caller.Actor.IsOrganizationAdmin);
            Assert.Null(caller.EmployeeId);
        }

        [Fact]
        public async Task HrCaller_IsLinkedToTheirOwnStaffRecord()
        {
            using var db = NewDb();
            var caller = await new StaffAttendanceAccess(db).RequireAsync(UserToken(50, UserRole.HR, Org));
            Assert.Equal(106, caller.EmployeeId);
        }

        [Theory]
        [InlineData(60, UserRole.Mentor)]
        [InlineData(61, UserRole.Employee)]
        [InlineData(62, UserRole.OperationAssociate)]
        [InlineData(63, UserRole.Student)]
        public async Task OtherRoles_AreRefused(int userId, UserRole role)
        {
            using var db = NewDb();
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => new StaffAttendanceAccess(db).RequireAsync(UserToken(userId, role, Org)));
            Assert.Equal(403, ex.StatusCode);
            Assert.Equal(StaffAttendanceAccess.DeniedMessage, ex.Message);
        }

        [Fact]
        public async Task RoleIsReadFromTheDatabase_NotTheToken()
        {
            using var db = NewDb();
            // A mentor whose token claims HR is still a mentor.
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => new StaffAttendanceAccess(db).RequireAsync(Token(60, "HR", Org)));
            Assert.Equal(403, ex.StatusCode);
        }

        [Fact]
        public async Task DeletedHrUser_IsRefused()
        {
            using var db = NewDb();
            await Assert.ThrowsAsync<StaffAttendanceException>(() => new StaffAttendanceAccess(db).RequireAsync(UserToken(65, UserRole.HR, Org)));
        }

        [Fact]
        public async Task TokenNamingAnotherInstitute_IsRefused()
        {
            using var db = NewDb();
            // HR of Kini with a token that claims the other institute (the HR queries read the institute from the token).
            await Assert.ThrowsAsync<StaffAttendanceException>(() => new StaffAttendanceAccess(db).RequireAsync(UserToken(50, UserRole.HR, OtherOrg)));
            // The other institute's owner claiming Kini.
            await Assert.ThrowsAsync<StaffAttendanceException>(() => new StaffAttendanceAccess(db).RequireAsync(Token(OtherOrg, "OrganizationAdmin", Org)));
        }

        [Fact]
        public async Task TokenWithoutAnInstitute_IsRefused()
        {
            using var db = NewDb();
            await Assert.ThrowsAsync<StaffAttendanceException>(() => new StaffAttendanceAccess(db).RequireAsync(Token(50, "HR", null)));
        }

        [Fact]
        public async Task HrOfAnotherInstitute_PassesOnlyForTheirOwnInstitute()
        {
            using var db = NewDb();
            var caller = await new StaffAttendanceAccess(db).RequireAsync(UserToken(70, UserRole.HR, OtherOrg));
            Assert.Equal(OtherOrg, caller.Actor.OrganizationId);
            Assert.Equal(201, caller.EmployeeId);
        }

        // ------------------------------------------------------------------ the filter runs before the action

        private static (AuthorizationFilterContext Ctx, ServiceProvider Sp) FilterContext(ApplicationDbContext db, ClaimsPrincipal user)
        {
            var services = new ServiceCollection();
            services.AddSingleton(db);
            services.AddScoped<IStaffAttendanceAccess>(sp => new StaffAttendanceAccess(sp.GetRequiredService<ApplicationDbContext>()));
            var sp = services.BuildServiceProvider();
            var http = new DefaultHttpContext { User = user, RequestServices = sp };
            var action = new ActionContext(http, new RouteData(), new ActionDescriptor());
            return (new AuthorizationFilterContext(action, new List<IFilterMetadata>()), sp);
        }

        [Theory]
        [InlineData(60, UserRole.Mentor)]
        [InlineData(61, UserRole.Employee)]
        [InlineData(63, UserRole.Student)]
        public async Task Filter_RefusesWith403_SoTheActionNeverRuns(int userId, UserRole role)
        {
            using var db = NewDb();
            var (ctx, sp) = FilterContext(db, UserToken(userId, role, Org));
            await new StaffAttendanceAccessAttribute().OnAuthorizationAsync(ctx);
            var result = Assert.IsType<ObjectResult>(ctx.Result);
            Assert.Equal(403, result.StatusCode);
            Assert.Throws<InvalidOperationException>(() => StaffAttendanceAccessAttribute.Caller(ctx.HttpContext));
            sp.Dispose();
        }

        [Fact]
        public async Task Filter_Unauthenticated_Is401()
        {
            using var db = NewDb();
            var (ctx, sp) = FilterContext(db, new ClaimsPrincipal(new ClaimsIdentity()));
            await new StaffAttendanceAccessAttribute().OnAuthorizationAsync(ctx);
            Assert.IsType<UnauthorizedResult>(ctx.Result);
            sp.Dispose();
        }

        [Fact]
        public async Task Filter_LetsHrThrough_AndKeepsTheCaller()
        {
            using var db = NewDb();
            var (ctx, sp) = FilterContext(db, UserToken(50, UserRole.HR, Org));
            await new StaffAttendanceAccessAttribute().OnAuthorizationAsync(ctx);
            Assert.Null(ctx.Result);
            Assert.Equal(106, StaffAttendanceAccessAttribute.Caller(ctx.HttpContext).EmployeeId);
            sp.Dispose();
        }

        // ------------------------------------------------------------------ own record and authorized writes

        private static async Task<HrAttendanceController> Controller(ApplicationDbContext db, ClaimsPrincipal user, int tenantOrg = Org)
        {
            var (ctx, _) = FilterContext(db, user);
            await new StaffAttendanceAccessAttribute().OnAuthorizationAsync(ctx);
            Assert.Null(ctx.Result);
            var service = new HrAttendanceService(db, new Tenant { OrganizationId = tenantOrg }, new DateTimeService());
            return new HrAttendanceController(service) { ControllerContext = new ControllerContext { HttpContext = ctx.HttpContext } };
        }

        private static HrMarkAttendanceDto MarkDto(string employee) =>
            new() { Reason = "Test change", EmployeeId = employee, Date = new DateOnly(2027, 3, 2), Status = "PRESENT", CheckIn = "09:30", CheckOut = "18:30" };

        [Theory]
        [InlineData("EMP-106")]
        [InlineData("emp-106")]
        [InlineData("106")]
        [InlineData(" EMP-0106 ")]
        public async Task Hr_CannotMarkTheirOwnAttendance(string code)
        {
            using var db = NewDb();
            var controller = await Controller(db, UserToken(50, UserRole.HR, Org));
            var before = db.EmployeeAttendances.Count();
            var result = Assert.IsType<ObjectResult>(await controller.MarkAttendance(MarkDto(code)));
            Assert.Equal(403, result.StatusCode);
            Assert.Equal(before, db.EmployeeAttendances.Count());
        }

        [Fact]
        public async Task Hr_CannotChangeTheirOwnAttendance()
        {
            using var db = NewDb();
            var controller = await Controller(db, UserToken(50, UserRole.HR, Org));
            var result = Assert.IsType<ObjectResult>(await controller.UpdateAttendance(1002, new HrUpdateAttendanceDto { Reason = "Test change", Status = "ABSENT" }));
            Assert.Equal(403, result.StatusCode);
            Assert.Equal("PRESENT", db.EmployeeAttendances.AsNoTracking().Single(a => a.EmployeeAttendanceId == 1002).Status);
        }

        [Fact]
        public async Task Hr_MarksAndChangesAnotherStaffMember()
        {
            using var db = NewDb();
            var controller = await Controller(db, UserToken(50, UserRole.HR, Org));
            Assert.IsType<CreatedAtActionResult>(await controller.MarkAttendance(MarkDto("EMP-102")));
            Assert.True(db.EmployeeAttendances.Any(a => a.EmployeeId == 102 && a.AttendanceDate == new DateOnly(2027, 3, 2)));
            Assert.IsType<OkObjectResult>(await controller.UpdateAttendance(1001, new HrUpdateAttendanceDto { Reason = "Test change", Status = "LATE", CheckIn = "09:50", CheckOut = "18:30" }));
            Assert.Equal("LATE", db.EmployeeAttendances.AsNoTracking().Single(a => a.EmployeeAttendanceId == 1001).Status);
        }

        [Fact]
        public async Task InstituteAdmin_MarksAndChangesAnyStaffMember()
        {
            using var db = NewDb();
            var controller = await Controller(db, AdminToken());
            Assert.IsType<CreatedAtActionResult>(await controller.MarkAttendance(MarkDto("EMP-106")));
            Assert.IsType<OkObjectResult>(await controller.UpdateAttendance(1002, new HrUpdateAttendanceDto { Reason = "Test change", Status = "LATE", CheckIn = "09:50", CheckOut = "18:30" }));
        }

        [Fact]
        public async Task Hr_ReadsAllStaffRecordsOfTheirInstitute()
        {
            using var db = NewDb();
            var controller = await Controller(db, UserToken(50, UserRole.HR, Org));
            var list = Assert.IsType<HrAttendancePagedResponse>(Assert.IsType<OkObjectResult>(await controller.GetAttendance(new HrAttendanceFilterDto())).Value);
            Assert.Equal(new[] { 1001, 1002 }, list.Items.Select(i => i.AttendanceId).OrderBy(i => i));
        }

        // ------------------------------------------------------------------ institute isolation

        [Fact]
        public async Task OtherInstitute_SeesAndChangesNothingOfKini()
        {
            using var db = NewDb();
            var controller = await Controller(db, UserToken(70, UserRole.HR, OtherOrg), tenantOrg: OtherOrg);

            var list = Assert.IsType<HrAttendancePagedResponse>(Assert.IsType<OkObjectResult>(await controller.GetAttendance(new HrAttendanceFilterDto())).Value);
            Assert.Equal(new[] { 2001 }, list.Items.Select(i => i.AttendanceId));
            Assert.IsType<NotFoundObjectResult>(await controller.GetById(1001));
            Assert.IsType<NotFoundObjectResult>(await controller.UpdateAttendance(1001, new HrUpdateAttendanceDto { Reason = "Test change", Status = "ABSENT" }));
            Assert.Equal("PRESENT", db.EmployeeAttendances.AsNoTracking().Single(a => a.EmployeeAttendanceId == 1001).Status);
            Assert.IsType<NotFoundObjectResult>(await controller.MarkAttendance(MarkDto("EMP-101")));
            Assert.False(db.EmployeeAttendances.Any(a => a.EmployeeId == 101 && a.AttendanceDate == new DateOnly(2027, 3, 2)));
            Assert.IsType<NotFoundObjectResult>(await controller.GetEmployeeHistory("EMP-101", null, null));

            var csv = System.Text.Encoding.UTF8.GetString(Assert.IsType<FileContentResult>(await controller.Export(new HrAttendanceFilterDto())).FileContents);
            Assert.DoesNotContain("Asha", csv);
            Assert.DoesNotContain("Hari", csv);
        }

        [Fact]
        public async Task OwnerLookup_IsLimitedToTheInstitute()
        {
            using var db = NewDb();
            var kini = new HrAttendanceService(db, new Tenant { OrganizationId = Org }, new DateTimeService());
            var other = new HrAttendanceService(db, new Tenant { OrganizationId = OtherOrg }, new DateTimeService());
            Assert.Equal(106, await kini.GetAttendanceEmployeeIdAsync(1002));
            Assert.Null(await other.GetAttendanceEmployeeIdAsync(1002));
            Assert.Null(await kini.GetAttendanceEmployeeIdAsync(999999));
        }

        // ------------------------------------------------------------------ unchanged: self service and student attendance

        [Theory]
        [InlineData("CheckIn")]
        [InlineData("CheckOut")]
        [InlineData("MyDays")]
        public void SelfService_StaysOpenToHrAndMentors_WithoutTheStaffCheck(string action)
        {
            var type = typeof(EmployeeAttendanceController);
            Assert.Null(type.GetCustomAttribute<StaffAttendanceAccessAttribute>());
            var method = type.GetMethods().Single(m => m.Name == action);
            Assert.Null(method.GetCustomAttribute<StaffAttendanceAccessAttribute>());
            var roles = method.GetCustomAttribute<AuthorizeAttribute>()!.Roles!.Split(',');
            Assert.Contains("HR", roles);
            Assert.Contains("Mentor", roles);
            Assert.DoesNotContain("Student", roles);
        }

        [Fact]
        public void StudentAttendance_IsUnchanged_ForMentorsWithThePermission()
        {
            var type = typeof(AttendanceController);
            Assert.Null(type.GetCustomAttribute<StaffAttendanceAccessAttribute>());
            var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            Assert.DoesNotContain(methods, m => m.GetCustomAttribute<StaffAttendanceAccessAttribute>() != null);
            var policies = methods.SelectMany(m => m.GetCustomAttributes<HasPermissionAttribute>()).Select(p => p.Policy!.ToLowerInvariant()).ToList();
            Assert.NotEmpty(policies);
            Assert.All(policies, p => Assert.StartsWith("permission:attendance:", p));
            // Marking (edit) and generating (add) student attendance still use the Attendance permission that mentors have by default.
            Assert.Contains("permission:attendance:edit", policies);
            Assert.Contains("permission:attendance:add", policies);
        }

        [Fact]
        public async Task StepFiveDailyBoard_UsesTheSameRule()
        {
            using var db = NewDb();
            var svc = new AttendanceSummaryService(db, new WorkCalendarService(db), new DateTimeService());
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => svc.GetIncompleteAsync(new OrganizationActor(Org, "User:60", false, 60), new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 2)));
            Assert.Equal(StaffAttendanceAccess.DeniedMessage, ex.Message);
            Assert.Same(StaffAttendanceAccess.HrRoles, AttendanceSummaryService.StaffAttendanceRoles);
        }
    }
}
