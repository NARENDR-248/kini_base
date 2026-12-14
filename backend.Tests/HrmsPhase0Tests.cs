using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.Controllers.v1;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs;
using TalentSphereAPI.DTOs.Employee;
using TalentSphereAPI.DTOs.EmployeeAttendance;
using TalentSphereAPI.DTOs.EmployeeProfile;
using TalentSphereAPI.DTOs.Mentor;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Helpers;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Repositories.Interfaces;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services.Staff;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// HRMS Phase 0. Runs on the EF Core InMemory provider, which enforces neither transactions nor unique
    /// indexes. Tests that depend on those are marked "SIMULATED" in their names: they check the code path
    /// (exception handling, nothing sent after a failure), not the MySQL behaviour itself.
    /// </summary>
    public class HrmsPhase0Tests
    {
        private const int Org = 1;

        // ------------------------------------------------------------------ helpers

        private static ClaimsPrincipal Principal(int userId, string role, int org = Org) =>
            new(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, role),
                new Claim("OrganizationId", org.ToString()),
            }, "Test"));

        private static IHttpContextAccessor Http(ClaimsPrincipal user) =>
            new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } };

        private static ITenantContext Tenant(int org = Org) =>
            Mock.Of<ITenantContext>(t => t.OrganizationId == org);

        /// <summary>A linked Users -> Employees (-> Mentors) chain, as the common creation path writes it.</summary>
        private static (User User, Employee Employee, Mentor? Mentor) Staff(
            ApplicationDbContext db, int userId, UserRole role, string status = StaffStatus.Active, int org = Org)
        {
            var user = new User
            {
                UserId = userId, OrganizationId = org, FirstName = "S" + userId, LastName = "T",
                Email = $"staff{userId}@test", Phone = $"90000{userId:00000}", Role = role,
                PasswordHash = PasswordHelper.HashPassword("Secret#123"), CreatedDate = DateTime.UtcNow,
            };
            var employee = new Employee
            {
                EmployeeId = userId + 1000, OrganizationId = org, UserId = userId, FirstName = user.FirstName,
                LastName = "T", Email = user.Email!, Phone = user.Phone!, Role = role.ToString(), Status = status,
            };
            db.Users.Add(user);
            db.Employees.Add(employee);
            Mentor? mentor = null;
            if (role == UserRole.Mentor)
            {
                mentor = new Mentor
                {
                    MentorId = userId + 5000, OrganizationId = org, EmployeeId = employee.EmployeeId,
                    FirstName = user.FirstName, LastName = "T", Email = user.Email!, Phone = user.Phone!,
                    Status = StaffStatus.MentorFlag(status), CreatedDate = DateTime.UtcNow,
                };
                db.Mentors.Add(mentor);
            }
            db.SaveChanges();
            db.ChangeTracker.Clear();
            return (user, employee, mentor);
        }

        private static IAuthorizationService RealAuthorization(Func<ApplicationDbContext> db)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAuthorization();
            services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
            services.AddScoped(_ => db());
            services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
            return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<IAuthorizationService>();
        }

        private static void GrantEmployee(ApplicationDbContext db, int employeeId, string module,
            bool view = false, bool add = false, bool edit = false, bool delete = false)
        {
            var permission = db.Permissions.FirstOrDefault(p => p.Module == module);
            if (permission == null)
            {
                permission = new Permission { Module = module, IsActive = true };
                db.Permissions.Add(permission);
                db.SaveChanges();
            }
            db.EmployeePermissions.Add(new EmployeePermission
            {
                EmployeeId = employeeId, PermissionId = permission.PermissionId,
                CanView = view, CanAdd = add, CanEdit = edit, CanDelete = delete, CanAccess = true,
            });
            db.SaveChanges();
            db.ChangeTracker.Clear();
        }

        private static (EmployeeService Service, Mock<IEmailService> Email, Mock<INotificationService> Notify)
            EmployeeSvc(ApplicationDbContext db, IAuthRepository? auth = null, IStaffAccessGuard? guard = null)
        {
            var email = new Mock<IEmailService>();
            var notify = new Mock<INotificationService>();
            var service = new EmployeeService(
                new EmployeeRepository(db, Tenant()), email.Object, notify.Object, Mock.Of<IJwtService>(),
                auth ?? new AuthRepository(db), new ConfigurationBuilder().Build(), db, guard);
            return (service, email, notify);
        }

        private static MentorController MentorApi(TestHarness h, ClaimsPrincipal user, out ApplicationDbContext db,
            IAuthorizationService? authorization = null)
        {
            db = h.FreshContext();
            var context = db;
            var (employees, _, _) = EmployeeSvc(context);
            var service = new MentorService(new MentorRepository(context, Tenant()), new AuthRepository(context),
                Mock.Of<IEmailService>(), Tenant(), Mock.Of<INotificationService>(), employees);
            return new MentorController(service, authorization ?? RealAuthorization(h.FreshContext))
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } },
            };
        }

        private static AuthService Auth(ApplicationDbContext db) =>
            new(new AuthRepository(db), Mock.Of<IJwtService>(), Mock.Of<IEmailService>(), Mock.Of<ISmsService>(),
                db: db);

        // ================================================================== B1 HR self-service attendance

        [Theory]
        [InlineData("CheckIn")]
        [InlineData("CheckOut")]
        [InlineData("GetMyAttendance")]
        [InlineData("GetMyReport")]
        [InlineData("RequestCorrection")]
        public void SelfServiceAttendance_AllowsHrAndMentor_NotStudents(string action)
        {
            var method = typeof(EmployeeAttendanceController).GetMethod(action)!;
            var roles = method.GetCustomAttributes(typeof(AuthorizeAttribute), true)
                .Cast<AuthorizeAttribute>().Single().Roles!.Split(',');
            Assert.Contains("HR", roles);
            Assert.Contains("Mentor", roles);
            Assert.DoesNotContain("Student", roles);
            Assert.DoesNotContain("OrganizationAdmin", roles);
        }

        [Fact]
        public async Task HrCheckIn_UsesTokenIdentity_AndRecordsPresent()
        {
            using var h = new TestHarness();
            var hr = Staff(h.Db, 11, UserRole.HR);
            var db = h.FreshContext();
            var service = new EmployeeAttendanceService(new EmployeeAttendanceRepository(db),
                new EmployeeIdentityService(Http(Principal(11, "HR")), db), Tenant(), new DateTimeService(),
                Mock.Of<INotificationService>());

            var result = await service.CheckInAsync(new CheckInDto());

            Assert.Equal(hr.Employee.EmployeeId, result.EmployeeId);
            var row = await h.FreshContext().EmployeeAttendances.SingleAsync();
            Assert.Equal(AttendanceDayStatus.Present, row.Status);
            Assert.Equal(Org, row.OrganizationId);
        }

        // ================================================================== B2 mentor API

        [Fact]
        public void MentorApi_RequiresAuthentication_AndPermissionsOnWrites()
        {
            Assert.NotEmpty(typeof(MentorController).GetCustomAttributes(typeof(AuthorizeAttribute), true));
            Assert.Equal("Permission:Employees:add", PolicyOf(nameof(MentorController.Create)));
            Assert.Equal("Permission:Employees:edit", PolicyOf(nameof(MentorController.Update)));
            Assert.Equal("Permission:Employees:delete", PolicyOf(nameof(MentorController.Delete)));

            static string PolicyOf(string action) => typeof(MentorController).GetMethod(action)!
                .GetCustomAttributes(typeof(HasPermissionAttribute), true).Cast<HasPermissionAttribute>().Single().Policy!;
        }

        [Fact]
        public async Task MentorApi_StudentIsForbidden()
        {
            using var h = new TestHarness();
            Staff(h.Db, 21, UserRole.Mentor);
            h.Db.Users.Add(new User { UserId = 30, OrganizationId = Org, Role = UserRole.Student, Email = "s@test", FirstName = "S" });
            h.Db.SaveChanges();

            var api = MentorApi(h, Principal(30, "Student"), out _);

            Assert.IsType<ForbidResult>(await api.GetAll(new MentorQueryParameters()));
            Assert.IsType<ForbidResult>(await api.GetById(5021));
        }

        [Fact]
        public async Task MentorApi_OrganizationAdminSeesAll()
        {
            using var h = new TestHarness();
            Staff(h.Db, 21, UserRole.Mentor);
            Staff(h.Db, 22, UserRole.Mentor);
            h.Db.Users.Add(new User { UserId = 40, OrganizationId = Org, Role = UserRole.Organization, Email = "a@test", FirstName = "A" });
            h.Db.SaveChanges();

            var api = MentorApi(h, Principal(40, "OrganizationAdmin"), out _);
            var ok = Assert.IsType<OkObjectResult>(await api.GetAll(new MentorQueryParameters()));

            Assert.Equal(2, (int)ok.Value!.GetType().GetProperty("TotalCount")!.GetValue(ok.Value)!);
        }

        [Fact]
        public async Task MentorApi_HrNeedsAnExplicitGrant_NoBlanketAccess()
        {
            using var h = new TestHarness();
            Staff(h.Db, 21, UserRole.Mentor);
            var hr = Staff(h.Db, 12, UserRole.HR);
            var other = Staff(h.Db, 13, UserRole.HR);
            GrantEmployee(h.Db, hr.Employee.EmployeeId, "Employees", view: true);

            var granted = MentorApi(h, Principal(12, "HR"), out _);
            Assert.IsType<OkObjectResult>(await granted.GetAll(new MentorQueryParameters()));

            var notGranted = MentorApi(h, Principal(other.User.UserId, "HR"), out _);
            Assert.IsType<ForbidResult>(await notGranted.GetAll(new MentorQueryParameters()));
        }

        [Fact]
        public async Task MentorApi_MentorSeesOnlyOwnRecord_EvenWhenSearchingOthers()
        {
            using var h = new TestHarness();
            var me = Staff(h.Db, 21, UserRole.Mentor);
            var colleague = Staff(h.Db, 22, UserRole.Mentor);

            var api = MentorApi(h, Principal(21, "Mentor"), out _);
            var ok = Assert.IsType<OkObjectResult>(await api.GetAll(new MentorQueryParameters { Search = me.User.Email }));
            var data = (IEnumerable<MentorListDto>)ok.Value!.GetType().GetProperty("Data")!.GetValue(ok.Value)!;
            Assert.Equal(me.Mentor!.MentorId, Assert.Single(data).MentorId);

            var none = Assert.IsType<OkObjectResult>(await api.GetAll(new MentorQueryParameters { Search = colleague.User.Email }));
            Assert.Empty((IEnumerable<MentorListDto>)none.Value!.GetType().GetProperty("Data")!.GetValue(none.Value)!);

            Assert.IsType<OkObjectResult>(await api.GetById(me.Mentor.MentorId));
            Assert.IsType<ForbidResult>(await api.GetById(colleague.Mentor!.MentorId));
        }

        // ================================================================== B3 / B13 creation and identity

        [Fact]
        public async Task CreateMentor_WritesLinkedUserEmployeeAndMentor()
        {
            using var h = new TestHarness();
            h.Db.Users.Add(new User { UserId = 40, OrganizationId = Org, Role = UserRole.Organization, Email = "a@test", FirstName = "A" });
            h.Db.SaveChanges();
            var api = MentorApi(h, Principal(40, "OrganizationAdmin"), out _);

            var result = await api.Create(new CreateMentorDto
            {
                FirstName = "New", LastName = "Mentor", Email = "new.mentor@test", Phone = "9876543210", Status = true,
            });

            Assert.IsType<OkObjectResult>(result);
            var db = h.FreshContext();
            var user = await db.Users.SingleAsync(u => u.Email == "new.mentor@test");
            var employee = await db.Employees.SingleAsync(e => e.Email == "new.mentor@test");
            var mentor = await db.Mentors.SingleAsync(m => m.Email == "new.mentor@test");
            Assert.Equal(UserRole.Mentor, user.Role);
            Assert.Equal(user.UserId, employee.UserId);
            Assert.Equal(employee.EmployeeId, mentor.EmployeeId);
            Assert.Equal(StaffStatus.Active, employee.Status);
            Assert.True(mentor.Status);
        }

        [Fact]
        public async Task CreateMentor_DuplicateEmail_CreatesNothing()
        {
            using var h = new TestHarness();
            var existing = Staff(h.Db, 21, UserRole.Mentor);
            var api = MentorApi(h, Principal(40, "OrganizationAdmin"), out _);

            var result = await api.Create(new CreateMentorDto { FirstName = "X", LastName = "Y", Email = existing.User.Email!, Phone = "1" });

            Assert.IsType<BadRequestObjectResult>(result);
            var db = h.FreshContext();
            Assert.Equal(1, await db.Employees.CountAsync());
            Assert.Equal(1, await db.Mentors.CountAsync());
        }

        [Fact]
        public async Task EmployeeCreation_FailureAfterEmployeeInsert_SendsNoEmailOrNotification_SIMULATED()
        {
            // SIMULATED: InMemory ignores transactions, so this checks the failure path (error surfaces, no
            // welcome email, no notification). The rollback of the Employees/Mentors rows itself is done by
            // the MySQL transaction and needs verification against a relational database.
            using var h = new TestHarness();
            var db = h.FreshContext();
            var auth = new Mock<IAuthRepository>();
            auth.Setup(a => a.GetByIdentifierAsync(It.IsAny<string>())).ReturnsAsync((User?)null);
            auth.Setup(a => a.CreateUserAsync(It.IsAny<User>())).ThrowsAsync(new DbUpdateException("simulated failure"));
            var (service, email, notify) = EmployeeSvc(db, auth.Object);

            await Assert.ThrowsAsync<DbUpdateException>(() => service.CreateAsync(new CreateEmployeeDto
            {
                FirstName = "Roll", LastName = "Back", Email = "rollback@test", Phone = "1", Role = "Mentor",
            }));

            email.VerifyNoOtherCalls();
            notify.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task UpdateMentor_EmailChange_SyncsEmployeeAndLogin_ById()
        {
            using var h = new TestHarness();
            var me = Staff(h.Db, 21, UserRole.Mentor);
            var api = MentorApi(h, Principal(40, "OrganizationAdmin"), out _);

            var result = await api.Update(me.Mentor!.MentorId, new UpdateMentorDto
            {
                FirstName = "Renamed", LastName = "T", Email = "changed@test", Phone = "111", Status = true,
            });

            Assert.IsType<OkObjectResult>(result);
            var db = h.FreshContext();
            Assert.Equal("changed@test", (await db.Users.SingleAsync(u => u.UserId == 21)).Email);
            Assert.Equal("changed@test", (await db.Employees.SingleAsync(e => e.UserId == 21)).Email);
            Assert.Equal("Renamed", (await db.Users.SingleAsync(u => u.UserId == 21)).FirstName);
            Assert.Equal(me.Mentor.MentorId, (await db.Mentors.SingleAsync()).MentorId); // same mentor kept
        }

        [Fact]
        public async Task UpdateMentor_EmailTakenByAnotherLogin_IsRejected()
        {
            using var h = new TestHarness();
            var me = Staff(h.Db, 21, UserRole.Mentor);
            var other = Staff(h.Db, 12, UserRole.HR);
            var api = MentorApi(h, Principal(40, "OrganizationAdmin"), out _);

            var result = await api.Update(me.Mentor!.MentorId, new UpdateMentorDto
            {
                FirstName = "A", LastName = "B", Email = other.User.Email!, Phone = "1", Status = true,
            });

            Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal(me.User.Email, (await h.FreshContext().Users.SingleAsync(u => u.UserId == 21)).Email);
        }

        // ================================================================== B4 status, login, tokens

        [Theory]
        [InlineData("Active", "ACTIVE", false)]
        [InlineData("on leave", "ON_LEAVE", false)]
        [InlineData("Inactive", "INACTIVE", true)]
        [InlineData("Resigned", "RESIGNED", true)]
        public void StaffStatus_NormalizesLegacySpellings(string input, string expected, bool blocked)
        {
            Assert.Equal(expected, StaffStatus.Normalize(input));
            Assert.Equal(blocked, StaffStatus.IsBlocked(input));
        }

        [Fact]
        public async Task ResignedEmployee_CannotSignIn_OnLeaveCan()
        {
            using var h = new TestHarness();
            Staff(h.Db, 21, UserRole.Mentor, StaffStatus.Resigned);
            Staff(h.Db, 22, UserRole.HR, StaffStatus.OnLeave);

            var resigned = await Auth(h.FreshContext()).LoginAsync(new LoginDto { Identifier = "staff21@test", Password = "Secret#123" });
            var onLeave = await Auth(h.FreshContext()).LoginAsync(new LoginDto { Identifier = "staff22@test", Password = "Secret#123" });

            Assert.False(resigned.Success);
            Assert.Equal(StaffStatus.BlockedMessage, resigned.Message);
            Assert.True(onLeave.Success);
        }

        [Fact]
        public async Task ResignedEmployee_ExistingTokenStops_OnNextRequestAfterStatusChange()
        {
            using var h = new TestHarness();
            var hr = Staff(h.Db, 12, UserRole.HR);
            var target = Staff(h.Db, 21, UserRole.Mentor);
            var services = new ServiceCollection();
            services.AddScoped(_ => h.FreshContext());
            var guard = new StaffAccessGuard(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
                new MemoryCache(new MemoryCacheOptions()));

            Assert.False(await guard.IsBlockedAsync(21)); // answer now cached for up to 60 s

            var db = h.FreshContext();
            var hrService = new HrEmployeeService(db, Tenant(), EmployeeSvc(db).Service, Mock.Of<INotificationService>(), guard);
            await hrService.ChangeStatusAsync(target.Employee.EmployeeId, "RESIGNED");

            // The status change invalidated the cache: the next request with the old token is refused.
            Assert.True(await guard.IsBlockedAsync(21));
            Assert.False((await h.FreshContext().Mentors.SingleAsync()).Status); // mentor flag follows, row kept
            Assert.Equal(target.Mentor!.MentorId, (await h.FreshContext().Mentors.SingleAsync()).MentorId);
            Assert.False(await guard.IsBlockedAsync(hr.User.UserId));
        }

        [Fact]
        public async Task StaffGuard_OnLeaveIsNotBlocked_DeletedLoginIs()
        {
            using var h = new TestHarness();
            Staff(h.Db, 21, UserRole.Mentor, StaffStatus.OnLeave);
            Staff(h.Db, 22, UserRole.HR);
            var u = h.Db.Users.Single(x => x.UserId == 22);
            u.IsDeleted = true;
            h.Db.SaveChanges();

            Assert.False(await StaffAccessGuard.IsBlockedAsync(h.FreshContext(), 21));
            Assert.True(await StaffAccessGuard.IsBlockedAsync(h.FreshContext(), 22));
        }

        [Fact]
        public async Task ResignedEmployee_CannotCheckIn()
        {
            using var h = new TestHarness();
            Staff(h.Db, 21, UserRole.Mentor, StaffStatus.Resigned);
            var db = h.FreshContext();
            var service = new EmployeeAttendanceService(new EmployeeAttendanceRepository(db),
                new EmployeeIdentityService(Http(Principal(21, "Mentor")), db), Tenant(), new DateTimeService(),
                Mock.Of<INotificationService>());

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CheckInAsync(new CheckInDto()));
            Assert.Empty(h.FreshContext().EmployeeAttendances);
        }

        [Fact]
        public void EmployeeRoleTokens_AreCheckedByTheGuard_OthersAreNot()
        {
            Assert.True(StaffAccessGuard.IsEmployeeRole("HR"));
            Assert.True(StaffAccessGuard.IsEmployeeRole("Mentor"));
            Assert.False(StaffAccessGuard.IsEmployeeRole("Student"));
            Assert.False(StaffAccessGuard.IsEmployeeRole("OrganizationAdmin"));
        }

        // ================================================================== B10 - B12 attendance

        [Fact]
        public async Task DuplicateCheckIn_InsertRace_ReturnsFriendlyError_SIMULATED()
        {
            // SIMULATED: InMemory has no unique index, so the second concurrent insert is simulated by a
            // repository that throws DbUpdateException (what MySQL's unique index produces).
            using var h = new TestHarness();
            Staff(h.Db, 21, UserRole.Mentor);
            var db = h.FreshContext();
            var repo = new Mock<IEmployeeAttendanceRepository>();
            repo.Setup(r => r.GetByEmployeeAndDateAsync(It.IsAny<int>(), It.IsAny<DateOnly>(), It.IsAny<int>()))
                .ReturnsAsync((EmployeeAttendance?)null);
            repo.Setup(r => r.AddAsync(It.IsAny<EmployeeAttendance>())).ThrowsAsync(new DbUpdateException("duplicate key"));
            var service = new EmployeeAttendanceService(repo.Object,
                new EmployeeIdentityService(Http(Principal(21, "Mentor")), db), Tenant(), new DateTimeService(),
                Mock.Of<INotificationService>());

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CheckInAsync(new CheckInDto()));
            Assert.Equal("Employee has already checked in today.", ex.Message);
        }

        [Fact]
        public async Task SecondCheckIn_SameDay_IsRefused()
        {
            using var h = new TestHarness();
            Staff(h.Db, 21, UserRole.Mentor);
            EmployeeAttendanceService Svc()
            {
                var db = h.FreshContext();
                return new EmployeeAttendanceService(new EmployeeAttendanceRepository(db),
                    new EmployeeIdentityService(Http(Principal(21, "Mentor")), db), Tenant(), new DateTimeService(),
                    Mock.Of<INotificationService>());
            }

            await Svc().CheckInAsync(new CheckInDto());
            await Assert.ThrowsAsync<InvalidOperationException>(() => Svc().CheckInAsync(new CheckInDto()));
            Assert.Single(h.FreshContext().EmployeeAttendances);
        }

        [Fact]
        public void AttendanceReport_CountsEachStatusSeparately()
        {
            var d = new DateTime(2026, 12, 1, 9, 0, 0);
            AttendanceResponseDto Row(string status, bool inn, bool outt, decimal hours = 0) => new()
            {
                EmployeeId = 1, EmployeeName = "A", Status = status, WorkingHours = hours,
                CheckIn = inn ? d : null, CheckOut = outt ? d.AddHours(8) : null,
            };

            var report = EmployeeAttendanceService.BuildReport(new[]
            {
                Row("PRESENT", true, true, 8),
                Row("Pending", true, true, 6),      // legacy self check-in, completed
                Row("LateCheckout", true, true, 10), // left late: still present, not "late"
                Row("LATE", true, true, 7),
                Row("ABSENT", false, false),
                Row("ON_LEAVE", false, false),
                Row("PRESENT", true, false),         // never checked out
            }).Single();

            Assert.Equal(3, report.PresentDays);
            Assert.Equal(1, report.LateDays);
            Assert.Equal(1, report.AbsentDays);
            Assert.Equal(1, report.LeaveDays);
            Assert.Equal(1, report.IncompleteDays);
            Assert.Equal(4, report.AttendedDays);           // incomplete is not attended
            Assert.Equal(7, report.TotalRecordedDays);
            Assert.Equal(7, report.TotalWorkingDays);       // legacy field kept for existing screens
            Assert.Equal(7.75m, report.AverageWorkingHours); // completed days only
        }

        [Fact]
        public void LateCheckout_IsNotALateArrival()
        {
            Assert.True(AttendanceDayStatus.IsPresentStatus("LateCheckout"));
            Assert.False(AttendanceDayStatus.IsLateStatus("LateCheckout"));
            Assert.True(AttendanceDayStatus.IsLateStatus("LATE"));
        }

        // ================================================================== B14 leave self-approval

        private static LeaveRequest PendingLeave(ApplicationDbContext db, int employeeId)
        {
            var leave = new LeaveRequest
            {
                OrganizationId = Org, EmployeeId = employeeId, LeaveType = "Casual",
                StartDate = new DateOnly(2026, 12, 20), EndDate = new DateOnly(2026, 12, 21),
                Status = LeaveRequestStatus.Pending, AppliedOn = DateTime.UtcNow,
            };
            db.LeaveRequests.Add(leave);
            db.SaveChanges();
            db.ChangeTracker.Clear();
            return leave;
        }

        [Fact]
        public async Task HrLeave_HrCannotApproveOrRejectOwnLeave()
        {
            using var h = new TestHarness();
            var hr = Staff(h.Db, 12, UserRole.HR);
            var leave = PendingLeave(h.Db, hr.Employee.EmployeeId);
            var db = h.FreshContext();
            var service = new HrLeaveService(db, Tenant(), Http(Principal(12, "HR")), Mock.Of<INotificationService>(), new DateTimeService());

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ApproveAsync(leave.LeaveRequestId));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.RejectAsync(leave.LeaveRequestId, "no"));
            Assert.Equal(LeaveRequestStatus.Pending, (await h.FreshContext().LeaveRequests.SingleAsync()).Status);
        }

        [Fact]
        public async Task HrLeave_AnotherHrOrAdminCanStillApprove()
        {
            using var h = new TestHarness();
            var hr = Staff(h.Db, 12, UserRole.HR);
            var leave = PendingLeave(h.Db, hr.Employee.EmployeeId);
            var db = h.FreshContext();
            var service = new HrLeaveService(db, Tenant(), Http(Principal(40, "OrganizationAdmin")), Mock.Of<INotificationService>(), new DateTimeService());

            await service.ApproveAsync(leave.LeaveRequestId);

            Assert.Equal(LeaveRequestStatus.Approved, (await h.FreshContext().LeaveRequests.SingleAsync()).Status);
        }

        [Fact]
        public async Task HrLeave_OtherOrganizationsLeaveIsNotFound()
        {
            using var h = new TestHarness();
            var outsider = Staff(h.Db, 31, UserRole.HR, org: 2);
            var leave = new LeaveRequest
            {
                OrganizationId = 2, EmployeeId = outsider.Employee.EmployeeId, LeaveType = "Casual",
                StartDate = new DateOnly(2026, 12, 20), EndDate = new DateOnly(2026, 12, 20), Status = LeaveRequestStatus.Pending,
            };
            h.Db.LeaveRequests.Add(leave);
            h.Db.SaveChanges();
            var service = new HrLeaveService(h.FreshContext(), Tenant(), Http(Principal(40, "OrganizationAdmin")), Mock.Of<INotificationService>(), new DateTimeService());

            await Assert.ThrowsAsync<KeyNotFoundException>(() => service.ApproveAsync(leave.LeaveRequestId));
        }

        [Fact]
        public async Task LegacyLeaveApi_SelfApprovalIsBlocked()
        {
            using var h = new TestHarness();
            var hr = Staff(h.Db, 12, UserRole.HR);
            var leave = PendingLeave(h.Db, hr.Employee.EmployeeId);
            var db = h.FreshContext();
            var service = new LeaveRequestService(new LeaveRequestRepository(db), new EmployeeIdentityService(Http(Principal(12, "HR")), db),
                Tenant(), Mock.Of<INotificationService>(), Http(Principal(12, "HR")));

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ApproveAsync(leave.LeaveRequestId));
        }

        // ---- ID collision: an organization admin's token id is the OrganizationId (here 1). An employee whose
        // UserId is also 1 must not make the admin look like that employee.

        [Fact]
        public async Task HrLeave_AdminTokenIdEqualsEmployeeUserId_AdminCanStillApprove()
        {
            using var h = new TestHarness();
            var colliding = Staff(h.Db, Org, UserRole.HR); // UserId == OrganizationId == 1
            var leave = PendingLeave(h.Db, colliding.Employee.EmployeeId);
            var service = new HrLeaveService(h.FreshContext(), Tenant(), Http(Principal(Org, "OrganizationAdmin")),
                Mock.Of<INotificationService>(), new DateTimeService());

            await service.ApproveAsync(leave.LeaveRequestId);

            Assert.Equal(LeaveRequestStatus.Approved, (await h.FreshContext().LeaveRequests.SingleAsync()).Status);
        }

        [Fact]
        public async Task HrLeave_AdminTokenIdEqualsEmployeeUserId_AdminCanStillReject()
        {
            using var h = new TestHarness();
            var colliding = Staff(h.Db, Org, UserRole.Mentor);
            var leave = PendingLeave(h.Db, colliding.Employee.EmployeeId);
            var service = new HrLeaveService(h.FreshContext(), Tenant(), Http(Principal(Org, "OrganizationAdmin")),
                Mock.Of<INotificationService>(), new DateTimeService());

            await service.RejectAsync(leave.LeaveRequestId, "not this week");

            Assert.Equal(LeaveRequestStatus.Rejected, (await h.FreshContext().LeaveRequests.SingleAsync()).Status);
        }

        [Fact]
        public async Task LegacyLeaveApi_AdminTokenIdEqualsEmployeeUserId_AdminCanStillApprove()
        {
            using var h = new TestHarness();
            var colliding = Staff(h.Db, Org, UserRole.HR);
            var leave = PendingLeave(h.Db, colliding.Employee.EmployeeId);
            var db = h.FreshContext();
            var admin = Http(Principal(Org, "OrganizationAdmin"));
            var service = new LeaveRequestService(new LeaveRequestRepository(db), new EmployeeIdentityService(admin, db),
                Tenant(), Mock.Of<INotificationService>(), admin);

            await service.ApproveAsync(leave.LeaveRequestId);

            Assert.Equal(LeaveRequestStatus.Approved, (await h.FreshContext().LeaveRequests.SingleAsync()).Status);
        }

        [Fact]
        public async Task HrLeave_CollidingEmployeeStillCannotApproveOwnLeave()
        {
            using var h = new TestHarness();
            var colliding = Staff(h.Db, Org, UserRole.HR);
            var leave = PendingLeave(h.Db, colliding.Employee.EmployeeId);
            var service = new HrLeaveService(h.FreshContext(), Tenant(), Http(Principal(Org, "HR")),
                Mock.Of<INotificationService>(), new DateTimeService());

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ApproveAsync(leave.LeaveRequestId));
        }

        [Fact]
        public async Task Profile_AdminTokenIdEqualsEmployeeUserId_IsNotTreatedAsSelf()
        {
            using var h = new TestHarness();
            var colliding = Staff(h.Db, Org, UserRole.Mentor);
            SeedProfile(h.Db, colliding.Employee);
            var deny = new Mock<IAuthorizationService>();
            deny.Setup(a => a.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object?>(), It.IsAny<string>()))
                .ReturnsAsync(AuthorizationResult.Failed());

            var (service, _) = ProfileSvc(h, Principal(Org, "OrganizationAdmin"), deny.Object);

            // Only the permission check can grant this; the colliding id must not count as "self".
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetByEmployeeIdAsync(colliding.Employee.EmployeeId, true));
        }

        // ---- Email capture can only suppress sending in Development/QA.

        [Theory]
        [InlineData("C:/qa-mail", "Development", true)]
        [InlineData("C:/qa-mail", "QA", true)]
        [InlineData("C:/qa-mail", "Production", false)]
        [InlineData("C:/qa-mail", "Staging", false)]
        [InlineData("C:/qa-mail", null, false)]
        [InlineData("", "Development", false)]
        [InlineData(null, "QA", false)]
        public void EmailCapture_OnlyInDevelopmentOrQa(string? dir, string? env, bool expected)
        {
            Assert.Equal(expected, EmailService.IsCaptureAllowed(dir, env));
        }

        // ================================================================== B8 sensitive data

        [Theory]
        [InlineData("123412341234", "********1234")]
        [InlineData("ABCDE1234F", "******234F")]
        [InlineData("12", "**")]
        public void SensitiveData_MasksAllButLastFour(string value, string masked)
        {
            Assert.Equal(masked, SensitiveData.Mask(value));
            Assert.True(SensitiveData.IsMasked(masked));
        }

        [Fact]
        public void SensitiveData_MaskedEchoNeverOverwritesStoredValue()
        {
            Assert.Equal("123412341234", SensitiveData.Resolve("********1234", "123412341234"));
            Assert.Equal("999988887777", SensitiveData.Resolve("999988887777", "123412341234"));
            Assert.Null(SensitiveData.Resolve("", "123412341234")); // explicit clear still works
        }

        private static (EmployeeProfileService Service, ApplicationDbContext Db) ProfileSvc(
            TestHarness h, ClaimsPrincipal user, IAuthorizationService? authorization = null)
        {
            var db = h.FreshContext();
            var service = new EmployeeProfileService(db, new EmployeeProfileRepository(db),
                new EmployeeProfileIdentityService(Http(user), db), new FakeEnvironment(h.Root), Http(user),
                Mock.Of<INotificationService>(), authorization ?? RealAuthorization(h.FreshContext));
            return (service, db);
        }

        private static void SeedProfile(ApplicationDbContext db, Employee employee)
        {
            db.EmployeeProfiles.Add(new TalentSphereAPI.Models.EmployeeProfile.EmployeeProfile
            {
                OrganizationId = Org, EmployeeId = employee.EmployeeId, EmployeeCode = "P1",
                AadhaarNumber = "123412341234", PanNumber = "ABCDE1234F", AccountNumber = "001122334455",
                UANNumber = "100200300400", PFAccountNumber = "TNMAS00123450001234567",
            });
            db.SaveChanges();
            db.ChangeTracker.Clear();
        }

        [Fact]
        public async Task Profile_IsMaskedByDefault_EvenForTheOwner()
        {
            using var h = new TestHarness();
            var me = Staff(h.Db, 21, UserRole.Mentor);
            SeedProfile(h.Db, me.Employee);

            var profile = await ProfileSvc(h, Principal(21, "Mentor")).Service.GetAsync();

            Assert.Equal("********1234", profile.PersonalInfo.AadhaarNumber);
            Assert.Equal("******234F", profile.PersonalInfo.PanNumber);
            Assert.Equal("********4455", profile.BankInfo.AccountNumber);
            Assert.True(SensitiveData.IsMasked(profile.BankInfo.UANNumber));
            Assert.True(SensitiveData.IsMasked(profile.BankInfo.PFAccountNumber));
        }

        [Fact]
        public async Task Profile_OwnerMayRevealOwnValues()
        {
            using var h = new TestHarness();
            var me = Staff(h.Db, 21, UserRole.Mentor);
            SeedProfile(h.Db, me.Employee);

            var profile = await ProfileSvc(h, Principal(21, "Mentor")).Service.GetAsync(revealSensitive: true);
            Assert.Equal("123412341234", profile.PersonalInfo.AadhaarNumber);

            var byId = await ProfileSvc(h, Principal(21, "Mentor")).Service.GetByEmployeeIdAsync(me.Employee.EmployeeId, true);
            Assert.Equal("001122334455", byId.BankInfo.AccountNumber);
        }

        [Fact]
        public async Task Profile_HrWithProfileEditButNoSensitiveGrant_CannotReveal()
        {
            using var h = new TestHarness();
            var target = Staff(h.Db, 21, UserRole.Mentor);
            var hr = Staff(h.Db, 12, UserRole.HR);
            SeedProfile(h.Db, target.Employee);
            GrantEmployee(h.Db, hr.Employee.EmployeeId, "EmployeeProfile", view: true, edit: true);

            var (service, _) = ProfileSvc(h, Principal(12, "HR"));

            var masked = await service.GetByEmployeeIdAsync(target.Employee.EmployeeId);
            Assert.Equal("********1234", masked.PersonalInfo.AadhaarNumber);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetByEmployeeIdAsync(target.Employee.EmployeeId, true));
        }

        [Fact]
        public async Task Profile_HrWithSensitiveGrant_OrAdmin_CanReveal()
        {
            using var h = new TestHarness();
            var target = Staff(h.Db, 21, UserRole.Mentor);
            var hr = Staff(h.Db, 12, UserRole.HR);
            SeedProfile(h.Db, target.Employee);
            GrantEmployee(h.Db, hr.Employee.EmployeeId, SensitiveData.PermissionModule, view: true);
            h.Db.Users.Add(new User { UserId = 40, OrganizationId = Org, Role = UserRole.Organization, Email = "a@test", FirstName = "A" });
            h.Db.SaveChanges();

            var asHr = await ProfileSvc(h, Principal(12, "HR")).Service.GetByEmployeeIdAsync(target.Employee.EmployeeId, true);
            var asAdmin = await ProfileSvc(h, Principal(40, "OrganizationAdmin")).Service.GetByEmployeeIdAsync(target.Employee.EmployeeId, true);

            Assert.Equal("123412341234", asHr.PersonalInfo.AadhaarNumber);
            Assert.Equal("123412341234", asAdmin.PersonalInfo.AadhaarNumber);
        }

        [Fact]
        public async Task Profile_SavingMaskedValuesKeepsOriginals()
        {
            using var h = new TestHarness();
            var me = Staff(h.Db, 21, UserRole.Mentor);
            SeedProfile(h.Db, me.Employee);
            var (service, _) = ProfileSvc(h, Principal(21, "Mentor"));
            var current = await service.GetAsync();

            await service.UpdateBankAsync(new UpdateBankInfoDto
            {
                AccountNumber = current.BankInfo.AccountNumber, UANNumber = current.BankInfo.UANNumber,
                PFAccountNumber = current.BankInfo.PFAccountNumber, BankName = "Bank",
            });

            var stored = await h.FreshContext().EmployeeProfiles.SingleAsync();
            Assert.Equal("001122334455", stored.AccountNumber);
            Assert.Equal("100200300400", stored.UANNumber);
            Assert.Equal("TNMAS00123450001234567", stored.PFAccountNumber);
            Assert.Equal("Bank", stored.BankName);
        }

        // ================================================================== public staff registration

        [Theory]
        [InlineData(UserRole.Employee)]
        [InlineData(UserRole.Mentor)]
        [InlineData(UserRole.HR)]
        [InlineData(UserRole.HRRecruiter)]
        [InlineData(UserRole.HRExecutive)]
        [InlineData(UserRole.OperationAssociate)]
        public async Task PublicRegistration_RefusesStaffRoles(UserRole role)
        {
            using var h = new TestHarness();
            var db = h.FreshContext();
            db.OtpVerifications.Add(new OtpVerification { Identifier = "x@test", OtpType = "Email", IsVerified = true, ExpiryTime = DateTime.UtcNow.AddMinutes(5) });
            db.SaveChanges();

            var result = await Auth(db).RegisterAsync(new RegisterDto
            {
                FirstName = "X", LastName = "Y", Email = "x@test", Password = "Secret#123", ConfirmPassword = "Secret#123", Role = role,
            });

            Assert.False(result.Success);
            Assert.False(await h.FreshContext().Users.AnyAsync(u => u.Email == "x@test"));
        }

        [Fact]
        public async Task PublicRegistration_StudentStillWorks()
        {
            using var h = new TestHarness();
            var db = h.FreshContext();
            db.OtpVerifications.Add(new OtpVerification { Identifier = "student@test", OtpType = "Email", IsVerified = true, ExpiryTime = DateTime.UtcNow.AddMinutes(5) });
            db.SaveChanges();

            var result = await Auth(db).RegisterAsync(new RegisterDto
            {
                FirstName = "Stu", LastName = "Dent", Email = "student@test", Password = "Secret#123", ConfirmPassword = "Secret#123", Role = UserRole.Student,
            });

            Assert.True(result.Success);
            Assert.Equal(UserRole.Student, (await h.FreshContext().Users.SingleAsync(u => u.Email == "student@test")).Role);
        }

        [Fact]
        public void PublicRegistration_KeepsStudentAndOrganizationOnly()
        {
            Assert.Equal(new[] { UserRole.Student, UserRole.Organization }.OrderBy(r => r),
                AuthService.SelfRegistrationRoles.OrderBy(r => r));
        }
    }
}
