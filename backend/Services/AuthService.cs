using TalentSphereAPI.Services.Security;


using TalentSphereAPI.DTOs;
using TalentSphereAPI.Helpers;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interfaces;

namespace TalentSphereAPI.Services
{
    public class AuthService : IAuthService
    {
        private readonly IAuthRepository _authRepository;
        private readonly IJwtService _jwtService;
        private readonly IEmailService _emailService;
        private readonly ISmsService _smsService;
        private readonly IPasswordResetTokenService? _resetTokens;

        private readonly IOrganizationAccessGuard? _organizationGuard;
        private readonly IStudentSessionService? _studentSessions;
        private readonly TalentSphereAPI.Data.ApplicationDbContext? _db;
        private readonly TalentSphereAPI.Services.StaffAttendance.IStaffSessionService? _staffSessions;

        public AuthService(
            IAuthRepository authRepository,
            IJwtService jwtService,
            IEmailService emailService,
            ISmsService smsService,
            IPasswordResetTokenService? resetTokens = null,
            IOrganizationAccessGuard? organizationGuard = null,
            IStudentSessionService? studentSessions = null,
            TalentSphereAPI.Data.ApplicationDbContext? db = null,
            TalentSphereAPI.Services.StaffAttendance.IStaffSessionService? staffSessions = null)
        {
            _db = db;
            _staffSessions = staffSessions;
            _studentSessions = studentSessions;
            _resetTokens = resetTokens;
            _organizationGuard = organizationGuard;
            _authRepository = authRepository;
            _jwtService = jwtService;
            _emailService = emailService;
            _smsService = smsService;
        }
        private static string GenerateOtp()
        {
            return Random.Shared.Next(100000, 999999).ToString();
        }


        /// <summary>
        /// Roles anyone may pick on the public sign-up form: students and institutes (organization
        /// onboarding). Every staff role (HR, Mentor and the legacy employee roles) and SuperAdmin is created
        /// only through the institute's employee management, never chosen by the person registering.
        /// </summary>
        public static readonly IReadOnlySet<UserRole> SelfRegistrationRoles = new HashSet<UserRole>
        {
            UserRole.Student,
            UserRole.Organization,
        };

        public async Task<LoginResponseDto> RegisterAsync(RegisterDto dto)
        {
            if (!SelfRegistrationRoles.Contains(dto.Role))
            {
                return new LoginResponseDto
                {
                    Success = false,
                    Message = "This account type cannot be created through registration."
                };
            }

            // ===========================
            // Check Duplicate Email
            // ===========================
            if (!string.IsNullOrWhiteSpace(dto.Email))
            {
                if (await _authRepository.EmailExistsAsync(dto.Email))
                {
                    return new LoginResponseDto
                    {
                        Success = false,
                        Message = "Email already exists."
                    };
                }
            }

            // ===========================
            // Check Duplicate Phone
            // ===========================
            if (!string.IsNullOrWhiteSpace(dto.Phone))
            {
                if (await _authRepository.PhoneExistsAsync(dto.Phone))
                {
                    return new LoginResponseDto
                    {
                        Success = false,
                        Message = "Phone number already exists."
                    };
                }
            }

            // ===========================
            // Check Verified OTP
            // ===========================
            string identifier = !string.IsNullOrWhiteSpace(dto.Email)
                ? dto.Email.Trim()
                : dto.Phone!.Trim();

            string otpType = !string.IsNullOrWhiteSpace(dto.Email)
                ? "Email"
                : "Mobile";

            var verifiedOtp = await _authRepository.GetVerifiedOtpAsync(
                identifier,
                otpType);

            if (verifiedOtp == null)
            {
                return new LoginResponseDto
                {
                    Success = false,
                    Message = "Please verify OTP before registration."
                };
            }

            // ===========================
            // Create User
            // ===========================
            var user = new User
            {
                FirstName = dto.FirstName.Trim(),
                LastName = dto.LastName.Trim(),

                Email = string.IsNullOrWhiteSpace(dto.Email)
                            ? null
                            : dto.Email.Trim(),

                Phone = string.IsNullOrWhiteSpace(dto.Phone)
                            ? null
                            : dto.Phone.Trim(),

                PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),

                Role = dto.Role,

                IsEmailVerified = !string.IsNullOrWhiteSpace(dto.Email),

                IsPhoneVerified = !string.IsNullOrWhiteSpace(dto.Phone),

                CreatedDate = DateTime.UtcNow
            };

