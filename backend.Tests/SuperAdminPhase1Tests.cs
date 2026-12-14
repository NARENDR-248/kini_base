using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.SuperAdmin;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Super Admin Phase 1: only the SuperAdmins table can produce a Super Admin
    /// session, sign-in needs password + authenticator code, failures lock the
    /// account, and nothing is created from passwords in source code.
    /// </summary>
    public class SuperAdminPhase1Tests
    {
        private const string Email = "owner@platform.test";
        private const string Password = "Correct-Horse-42";

        private sealed class FixedClock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private static IConfiguration Config(Dictionary<string, string?>? extra = null)
        {
            var values = new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "unit-test-signing-key-that-is-long-enough-for-hs256-0123456789",
                ["Jwt:Issuer"] = "kini-tests",
                ["Jwt:Audience"] = "kini-tests",
                ["Jwt:DurationInMinutes"] = "60",
            };
            foreach (var kv in extra ?? new()) values[kv.Key] = kv.Value;
            return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        }

        private static (SuperAdminAuthService Service, FixedClock Clock, ApplicationDbContext Db) Auth(TestHarness h, FixedClock? clock = null)
        {
            clock ??= new FixedClock();
            var db = h.FreshContext();
            var config = Config();
            var service = new SuperAdminAuthService(db, new JwtService(config), new MfaSecretProtector(config),
                new PlatformAuditLogger(db, new HttpContextAccessor()), clock);
            return (service, clock, db);
        }

        private static SuperAdmin AddAdmin(TestHarness h, bool active = true)
        {
            var admin = new SuperAdmin
            {
                Email = Email,
                PasswordHash = new PasswordHasher<object>().HashPassword(new object(), Password),
                IsActive = active
            };
            h.Db.SuperAdmins.Add(admin);
            h.Db.SaveChanges();
            return admin;
        }

        private static ClaimsPrincipal Read(string jwt) =>
            new(new ClaimsIdentity(new JwtSecurityTokenHandler().ReadJwtToken(jwt).Claims, "test", ClaimTypes.Name, ClaimTypes.Role));

        private static byte[] SecretOf(TestHarness h, int id)
        {
            var stored = h.FreshContext().SuperAdmins.AsNoTracking().Single(a => a.SuperAdminId == id).MfaSecretEncrypted;
            return new MfaSecretProtector(Config()).Unprotect(stored)!;
        }

        private static async Task<SuperAdminAuthException> Fails(Func<Task> act) =>
            await Assert.ThrowsAsync<SuperAdminAuthException>(act);

        // ---------------- TOTP ----------------

        [Fact]
        public void Totp_matches_the_RFC_6238_test_vector()
        {
            // RFC 6238 Appendix B, SHA1, T = 59 s -> 94287082 (8 digits); 6-digit code = last 6.
            var secret = System.Text.Encoding.ASCII.GetBytes("12345678901234567890");
            Assert.Equal("287082", Totp.Code(secret, 59 / 30));
        }

        [Fact]
        public void Totp_accepts_one_step_of_drift_but_never_a_reused_step()
        {
            var secret = Totp.NewSecret();
            var now = new DateTimeOffset(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);
            var step = Totp.CurrentStep(now);

            Assert.Equal(step - 1, Totp.Verify(secret, Totp.Code(secret, step - 1), now, null));
            Assert.Null(Totp.Verify(secret, Totp.Code(secret, step - 2), now, null));
            Assert.Null(Totp.Verify(secret, Totp.Code(secret, step), now, lastUsedStep: step));
            Assert.Null(Totp.Verify(secret, "12345", now, null));
        }

        [Fact]
        public void Authenticator_secrets_are_stored_encrypted_and_round_trip()
        {
            var protector = new MfaSecretProtector(Config());
            var secret = Totp.NewSecret();
            var stored = protector.Protect(secret);

            Assert.DoesNotContain(Totp.ToBase32(secret), stored);
            Assert.Equal(secret, protector.Unprotect(stored));
            Assert.Null(new MfaSecretProtector(Config(new() { ["Jwt:Key"] = "a-different-key-entirely-0123456789-abcdefghijklmnop" })).Unprotect(stored));
        }

        // ---------------- Sign-in flow ----------------

        [Fact]
        public async Task First_sign_in_without_an_authenticator_only_allows_setup()
        {
            using var h = new TestHarness();
            AddAdmin(h);
            var (auth, _, _) = Auth(h);

            var result = await auth.LoginAsync(new SuperAdminLoginDto { Email = Email, Password = Password });

            Assert.True(result.MfaSetupRequired);
            Assert.False(result.MfaRequired);
            var claims = Read(result.Token!);
            Assert.True(claims.IsInRole("SuperAdmin"));
            Assert.Equal(SuperAdminPolicies.ScopeMfaSetup, claims.FindFirst(SuperAdminPolicies.ScopeClaim)?.Value);
        }

        [Fact]
        public async Task Setup_then_sign_in_needs_password_and_a_fresh_code()
        {
            using var h = new TestHarness();
            var admin = AddAdmin(h);
            var (auth, clock, _) = Auth(h);

            var setup = await auth.BeginMfaSetupAsync(admin.SuperAdminId);
            Assert.StartsWith("otpauth://totp/", setup.OtpAuthUri);
            var secret = SecretOf(h, admin.SuperAdminId);

            var enabled = await auth.EnableMfaAsync(admin.SuperAdminId, Totp.Code(secret, Totp.CurrentStep(clock.Now)));
            Assert.Equal(SuperAdminPolicies.ScopeFull, Read(enabled.Token!).FindFirst(SuperAdminPolicies.ScopeClaim)?.Value);

            // Next sign-in: the password alone gives only a challenge, never a session.
            clock.Now = clock.Now.AddMinutes(2);
            var (auth2, _, _) = Auth(h, clock);
            var first = await auth2.LoginAsync(new SuperAdminLoginDto { Email = Email, Password = Password });
            Assert.True(first.MfaRequired);
            Assert.Null(first.Token);
            Assert.True(Read(first.ChallengeToken!).IsInRole(SuperAdminPolicies.MfaChallengeRole));

            var code = Totp.Code(secret, Totp.CurrentStep(clock.Now));
            var session = await auth2.VerifyMfaAsync(admin.SuperAdminId, code);
            Assert.Equal(SuperAdminPolicies.ScopeFull, Read(session.Token!).FindFirst(SuperAdminPolicies.ScopeClaim)?.Value);

            // The same code cannot be used twice.
            var (auth3, _, _) = Auth(h, clock);
            var replay = await Fails(() => auth3.VerifyMfaAsync(admin.SuperAdminId, code));
            Assert.Equal("INVALID_CODE", replay.Code);
        }

        [Fact]
        public async Task Unknown_email_and_wrong_password_get_the_same_answer()
        {
            using var h = new TestHarness();
            AddAdmin(h);
            var (auth, _, _) = Auth(h);

            var unknown = await Fails(() => auth.LoginAsync(new SuperAdminLoginDto { Email = "nobody@platform.test", Password = Password }));
            var wrong = await Fails(() => auth.LoginAsync(new SuperAdminLoginDto { Email = Email, Password = "wrong-password" }));

            Assert.Equal((401, "INVALID_CREDENTIALS", unknown.Message), (wrong.StatusCode, wrong.Code, wrong.Message));
        }

        [Fact]
        public async Task Five_failures_lock_the_account_even_for_the_right_password()
        {
            using var h = new TestHarness();
            AddAdmin(h);
            var clock = new FixedClock();

            for (var i = 1; i <= 4; i++)
            {
                var (a, _, _) = Auth(h, clock);
                Assert.Equal(401, (await Fails(() => a.LoginAsync(new SuperAdminLoginDto { Email = Email, Password = "nope" }))).StatusCode);
            }
            var (fifth, _, _) = Auth(h, clock);
            Assert.Equal(423, (await Fails(() => fifth.LoginAsync(new SuperAdminLoginDto { Email = Email, Password = "nope" }))).StatusCode);

            var (locked, _, _) = Auth(h, clock);
            Assert.Equal("ACCOUNT_LOCKED", (await Fails(() => locked.LoginAsync(new SuperAdminLoginDto { Email = Email, Password = Password }))).Code);

            clock.Now = clock.Now.Add(SuperAdminAuthService.LockoutDuration).AddSeconds(1);
            var (later, _, _) = Auth(h, clock);
            Assert.True((await later.LoginAsync(new SuperAdminLoginDto { Email = Email, Password = Password })).MfaSetupRequired);
        }

        [Fact]
        public async Task An_inactive_account_cannot_sign_in()
        {
            using var h = new TestHarness();
            AddAdmin(h, active: false);
            var (auth, _, _) = Auth(h);

            Assert.Equal("ACCOUNT_INACTIVE", (await Fails(() => auth.LoginAsync(new SuperAdminLoginDto { Email = Email, Password = Password }))).Code);
        }

        [Fact]
        public async Task Sign_in_events_are_audited_without_secrets()
        {
            using var h = new TestHarness();
            AddAdmin(h);
            var (auth, _, _) = Auth(h);

            await Fails(() => auth.LoginAsync(new SuperAdminLoginDto { Email = Email, Password = "wrong-password" }));
            await auth.LoginAsync(new SuperAdminLoginDto { Email = Email, Password = Password });

            var logs = await h.FreshContext().PlatformAuditLogs.AsNoTracking().OrderBy(l => l.PlatformAuditLogId).ToListAsync();
            Assert.Equal(new[] { "SignIn.Failed", "SignIn.MfaSetupRequired" }, logs.Select(l => l.Action));
            Assert.All(logs, l => Assert.DoesNotContain("wrong-password", l.Details ?? ""));
            Assert.All(logs, l => Assert.DoesNotContain(Password, l.Details ?? ""));
        }

        // ---------------- Privilege boundaries ----------------

        [Theory]
        [InlineData("SuperAdmin")]
        [InlineData("superadmin")]
        [InlineData("SuperAdminMfaChallenge")]
        public void Ordinary_logins_can_never_be_issued_a_Super_Admin_token(string role)
        {
            var jwt = new JwtService(Config());
            Assert.Throws<UnauthorizedAccessException>(() => jwt.GenerateToken(1, "x@test", role, 1));
        }

        [Fact]
        public void Public_registration_cannot_choose_the_Super_Admin_or_HR_roles()
        {
            Assert.DoesNotContain(UserRole.SuperAdmin, AuthService.SelfRegistrationRoles);
            Assert.DoesNotContain(UserRole.HR, AuthService.SelfRegistrationRoles);
            Assert.Contains(UserRole.Student, AuthService.SelfRegistrationRoles);
            Assert.Contains(UserRole.Organization, AuthService.SelfRegistrationRoles);
        }

        [Fact]
        public async Task A_Super_Admin_token_never_borrows_an_organization_users_permissions()
        {
            using var h = new TestHarness();
            var handler = new PermissionAuthorizationHandler(h.FreshContext());
            var superAdmin = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "1"),
                new Claim(ClaimTypes.Role, "SuperAdmin"),
            }, "test"));
            var requirement = new PermissionRequirement("Courses", "view");
            var context = new AuthorizationHandlerContext(new[] { requirement }, superAdmin, null);

            await handler.HandleAsync(context);

            Assert.False(context.HasSucceeded);
        }

        // ---------------- Seeding ----------------

        [Fact]
        public async Task No_Super_Admin_is_created_unless_configured()
        {
            using var h = new TestHarness();
            await DbSeeder.SeedSuperAdminAsync(h.FreshContext(), Config(), NullLogger.Instance);
            Assert.False(await h.FreshContext().SuperAdmins.AnyAsync());

            await DbSeeder.SeedSuperAdminAsync(h.FreshContext(),
                Config(new() { [DbSeeder.EmailSetting] = Email, [DbSeeder.InitialPasswordSetting] = "short" }), NullLogger.Instance);
            Assert.False(await h.FreshContext().SuperAdmins.AnyAsync());

            await DbSeeder.SeedSuperAdminAsync(h.FreshContext(),
                Config(new() { [DbSeeder.EmailSetting] = Email, [DbSeeder.InitialPasswordSetting] = Password }), NullLogger.Instance);
            var admin = await h.FreshContext().SuperAdmins.SingleAsync();
            Assert.Equal(Email, admin.Email);
            Assert.NotEqual(Password, admin.PasswordHash);
            Assert.False(admin.MfaEnabled);
        }

        // ---------------- Dashboard ----------------

        [Fact]
        public async Task Dashboard_counts_only_current_subscriptions_as_active()
        {
            using var h = new TestHarness();
            var clock = new FixedClock();
            var now = clock.Now.UtcDateTime;
            h.Db.Subscriptions.AddRange(
                new Subscription { OrganizationId = 1, PlanName = "Pro", Price = 4999, IsActive = true, StartDate = now.AddDays(-10), ExpiryDate = now.AddDays(10) },   // active, expiring soon
                new Subscription { OrganizationId = 2, PlanName = "Basic", Price = 1999, IsActive = true, StartDate = now.AddMonths(-13), ExpiryDate = now.AddDays(-5) } // expired
            );
            h.Db.SaveChanges();

            var dto = await new SuperAdminPlatformService(h.FreshContext(), clock).GetDashboardAsync();

            Assert.Equal(1, dto.ActiveSubscriptions);
            Assert.Equal(1, dto.ActiveOrganizations);
            Assert.Equal(1, dto.ExpiringSubscriptions);
            // Phase 4: revenue is money actually collected (verified payments), never subscription prices.
            Assert.Equal(0m, dto.SubscriptionRevenueThisMonth);
            Assert.Equal(0m, dto.SubscriptionRevenueTotal);
            Assert.Equal(await h.FreshContext().Organizations.CountAsync(), dto.TotalOrganizations);
        }
    }
}
