using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Super Admin password recovery and account: codes are emailed, hashed,
    /// short-lived and limited; reset tokens die when the password changes;
    /// the dashboard counts statuses and months from real rows.
    /// </summary>
    public class SuperAdminAccountTests
    {
        private const string Email = "owner@platform.test";
        private const string Password = "Correct-Horse-42!";

        private sealed class Clock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private static IConfiguration Config() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "unit-test-signing-key-that-is-long-enough-for-hs256-0123456789",
        }).Build();

        private sealed class Env
        {
            public required TestHarness H;
            public required IMemoryCache Cache;
            public required List<string> Mail;
            public required Clock Clock;
            public SuperAdminAccountService New()
            {
                var db = H.FreshContext();
                var email = new Mock<IEmailService>();
                email.Setup(e => e.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                    .Callback<string, string, string>((_, _, body) => Mail.Add(body)).Returns(Task.CompletedTask);
                return new SuperAdminAccountService(db, email.Object, new PlatformAuditLogger(db, new HttpContextAccessor()),
                    Cache, Config(), NullLogger<SuperAdminAccountService>.Instance, Clock);
            }
            public string LastCode() => Regex.Match(Mail.Last(), @">(\d{6})<").Groups[1].Value;
        }

        private static Env Setup(TestHarness h)
        {
            h.Db.SuperAdmins.Add(new SuperAdmin { Email = Email, PasswordHash = new PasswordHasher<object>().HashPassword(new object(), Password), IsActive = true, FailedLoginCount = 3 });
            h.Db.SaveChanges();
            return new Env { H = h, Cache = new MemoryCache(new MemoryCacheOptions()), Mail = new List<string>(), Clock = new Clock() };
        }

        private static async Task<SuperAdmin> Admin(TestHarness h) => await h.FreshContext().SuperAdmins.AsNoTracking().SingleAsync();

        [Fact]
        public async Task Unknown_emails_get_no_code_and_no_hint()
        {
            using var h = new TestHarness();
            var env = Setup(h);

            await env.New().RequestPasswordResetAsync("someone.else@platform.test");

            Assert.Empty(env.Mail);
            Assert.False(await h.FreshContext().OtpVerifications.AnyAsync());
        }

        [Fact]
        public async Task Code_then_reset_sets_the_password_clears_lockout_and_kills_the_token()
        {
            using var h = new TestHarness();
            var env = Setup(h);

            await env.New().RequestPasswordResetAsync(" Owner@Platform.test ");
            var code = env.LastCode();
            Assert.Matches(@"^\d{6}$", code);
            var stored = await h.FreshContext().OtpVerifications.AsNoTracking().SingleAsync();
            Assert.NotEqual(code, stored.Otp);                       // only a hash is stored

            var token = await env.New().VerifyResetCodeAsync(Email, code);
            await env.New().ResetPasswordAsync(new SuperAdminResetPasswordDto
            {
                Email = Email, ResetToken = token, NewPassword = "Brand-New-Pass-77", ConfirmPassword = "Brand-New-Pass-77"
            });

            var admin = await Admin(h);
            Assert.NotEqual(PasswordVerificationResult.Failed, new PasswordHasher<object>().VerifyHashedPassword(new object(), admin.PasswordHash, "Brand-New-Pass-77"));
            Assert.Equal(0, admin.FailedLoginCount);

            // The same token can't be used again: it was bound to the old password hash.
            var reuse = await Assert.ThrowsAsync<SuperAdminAuthException>(() => env.New().ResetPasswordAsync(new SuperAdminResetPasswordDto
            {
                Email = Email, ResetToken = token, NewPassword = "Another-Pass-88!", ConfirmPassword = "Another-Pass-88!"
            }));
            Assert.Equal("INVALID_RESET", reuse.Code);
        }

        [Fact]
        public async Task Codes_expire_and_five_wrong_tries_lock_the_code()
        {
            using var h = new TestHarness();
            var env = Setup(h);
            await env.New().RequestPasswordResetAsync(Email);
            var code = env.LastCode();

            for (var i = 0; i < SuperAdminAccountService.MaxCodeAttempts; i++)
                await Assert.ThrowsAsync<SuperAdminAuthException>(() => env.New().VerifyResetCodeAsync(Email, "000000" == code ? "111111" : "000000"));

            var locked = await Assert.ThrowsAsync<SuperAdminAuthException>(() => env.New().VerifyResetCodeAsync(Email, code));
            Assert.Equal(429, locked.StatusCode);

            // A fresh code works again, but not after it expires.
            await env.New().RequestPasswordResetAsync(Email);
            var fresh = env.LastCode();
            env.Clock.Now = env.Clock.Now.Add(SuperAdminAccountService.CodeLifetime).AddSeconds(1);
            Assert.Equal("INVALID_CODE", (await Assert.ThrowsAsync<SuperAdminAuthException>(() => env.New().VerifyResetCodeAsync(Email, fresh))).Code);
        }

        [Fact]
        public async Task Weak_passwords_are_refused()
        {
            Assert.Equal("WEAK_PASSWORD", Assert.Throws<SuperAdminAuthException>(() => SuperAdminAccountService.ValidateNewPassword("Short1!", "Short1!")).Code);
            Assert.Equal("WEAK_PASSWORD", Assert.Throws<SuperAdminAuthException>(() => SuperAdminAccountService.ValidateNewPassword("alllowercase123!", "alllowercase123!")).Code);
            Assert.Equal("PASSWORD_MISMATCH", Assert.Throws<SuperAdminAuthException>(() => SuperAdminAccountService.ValidateNewPassword("Good-Password-12", "Good-Password-13")).Code);
            SuperAdminAccountService.ValidateNewPassword("Good-Password-12", "Good-Password-12");
            await Task.CompletedTask;
        }

        [Fact]
        public async Task Changing_the_password_needs_the_current_one_and_is_audited()
        {
            using var h = new TestHarness();
            var env = Setup(h);
            var id = (await Admin(h)).SuperAdminId;

            var wrong = await Assert.ThrowsAsync<SuperAdminAuthException>(() => env.New().ChangePasswordAsync(id, new SuperAdminChangePasswordDto
            {
                CurrentPassword = "not-it", NewPassword = "Brand-New-Pass-77", ConfirmPassword = "Brand-New-Pass-77"
            }));
            Assert.Equal("WRONG_PASSWORD", wrong.Code);

            await env.New().ChangePasswordAsync(id, new SuperAdminChangePasswordDto
            {
                CurrentPassword = Password, NewPassword = "Brand-New-Pass-77", ConfirmPassword = "Brand-New-Pass-77"
            });
            await env.New().LogoutAsync(id);

            var actions = await h.FreshContext().PlatformAuditLogs.AsNoTracking().Select(l => l.Action).ToListAsync();
            Assert.Contains("Password.ChangeRejected", actions);
            Assert.Contains("Password.Changed", actions);
            Assert.Contains("SignOut", actions);
            var profile = await env.New().GetProfileAsync(id);
            Assert.Equal(Email, profile.Email);
        }

        [Fact]
        public async Task Dashboard_reports_statuses_twelve_months_and_expired_subscriptions()
        {
            using var h = new TestHarness();
            var clock = new Clock();
            var now = clock.Now.UtcDateTime;
            var org2 = await h.Db.Organizations.SingleAsync(o => o.OrganizationId == 2);
            org2.Status = OrganizationStatus.Suspended;
            h.Db.Subscriptions.AddRange(
                new Subscription { OrganizationId = 1, PlanName = "Pro", Price = 4999, IsActive = true, StartDate = now.AddDays(-3), ExpiryDate = now.AddDays(5) },
                new Subscription { OrganizationId = 2, PlanName = "Basic", Price = 1999, IsActive = true, StartDate = now.AddMonths(-14), ExpiryDate = now.AddMonths(-2) });
            // Phase 4: revenue is verified platform payments only (not subscription prices).
            var plan = new SubscriptionPlan { PlanId = 1, Code = "PRO", Name = "Pro", MonthlyPrice = 4999 };
            var order = new SubscriptionOrder { OrderId = 1, OrderNumber = "SO-1", OrganizationId = 1, PlanId = 1, PlanCode = "PRO", PlanName = "Pro", TotalAmount = 4999 };
            h.Db.SubscriptionPlans.Add(plan);
            h.Db.SubscriptionOrders.Add(order);
            h.Db.SubscriptionPayments.AddRange(
                new SubscriptionPayment { PaymentId = 1, OrderId = 1, OrganizationId = 1, Utr = "UTR000000000001", Amount = 4999, Status = PlatformPaymentStatus.Verified, VerifiedAt = now.AddDays(-1) },
                new SubscriptionPayment { PaymentId = 2, OrderId = 1, OrganizationId = 1, Utr = "UTR000000000002", Amount = 4999, Status = PlatformPaymentStatus.Rejected, VerifiedAt = now.AddDays(-2) },
                new SubscriptionPayment { PaymentId = 3, OrderId = 1, OrganizationId = 1, Utr = "UTR000000000003", Amount = 1000, Status = PlatformPaymentStatus.Verified, VerifiedAt = now.AddMonths(-14) });
            h.Db.SaveChanges();

            var d = await new SuperAdminPlatformService(h.FreshContext(), clock).GetDashboardAsync();

            Assert.Equal(1, d.SuspendedOrganizations);
            Assert.Equal(1, d.ExpiredSubscriptions);           // org 2 has only an ended subscription
            Assert.Equal(12, d.MonthlyRevenue.Count);
            Assert.Equal("2026-11", d.MonthlyRevenue.Last().Month);
            Assert.Equal(4999m, d.MonthlyRevenue.Last().Value);
            Assert.Equal(4999m, d.SubscriptionRevenueLast12Months);
            Assert.Equal(4999m, d.SubscriptionRevenueThisMonth);
            Assert.Equal(5999m, d.SubscriptionRevenueTotal);   // rejected payment and prices not counted
            Assert.Equal("Pro", Assert.Single(d.PlanDistribution).Name);
            Assert.Equal("Pro", Assert.Single(d.UpcomingRenewals).PlanName);
            Assert.Equal(5, d.OrganizationStatus.Count);   // incl. Archived (Phase 3)
        }
    }
}
