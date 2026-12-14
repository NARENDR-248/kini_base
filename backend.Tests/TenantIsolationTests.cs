using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.DTOs.Assessment;
using TalentSphereAPI.DTOs.Goals;
using TalentSphereAPI.DTOs.Team;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interfaces;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Organization A (1, "KINI") must never read or change Organization B's (2, "Other")
    /// records, including records scoped through a parent (team → department,
    /// goal → employee, assessment → course, live class → batch).
    /// Seeded: courses 10, 11 (org 1) and 20 (org 2); batches 100 (org 1) and 200 (org 2).
    /// </summary>
    public class TenantIsolationTests
    {
        private static ClaimsPrincipal OrgUser(int organizationId, string role = "OrganizationAdmin") =>
            new(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Role, role),
                new Claim(ClaimTypes.NameIdentifier, organizationId.ToString()),
                new Claim("OrganizationId", organizationId.ToString()),
            }, "test"));

        private static ClaimsPrincipal SuperAdmin() =>
            new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "SuperAdmin"), new Claim(ClaimTypes.NameIdentifier, "1") }, "test"));

        private static TenantGuard Guard(TestHarness h, ClaimsPrincipal user) =>
            new(h.FreshContext(), new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } });

        private static void Seed(TestHarness h)
        {
            var db = h.Db;
            db.Departments.AddRange(
                new Department { DepartmentId = 301, OrganizationId = 1, Name = "Training" },
                new Department { DepartmentId = 302, OrganizationId = 2, Name = "Other dept" });
            db.Teams.AddRange(
                new Team { TeamId = 401, Name = "A team", DepartmentId = 301 },
                new Team { TeamId = 402, Name = "B team", DepartmentId = 302 });
            db.Assessments.AddRange(
                new Assessment { AssessmentId = 501, Title = "A test", CourseId = 10, BatchId = 100, AssessmentType = "Quiz", Status = "Draft" },
                new Assessment { AssessmentId = 502, Title = "B test", CourseId = 20, BatchId = 200, AssessmentType = "Quiz", Status = "Draft" });
            db.SaveChanges();
        }

        private static T As<T>(T controller, ClaimsPrincipal user) where T : ControllerBase
        {
            controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } };
            return controller;
        }

        [Fact]
        public async Task The_guard_only_accepts_records_of_the_callers_organization()
        {
            using var h = new TestHarness();
            Seed(h);
            var a = Guard(h, OrgUser(1));

            Assert.True(await a.OwnsCourseAsync(10));
            Assert.False(await a.OwnsCourseAsync(20));
            Assert.True(await a.OwnsBatchAsync(100));
            Assert.False(await a.OwnsBatchAsync(200));
            Assert.True(await a.OwnsTeamAsync(401));
            Assert.False(await a.OwnsTeamAsync(402));          // through the department
            Assert.True(await a.OwnsAssessmentAsync(501));
            Assert.False(await a.OwnsAssessmentAsync(502));    // through the course
            Assert.Equal(new HashSet<int> { 501 }, await a.AssessmentIdsAsync());

            // No organization in the token (Super Admin) owns nothing through this guard.
            Assert.False(await Guard(h, SuperAdmin()).OwnsCourseAsync(10));
        }

        private static async Task<IActionResult?> RunFilter(TestHarness h, ClaimsPrincipal user, string key, int id)
        {
            var services = new ServiceCollection();
            services.AddScoped<ITenantGuard>(_ => Guard(h, user));
            var http = new DefaultHttpContext { User = user, RequestServices = services.BuildServiceProvider() };
            var route = new RouteData();
            route.Values[key] = id.ToString();
            var context = new ActionExecutingContext(new ActionContext(http, route, new ActionDescriptor()),
                new List<IFilterMetadata>(), new Dictionary<string, object?>(), controller: new object());
            var ran = false;
            await new TenantRouteFilter().OnActionExecutionAsync(context, () =>
            {
                ran = true;
                return Task.FromResult(new ActionExecutedContext(context, new List<IFilterMetadata>(), new object()));
            });
            return ran ? null : context.Result;
        }

        [Theory]
        [InlineData("courseId", 20)]
        [InlineData("batchId", 200)]
        [InlineData("assessmentId", 502)]
        [InlineData("teamId", 402)]
        public async Task Changing_a_route_id_to_another_organizations_record_is_refused(string key, int foreignId)
        {
            using var h = new TestHarness();
            Seed(h);
            Assert.IsType<NotFoundObjectResult>(await RunFilter(h, OrgUser(1), key, foreignId));
        }

        [Fact]
        public async Task Own_records_pass_and_Super_Admin_and_anonymous_callers_are_not_filtered()
        {
            using var h = new TestHarness();
            Seed(h);
            Assert.Null(await RunFilter(h, OrgUser(1), "courseId", 10));
            Assert.Null(await RunFilter(h, SuperAdmin(), "courseId", 20));
            Assert.Null(await RunFilter(h, new ClaimsPrincipal(new ClaimsIdentity()), "courseId", 20));
        }

        [Fact]
        public async Task Teams_are_listed_and_changed_only_within_the_organization()
        {
            using var h = new TestHarness();
            Seed(h);
            var service = new Mock<ITeamService>();
            service.Setup(s => s.GetTeamsAsync()).ReturnsAsync(new List<TalentSphereAPI.DTOs.Team.TeamResponseDto>
            {
                new() { TeamId = 401, DepartmentId = 301 }, new() { TeamId = 402, DepartmentId = 302 },
            });
            var controller = As(new TeamController(service.Object, Guard(h, OrgUser(1))), OrgUser(1));

            var listed = Assert.IsAssignableFrom<IEnumerable<TalentSphereAPI.DTOs.Team.TeamResponseDto>>(((OkObjectResult)await controller.GetAll()).Value);
            Assert.Equal(new[] { 401 }, listed.Select(t => t.TeamId));
            Assert.IsType<NotFoundResult>(await controller.Delete(402));
            Assert.IsType<BadRequestObjectResult>(await controller.Create(new CreateTeamDto { Name = "Sneaky", DepartmentId = 302 }));
            service.Verify(s => s.DeleteTeamAsync(402), Times.Never);
            service.Verify(s => s.AddTeamAsync(It.IsAny<CreateTeamDto>()), Times.Never);
        }

        [Fact]
        public async Task Goals_cannot_be_given_to_another_organizations_employee()
        {
            using var h = new TestHarness();
            Seed(h);
            var service = new Mock<IGoalService>();
            var controller = As(new GoalController(service.Object, Guard(h, OrgUser(1))), OrgUser(1));

            Assert.IsType<BadRequestObjectResult>(await controller.CreateGoal(new CreateGoalDto { OwnerId = 999999 }));
            service.Verify(s => s.CreateGoalAsync(It.IsAny<CreateGoalDto>()), Times.Never);
        }

        [Fact]
        public async Task Assessments_are_isolated_and_cannot_be_created_on_another_organizations_course()
        {
            using var h = new TestHarness();
            Seed(h);
            var service = new Mock<IAssessmentService>();
            service.Setup(s => s.GetAllAsync()).ReturnsAsync(new List<AssessmentDto> { new() { AssessmentId = 501 }, new() { AssessmentId = 502 } });
            var controller = As(new AssessmentController(service.Object, Mock.Of<IStudentAssessmentService>(), Guard(h, OrgUser(1))), OrgUser(1));

            var listed = Assert.IsAssignableFrom<IEnumerable<AssessmentDto>>(((OkObjectResult)await controller.GetAll()).Value);
            Assert.Equal(new[] { 501 }, listed.Select(a => a.AssessmentId));
            Assert.IsType<NotFoundObjectResult>(await controller.GetById(502));
            Assert.IsType<NotFoundObjectResult>(await controller.Delete(502));
            Assert.IsType<BadRequestObjectResult>(await controller.Create(new CreateAssessmentDto { CourseId = 20, BatchId = 200, Title = "x" }));
            Assert.IsType<BadRequestObjectResult>(await controller.Create(new CreateAssessmentDto { CourseId = 10, BatchId = 200, Title = "x" })); // own course, foreign batch
            service.Verify(s => s.DeleteAsync(502), Times.Never);
            service.Verify(s => s.CreateAsync(It.IsAny<CreateAssessmentDto>()), Times.Never);
        }

        [Fact]
        public async Task Skills_roles_and_competencies_are_private_to_each_organization()
        {
            using var h = new TestHarness();
            h.Db.Skills.AddRange(new Skill { SkillId = 1, Name = "A skill", OrganizationId = 1 }, new Skill { SkillId = 2, Name = "B skill", OrganizationId = 2 });
            h.Db.Roles.AddRange(new Role { RoleId = 1, RoleName = "A role", OrganizationId = 1 }, new Role { RoleId = 2, RoleName = "B role", OrganizationId = 2 });
            h.Db.Competencies.AddRange(new Competency { CompetencyId = 1, CompetencyName = "A comp", OrganizationId = 1 }, new Competency { CompetencyId = 2, CompetencyName = "B comp", OrganizationId = 2 });
            h.Db.RoleCompetencies.AddRange(new RoleCompetency { RoleCompetencyId = 1, RoleId = 1, CompetencyId = 1 }, new RoleCompetency { RoleCompetencyId = 2, RoleId = 2, CompetencyId = 2 });
            h.Db.SaveChanges();

            var guard = Guard(h, OrgUser(1));
            var db = h.FreshContext();
            var skills = new TalentSphereAPI.Repositories.SkillRepository(db, guard);
            Assert.Equal(new[] { 1 }, (await skills.GetAllAsync()).Select(x => x.SkillId));
            Assert.Null(await skills.GetByIdAsync(2));

            var roles = new TalentSphereAPI.Repositories.RoleRepository(db, guard);
            Assert.Equal(new[] { 1 }, (await roles.GetAllAsync()).Select(x => x.RoleId));
            Assert.Null(await roles.GetByIdAsync(2));

            var comps = new TalentSphereAPI.Repositories.CompetencyRepository(db, guard);
            Assert.Equal(new[] { 1 }, (await comps.GetAllAsync()).Select(x => x.CompetencyId));
            Assert.Equal(1, await comps.GetRoleCompetencyCountAsync());
            Assert.Empty(await comps.GetRoleCompetenciesAsync(2));

            var links = new TalentSphereAPI.Repositories.RoleCompetencyRepository(db, guard);
            Assert.Equal(new[] { 1 }, (await links.GetAllAsync()).Select(x => x.RoleCompetencyId));
            Assert.Null(await links.GetByIdAsync(2));

            // A new record takes the organization from the token, never from the request.
            var created = new Skill { Name = "New", OrganizationId = 2 };
            await skills.AddAsync(created);
            Assert.Equal(1, created.OrganizationId);

            // Linking to another organization's role or competency is refused.
            var linkService = new Mock<IRoleCompetencyService>();
            var controller = As(new RoleCompetencyController(linkService.Object, guard), OrgUser(1));
            Assert.IsType<BadRequestObjectResult>(await controller.Create(new TalentSphereAPI.DTOs.CreateRoleCompetencyDto { RoleId = 1, CompetencyId = 2 }));
            Assert.IsType<BadRequestObjectResult>(await controller.Update(1, new TalentSphereAPI.DTOs.UpdateRoleCompetencyDto { RoleId = 2, CompetencyId = 1 }));
            linkService.VerifyNoOtherCalls();

            // No organization in the token: nothing visible, nothing creatable.
            var none = new TalentSphereAPI.Repositories.SkillRepository(db, Guard(h, SuperAdmin()));
            Assert.Empty(await none.GetAllAsync());
            await Assert.ThrowsAsync<InvalidOperationException>(() => none.AddAsync(new Skill { Name = "x" }));
        }

        [Fact]
        public async Task Orders_and_payment_history_only_belong_to_the_signed_in_user()
        {
            var service = new Mock<IPaymentService>();
            service.Setup(s => s.GetOrderAsync(5)).ReturnsAsync(new Order { Id = 5, UserId = 42 });
            service.Setup(s => s.GetPaymentHistoryAsync(It.IsAny<int>())).ReturnsAsync(new List<Payment>());

            var owner = As(new PaymentController(service.Object), new ClaimsPrincipal(new ClaimsIdentity(new[]
                { new Claim(ClaimTypes.Role, "Student"), new Claim(ClaimTypes.NameIdentifier, "42") }, "test")));
            Assert.IsType<OkObjectResult>(await owner.GetOrder(5));

            var stranger = As(new PaymentController(service.Object), new ClaimsPrincipal(new ClaimsIdentity(new[]
                { new Claim(ClaimTypes.Role, "Student"), new Claim(ClaimTypes.NameIdentifier, "77") }, "test")));
            Assert.IsType<NotFoundResult>(await stranger.GetOrder(5));

            // History is always the caller's own, whatever the request says.
            await stranger.PaymentHistory();
            service.Verify(s => s.GetPaymentHistoryAsync(77), Times.Once);
            service.Verify(s => s.GetPaymentHistoryAsync(42), Times.Never);

            Assert.IsType<OkObjectResult>(await As(new PaymentController(service.Object), SuperAdmin()).GetOrder(5));
        }

        private static ClaimsPrincipal Student(int userId, int organizationId = 1) => new(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Role, "Student"), new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("OrganizationId", organizationId.ToString()),
        }, "test"));

        [Fact]
        public void Legacy_checkout_endpoints_are_not_anonymous()
        {
            foreach (var name in new[] { nameof(PaymentController.CreateOrder), nameof(PaymentController.VerifyPayment) })
            {
                var method = typeof(PaymentController).GetMethod(name)!;
                Assert.Empty(method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), true));
            }
            // Coupon validation stays public and read-only.
            Assert.NotEmpty(typeof(PaymentController).GetMethod(nameof(PaymentController.ValidateCoupon))!
                .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), true));
        }

        [Fact]
        public async Task Checkout_order_belongs_to_the_token_user_never_the_browser_supplied_id()
        {
            var service = new Mock<IPaymentService>();
            service.Setup(s => s.CreateOrderAsync(It.IsAny<TalentSphereAPI.DTOs.Payment.CreateOrderDto>()))
                .ReturnsAsync((TalentSphereAPI.DTOs.Payment.CreateOrderDto d) => new Order { Id = 1, UserId = d.UserId, FinalAmount = d.Amount });

            // Signed-in student: the order is created for the token's user.
            var own = new TalentSphereAPI.DTOs.Payment.CreateOrderDto { Amount = 100 };
            Assert.IsType<OkObjectResult>(await As(new PaymentController(service.Object), Student(42)).CreateOrder(own));
            Assert.Equal(42, own.UserId);

            // Another user's id in the body is refused.
            var forged = await As(new PaymentController(service.Object), Student(42)).CreateOrder(new() { UserId = 77, Amount = 100 });
            Assert.Equal(403, Assert.IsType<ObjectResult>(forged).StatusCode);

            // No user in the token (anonymous, organization admin) can't create orders.
            var anonymous = await As(new PaymentController(service.Object), new ClaimsPrincipal(new ClaimsIdentity())).CreateOrder(new() { UserId = 42, Amount = 100 });
            Assert.Equal(403, Assert.IsType<ObjectResult>(anonymous).StatusCode);
            var orgAdmin = await As(new PaymentController(service.Object), OrgUser(2)).CreateOrder(new() { UserId = 42, Amount = 100 });
            Assert.Equal(403, Assert.IsType<ObjectResult>(orgAdmin).StatusCode);

            service.Verify(s => s.CreateOrderAsync(It.Is<TalentSphereAPI.DTOs.Payment.CreateOrderDto>(d => d.UserId != 42)), Times.Never);
        }

        [Fact]
        public async Task Payment_verification_never_marks_an_order_paid_without_a_gateway_check()
        {
            var service = new Mock<IPaymentService>();
            service.Setup(s => s.GetOrderAsync(5)).ReturnsAsync(new Order { Id = 5, UserId = 42 });

            // Someone else's order (another student, another organization, or anonymous): not found.
            Assert.IsType<NotFoundObjectResult>(await As(new PaymentController(service.Object), Student(77, organizationId: 2))
                .VerifyPayment(new() { OrderId = 5, PaymentId = "pay_x" }));
            Assert.IsType<NotFoundObjectResult>(await As(new PaymentController(service.Object), new ClaimsPrincipal(new ClaimsIdentity()))
                .VerifyPayment(new() { OrderId = 5, PaymentId = "pay_x" }));

            // Own order: refused until a real gateway check exists.
            var own = await As(new PaymentController(service.Object), Student(42)).VerifyPayment(new() { OrderId = 5, PaymentId = "pay_x" });
            Assert.Equal(503, Assert.IsType<ObjectResult>(own).StatusCode);

            service.Verify(s => s.VerifyPaymentAsync(It.IsAny<TalentSphereAPI.DTOs.Payment.VerifyPaymentDto>()), Times.Never);
        }
    }
}