            var result = await _authRepository.RegisterAsync(user);

            if (!result)
            {
                return new LoginResponseDto
                {
                    Success = false,
                    Message = "Registration failed."
                };
            }

            // Remove OTP after successful registration
            await _authRepository.DeleteOtpAsync(identifier, otpType);

            return new LoginResponseDto
            {
                Success = true,
                Message = "Registration completed successfully."
            };
        }

      
public async Task<LoginResponseDto> LoginAsync(LoginDto dto)
        {
            // ============================================================
            // 1. Validate Identifier
            // ============================================================

            if (string.IsNullOrWhiteSpace(dto.Identifier))
            {
                return new LoginResponseDto
                {
                    Success = false,
                    Message = "Email or phone is required."
                };
            }

            // ============================================================
            // 2. Validate Password
            // ============================================================

            if (string.IsNullOrWhiteSpace(dto.Password))
            {
                return new LoginResponseDto
                {
                    Success = false,
                    Message = "Password is required."
                };
            }

            // ============================================================
            // 3. Clean Identifier
            // ============================================================

            var identifier = dto.Identifier.Trim();

            // ============================================================
            // 4. Find User
            // ============================================================

            var user =
                await _authRepository.GetByIdentifierAsync(
                    identifier);

            if (user == null)
            {
                return new LoginResponseDto
                {
                    Success = false,
                    Message = "Invalid credentials."
                };
            }

            // ============================================================
            // 5. Check Deleted User
            // ============================================================

            if (user.IsDeleted)
            {
                return new LoginResponseDto
                {
                    Success = false,
                    Message = "This account has been deleted."
                };
            }

            // ============================================================
            // 6. Check Password
            // ============================================================

            bool passwordValid;

            try
            {
                passwordValid =
                    PasswordHelper.VerifyPassword(
                        dto.Password,
                        user.PasswordHash);
            }
            catch
            {
                passwordValid = false;
            }

            if (!passwordValid)
            {
                if (user.Role == UserRole.Student && _studentSessions != null)
                    await _studentSessions.RecordFailedAsync(user, "WrongPassword");
                return new LoginResponseDto
                {
                    Success = false,
                    Message = "Invalid credentials."
                };
            }

            // ============================================================
            // 7. Resolve Student ID
            // ============================================================
            //
            // Users.UserId and Students.StudentId are different IDs.
            //
            // Example:
            // Users.UserId       = 15
            // Students.StudentId = 5
            //
            // We keep UserId as the universal JWT identity and add
            // StudentId as a separate claim for Student accounts.
            // ============================================================

            int? studentId = null;

            if (user.Role.ToString().Equals(
                "Student",
                StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(user.Email))
                {
                    return new LoginResponseDto
                    {
                        Success = false,
                        Message = "Student email is missing."
                    };
                }

                var student =
                    await _authRepository.GetStudentByEmailAsync(
                        user.Email.Trim());

                if (student == null)
                {
                    return new LoginResponseDto
                    {
                        Success = false,
                        Message =
                            "Student profile was not found for this account."
                    };
                }

                if (student.IsDeleted)
                {
                    return new LoginResponseDto
                    {
                        Success = false,
                        Message =
                            "The student profile has been deleted."
                    };
                }

                studentId = student.StudentId;
            }

            // Members of a pending, suspended or rejected institute cannot sign in.
            if (_organizationGuard != null)
            {
                try
                {
                    await _organizationGuard.EnsureActiveAsync(user.OrganizationId);
                }
                catch (OrganizationAccessException ex)
                {
                    return new LoginResponseDto { Success = false, Message = ex.Message };
                }
            }

            // HRMS Phase 0: a resigned or deactivated HR/Mentor employee cannot sign in. Checked uncached so
            // a status change applies to the very next sign-in attempt.
            if (_db != null &&
                TalentSphereAPI.Services.Staff.StaffAccessGuard.IsEmployeeRole(user.Role.ToString()) &&
                await TalentSphereAPI.Services.Staff.StaffAccessGuard.IsBlockedAsync(_db, user.UserId))
            {
                return new LoginResponseDto { Success = false, Message = TalentSphereAPI.Services.Staff.StaffStatus.BlockedMessage };
            }

            // ============================================================
            // 8. Generate JWT
            // ============================================================

            // Phase 7I: a student gets ONE active session; this sign-in ends any other device's.
            StudentSessionStart? session = null;
            if (user.Role == UserRole.Student && _studentSessions != null)
                session = await _studentSessions.StartAsync(user);

            // HRMS Phase 1 (D8): every staff sign-in is recorded; with the institute's single-session switch on it
            // ends the staff member's other sessions.
            TalentSphereAPI.Services.StaffAttendance.StaffSessionStart? staffSession = null;
            if (session == null && _staffSessions != null && user.OrganizationId != null &&
                TalentSphereAPI.Services.Staff.StaffAccessGuard.IsEmployeeRole(user.Role.ToString()))
                staffSession = await _staffSessions.StartAsync(user);

            var token = session != null
                ? _jwtService.GenerateStudentToken(user.UserId, user.Email ?? user.Phone ?? string.Empty, user.OrganizationId, studentId, session.SessionId)
                : staffSession != null
                ? _jwtService.GenerateStaffToken(user.UserId, user.Email ?? user.Phone ?? string.Empty, user.Role.ToString(), user.OrganizationId, staffSession.SessionId)
                : _jwtService.GenerateToken(
                    user.UserId,
                    user.Email ?? user.Phone ?? string.Empty,
                    user.Role.ToString(),
                    user.OrganizationId,
                    studentId);

            // ============================================================
            // 9. Return Login Response
            // ============================================================

            return new LoginResponseDto
            {
                Success = true,
                Message = "Login successful.",
                Token = token,
                Role = user.Role.ToString(),

                // This remains UserId.
                // Do NOT change this to StudentId.
                UserId = user.UserId,

                Name = $"{user.FirstName} {user.LastName}",
                Email = user.Email ?? string.Empty,
                DeviceId = session?.DeviceId ?? staffSession?.DeviceId,
                PreviousSessionEnded = session?.PreviousSessionEnded ?? staffSession?.PreviousSessionEnded
            };
        }

