using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services.Security;

namespace TalentSphereAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;
        private readonly IStudentSessionService? _studentSessions;

        private readonly TalentSphereAPI.Services.StaffAttendance.IStaffSessionService? _staffSessions;

        public AuthController(IAuthService authService, IStudentSessionService? studentSessions = null,
            TalentSphereAPI.Services.StaffAttendance.IStaffSessionService? staffSessions = null)
        {
            _authService = authService;
            _studentSessions = studentSessions;
            _staffSessions = staffSessions;
        }

        /// <summary>
        /// Signs the caller out on the server. For a student this ends their one active session, so the token
        /// stops working at once (before it would expire). Other roles have no server session; it simply succeeds.
        /// </summary>
        [Authorize]
        [HttpPost("logout")]
        public async Task<IActionResult> Logout(CancellationToken ct)
        {
            var sessionId = User.FindFirst(JwtService.SessionClaim)?.Value;
            if (User.IsInRole("Student") && sessionId != null && _studentSessions != null)
                await _studentSessions.EndAsync(sessionId, StudentSessionEndReasons.Logout, "Student", ct);
            // HRMS Phase 1 (D8): staff sessions end on sign-out too.
            else if (sessionId != null && _staffSessions != null &&
                     TalentSphereAPI.Services.Staff.StaffAccessGuard.IsEmployeeRole(User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value))
                await _staffSessions.EndAsync(sessionId, TalentSphereAPI.Services.StaffAttendance.StaffSessionEndReasons.Logout, ct);
            return Ok(new { success = true, message = "Signed out." });
        }

        /// <summary>
        /// Cheap "am I still signed in here?" check the student app calls about once a minute. The session check
        /// itself runs before this action: an ended session gets 401 with X-Session-Status.
        /// </summary>
        [Authorize]
        [HttpGet("session")]
        public IActionResult Session() => Ok(new { success = true, active = true });

        // ===========================
        // Register
        // ===========================

        [AllowAnonymous]
        [HttpPost("register")]
        public async Task<IActionResult> Register(
     [FromBody] RegisterDto dto)
        {
            var result = await _authService.RegisterAsync(dto);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        // ===========================
        // Login
        // ===========================

        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginDto dto)
        {
            var result = await _authService.LoginAsync(dto);

            if (!result.Success)
                return Unauthorized(result);

            return Ok(result);
        }

        // ===========================
        // Send OTP
        // ===========================

        [AllowAnonymous]
        [HttpPost("send-otp")]
        public async Task<IActionResult> SendOtp(SendOtpDto dto)
        {
            var result = await _authService.SendOtpAsync(dto);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        // ===========================
        // Verify OTP
        // ===========================

        [AllowAnonymous]
        [HttpPost("verify-otp")]
        public async Task<IActionResult> VerifyOtp(VerifyOtpDto dto)
        {
            var result = await _authService.VerifyOtpAsync(dto);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        // ===========================
        // Forgot Password
        // ===========================

        [AllowAnonymous]
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordDto dto)
        {
            var result = await _authService.ForgotPasswordAsync(dto);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        // ===========================
        // Reset Password
        // ===========================

        [AllowAnonymous]
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword(ResetPasswordDto dto)
        {
            var result = await _authService.ResetPasswordAsync(dto);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        // ===========================
        // Change Password — own account only (old password required)
        // ===========================

        [Authorize]
        [HttpPost("change-password/{userId}")]
        public async Task<IActionResult> ChangePassword(int userId, ChangePasswordDto dto)
        {
            if (Caller.UserId(User) != userId)
                return Forbid();

            var result = await _authService.ChangePasswordAsync(userId, dto);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        // ===========================
        // Get Profile — own, or a user of the caller's organization (org admin)
        // ===========================

        [Authorize]
        [HttpGet("profile/{userId}")]
        public async Task<IActionResult> GetProfile(int userId)
        {
            var profile = await _authService.GetProfileAsync(userId);

            if (profile == null || !CanManage(userId, profile.OrganizationId))
                return NotFound(new
                {
                    Success = false,
                    Message = "User not found."
                });

            return Ok(profile);
        }

        // ===========================
        // Update Profile — own, or a user of the caller's organization (org admin)
        // ===========================

        [Authorize]
        [HttpPut("profile/{userId}")]
        public async Task<IActionResult> UpdateProfile(int userId, UpdateProfileDto dto)
        {
            var existing = await _authService.GetProfileAsync(userId);
            if (existing == null || !CanManage(userId, existing.OrganizationId))
                return NotFound(new { Success = false, Message = "User not found." });

            var result = await _authService.UpdateProfileAsync(userId, dto);

            if (!result.Success)
                return BadRequest(result);

            return Ok(result);
        }

        // ===========================
        // Delete User — Super Admin, or the org admin of that user's organization
        // ===========================

        [Authorize(Roles = Caller.SuperAdminRole + "," + Caller.OrganizationAdminRole)]
        [HttpDelete("delete-user/{id}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var existing = await _authService.GetProfileAsync(id);
            if (existing == null || !(Caller.IsSuperAdmin(User) || SameOrganization(existing.OrganizationId)))
                return NotFound("User not found.");

            var result = await _authService.DeleteUserAsync(id);

            if (!result)
                return NotFound("User not found.");

            return Ok("User moved to Recycle Bin successfully.");
        }

        // ===========================
        // Get All Users — Super Admin sees all; an org admin sees only its organization
        // ===========================

        [Authorize(Roles = Caller.SuperAdminRole + "," + Caller.OrganizationAdminRole)]
        [HttpGet("users")]
        public async Task<IActionResult> GetAllUsers()
        {
            var users = await _authService.GetAllUsersAsync();

            if (!Caller.IsSuperAdmin(User))
            {
                var organizationId = Caller.OrganizationId(User);
                users = users.Where(u => organizationId.HasValue && u.OrganizationId == organizationId).ToList();
            }

            return Ok(users);
        }

        /// <summary>The caller's own account, or (org admin) a user in the caller's organization.</summary>
        private bool CanManage(int userId, int? targetOrganizationId) =>
            Caller.UserId(User) == userId ||
            (Caller.IsOrganizationAdmin(User) && SameOrganization(targetOrganizationId));

        private bool SameOrganization(int? targetOrganizationId) =>
            targetOrganizationId.HasValue && targetOrganizationId == Caller.OrganizationId(User);
    }
}
