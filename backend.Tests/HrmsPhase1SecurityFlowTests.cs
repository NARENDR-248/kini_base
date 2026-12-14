using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Moq;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.EmployeeAttendance;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Helpers;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services.StaffAttendance;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// HRMS Phase 1, Step 4 (D8): end-to-end flows through the real check-in service, sign-in, sign-out, the policy,
    /// today's view and the device endpoints. EF InMemory has no row locks, so simultaneous sign-ins are checked live.
    /// </summary>
    public class HrmsPhase1SecurityFlowTests
    {
        private const int Org = 1;
        private const int OtherOrg = 2;
        private const string DeviceA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string DeviceB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
        private static readonly DateTimeService Clock = new();
        private static readonly OrganizationActor Admin = new(Org, "OrganizationAdmin:1", true);

        private sealed class World
        {
            public ApplicationDbContext Db = null!;
            public IMemoryCache Cache = new MemoryCache(new MemoryCacheOptions());
            public StaffSecuritySettingsProvider Settings => new(Db, Cache);
        }

        private static World NewWorld()
        {
            var w = new World
            {
                Db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseInMemoryDatabase("hrms-p1-secflow-" + Guid.NewGuid()).Options)
            };
            AddStaff(w.Db, 60, 101, Org, UserRole.Mentor, "Asha");
            AddStaff(w.Db, 61, 102, Org, UserRole.HR, "Hari");
            AddStaff(w.Db, 62, 103, Org, UserRole.HR, "Indu");
            AddStaff(w.Db, 70, 201, OtherOrg, UserRole.HR, "Other");
            w.Db.Shifts.Add(new Shift { ShiftId = 5, OrganizationId = Org, Name = "General", StartTime = new(9, 30), EndTime = new(18, 30), BreakMinutes = 60, GraceMinutes = 10, IsDefault = true, IsActive = true });
            w.Db.SaveChanges();
            return w;
        }

        private static void AddStaff(ApplicationDbContext db, int userId, int employeeId, int org, UserRole role, string name)
        {
            db.Users.Add(new User { UserId = userId, OrganizationId = org, FirstName = name, LastName = "T", Email = $"{userId}@qa.invalid", Phone = $"90000000{userId}", Role = role, PasswordHash = PasswordHelper.HashPassword("Qa#Pass1") });
            db.Employees.Add(new Employee { EmployeeId = employeeId, UserId = userId, OrganizationId = org, FirstName = name, LastName = "T", Email = $"{userId}@qa.invalid", Phone = "9", Role = role.ToString(), Status = "Active" });
        }

        private static void Policy(World w, bool single = false, bool devices = false, string? ips = null)
        {
            w.Db.AttendancePolicies.Add(new AttendancePolicy { OrganizationId = Org, SingleStaffSession = single, RequireApprovedDevice = devices, CheckInIpAllowListJson = ips });
            w.Db.SaveChanges();
        }

        private static ClaimsPrincipal Principal(int userId, string role, int org = Org, string? sid = null)
        {
            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId.ToString()), new(ClaimTypes.Role, role), new("OrganizationId", org.ToString()) };
            if (sid != null) claims.Add(new Claim(JwtService.SessionClaim, sid));
            return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
        }

        private static IHttpContextAccessor Http(ClaimsPrincipal? user = null, string ip = "203.0.113.7", string? device = DeviceA)
        {
            var ctx = new DefaultHttpContext();
            if (user != null) ctx.User = user;
            ctx.Connection.RemoteIpAddress = IPAddress.Parse(ip);
            if (device != null) ctx.Request.Headers["X-Device-Id"] = device;
            return new HttpContextAccessor { HttpContext = ctx };
        }

        private static EmployeeAttendanceService Attendance(World w, IHttpContextAccessor http) =>
            new(new EmployeeAttendanceRepository(w.Db), new EmployeeIdentityService(http, w.Db), Mock.Of<ITenantContext>(t => t.OrganizationId == Org),
                Clock, Mock.Of<INotificationService>(), new StaffPunchGuard(w.Db, w.Settings, new WorkCalendarService(w.Db), http));

        private static StaffDevice Device(World w, int employeeId, string deviceId, string status, int org = Org)
        {
            var d = new StaffDevice { OrganizationId = org, EmployeeId = employeeId, DeviceIdHash = TalentSphereAPI.Services.Security.StudentSessionService.Hash("device:" + deviceId), Status = status, Label = "Test" };
            w.Db.StaffDevices.Add(d);
            w.Db.SaveChanges();
            return d;
        }

        // ------------------------------------------------------------------ check-in and check-out

        [Fact]
        public async Task SwitchesOff_CheckInUnchanged_RecordsShiftAndIp()
        {
            var w = NewWorld();
            var http = Http(Principal(60, "Mentor"), device: null);
            await Attendance(w, http).CheckInAsync(new CheckInDto());
            var row = await w.Db.EmployeeAttendances.SingleAsync();
            Assert.Equal("PRESENT", row.Status.ToUpperInvariant());
            Assert.Equal(5, row.ShiftId);
            Assert.Equal("203.0.113.7", row.CheckInIp);
            Assert.Null(row.CheckInDeviceId);
            Assert.Empty(w.Db.StaffDevices);   // nothing registered while the rule is off
        }

        [Fact]
        public async Task PendingDevice_CheckInRefused_NothingSaved()
        {
            var w = NewWorld();
            Policy(w, devices: true);
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => Attendance(w, Http(Principal(60, "Mentor"))).CheckInAsync(new CheckInDto()));
            Assert.Equal(StaffSecurityCodes.DeviceNotApproved, ex.Code);
            Assert.Empty(w.Db.EmployeeAttendances);
            Assert.Equal(StaffDeviceStatuses.Pending, w.Db.StaffDevices.Single().Status);
        }

        [Fact]
        public async Task ApprovedDevice_PersistsDeviceAndIp_OnBothPunches()
        {
            var w = NewWorld();
            Policy(w, devices: true);
            var device = Device(w, 101, DeviceA, StaffDeviceStatuses.Approved);
            var svc = Attendance(w, Http(Principal(60, "Mentor"), ip: "10.0.0.5"));
            await svc.CheckInAsync(new CheckInDto());
            await svc.CheckOutAsync(new CheckOutDto());
            var row = await w.Db.EmployeeAttendances.AsNoTracking().SingleAsync();
            Assert.Equal(device.StaffDeviceId, row.CheckInDeviceId);
            Assert.Equal(device.StaffDeviceId, row.CheckOutDeviceId);
            Assert.Equal("10.0.0.5", row.CheckInIp);
            Assert.Equal("10.0.0.5", row.CheckOutIp);
            Assert.NotNull(w.Db.StaffDevices.AsNoTracking().Single().LastSeenAtUtc);
        }

        [Fact]
        public async Task RevokedAfterCheckIn_CheckOutRefused_RowUnchanged()
        {
            var w = NewWorld();
            Policy(w, devices: true);
            var device = Device(w, 101, DeviceA, StaffDeviceStatuses.Approved);
            await Attendance(w, Http(Principal(60, "Mentor"))).CheckInAsync(new CheckInDto());
            await new StaffDeviceAdminService(w.Db, w.Settings).RevokeAsync(Admin, device.StaffDeviceId);
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => Attendance(w, Http(Principal(60, "Mentor"))).CheckOutAsync(new CheckOutDto()));
            Assert.Equal(StaffSecurityCodes.DeviceNotApproved, ex.Code);
            Assert.Null((await w.Db.EmployeeAttendances.AsNoTracking().SingleAsync()).CheckOut);
        }

        [Fact]
        public async Task AnotherStaffMembersApprovedDevice_DoesNotCountForMe()
        {
            var w = NewWorld();
            Policy(w, devices: true);
            Device(w, 102, DeviceA, StaffDeviceStatuses.Approved);   // Hari's device, same browser id
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => Attendance(w, Http(Principal(60, "Mentor"))).CheckInAsync(new CheckInDto()));
            Assert.Equal(StaffSecurityCodes.DeviceNotApproved, ex.Code);
        }

        [Fact]
        public async Task OtherInstitutesDeviceRow_NeverUsed()
        {
            var w = NewWorld();
            Policy(w, devices: true);
            Device(w, 101, DeviceA, StaffDeviceStatuses.Approved, org: OtherOrg);
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() =>
                new StaffPunchGuard(w.Db, w.Settings, new WorkCalendarService(w.Db), Http()).CheckAsync(Org, 101, Clock.Today(), true));
            Assert.Equal(StaffSecurityCodes.DeviceNotApproved, ex.Code);
        }

        [Fact]
        public async Task Network_RefusesCheckIn_NothingSaved_CheckOutAllowedOutside()
        {
            var w = NewWorld();
            Policy(w, ips: "[\"10.0.0.0/24\",\"2001:db8::/32\"]");
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => Attendance(w, Http(Principal(60, "Mentor"))).CheckInAsync(new CheckInDto()));
            Assert.Equal(StaffSecurityCodes.NetworkNotAllowed, ex.Code);
            Assert.Empty(w.Db.EmployeeAttendances);

            await Attendance(w, Http(Principal(60, "Mentor"), ip: "2001:db8::42")).CheckInAsync(new CheckInDto());   // IPv6 range
            await Attendance(w, Http(Principal(60, "Mentor"), ip: "198.51.100.9")).CheckOutAsync(new CheckOutDto()); // outside
            Assert.NotNull((await w.Db.EmployeeAttendances.AsNoTracking().SingleAsync()).CheckOut);
        }

        [Fact]
        public void ForgedForwardedHeader_IsNotTheAddressUsed()
        {
            // Without configured proxies the forwarded-headers middleware is off; the guard reads only the connection address.
            var http = Http(ip: "198.51.100.9");
            http.HttpContext!.Request.Headers["X-Forwarded-For"] = "10.0.0.5";
            Assert.False(IpAllowList.Allows(new[] { "10.0.0.0/24" }, http.HttpContext.Connection.RemoteIpAddress));
            // No KnownProxies or KnownNetworks configured: forwarded headers are not honoured at all.
            Assert.False(new Microsoft.Extensions.DependencyInjection.ServiceCollection().AddTrustedProxies(new ConfigurationBuilder().Build()));
        }

        // ------------------------------------------------------------------ policy

        [Fact]
        public async Task Policy_SaveAndRead_SecuritySwitches_InvalidatesCache()
        {
            var w = NewWorld();
            var settings = w.Settings;
            Assert.False((await settings.GetAsync(Org)).RequireApprovedDevice);   // cached "off"
            var svc = new AttendanceSetupService(w.Db, new WorkCalendarService(w.Db), Clock, w.Cache);
            var saved = await svc.SavePolicyAsync(Admin, new SaveAttendancePolicyDto
            {
                RequireApprovedDevice = true, SingleStaffSession = true, CheckInIpAllowList = new() { " 10.0.0.0/24 ", "203.0.113.7", "203.0.113.7", "" },
            });
            Assert.True(saved.RequireApprovedDevice);
            Assert.True(saved.SingleStaffSession);
            Assert.Equal(new[] { "10.0.0.0/24", "203.0.113.7" }, saved.CheckInIpAllowList);
            Assert.True((await settings.GetAsync(Org)).RequireApprovedDevice);    // cache cleared by the save

            // A client that does not send the switches keeps them.
            var kept = await svc.SavePolicyAsync(Admin, new SaveAttendancePolicyDto { MissedCheckoutGraceMinutes = 60 });
            Assert.True(kept.RequireApprovedDevice);
            Assert.Equal(2, kept.CheckInIpAllowList.Count);

            var cleared = await svc.SavePolicyAsync(Admin, new SaveAttendancePolicyDto { CheckInIpAllowList = new() });
            Assert.Empty(cleared.CheckInIpAllowList);
        }

        [Fact]
        public async Task Policy_InvalidOrTooManyAddresses_Refused_HrRefused()
        {
            var w = NewWorld();
            var svc = new AttendanceSetupService(w.Db, new WorkCalendarService(w.Db), Clock, w.Cache);
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => svc.SavePolicyAsync(Admin, new SaveAttendancePolicyDto { CheckInIpAllowList = new() { "office", "10.0.0.0/33" } }));
            Assert.Contains("checkInIpAllowList", ((Dictionary<string, string>)ex.Details!).Keys);
            var many = Enumerable.Range(1, 51).Select(i => $"10.0.{i}.1").ToList();
            ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => svc.SavePolicyAsync(Admin, new SaveAttendancePolicyDto { CheckInIpAllowList = many }));
            Assert.Contains("checkInIpAllowList", ((Dictionary<string, string>)ex.Details!).Keys);
            ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => svc.SavePolicyAsync(new(Org, "User:61", false, 61), new SaveAttendancePolicyDto { SingleStaffSession = true }));
            Assert.Equal(403, ex.StatusCode);
            Assert.Empty(w.Db.AttendancePolicies);
        }

        // ------------------------------------------------------------------ today

        [Fact]
        public async Task Today_ShowsShift_LiveLateness_AndDeviceState()
        {
            var w = NewWorld();
            Policy(w, devices: true, ips: "[\"10.0.0.0/24\"]");
            var today = Clock.Today();
            w.Db.EmployeeAttendances.Add(new EmployeeAttendance { OrganizationId = Org, EmployeeId = 101, AttendanceDate = today, CheckIn = today.ToDateTime(new TimeOnly(10, 30)), Status = "PRESENT", ShiftId = 5 });
            w.Db.SaveChanges();
            var http = Http();
            var svc = new StaffTodayService(w.Db, new WorkCalendarService(w.Db), new StaffPunchGuard(w.Db, w.Settings, new WorkCalendarService(w.Db), http), w.Settings, Clock, http);

            var dto = await svc.GetTodayAsync(Org, 101);
            Assert.Equal("General", dto.Shift!.Name);
            Assert.True(dto.IsLate);
            Assert.Equal(60, dto.LateMinutes);
            Assert.Equal(DailyStatus.Pending, dto.Status);          // no check-out yet
            Assert.Equal(StaffDeviceStates.NotRegistered, dto.Security.DeviceStatus);
            Assert.True(dto.Security.NetworkRestricted);
            Assert.False(dto.Security.NetworkAllowed);
            Assert.Empty(w.Db.StaffDevices);                         // reading never registers

            var registered = await svc.RegisterDeviceAsync(Org, 101);
            Assert.Equal(StaffDeviceStatuses.Pending, registered.DeviceStatus);
            Assert.Single(w.Db.StaffDevices);
        }

        [Fact]
        public async Task Today_RuleOff_RegisterDoesNothing()
        {
            var w = NewWorld();
            var http = Http();
            var svc = new StaffTodayService(w.Db, new WorkCalendarService(w.Db), new StaffPunchGuard(w.Db, w.Settings, new WorkCalendarService(w.Db), http), w.Settings, Clock, http);
            var state = await svc.RegisterDeviceAsync(Org, 101);
            Assert.False(state.RequireApprovedDevice);
            Assert.Empty(w.Db.StaffDevices);
        }

        // ------------------------------------------------------------------ sign-in and sign-out

        private static JwtService Jwt() => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "qa-test-signing-key-that-is-long-enough-1234567890",
            ["Jwt:Issuer"] = "qa", ["Jwt:Audience"] = "qa", ["Jwt:DurationInMinutes"] = "60",
        }).Build());

        [Fact]
        public async Task PasswordSignIn_Staff_GetsSessionClaim_AndDeviceId()
        {
            var w = NewWorld();
            var sessions = new StaffSessionService(w.Db, w.Cache, w.Settings, Http(device: DeviceB));
            var auth = new AuthService(new AuthRepository(w.Db), Jwt(), Mock.Of<IEmailService>(), Mock.Of<ISmsService>(), db: w.Db, staffSessions: sessions);
            var result = await auth.LoginAsync(new LoginDto { Identifier = "61@qa.invalid", Password = "Qa#Pass1" });
            Assert.True(result.Success, result.Message);
            var sid = new JwtSecurityTokenHandler().ReadJwtToken(result.Token).Claims.Single(c => c.Type == JwtService.SessionClaim).Value;
            Assert.Equal(sid, w.Db.Users.AsNoTracking().Single(u => u.UserId == 61).ActiveStaffSessionId);
            Assert.Equal(DeviceB, result.DeviceId);
        }

        [Fact]
        public void StaffToken_NeverIssuesSuperAdmin()
        {
            Assert.Throws<UnauthorizedAccessException>(() => Jwt().GenerateStaffToken(1, "x", "SuperAdmin", 1, "s"));
        }

        [Fact]
        public async Task Logout_OldSession_DoesNotEndTheNewerOne()
        {
            var w = NewWorld();
            var sessions = new StaffSessionService(w.Db, w.Cache, w.Settings, Http());
            var user = w.Db.Users.Single(u => u.UserId == 61);
            var older = await sessions.StartAsync(user);
            var newer = await sessions.StartAsync(user);      // switch off: both open

            var controller = new AuthController(Mock.Of<IAuthService>(), null, sessions)
            { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = Principal(61, "HR", sid: older.SessionId) } } };
            await controller.Logout(CancellationToken.None);

            Assert.NotNull(w.Db.StaffSessions.AsNoTracking().Single(s => s.SessionId == older.SessionId).EndedAt);
            Assert.Null(w.Db.StaffSessions.AsNoTracking().Single(s => s.SessionId == newer.SessionId).EndedAt);
            Assert.Equal(newer.SessionId, w.Db.Users.AsNoTracking().Single(u => u.UserId == 61).ActiveStaffSessionId);
        }

        [Fact]
        public async Task SwitchTurnedOnLater_OnlyNewestSignInWorks()
        {
            var w = NewWorld();
            var sessions = new StaffSessionService(w.Db, w.Cache, w.Settings, Http());
            var user = w.Db.Users.Single(u => u.UserId == 61);
            var older = await sessions.StartAsync(user);
            var newer = await sessions.StartAsync(user);
            Policy(w, single: true);
            StaffSecuritySettingsProvider.Invalidate(w.Cache, Org);
            Assert.Equal(StaffSessionStatus.Replaced, await sessions.CheckAsync(61, older.SessionId));
            Assert.Null(await sessions.CheckAsync(61, newer.SessionId));
        }

        [Fact]
        public async Task OtherInstitutesSwitch_DoesNotAffectMe()
        {
            var w = NewWorld();
            w.Db.AttendancePolicies.Add(new AttendancePolicy { OrganizationId = OtherOrg, SingleStaffSession = true });
            w.Db.SaveChanges();
            var sessions = new StaffSessionService(w.Db, w.Cache, w.Settings, Http());
            var a = await sessions.StartAsync(w.Db.Users.Single(u => u.UserId == 61));
            await sessions.StartAsync(w.Db.Users.Single(u => u.UserId == 61));
            Assert.Null(await sessions.CheckAsync(61, a.SessionId));
        }

        // ------------------------------------------------------------------ device approval

        [Fact]
        public async Task Hr_CannotApproveOwnDevice_OthersCan_AdminCan()
        {
            var w = NewWorld();
            var own = Device(w, 102, DeviceA, StaffDeviceStatuses.Pending);
            var svc = new StaffDeviceAdminService(w.Db, w.Settings);
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => svc.ApproveAsync(new(Org, "User:61", false, 61), own.StaffDeviceId));
            Assert.Equal(403, ex.StatusCode);
            var byColleague = await svc.ApproveAsync(new(Org, "User:62", false, 62), own.StaffDeviceId);
            Assert.Equal("Indu T", byColleague.DecidedBy);

            var mentors = Device(w, 101, DeviceB, StaffDeviceStatuses.Pending);
            var byAdmin = await svc.ApproveAsync(Admin, mentors.StaffDeviceId);
            Assert.Equal("Institute admin", byAdmin.DecidedBy);
            var again = await Assert.ThrowsAsync<StaffAttendanceException>(() => svc.ApproveAsync(Admin, mentors.StaffDeviceId));
            Assert.Equal("DEVICE_UNCHANGED", again.Code);
        }

        [Fact]
        public async Task DeviceList_ScopedToInstitute_WithCounts()
        {
            var w = NewWorld();
            Device(w, 101, DeviceA, StaffDeviceStatuses.Pending);
            Device(w, 102, DeviceB, StaffDeviceStatuses.Approved);
            Device(w, 201, DeviceA, StaffDeviceStatuses.Pending, org: OtherOrg);
            var list = await new StaffDeviceAdminService(w.Db, w.Settings).ListAsync(Admin, "All");
            Assert.Equal(2, list.Items.Count);
            Assert.Equal(1, list.Pending);
            Assert.Equal(1, list.Approved);
            Assert.All(list.Items, i => Assert.NotEqual(201, i.EmployeeId));
            await Assert.ThrowsAsync<StaffAttendanceException>(() => new StaffDeviceAdminService(w.Db, w.Settings).ListAsync(Admin, "Lost"));
        }

        [Theory]
        [InlineData(nameof(AttendanceSetupController.StaffDevices), "Permission:Shifts:View")]
        [InlineData(nameof(AttendanceSetupController.ApproveStaffDevice), "Permission:Shifts:Edit")]
        [InlineData(nameof(AttendanceSetupController.RevokeStaffDevice), "Permission:Shifts:Edit")]
        public void DeviceEndpoints_RequireShiftsPermission(string action, string policy)
        {
            var attr = typeof(AttendanceSetupController).GetMethod(action)!.GetCustomAttributes<HasPermissionAttribute>().Single();
            Assert.Equal(policy, attr.Policy, ignoreCase: true);
        }

        [Theory]
        [InlineData(nameof(EmployeeAttendanceController.CheckIn))]
        [InlineData(nameof(EmployeeAttendanceController.CheckOut))]
        [InlineData(nameof(EmployeeAttendanceController.MyToday))]
        [InlineData(nameof(EmployeeAttendanceController.RegisterMyDevice))]
        public void StaffEndpoints_StaffOnly_WithErrorFilter(string action)
        {
            var m = typeof(EmployeeAttendanceController).GetMethod(action)!;
            var roles = m.GetCustomAttributes<AuthorizeAttribute>().Single(a => a.Roles != null).Roles!.Split(',');
            Assert.Contains("Mentor", roles);
            Assert.Contains("HR", roles);
            Assert.DoesNotContain("Student", roles);
            Assert.NotNull(m.GetCustomAttribute<StaffAttendanceErrorsAttribute>());
        }

        [Fact]
        public void DeviceEndpoints_AreUnderHrAttendanceFeature() =>
            Assert.Equal(FeatureCodes.HrAttendance, FeatureRouteMap.FeatureFor(new PathString("/api/hr/staff-devices/4/approve")));
    }
}
