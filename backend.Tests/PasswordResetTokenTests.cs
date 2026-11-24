using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.DTOs;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Helpers;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interfaces;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Two-screen forgot password: verify-otp issues a reset-only token, reset-password consumes it.</summary>
    public class PasswordResetTokenTests
    {
        private const string Email = "reset.user@example.com";
        private const string NewPassword = "N3w-Passw0rd!";

        private static int SeedUser(TestHarness h)
        {
            var user = new User
            {
                OrganizationId = 1,
                FirstName = "Reset",
                LastName = "User",
                Email = Email,
                Role = UserRole.Student,
                PasswordHash = PasswordHelper.HashPassword("Old-Passw0rd!"),
                CreatedDate = DateTime.UtcNow
            };
            h.Db.Users.Add(user);
            h.Db.OtpVerifications.Add(new OtpVerification
            {
                Identifier = Email,
                OtpType = "Email",
                Otp = "123456",
                ExpiryTime = DateTime.UtcNow.AddMinutes(5),
                CreatedDate = DateTime.UtcNow
            });
            h.Db.SaveChanges();
            return user.UserId;
        }

        private static AuthService Auth(TestHarness h)
        {
            var db = h.FreshContext();
            return new AuthService(new AuthRepository(db), Mock.Of<IJwtService>(), Mock.Of<IEmailService>(),
                Mock.Of<ISmsService>(), new PasswordResetTokenService(db));
        }

        private static async Task<string> VerifyAsync(TestHarness h)
        {
            var result = await Auth(h).VerifyOtpAsync(new VerifyOtpDto { Identifier = Email, OtpType = "Email", Otp = "123456" });
            var verified = Assert.IsType<VerifyOtpResponseDto>(result);
            Assert.True(verified.Success);
            Assert.False(string.IsNullOrWhiteSpace(verified.ResetToken));
            Assert.True(verified.ResetTokenExpiresAt > DateTime.UtcNow);
            return verified.ResetToken!;
        }

        private static ResetPasswordDto Reset(string token, string identifier = Email) => new()
        {
            Identifier = identifier, ResetToken = token, NewPassword = NewPassword, ConfirmPassword = NewPassword
        };

        [Fact]
        public async Task Verified_code_returns_reset_token_that_resets_the_password_once()
        {
            using var h = new TestHarness();
            var userId = SeedUser(h);
            var token = await VerifyAsync(h);

            await using (var db = h.FreshContext())
            {
                var stored = await db.PasswordSetupTokens.SingleAsync();
                Assert.Equal(PasswordSetupTokenPurpose.PasswordReset, stored.Purpose);
                Assert.NotEqual(token, stored.TokenHash);                  // only the hash is stored
            }

            var first = await Auth(h).ResetPasswordAsync(Reset(token));
            Assert.True(first.Success);
            await using (var db = h.FreshContext())
                Assert.True(PasswordHelper.VerifyPassword(NewPassword, (await db.Users.FindAsync(userId))!.PasswordHash));

            var replay = await Auth(h).ResetPasswordAsync(Reset(token));
            Assert.False(replay.Success);
        }

        [Fact]
        public async Task Reset_token_is_bound_to_its_account()
        {
            using var h = new TestHarness();
            var userId = SeedUser(h);
            var token = await VerifyAsync(h);

            var result = await Auth(h).ResetPasswordAsync(Reset(token, identifier: "someone.else@example.com"));
            Assert.False(result.Success);
            await using var db = h.FreshContext();
            Assert.False(PasswordHelper.VerifyPassword(NewPassword, (await db.Users.FindAsync(userId))!.PasswordHash));
        }

        [Fact]
        public async Task Expired_or_unknown_token_is_refused()
        {
            using var h = new TestHarness();
            SeedUser(h);
            var token = await VerifyAsync(h);
            await using (var db = h.FreshContext())
            {
                (await db.PasswordSetupTokens.SingleAsync()).ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
                await db.SaveChangesAsync();
            }

            Assert.False((await Auth(h).ResetPasswordAsync(Reset(token))).Success);
            Assert.False((await Auth(h).ResetPasswordAsync(Reset("not-a-real-token"))).Success);
        }

        [Fact]
        public async Task Reset_token_cannot_be_used_as_an_account_setup_link()
        {
            using var h = new TestHarness();
            SeedUser(h);
            var token = await VerifyAsync(h);
            var ex = await Assert.ThrowsAsync<EnrollmentWorkflowException>(() => h.SetupService().InspectAsync(token));
            Assert.Equal("SETUP_LINK_INVALID", ex.Code);
        }

        [Fact]
        public void Validator_accepts_token_requests_without_otp_fields()
        {
            var validator = new TalentSphereAPI.Validators.ResetPasswordValidator();
            Assert.True(validator.Validate(Reset("token")).IsValid);
            Assert.False(validator.Validate(new ResetPasswordDto
            {
                Identifier = Email, NewPassword = NewPassword, ConfirmPassword = NewPassword
            }).IsValid);                                                       // neither token nor OTP
        }
    }
}
