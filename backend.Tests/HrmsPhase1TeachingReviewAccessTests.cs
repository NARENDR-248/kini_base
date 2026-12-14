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
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.CoursePlanning;
using TalentSphereAPI.Services.CoursePlanning;
using TalentSphereAPI.Services.StaffAttendance;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// HRMS Phase 1, Step 6 (S8): the six institute teaching-review endpoints are for the institute admin and HR of the
    /// same institute only, on top of the Attendance permission; nobody reviews their own teaching; lookups stay inside
    /// the caller's institute; the mentor's own teaching endpoints are unchanged.
    /// </summary>
    public class HrmsPhase1TeachingReviewAccessTests
    {
        private const int Org = 1;
        private const int OtherOrg = 2;

        public static IEnumerable<object[]> InstituteEndpoints() => new[]
        {
            new object[] { nameof(TeachingReviewController.Overview), "GET", "overview", "view" },
            new object[] { nameof(TeachingReviewController.MentorDay), "GET", "mentor-day", "view" },
            new object[] { nameof(TeachingReviewController.Queue), "GET", "review-queue", "view" },
            new object[] { nameof(TeachingReviewController.ReviewSession), "PUT", "sessions/{id:int}/review", "edit" },
            new object[] { nameof(TeachingReviewController.ReviewCorrection), "PUT", "corrections/{id:int}/review", "edit" },
            new object[] { nameof(TeachingReviewController.ReviewWork), "PUT", "work/{id:int}/review", "edit" },
        };

        [Theory]
        [MemberData(nameof(InstituteEndpoints))]
        public void InstituteEndpoint_KeepsAttendancePermission_AndUsesTheStaffAccessCheck(string action, string verb, string template, string permission)
        {
            var method = typeof(TeachingReviewController).GetMethod(action)!;
            var http = method.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>().Single();
            Assert.Contains(verb, http.HttpMethods);
            Assert.Equal(template, http.Template);
            var perm = Assert.Single(method.GetCustomAttributes<HasPermissionAttribute>());
            Assert.Equal($"Permission:Attendance:{permission}", perm.Policy, ignoreCase: true);
            Assert.NotNull(method.GetCustomAttribute<StaffAttendanceAccessAttribute>());
            Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());
        }

        [Fact]
        public void MentorOwnEndpoints_AreUnchanged_LiveClassPermission_NoStaffCheck()
        {
            var mine = typeof(TeachingReviewController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>().Any(h => h.Template!.StartsWith("my/")))
                .ToList();
            Assert.Equal(6, mine.Count);
            foreach (var m in mine)
            {
                Assert.StartsWith("Permission:LiveClass:", Assert.Single(m.GetCustomAttributes<HasPermissionAttribute>()).Policy);
                Assert.Null(m.GetCustomAttribute<StaffAttendanceAccessAttribute>());
            }
            Assert.Null(typeof(TeachingReviewController).GetCustomAttribute<StaffAttendanceAccessAttribute>());
        }

        // ------------------------------------------------------------------ data

        // Users: 50 HR (employee 106, also mentor 9), 51 HR (employee 108), 60 Mentor (employee 107, mentor 7),
        // 61 Employee, 62 Operation Associate, 63 Student, 70 HR of the other institute.
        private static ApplicationDbContext NewDb()
        {
            var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase("hrms-p1-teaching-access-" + Guid.NewGuid()).Options);
            db.Organizations.Add(new Organization { OrganizationId = Org, OrganizationName = "Kini", Email = "k@t", Phone = "9" });
            db.Organizations.Add(new Organization { OrganizationId = OtherOrg, OrganizationName = "Other", Email = "o@t", Phone = "9" });
            foreach (var (id, org, role) in new[]
                     {
                         (50, Org, UserRole.HR), (51, Org, UserRole.HR), (60, Org, UserRole.Mentor), (61, Org, UserRole.Employee),
                         (62, Org, UserRole.OperationAssociate), (63, Org, UserRole.Student), (70, OtherOrg, UserRole.HR),
                     })
                db.Users.Add(new User { UserId = id, OrganizationId = org, FirstName = "U" + id, LastName = "T", Email = $"u{id}@t", Phone = "9", Role = role, PasswordHash = "x" });
            Emp(db, 106, Org, 50);
            Emp(db, 108, Org, 51);
            Emp(db, 107, Org, 60);
            Emp(db, 201, OtherOrg, 70);
            db.Mentors.Add(new Mentor { MentorId = 7, OrganizationId = Org, EmployeeId = 107, FirstName = "Mani", LastName = "T", Email = "m7@t" });
            db.Mentors.Add(new Mentor { MentorId = 9, OrganizationId = Org, EmployeeId = 106, FirstName = "Hari", LastName = "T", Email = "m9@t" });
            db.Mentors.Add(new Mentor { MentorId = 20, OrganizationId = OtherOrg, EmployeeId = 201, FirstName = "Other", LastName = "T", Email = "m20@t" });
            Class(db, 300, 7, new DateTime(2027, 3, 4));
            Class(db, 301, 9, new DateTime(2027, 3, 5));
            Class(db, 400, 20, new DateTime(2027, 3, 6));
            Session(db, 500, Org, 300, 7);
            Session(db, 501, Org, 301, 9);
            Session(db, 600, OtherOrg, 400, 20);
            db.ClassSessionCorrections.Add(new ClassSessionCorrection { ClassSessionCorrectionId = 700, OrganizationId = Org, LiveClassId = 301, MentorId = 9, Reason = "r" });
            db.ClassSessionCorrections.Add(new ClassSessionCorrection { ClassSessionCorrectionId = 701, OrganizationId = Org, LiveClassId = 300, MentorId = 7, Reason = "r" });
            db.MentorWorkLogs.Add(new MentorWorkLog { MentorWorkLogId = 800, OrganizationId = Org, MentorId = 9, WorkDate = new DateTime(2027, 3, 8), Minutes = 30 });
            db.MentorWorkLogs.Add(new MentorWorkLog { MentorWorkLogId = 801, OrganizationId = Org, MentorId = 7, WorkDate = new DateTime(2027, 3, 9), Minutes = 30 });
            db.MentorWorkLogs.Add(new MentorWorkLog { MentorWorkLogId = 900, OrganizationId = OtherOrg, MentorId = 20, WorkDate = new DateTime(2027, 3, 9), Minutes = 30 });
            db.SaveChanges();
            return db;
        }

        private static void Emp(ApplicationDbContext db, int id, int org, int userId) =>
            db.Employees.Add(new Employee { EmployeeId = id, OrganizationId = org, UserId = userId, FirstName = "E" + id, LastName = "T", Email = $"{id}@t", Phone = "9", Role = "HR", Status = "Active" });

        private static void Class(ApplicationDbContext db, int id, int mentor, DateTime date) =>
            db.LiveClasses.Add(new LiveClass { LiveClassId = id, MentorId = mentor, ScheduledDate = date, StartTime = new TimeSpan(10, 0, 0), EndTime = new TimeSpan(11, 0, 0), ClassTitle = "C" });

        private static void Session(ApplicationDbContext db, int id, int org, int liveClass, int mentor) =>
            db.ClassSessions.Add(new ClassSession { ClassSessionId = id, OrganizationId = org, LiveClassId = liveClass, MentorId = mentor, Status = ClassSessionStatus.Ended });

        private static ClaimsPrincipal Token(int subject, string role, int org) => new(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, subject.ToString()), new Claim(ClaimTypes.Role, role), new Claim("OrganizationId", org.ToString()),
        }, "test"));

        private static HttpContext Http(ApplicationDbContext db, ClaimsPrincipal user)
        {
            var services = new ServiceCollection();
            services.AddSingleton(db);
            services.AddScoped<IStaffAttendanceAccess>(sp => new StaffAttendanceAccess(sp.GetRequiredService<ApplicationDbContext>()));
            return new DefaultHttpContext { User = user, RequestServices = services.BuildServiceProvider() };
        }

        private static async Task<AuthorizationFilterContext> RunFilterAsync(HttpContext http)
        {
            var ctx = new AuthorizationFilterContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>());
            await new StaffAttendanceAccessAttribute().OnAuthorizationAsync(ctx);
            return ctx;
        }

        // ------------------------------------------------------------------ who passes

        [Theory]
        [InlineData(60, UserRole.Mentor)]
        [InlineData(61, UserRole.Employee)]
        [InlineData(62, UserRole.OperationAssociate)]
        [InlineData(63, UserRole.Student)]
        public async Task NonHrStaff_AndStudents_Are403_BeforeAnyReview(int userId, UserRole role)
        {
            using var db = NewDb();
            var ctx = await RunFilterAsync(Http(db, Token(userId, role.ToString(), Org)));
            Assert.Equal(403, Assert.IsType<ObjectResult>(ctx.Result).StatusCode);
        }

        [Fact]
        public async Task HrOfAnotherInstitute_WithThisInstitutesToken_Is403()
        {
            using var db = NewDb();
            var ctx = await RunFilterAsync(Http(db, Token(70, "HR", Org)));
            Assert.Equal(403, Assert.IsType<ObjectResult>(ctx.Result).StatusCode);
        }

        [Fact]
        public async Task HrAndAdmin_Pass()
        {
            using var db = NewDb();
            Assert.Null((await RunFilterAsync(Http(db, Token(51, "HR", Org)))).Result);
            Assert.Null((await RunFilterAsync(Http(db, Token(Org, "OrganizationAdmin", Org)))).Result);
        }

        // ------------------------------------------------------------------ own record and isolation

        [Theory]
        [InlineData(TeachingReviewKind.Session, 501, 9, 2027, 3, 5)]
        [InlineData(TeachingReviewKind.Correction, 700, 9, 2027, 3, 5)]
        [InlineData(TeachingReviewKind.WorkLog, 800, 9, 2027, 3, 8)]
        public async Task Subject_FindsMentorEmployeeAndDay(TeachingReviewKind kind, int id, int mentor, int y, int m, int d)
        {
            using var db = NewDb();
            var s = await new TeachingReviewSubjects(db).FindAsync(Org, kind, id);
            Assert.Equal(new TeachingReviewSubject(mentor, 106, new DateOnly(y, m, d)), s);
        }

        [Theory]
        [InlineData(TeachingReviewKind.Session, 600)]
        [InlineData(TeachingReviewKind.WorkLog, 900)]
        [InlineData(TeachingReviewKind.Session, 99999)]
        public async Task Subject_OfAnotherInstitute_OrMissing_IsNotFound(TeachingReviewKind kind, int id)
        {
            using var db = NewDb();
            Assert.Null(await new TeachingReviewSubjects(db).FindAsync(Org, kind, id));
        }

        public class RecordingService : DispatchProxy
        {
            public List<string> Calls { get; } = new();
            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                Calls.Add(targetMethod!.Name);
                return Task.CompletedTask;
            }
        }

        private static async Task<(TeachingReviewController Controller, RecordingService Service)> ControllerAsync(ApplicationDbContext db, ClaimsPrincipal user)
        {
            var http = Http(db, user);
            Assert.Null((await RunFilterAsync(http)).Result);
            var service = DispatchProxy.Create<ITeachingReviewService, RecordingService>();
            var controller = new TeachingReviewController(new NoActors(), service, new TeachingReviewSubjects(db))
            {
                ControllerContext = new ControllerContext { HttpContext = http },
            };
            return (controller, (RecordingService)(object)service);
        }

        private sealed class NoActors : TalentSphereAPI.Services.ModuleProgress.IProgressActorResolver
        {
            public Task<TalentSphereAPI.Services.ModuleProgress.ProgressActor> ResolveAsync(ClaimsPrincipal user, CancellationToken ct = default) =>
                Task.FromResult<TalentSphereAPI.Services.ModuleProgress.ProgressActor>(null!);
        }

        [Fact]
        public async Task HrWhoIsAlsoAMentor_CannotReviewOwnSession_Correction_OrWork()
        {
            using var db = NewDb();
            var (c, service) = await ControllerAsync(db, Token(50, "HR", Org));
            var dto = new ReviewDecisionDto { Approve = true };
            foreach (var result in new[] { await c.ReviewSession(501, dto), await c.ReviewCorrection(700, dto), await c.ReviewWork(800, dto) })
            {
                var refused = Assert.IsType<ObjectResult>(result);
                Assert.Equal(403, refused.StatusCode);
                Assert.Contains("OWN_RECORD", System.Text.Json.JsonSerializer.Serialize(refused.Value));
            }
            Assert.Empty(service.Calls);
        }

        [Fact]
        public async Task Hr_ReviewsSomeoneElsesTeaching()
        {
            using var db = NewDb();
            var (c, service) = await ControllerAsync(db, Token(50, "HR", Org));
            var dto = new ReviewDecisionDto { Approve = true };
            Assert.IsType<OkObjectResult>(await c.ReviewSession(500, dto));
            Assert.IsType<OkObjectResult>(await c.ReviewCorrection(701, dto));
            Assert.IsType<OkObjectResult>(await c.ReviewWork(801, dto));
            Assert.Equal(new[] { "ReviewSessionAsync", "ReviewCorrectionAsync", "ReviewWorkLogAsync" }, service.Calls);
        }

        [Fact]
        public async Task Admin_ReviewsAnyMentor()
        {
            using var db = NewDb();
            var (c, service) = await ControllerAsync(db, Token(Org, "OrganizationAdmin", Org));
            Assert.IsType<OkObjectResult>(await c.ReviewSession(501, new ReviewDecisionDto { Approve = false, Note = "n" }));
            Assert.Single(service.Calls);
        }

        [Fact]
        public async Task OtherInstitutesRecord_IsNotTreatedAsOwn_AndIsLeftToTheServiceOrgCheck()
        {
            using var db = NewDb();
            var (c, service) = await ControllerAsync(db, Token(50, "HR", Org));
            Assert.IsType<OkObjectResult>(await c.ReviewWork(900, new ReviewDecisionDto { Approve = true }));
            Assert.Single(service.Calls); // the service looks it up inside the caller's institute and answers 404
        }
    }
}
