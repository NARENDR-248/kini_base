using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TalentSphereAPI.DTOs.SuperAdmin;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interfaces;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Super Admin sign-in: password, then a 6-digit authenticator code.
    /// The first sign-in without an authenticator only allows setting one up.
    /// </summary>
    [ApiController]
    [Route("api/v1/SuperAdmin")]
    public class SuperAdminAuthController : ControllerBase
    {
        private readonly ISuperAdminAuthService _service;
        private readonly ISuperAdminAccountService _account;

        public SuperAdminAuthController(ISuperAdminAuthService service, ISuperAdminAccountService account)
        {
            _service = service;
            _account = account;
        }

        // POST /api/v1/SuperAdmin/login  — password step
        [HttpPost("login")]
        [HttpPost("/api/v1/super-admin/login")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitPolicies.SuperAdminSignIn)]
        public Task<IActionResult> Login([FromBody] SuperAdminLoginDto dto, CancellationToken ct) =>
            Run(async () => Ok(await _service.LoginAsync(dto, ct)));

        // POST /api/v1/SuperAdmin/login/mfa  — code step; Bearer = the challenge token
        [HttpPost("login/mfa")]
        [Authorize(Roles = SuperAdminPolicies.MfaChallengeRole)]
        [EnableRateLimiting(RateLimitPolicies.SuperAdminSignIn)]
        public Task<IActionResult> VerifyMfa([FromBody] SuperAdminMfaCodeDto dto, CancellationToken ct) =>
            Run(async () => Ok(await _service.VerifyMfaAsync(CurrentId(), dto.Code, ct)));

        // POST /api/v1/SuperAdmin/mfa/setup  — new authenticator secret (QR)
        [HttpPost("mfa/setup")]
        [Authorize(Roles = JwtService.SuperAdminRole)]
        public Task<IActionResult> BeginMfaSetup(CancellationToken ct) =>
            Run(async () =>
            {
                Response.Headers.CacheControl = "no-store";
                return Ok(await _service.BeginMfaSetupAsync(CurrentId(), ct));
            });

        // POST /api/v1/SuperAdmin/mfa/enable  — confirm the first code
        [HttpPost("mfa/enable")]
        [Authorize(Roles = JwtService.SuperAdminRole)]
        [EnableRateLimiting(RateLimitPolicies.SuperAdminSignIn)]
        public Task<IActionResult> EnableMfa([FromBody] SuperAdminMfaCodeDto dto, CancellationToken ct) =>
            Run(async () => Ok(await _service.EnableMfaAsync(CurrentId(), dto.Code, ct)));

        // ---------------- Password recovery (anonymous) ----------------

        // POST /api/v1/SuperAdmin/password/forgot  { email } — always 202
        [HttpPost("password/forgot")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitPolicies.SuperAdminSignIn)]
        public Task<IActionResult> ForgotPassword([FromBody] SuperAdminForgotPasswordDto dto, CancellationToken ct) =>
            Run(async () =>
            {
                await _account.RequestPasswordResetAsync(dto.Email, ct);
                return Accepted(new { success = true, message = "If this email belongs to a Super Admin, a reset code has been sent." });
            });

        // POST /api/v1/SuperAdmin/password/verify-code  { email, code } → { resetToken }
        [HttpPost("password/verify-code")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitPolicies.SuperAdminSignIn)]
        public Task<IActionResult> VerifyResetCode([FromBody] SuperAdminVerifyResetCodeDto dto, CancellationToken ct) =>
            Run(async () =>
            {
                Response.Headers.CacheControl = "no-store";
                return Ok(new { success = true, resetToken = await _account.VerifyResetCodeAsync(dto.Email, dto.Code, ct) });
            });

        // POST /api/v1/SuperAdmin/password/reset  { email, resetToken, newPassword, confirmPassword }
        [HttpPost("password/reset")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitPolicies.SuperAdminSignIn)]
        public Task<IActionResult> ResetPassword([FromBody] SuperAdminResetPasswordDto dto, CancellationToken ct) =>
            Run(async () =>
            {
                await _account.ResetPasswordAsync(dto, ct);
                return Ok(new { success = true, message = "Password reset. Sign in with your new password and your authenticator code." });
            });

        // ---------------- Signed-in account (full session) ----------------

        [HttpGet("profile")]
        [Authorize(Roles = JwtService.SuperAdminRole)]
        public Task<IActionResult> Profile(CancellationToken ct) =>
            Run(async () => Ok(await _account.GetProfileAsync(CurrentId(), ct)));

        [HttpPost("password/change")]
        [Authorize(Roles = JwtService.SuperAdminRole)]
        [EnableRateLimiting(RateLimitPolicies.SuperAdminSignIn)]
        public Task<IActionResult> ChangePassword([FromBody] SuperAdminChangePasswordDto dto, CancellationToken ct) =>
            Run(async () =>
            {
                await _account.ChangePasswordAsync(CurrentId(), dto, ct);
                return Ok(new { success = true, message = "Password changed." });
            });

        [HttpPost("logout")]
        [Authorize(Roles = JwtService.SuperAdminRole)]
        public Task<IActionResult> Logout(CancellationToken ct) =>
            Run(async () =>
            {
                await _account.LogoutAsync(CurrentId(), ct);
                return Ok(new { success = true });
            });

        private int CurrentId() =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? id
                : throw new SuperAdminAuthException(401, "SESSION_INVALID", "Your session has ended. Please sign in again.");

        private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (SuperAdminAuthException ex)
            {
                return StatusCode(ex.StatusCode, new { success = false, code = ex.Code, message = ex.Message });
            }
        }
    }
}
