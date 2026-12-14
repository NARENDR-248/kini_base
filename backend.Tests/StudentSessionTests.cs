using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Security;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Phase 7I: one student account = one active session = one device.</summary>
    public class StudentSessionTests
    {
        private sealed class Clock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private sealed class Env
        {
            private readonly DbContextOptions<ApplicationDbContext> _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            public readonly MemoryCache Cache = new(new MemoryCacheOptions());
            public readonly Clock Clock = new();
            public readonly HttpContextAccessor Http = new() { HttpContext = new DefaultHttpContext() };

            public Env()
            {
                using var db = Db();
                db.Users.AddRange(
                    new User { UserId = 1, OrganizationId = 3, FirstName = "A", LastName = "Student", Email = "a@kini-test.test", PasswordHash = "hash-1", Role = UserRole.Student },
                    new User { UserId = 2, OrganizationId = 4, FirstName = "B", LastName = "Student", Email = "b@kini-test.test", PasswordHash = "hash-2", Role = UserRole.Student });
                db.SaveChanges();
            }

            public ApplicationDbContext Db() => new(_options);

            public StudentSessionService Sessions(ApplicationDbContext? db = null) =>
                new(db ?? Db(), Cache, Options.Create(new StudentSessionOptions { IdleTimeoutMinutes = 120, SuspiciousDeviceCount = 3 }), Http, Clock);

            /// <summary>Signs in "from a browser" that already has the given device id (or none).</summary>
            public StudentSessionStart SignIn(int userId, string? deviceId = null, string ua = "Mozilla/5.0 (Windows NT 10.0) Chrome/120.0")
            {
                Http.HttpContext = new DefaultHttpContext();
                Http.HttpContext.Request.Headers.UserAgent = ua;
                if (deviceId != null) Http.HttpContext.Request.Headers[StudentSessionService.DeviceHeader] = deviceId;
                using var db = Db();
                var user = db.Users.AsNoTracking().First(u => u.UserId == userId);
                return Sessions(db).StartAsync(user).GetAwaiter().GetResult();
            }

            public string? Check(int userId, string? sid)
            {
                using var db = Db();
                return Sessions(db).CheckAsync(userId, sid).GetAwaiter().GetResult();
            }
        }

        [Fact]
        public void New_sign_in_on_another_device_replaces_the_first()
        {
            var env = new Env();
            var a = env.SignIn(1);
            Assert.Null(env.Check(1, a.SessionId));
            Assert.False(a.PreviousSessionEnded);

            var b = env.SignIn(1, ua: "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0) Mobile Safari/604.1");
            Assert.True(b.PreviousSessionEnded);
            Assert.Equal(StudentSessionStatus.Replaced, env.Check(1, a.SessionId));
            Assert.Null(env.Check(1, b.SessionId));

            using var db = env.Db();
            Assert.Single(db.StudentSessions.Where(s => s.UserId == 1 && s.EndedAt == null));
            Assert.Equal(b.SessionId, db.Users.Single(u => u.UserId == 1).ActiveStudentSessionId);
            Assert.Equal("Mobile", db.StudentSessions.Single(s => s.SessionId == b.SessionId).DeviceType);
        }

        [Fact]
        public void Same_browser_keeps_its_device_id_and_is_not_reported_as_another_device()
        {
            var env = new Env();
            var first = env.SignIn(1);
            var again = env.SignIn(1, first.DeviceId);
            Assert.Equal(first.DeviceId, again.DeviceId);
            Assert.False(again.PreviousSessionEnded);
            Assert.Equal(StudentSessionStatus.Replaced, env.Check(1, first.SessionId));   // still only one active session
        }

        [Fact]
        public void Token_without_a_session_id_is_refused()
        {
            var env = new Env();
            env.SignIn(1);
            Assert.Equal(StudentSessionStatus.Ended, env.Check(1, null));
        }

        [Fact]
        public void Logout_ends_the_session_and_the_token_stops_working()
        {
            var env = new Env();
            var a = env.SignIn(1);
            using (var db = env.Db()) Assert.True(env.Sessions(db).EndAsync(a.SessionId, StudentSessionEndReasons.Logout, "Student").GetAwaiter().GetResult());
            Assert.Equal(StudentSessionStatus.Ended, env.Check(1, a.SessionId));
            using var db2 = env.Db();
            Assert.Null(db2.Users.Single(u => u.UserId == 1).ActiveStudentSessionId);
        }

        [Fact]
        public void Idle_session_expires()
        {
            var env = new Env();
            var a = env.SignIn(1);
            env.Clock.Now = env.Clock.Now.AddMinutes(121);
            env.Cache.Clear();
            Assert.Equal(StudentSessionStatus.Expired, env.Check(1, a.SessionId));
            Assert.Equal(StudentSessionStatus.Expired, env.Check(1, a.SessionId));
        }

        [Fact]
        public void Activity_keeps_the_session_alive()
        {
            var env = new Env();
            var a = env.SignIn(1);
            for (var i = 0; i < 4; i++)
            {
                env.Clock.Now = env.Clock.Now.AddMinutes(60);
                env.Cache.Clear();
                Assert.Null(env.Check(1, a.SessionId));
            }
        }

        [Fact]
        public void Password_change_ends_the_session()
        {
            var env = new Env();
            var a = env.SignIn(1);
            using (var db = env.Db()) { db.Users.Single(u => u.UserId == 1).PasswordHash = "hash-1-new"; db.SaveChanges(); }
            env.Cache.Clear();
            Assert.Equal(StudentSessionStatus.PasswordChanged, env.Check(1, a.SessionId));
        }

        [Fact]
        public void Deleted_account_is_refused()
        {
            var env = new Env();
            var a = env.SignIn(1);
            using (var db = env.Db()) { db.Users.Single(u => u.UserId == 1).IsDeleted = true; db.SaveChanges(); }
            env.Cache.Clear();
            Assert.Equal(StudentSessionStatus.AccountClosed, env.Check(1, a.SessionId));
        }

        [Fact]
        public void One_students_session_never_works_for_another_student()
        {
            var env = new Env();
            var a = env.SignIn(1);
            var b = env.SignIn(2);
            Assert.Equal(StudentSessionStatus.Ended, env.Check(2, a.SessionId));
            Assert.Null(env.Check(2, b.SessionId));
            Assert.Null(env.Check(1, a.SessionId));
        }

        [Fact]
        public void Three_devices_in_a_day_is_flagged_for_review()
        {
            var env = new Env();
            env.SignIn(1);
            env.SignIn(1);
            env.SignIn(1);
            using var db = env.Db();
            var events = db.StudentLoginEvents.Where(e => e.UserId == 1).OrderBy(e => e.Id).ToList();
            Assert.False(events[1].Suspicious);
            Assert.True(events[2].Suspicious);
        }

        [Fact]
        public void Force_logout_by_an_institute_only_reaches_its_own_students()
        {
            var env = new Env();
            var a = env.SignIn(1);   // institute 3
            using var db = env.Db();
            var admin = new StudentSecurityAdminService(db, env.Sessions(db), Options.Create(new StudentSessionOptions()), env.Clock);
            var rowId = db.StudentSessions.Single(s => s.SessionId == a.SessionId).Id;
            Assert.False(admin.RevokeAsync(4, rowId, "OrganizationAdmin:4").GetAwaiter().GetResult());
            Assert.Null(env.Check(1, a.SessionId));
            Assert.True(admin.RevokeAsync(3, rowId, "OrganizationAdmin:3").GetAwaiter().GetResult());
            Assert.Equal(StudentSessionStatus.Ended, env.Check(1, a.SessionId));
        }
    }
}