        public async Task<ApiResponseDto> SendOtpAsync(SendOtpDto dto)
        {
            // Generate 6-digit OTP
            var otp = new Random().Next(100000, 999999).ToString();

            var otpVerification = new OtpVerification
            {
                Identifier = dto.Identifier.Trim(),
                OtpType = dto.OtpType.Trim(),
                Otp = otp,
                ExpiryTime = DateTime.UtcNow.AddMinutes(5),
                IsVerified = false,
                CreatedDate = DateTime.UtcNow
            };

            var saved = await _authRepository.SaveOtpAsync(otpVerification);

            if (!saved)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "Unable to generate OTP."
                };
            }

            if (dto.OtpType.Equals("Email", StringComparison.OrdinalIgnoreCase))
            {
                await _emailService.SendOtpAsync(dto.Identifier, otp);
            }
            else if (dto.OtpType.Equals("Mobile", StringComparison.OrdinalIgnoreCase))
            {
                await _smsService.SendOtpAsync(dto.Identifier, otp);
            }
            else
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "Invalid OTP type."
                };
            }

            return new ApiResponseDto
            {
                Success = true,
                Message = "OTP sent successfully."
            };
        }
        public async Task<ApiResponseDto> VerifyOtpAsync(VerifyOtpDto dto)
        {
            var otpRecord = await _authRepository.GetOtpAsync(
                dto.Identifier,
                dto.OtpType);

            if (otpRecord == null)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "OTP not found."
                };
            }

            if (otpRecord.IsVerified)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "OTP is already verified."
                };
            }

            if (otpRecord.ExpiryTime < DateTime.UtcNow)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "OTP has expired."
                };
            }

            if (otpRecord.Otp != dto.Otp)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "Invalid OTP."
                };
            }

            var verified = await _authRepository.VerifyOtpAsync(
                dto.Identifier,
                dto.Otp,
                dto.OtpType);

            if (!verified)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "OTP verification failed."
                };
            }

            var response = new VerifyOtpResponseDto
            {
                Success = true,
                Message = "OTP verified successfully."
            };

            // The code is now consumed, so hand back reset-only authorization for
            // the two-screen forgot-password flow (other callers ignore it).
            if (_resetTokens != null)
            {
                var issued = await _resetTokens.IssueAsync(dto.Identifier);
                if (issued is { } reset)
                {
                    response.ResetToken = reset.Token;
                    response.ResetTokenExpiresAt = reset.ExpiresAt;
                }
            }

            return response;
        }
        public async Task<ApiResponseDto> ForgotPasswordAsync(ForgotPasswordDto dto)
        {
            // Check whether the user exists
            var user = await _authRepository.GetByIdentifierAsync(dto.Identifier);

            if (user == null)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "User not found."
                };
            }

            // Generate OTP
            var otp = GenerateOtp();

            var otpVerification = new OtpVerification
            {
                Identifier = dto.Identifier.Trim(),
                OtpType = dto.OtpType.Trim(),
                Otp = otp,
                ExpiryTime = DateTime.UtcNow.AddMinutes(5),
                IsVerified = false,
                CreatedDate = DateTime.UtcNow
            };

            // Save OTP
            var saved = await _authRepository.SaveOtpAsync(otpVerification);

            if (!saved)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "Failed to generate OTP."
                };
            }

            // Send OTP
            if (dto.OtpType.Equals("Email", StringComparison.OrdinalIgnoreCase))
            {
                await _emailService.SendOtpAsync(dto.Identifier, otp);
            }
            else if (dto.OtpType.Equals("Mobile", StringComparison.OrdinalIgnoreCase))
            {
                await _smsService.SendOtpAsync(dto.Identifier, otp);
            }
            else
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "Invalid OTP Type."
                };
            }

            return new ApiResponseDto
            {
                Success = true,
                Message = "OTP sent successfully."
            };
        }
        public async Task<ApiResponseDto> ResetPasswordAsync(ResetPasswordDto dto)
        {
            // Check Password and Confirm Password
            if (dto.NewPassword != dto.ConfirmPassword)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "New Password and Confirm Password do not match."
                };
            }

            // Two-screen flow: verify-otp already consumed the code and issued a
            // reset token. The token path never falls back to the OTP path.
            if (!string.IsNullOrWhiteSpace(dto.ResetToken))
            {
                if (_resetTokens == null)
                    return new ApiResponseDto { Success = false, Message = "Password reset is not available." };
                return await _resetTokens.ResetAsync(dto.Identifier, dto.ResetToken, dto.NewPassword);
            }

            // Get OTP Record
            var otpRecord = await _authRepository.GetOtpAsync(
                dto.Identifier,
               dto.OtpType);

            if (otpRecord == null)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "OTP not found."
                };
            }

            // OTP Already Used
            if (otpRecord.IsVerified)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "OTP has already been used."
                };
            }

            // OTP Expired
            if (otpRecord.ExpiryTime < DateTime.UtcNow)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "OTP has expired."
                };
            }

            // OTP Mismatch
            if (otpRecord.Otp != dto.Otp)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "Invalid OTP."
                };
            }

            // Mark OTP Verified
            await _authRepository.VerifyOtpAsync(
                dto.Identifier,
                dto.Otp,
                otpRecord.OtpType);

            // Reset Password
            var updated = await _authRepository.ResetPasswordAsync(
                dto.Identifier,
                dto.NewPassword);

            if (!updated)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "Password reset failed."
                };
            }

            // Delete OTP
            await _authRepository.DeleteOtpAsync(
                dto.Identifier,
                otpRecord.OtpType);

            return new ApiResponseDto
            {
                Success = true,
                Message = "Password reset successfully."
            };
        }
        public async Task<ApiResponseDto> ChangePasswordAsync(
            int userId,
            ChangePasswordDto dto)
        {
            if (dto.NewPassword != dto.ConfirmPassword)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "New Password and Confirm Password do not match."
                };
            }

            var result = await _authRepository.ChangePasswordAsync(
                userId,
                dto.OldPassword,
                dto.NewPassword);

            if (!result)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "Old password is incorrect."
                };
            }

            return new ApiResponseDto
            {
                Success = true,
                Message = "Password changed successfully."
            };
        }
        public async Task<List<ProfileResponseDto>> GetAllUsersAsync()
        {
            return await _authRepository.GetAllUsersAsync();
        }
        public async Task<ProfileResponseDto?> GetProfileAsync(int userId)
        {
            return await _authRepository.GetProfileAsync(userId);
        }
        public async Task<bool> DeleteUserAsync(int userId)
        {
            return await _authRepository.DeleteUserAsync(userId);
        }
        public async Task<ApiResponseDto> UpdateProfileAsync(
            int userId,
            UpdateProfileDto dto)
        {
            var updated = await _authRepository.UpdateProfileAsync(
                userId,
                dto);

            if (!updated)
            {
                return new ApiResponseDto
                {
                    Success = false,
                    Message = "User not found."
                };
            }

            return new ApiResponseDto
            {
                Success = true,
                Message = "Profile updated successfully."
            };
        }
    }
}
