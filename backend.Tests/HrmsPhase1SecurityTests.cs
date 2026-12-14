using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Services.StaffAttendance;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>HRMS Phase 1, Step 4 (D8): office network list, single staff session, approved devices.</summary>
    public class HrmsPhase1SecurityTests
    {
        private const int Org = 1;
        private const string DeviceA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

        private static ApplicationDbContext NewDb()
        {
            var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase("hrms-p1-sec-" + Guid.NewGuid()).Options);
            db.Users.Add(new User { UserId = 60, OrganizationId = Org, FirstName = "M", LastName = "T", Email = "m@t", Phone = "9", Role = UserRole.Mentor, PasswordHash = "x" });
            db.Employees.Add(new Employee { EmployeeId = 101, OrganizationId = Org, UserId = 60, FirstName = "Asha", LastName = "T", Email = "a@t", Phone = "9", Role = "Mentor", Status = "Active" });
            db.SaveChanges();
            return db;
        }

        private static void Policy(ApplicationDbContext db, bool single = false, bool devices = false, string? ips = null)
        {
            db.AttendancePolicies.Add(new AttendancePolicy { OrganizationId = Org, SingleStaffSession = single, RequireApprovedDevice = devices, CheckInIpAllowListJson = ips });
            db.SaveChanges();
        }

        private static IHttpContextAccessor Http(string ip = "203.0.113.7", string? device = DeviceA)
        {
            var ctx = new DefaultHttpContext();
            ctx.Connection.RemoteIpAddress = IPAddress.Parse(ip);
            if (device != null) ctx.Request.Headers["X-Device-Id"] = device;
            return new HttpContextAccessor { HttpContext = ctx };
        }

        private static StaffSecuritySettingsProvider Settings(ApplicationDbContext db) => new(db, new MemoryCache(new MemoryCacheOptions()));
        private static StaffPunchGuard Guard(ApplicationDbContext db, IHttpContextAccessor http) => new(db, Settings(db), new WorkCalendarService(db), http);
        private static DateOnly Day => new(2027, 3, 2);

        [Theory]
        [InlineData("203.0.113.7", "203.0.113.7", true)]
        [InlineData("10.0.0.0/24", "10.0.0.55", true)]
        [InlineData("10.0.0.0/24", "10.0.1.5", false)]
        [InlineData("203.0.113.7", "::ffff:203.0.113.7", true)]
        public void IpAllowList_Matches(string entry, string remote, bool allowed) =>
            Assert.Equal(allowed, IpAllowList.Allows(new[] { entry }, IPAddress.Parse(remote)));

        [Fact]
        public void IpAllowList_EmptyAllows_InvalidRefused()
        {
            Assert.True(IpAllowList.Allows(Array.Empty<string>(), null));
            Assert.False(IpAllowList.TryNormalize("office-wifi", out _));
            Assert.True(IpAllowList.TryNormalize(" 10.0.0.0/8 ", out var n));
            Assert.Equal("10.0.0.0/8", n);
        }

        [Fact]
        public async Task Session_SwitchOff_BothSignInsWork()
        {
            var db = NewDb();
            var svc = new StaffSessionService(db, new MemoryCache(new MemoryCacheOptions()), Settings(db), Http());
            var user = db.Users.Single();
            var a = await svc.StartAsync(user);
            var b = await svc.StartAsync(user);
            Assert.Null(await svc.CheckAsync(60, a.SessionId));
            Assert.Null(await svc.CheckAsync(60, b.SessionId));
            Assert.Null(await svc.CheckAsync(60, null));
        }

        [Fact]
        public async Task Session_SwitchOn_NewSignInReplacesOld()
        {
            var db = NewDb();
            Policy(db, single: true);
            var svc = new StaffSessionService(db, new MemoryCache(new MemoryCacheOptions()), Settings(db), Http());
            var user = db.Users.Single();
            var a = await svc.StartAsync(user);
            var b = await svc.StartAsync(user);
            Assert.Equal(StaffSessionStatus.Replaced, await svc.CheckAsync(60, a.SessionId));
            Assert.Null(await svc.CheckAsync(60, b.SessionId));
            Assert.Equal(StaffSessionStatus.Ended, await svc.CheckAsync(60, null));
            await svc.EndAsync(b.SessionId, StaffSessionEndReasons.Logout);
            Assert.Equal(StaffSessionStatus.Ended, await svc.CheckAsync(60, b.SessionId));
        }

        [Fact]
        public async Task Guard_AllOff_RecordsShiftAndIp()
        {
            var db = NewDb();
            db.Shifts.Add(new Shift { ShiftId = 5, OrganizationId = Org, Name = "General", StartTime = new(9, 30), EndTime = new(18, 30), IsDefault = true });
            db.SaveChanges();
            var ctx = await Guard(db, Http()).CheckAsync(Org, 101, Day, isCheckIn: true);
            Assert.Equal(5, ctx.ShiftId);
            Assert.Null(ctx.StaffDeviceId);
            Assert.Equal("203.0.113.7", ctx.IpAddress);
        }

        [Fact]
        public async Task Guard_Network_RefusesCheckInOnly()
        {
            var db = NewDb();
            Policy(db, ips: "[\"10.0.0.0/24\"]");
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => Guard(db, Http()).CheckAsync(Org, 101, Day, true));
            Assert.Equal(StaffSecurityCodes.NetworkNotAllowed, ex.Code);
            Assert.Equal(403, ex.StatusCode);
            await Guard(db, Http()).CheckAsync(Org, 101, Day, false);              // check-out anywhere
            await Guard(db, Http("10.0.0.9")).CheckAsync(Org, 101, Day, true);     // office network
        }

        [Fact]
        public async Task Guard_Devices_PendingThenApprovedThenRevoked()
        {
            var db = NewDb();
            Policy(db, devices: true);
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => Guard(db, Http()).CheckAsync(Org, 101, Day, true));
            Assert.Equal(StaffSecurityCodes.DeviceNotApproved, ex.Code);
            var device = db.StaffDevices.Single();
            Assert.Equal(StaffDeviceStatuses.Pending, device.Status);

            var admin = new StaffDeviceAdminService(db, Settings(db));
            await admin.ApproveAsync(new(Org, "OrganizationAdmin:1", true), device.StaffDeviceId);
            var ok = await Guard(db, Http()).CheckAsync(Org, 101, Day, true);
            Assert.Equal(device.StaffDeviceId, ok.StaffDeviceId);

            await admin.RevokeAsync(new(Org, "OrganizationAdmin:1", true), device.StaffDeviceId);
            ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => Guard(db, Http()).CheckAsync(Org, 101, Day, false));
            Assert.Equal(StaffSecurityCodes.DeviceNotApproved, ex.Code);
        }

        [Fact]
        public async Task Guard_NoDeviceId_IssuesOne_AndLimitsPending()
        {
            var db = NewDb();
            Policy(db, devices: true);
            for (var i = 0; i < StaffPunchGuard.MaxPendingDevices; i++)
            {
                var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() => Guard(db, Http(device: null)).CheckAsync(Org, 101, Day, true));
                Assert.Contains("deviceId", System.Text.Json.JsonSerializer.Serialize(ex.Details));
            }
            var limit = await Assert.ThrowsAsync<StaffAttendanceException>(() => Guard(db, Http(device: null)).CheckAsync(Org, 101, Day, true));
            Assert.Equal(StaffSecurityCodes.DeviceLimit, limit.Code);
        }

        [Fact]
        public async Task DeviceAdmin_OtherInstitute_NotFound()
        {
            var db = NewDb();
            db.StaffDevices.Add(new StaffDevice { StaffDeviceId = 9, OrganizationId = Org, EmployeeId = 101, DeviceIdHash = "h", Status = StaffDeviceStatuses.Pending });
            db.SaveChanges();
            var ex = await Assert.ThrowsAsync<StaffAttendanceException>(() =>
                new StaffDeviceAdminService(db, Settings(db)).ApproveAsync(new(2, "OrganizationAdmin:2", true), 9));
            Assert.Equal(404, ex.StatusCode);
        }

        [Theory]
        [InlineData(false, "NotRegistered", "Approved devices are not required, so this device was not registered.")]
        [InlineData(true, "Pending", "This device has been sent to HR for approval.")]
        [InlineData(true, "Approved", "This device is approved.")]
        [InlineData(true, "Revoked", "This device was revoked. Ask HR to approve it again.")]
        public void Register_device_message_matches_what_happened(bool required, string status, string expected) =>
            Assert.Equal(expected, TalentSphereAPI.Controllers.EmployeeAttendanceController.RegisterMessage(
                new StaffSecurityStateDto { RequireApprovedDevice = required, DeviceStatus = status }));
    }
}
