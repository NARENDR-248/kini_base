using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs;
using TalentSphereAPI.DTOs.Department;
using TalentSphereAPI.DTOs.Organization;
using TalentSphereAPI.Helpers;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interfaces;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Super Admin Phase 2: institutes go through approval, suspension blocks
    /// everyone in the institute without deleting data, and one organization
    /// can never read or change another organization's records.
    /// Seeded: organization 1 "KINI" and organization 2 "Other", both Active.
    /// </summary>
    public class SuperAdminPhase2Tests
    {
        // ---------------- helpers ----------------

        private sealed class Clock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private static IConfiguration Config() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "unit-test-signing-key-that-is-long-enough-for-hs256-0123456789",
            ["Jwt:Issuer"] = "kini-tests",
            ["Jwt:Audience"] = "kini-tests",
            ["Jwt:DurationInMinutes"] = "60",
        }).Build();

        private static OrganizationAccessGuard Guard(TestHarness h)
        {
            var services = new ServiceCollection();
            services.AddScoped(_ => h.FreshContext());
            return new OrganizationAccessGuard(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), new MemoryCache(new MemoryCacheOptions()));
        }

        private static (OrganizationLifecycleService Service, List<(string To, string Subject, string Body)> Mail, OrganizationAccessGuard Guard, Clock Clock) Lifecycle(TestHarness h, Clock? clock = null)
        {
            clock ??= new Clock();
            var mail = new List<(string, string, string)>();
            var email = new Mock<IEmailService>();
            email.Setup(e => e.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .Callback<string, string, string>((to, subject, body) => mail.Add((to, subject, body)))
                .Returns(Task.CompletedTask);
            var db = h.FreshContext();
            var guard = Guard(h);
            var service = new OrganizationLifecycleService(db, email.Object, new PlatformAuditLogger(db, new HttpContextAccessor()), guard,
                Microsoft.Extensions.Options.Options.Create(new PublicEnrollmentOptions { FrontendBaseUrl = "https://app.test" }),
                NullLogger<OrganizationLifecycleService>.Instance, clock);
            return (service, mail, guard, clock);
        }

        private static OrganizationApplicationDto Application(string email = "owner@newinstitute.test") => new()
        {
            OrganizationName = "Java Masters Academy",
            OwnerName = "Asha Rao",
            Email = email,
            Phone = "98765 43210",
            City = "Hyderabad",
            Website = "https://javamasters.test",
        };

        private static string TokenFrom(string body)
        {
            var marker = "activate-institute?token=";
            var start = body.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
            var end = body.IndexOf('"', start);
            return Uri.UnescapeDataString(body[start..end]);
        }

        private static async Task<Organization> Org(TestHarness h, int id) =>
            await h.FreshContext().Organizations.AsNoTracking().SingleAsync(o => o.OrganizationId == id);

        private static ClaimsPrincipal Principal(string role, int nameId, int? organizationId)
        {
            var claims = new List<Claim> { new(ClaimTypes.Role, role), new(ClaimTypes.NameIdentifier, nameId.ToString()) };
            if (organizationId.HasValue) claims.Add(new Claim("OrganizationId", organizationId.Value.ToString()));
            return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        }

        private static T As<T>(T controller, ClaimsPrincipal user) where T : ControllerBase
        {
            controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } };
            return controller;
        }

        // ---------------- Data never leaks secrets ----------------

        [Fact]
        public void Organization_responses_never_include_password_or_token_hashes()
        {
            var names = typeof(OrganizationProfileDto).GetProperties().Select(p => p.Name).ToList();
            Assert.DoesNotContain(names, n => n.Contains("Password", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(names, n => n.Contains("Token", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(names, n => n.Contains("GoogleSubject", StringComparison.OrdinalIgnoreCase));
        }

        // ---------------- Registration and approval ----------------

        [Fact]
        public async Task A_public_application_waits_for_approval_and_has_no_password()
        {
            using var h = new TestHarness();
            var (service, mail, _, _) = Lifecycle(h);

            var created = await service.ApplyAsync(Application());

            var org = await Org(h, created.OrganizationId);
            Assert.Equal(OrganizationStatus.PendingApproval, org.Status);
            Assert.Equal("", org.PasswordHash);
            Assert.Equal("9876543210", org.Phone);
            Assert.Single(mail);
            Assert.Contains("review", mail[0].Body);
        }

        [Fact]
        public async Task Approval_activates_and_emails_a_single_use_link_that_sets_the_password()
        {
            using var h = new TestHarness();
            var (service, mail, _, _) = Lifecycle(h);
            var created = await service.ApplyAsync(Application());

            await service.ApproveAsync(created.OrganizationId, superAdminId: 1);
            var org = await Org(h, created.OrganizationId);
            Assert.Equal(OrganizationStatus.Active, org.Status);
            var token = TokenFrom(mail.Last().Body);
            Assert.NotEqual(token, org.ActivationTokenHash);          // only the hash is stored
            Assert.Equal(SecureTokenHelper.Hash(token), org.ActivationTokenHash);

            var (activation, _, _, _) = Lifecycle(h);
            Assert.Equal("Java Masters Academy", (await activation.InspectActivationAsync(token)).OrganizationName);
            await activation.CompleteActivationAsync(new OrganizationActivationCompleteDto { Token = token, Password = "Strong1Pass", ConfirmPassword = "Strong1Pass" });

            org = await Org(h, created.OrganizationId);
            Assert.True(BCrypt.Net.BCrypt.Verify("Strong1Pass", org.PasswordHash));
            Assert.Null(org.ActivationTokenHash);

            var (again, _, _, _) = Lifecycle(h);
            var reuse = await Assert.ThrowsAsync<OrganizationLifecycleException>(() => again.InspectActivationAsync(token));
            Assert.Equal("INVALID_LINK", reuse.Code);
        }

        [Fact]
        public async Task Activation_links_expire()
        {
            using var h = new TestHarness();
            var clock = new Clock();
            var (service, mail, _, _) = Lifecycle(h, clock);
            var created = await service.CreateAsync(Application(), superAdminId: 1);
            var token = TokenFrom(mail.Single().Body);

            clock.Now = clock.Now.Add(OrganizationLifecycleService.ActivationLinkLifetime).AddMinutes(1);
            var (later, _, _, _) = Lifecycle(h, clock);
            Assert.Equal("INVALID_LINK", (await Assert.ThrowsAsync<OrganizationLifecycleException>(() => later.InspectActivationAsync(token))).Code);
        }

        [Fact]
        public async Task Duplicate_email_and_bad_details_are_refused()
        {
            using var h = new TestHarness();
            var (service, _, _, _) = Lifecycle(h);

            var duplicate = await Assert.ThrowsAsync<OrganizationLifecycleException>(() => service.ApplyAsync(Application("org@test")));
            Assert.Equal(409, duplicate.StatusCode);

            var bad = await Assert.ThrowsAsync<OrganizationLifecycleException>(() => service.ApplyAsync(new OrganizationApplicationDto { OrganizationName = "X", Email = "nope", Phone = "12" }));
            Assert.Equal(400, bad.StatusCode);
            Assert.True(bad.Errors!.ContainsKey("email"));
            Assert.True(bad.Errors.ContainsKey("phone"));
        }

        [Fact]
        public async Task Only_allowed_status_changes_happen_and_reasons_are_required()
        {
            using var h = new TestHarness();
            var (service, _, _, _) = Lifecycle(h);

            // Organization 1 is Active: it can't be rejected, and suspending needs a real reason.
            Assert.Equal(409, (await Assert.ThrowsAsync<OrganizationLifecycleException>(() => service.RejectAsync(1, "Not eligible here", 1))).StatusCode);
            Assert.Equal(400, (await Assert.ThrowsAsync<OrganizationLifecycleException>(() => service.SuspendAsync(1, "no", 1))).StatusCode);
            Assert.Equal(409, (await Assert.ThrowsAsync<OrganizationLifecycleException>(() => service.ReactivateAsync(1, 1))).StatusCode);

            await service.SuspendAsync(1, "Subscription payment overdue", 1);
            var org = await Org(h, 1);
            Assert.Equal(OrganizationStatus.Suspended, org.Status);
            Assert.Equal("Subscription payment overdue", org.StatusReason);

            var (again, _, _, _) = Lifecycle(h);
            await again.ReactivateAsync(1, 1);
            Assert.Equal(OrganizationStatus.Active, (await Org(h, 1)).Status);

            var actions = await h.FreshContext().PlatformAuditLogs.AsNoTracking().Select(l => l.Action).ToListAsync();
            Assert.Contains("Organization.Suspended", actions);
            Assert.Contains("Organization.Reactivated", actions);
        }

        [Fact]
        public async Task Suspension_keeps_all_data()
        {
            using var h = new TestHarness();
            var before = await h.FreshContext().Courses.CountAsync(c => c.OrganizationId == 1);
            var (service, _, _, _) = Lifecycle(h);

            await service.SuspendAsync(1, "Subscription payment overdue", 1);

            Assert.Equal(before, await h.FreshContext().Courses.CountAsync(c => c.OrganizationId == 1));
            Assert.True(before > 0);
        }

        // ---------------- Enforcement ----------------

        [Fact]
        public async Task A_suspended_institute_is_blocked_at_once_after_the_status_change()
        {
            using var h = new TestHarness();
            var (service, _, guard, _) = Lifecycle(h);

            await guard.EnsureActiveAsync(1);                    // caches "Active"
            await service.SuspendAsync(1, "Subscription payment overdue", 1); // invalidates the cache

            var ex = await Assert.ThrowsAsync<OrganizationAccessException>(() => guard.EnsureActiveAsync(1));
            Assert.Equal(OrganizationStatus.Suspended, ex.Status);
            await guard.EnsureActiveAsync(null);                 // accounts without an organization are unaffected
        }

        [Fact]
        public async Task Organization_admins_of_pending_or_suspended_institutes_cannot_sign_in()
        {
            using var h = new TestHarness();
            var db = h.FreshContext();
            var org = await db.Organizations.SingleAsync(o => o.OrganizationId == 2);
            org.PasswordHash = BCrypt.Net.BCrypt.HashPassword("Pass1234");
            org.Status = OrganizationStatus.Suspended;
            await db.SaveChangesAsync();

            var service = new OrganizationService(new OrganizationRepository(h.FreshContext()), new JwtService(Config()), Config());
            var ex = await Assert.ThrowsAsync<OrganizationAccessException>(() => service.LoginAsync(new LoginOrganizationDto { Email = "o2@test", Password = "Pass1234" }));
            Assert.Contains("suspended", ex.Message);

            // An approved owner who never set a password gets the normal "invalid" answer, never a crash.
            await service.RegisterOrganizationAsync(new CreateOrganizationDto
            {
                OrganizationName = "Pending One", Email = "pending@test", Password = "Pass1234", ConfirmPassword = "Pass1234"
            });
            Assert.Equal(OrganizationStatus.PendingApproval, (await h.FreshContext().Organizations.SingleAsync(o => o.Email == "pending@test")).Status);
            await Assert.ThrowsAsync<OrganizationAccessException>(() => service.LoginAsync(new LoginOrganizationDto { Email = "pending@test", Password = "Pass1234" }));
        }

        [Fact]
        public async Task Organizations_created_by_the_Super_Admin_through_the_old_endpoint_are_active()
        {
            using var h = new TestHarness();
            var service = new OrganizationService(new OrganizationRepository(h.FreshContext()), new JwtService(Config()), Config());

            await service.RegisterOrganizationAsync(new CreateOrganizationDto
            {
                OrganizationName = "Direct", Email = "direct@test", Password = "Pass1234", ConfirmPassword = "Pass1234"
            }, createdBySuperAdmin: true);

            Assert.Equal(OrganizationStatus.Active, (await h.FreshContext().Organizations.SingleAsync(o => o.Email == "direct@test")).Status);
        }

        // ---------------- Tenant isolation ----------------

        [Fact]
        public async Task An_organization_admin_reads_and_edits_only_its_own_organization()
        {
            using var h = new TestHarness();
            var service = new OrganizationService(new OrganizationRepository(h.FreshContext()), new JwtService(Config()), Config());
            var controller = As(new OrganizationController(service), Principal("OrganizationAdmin", 1, 1));

            Assert.IsType<OkObjectResult>(await controller.GetById(1));
            Assert.IsType<NotFoundObjectResult>(await controller.GetById(2));
            Assert.IsType<NotFoundObjectResult>(await controller.Update(2, new UpdateOrganizationDto { OrganizationName = "Hacked", Email = "x@test" }));
            Assert.Equal("Other", (await Org(h, 2)).OrganizationName);

            var ok = (OkObjectResult)await controller.GetById(1);
            Assert.IsType<OrganizationProfileDto>(ok.Value);
        }

        [Fact]
        public async Task User_endpoints_are_scoped_to_the_caller()
        {
            var users = new List<ProfileResponseDto>
            {
                new() { UserId = 5, OrganizationId = 1, Email = "a@1" },
                new() { UserId = 6, OrganizationId = 2, Email = "b@2" },
            };
            var auth = new Mock<IAuthService>();
            auth.Setup(a => a.GetAllUsersAsync()).ReturnsAsync(users);
            auth.Setup(a => a.GetProfileAsync(It.IsAny<int>())).ReturnsAsync((int id) => users.FirstOrDefault(u => u.UserId == id));
            auth.Setup(a => a.ChangePasswordAsync(It.IsAny<int>(), It.IsAny<ChangePasswordDto>())).ReturnsAsync(new ApiResponseDto { Success = true });

            // Organization 1's admin sees only organization 1's users, and can't open organization 2's.
            var orgAdmin = As(new AuthController(auth.Object), Principal("OrganizationAdmin", 1, 1));
            var listed = Assert.IsAssignableFrom<IEnumerable<ProfileResponseDto>>(((OkObjectResult)await orgAdmin.GetAllUsers()).Value);
            Assert.Equal(new[] { 5 }, listed.Select(u => u.UserId));
            Assert.IsType<NotFoundObjectResult>(await orgAdmin.GetProfile(6));
            Assert.IsType<OkObjectResult>(await orgAdmin.GetProfile(5));

            // A user can read their own profile and change only their own password.
            var student = As(new AuthController(auth.Object), Principal("Student", 5, 1));
            Assert.IsType<OkObjectResult>(await student.GetProfile(5));
            Assert.IsType<NotFoundObjectResult>(await student.GetProfile(6));
            Assert.IsType<ForbidResult>(await student.ChangePassword(6, new ChangePasswordDto()));
            Assert.IsType<OkObjectResult>(await student.ChangePassword(5, new ChangePasswordDto()));
        }

        [Fact]
        public async Task Departments_use_the_organization_from_the_token_never_the_request()
        {
            var service = new Mock<IDepartmentService>();
            CreateDepartmentDto? saved = null;
            service.Setup(s => s.AddDepartmentAsync(It.IsAny<CreateDepartmentDto>()))
                .Callback<CreateDepartmentDto>(d => saved = d).ReturnsAsync("Department Created Successfully");
            service.Setup(s => s.GetDepartmentsAsync(1)).ReturnsAsync(new List<DepartmentResponseDto> { new() { DepartmentId = 7 } });
            service.Setup(s => s.GetDepartmentsAsync(2)).ReturnsAsync(new List<DepartmentResponseDto> { new() { DepartmentId = 9 } });
            service.Setup(s => s.GetDepartmentByIdAsync(It.IsAny<int>())).ReturnsAsync(new DepartmentResponseDto());

            var controller = As(new DepartmentController(service.Object), Principal("OrganizationAdmin", 1, 1));

            await controller.AddDepartment(new CreateDepartmentDto { OrganizationId = 2 });
            Assert.Equal(1, saved!.OrganizationId);

            Assert.IsType<OkObjectResult>(await controller.GetDepartmentById(7));
            Assert.IsType<NotFoundObjectResult>(await controller.GetDepartmentById(9));
            Assert.IsType<NotFoundObjectResult>(await controller.DeleteDepartment(9));
            service.Verify(s => s.DeleteDepartmentAsync(9), Times.Never);
        }
    }
}
