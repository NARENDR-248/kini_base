using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services
{
    public class SuperAdminProfileDto
    {
        public int SuperAdminId { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = "Super Admin";
        public bool MfaEnabled { get; set; }
        public DateTime? MfaEnabledAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
    }

    public class SuperAdminForgotPasswordDto { public string Email { get; set; } = string.Empty; }

    public class SuperAdminVerifyResetCodeDto
    {
        public string Email { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }

    public class SuperAdminResetPasswordDto
    {
        public string Email { get; set; } = string.Empty;
        public string ResetToken { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class SuperAdminChangePasswordDto
    {
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public interface ISuperAdminAccountService
    {
        /// <summary>Emails a 6-digit code when the account exists and is active. Never reveals which.</summary>
        Task RequestPasswordResetAsync(string email, CancellationToken ct = default);

        /// <summary>Checks the code; returns a short-lived reset token.</summary>
        Task<string> VerifyResetCodeAsync(string email, string code, CancellationToken ct = default);

        Task ResetPasswordAsync(SuperAdminResetPasswordDto dto, CancellationToken ct = default);
        Task ChangePasswordAsync(int superAdminId, SuperAdminChangePasswordDto dto, CancellationToken ct = default);
        Task<SuperAdminProfileDto> GetProfileAsync(int superAdminId, CancellationToken ct = default);
        Task LogoutAsync(int superAdminId, CancellationToken ct = default);
    }

    /// <summary>
    /// Super Admin password recovery, password change, profile and sign-out.
    /// Recovery: email → 6-digit code (stored hashed, 10 minutes, 5 tries) →
    /// reset token (15 minutes, signed and bound to the current password hash,
    /// so it dies the moment the password changes) → new password.
    /// Two-step sign-in stays on after a reset.
    /// </summary>
    public class SuperAdminAccountService : ISuperAdminAccountService
    {
        public const string OtpType = "SuperAdminPasswordReset";
        public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
        public static readonly TimeSpan ResetTokenLifetime = TimeSpan.FromMinutes(15);
        public const int MaxCodeAttempts = 5;
        public const int MinPasswordLength = 12;

        private readonly ApplicationDbContext _context;
        private readonly IEmailService _email;
        private readonly IPlatformAuditLogger _audit;
        private readonly IMemoryCache _cache;
        private readonly byte[] _tokenKey;
        private readonly ILogger<SuperAdminAccountService> _logger;
        private readonly TimeProvider _clock;

        public SuperAdminAccountService(
            ApplicationDbContext context,
            IEmailService email,
            IPlatformAuditLogger audit,
            IMemoryCache cache,
            IConfiguration configuration,
            ILogger<SuperAdminAccountService> logger,
            TimeProvider? clock = null)
        {
            _context = context;
            _email = email;
            _audit = audit;
            _cache = cache;
            _logger = logger;
            _clock = clock ?? TimeProvider.System;
            var jwtKey = configuration["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");
            _tokenKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(jwtKey), 32,
                info: Encoding.UTF8.GetBytes("kini-superadmin-password-reset-v1"));
        }

        private DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

        // ================= Forgot password =================

        public async Task RequestPasswordResetAsync(string email, CancellationToken ct = default)
        {
            var normalized = Normalize(email);
            var admin = normalized.Length == 0 ? null : await FindByEmailAsync(normalized, ct);

            if (admin == null || !admin.IsActive)
            {
                _audit.Add("Password.ResetRequested", null, normalized, "No active account for this email", actorType: "Anonymous");
                await _context.SaveChangesAsync(ct);
                return;
            }

            // One live code per account.
            var old = await _context.OtpVerifications.Where(o => o.Identifier == normalized && o.OtpType == OtpType && !o.IsUsed).ToListAsync(ct);
            foreach (var o in old) o.IsUsed = true;

            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
            _context.OtpVerifications.Add(new OtpVerification
            {
                Identifier = normalized,
                Otp = Hash(code),
                OtpType = OtpType,
                ExpiryTime = UtcNow.Add(CodeLifetime),
                CreatedDate = UtcNow
            });
            _cache.Remove(AttemptsKey(normalized));
            _audit.Add("Password.ResetRequested", admin.SuperAdminId, admin.Email, "Reset code emailed");
            await _context.SaveChangesAsync(ct);

            try
            {
                await _email.SendEmailAsync(admin.Email, "Your Kini EduHub Super Admin reset code",
                    $"<p>Your password reset code is <strong style=\"font-size:20px;letter-spacing:4px\">{code}</strong>.</p>" +
                    $"<p>It expires in {CodeLifetime.TotalMinutes:0} minutes. If you didn't ask for this, ignore this email; your password stays the same.</p>");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Super Admin reset code email failed");
            }
        }

        public async Task<string> VerifyResetCodeAsync(string email, string code, CancellationToken ct = default)
        {
            var normalized = Normalize(email);
            var attemptsKey = AttemptsKey(normalized);
            var attempts = _cache.TryGetValue(attemptsKey, out int a) ? a : 0;
            if (attempts >= MaxCodeAttempts)
                throw new SuperAdminAuthException(429, "TOO_MANY_ATTEMPTS", "Too many wrong codes. Request a new code.");

            var record = await _context.OtpVerifications
                .Where(o => o.Identifier == normalized && o.OtpType == OtpType && !o.IsUsed && o.ExpiryTime > UtcNow)
                .OrderByDescending(o => o.OtpVerificationId)
                .FirstOrDefaultAsync(ct);
            var admin = record == null ? null : await FindByEmailAsync(normalized, ct);

            var digits = new string((code ?? string.Empty).Where(char.IsDigit).ToArray());
            var match = record != null && digits.Length == 6 &&
                CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(digits)), Encoding.ASCII.GetBytes(record.Otp));

            if (!match || admin == null || !admin.IsActive)
            {
                _cache.Set(attemptsKey, attempts + 1, CodeLifetime);
                if (admin != null) _audit.Add("Password.ResetCodeRejected", admin.SuperAdminId, admin.Email);
                await _context.SaveChangesAsync(ct);
                throw new SuperAdminAuthException(400, "INVALID_CODE", "The code is invalid or has expired. Request a new code.");
            }

            record!.IsVerified = true;
            await _context.SaveChangesAsync(ct);
            _cache.Remove(attemptsKey);
            return IssueResetToken(admin, UtcNow.Add(ResetTokenLifetime));
        }

        public async Task ResetPasswordAsync(SuperAdminResetPasswordDto dto, CancellationToken ct = default)
        {
            var normalized = Normalize(dto.Email);
            var admin = await FindByEmailAsync(normalized, ct);
            if (admin == null || !admin.IsActive || !ResetTokenValid(admin, dto.ResetToken))
                throw new SuperAdminAuthException(400, "INVALID_RESET", "This reset session has expired. Start again to get a new code.");

            ValidateNewPassword(dto.NewPassword, dto.ConfirmPassword);

            admin.PasswordHash = new PasswordHasher<object>().HashPassword(new object(), dto.NewPassword);
            admin.FailedLoginCount = 0;
            admin.LockoutUntil = null;

            var codes = await _context.OtpVerifications.Where(o => o.Identifier == normalized && o.OtpType == OtpType && !o.IsUsed).ToListAsync(ct);
            foreach (var o in codes) o.IsUsed = true;

            _audit.Add("Password.Reset", admin.SuperAdminId, admin.Email, "Password reset with emailed code");
            await _context.SaveChangesAsync(ct);
        }

        // ================= Signed-in account =================

        public async Task ChangePasswordAsync(int superAdminId, SuperAdminChangePasswordDto dto, CancellationToken ct = default)
        {
            var admin = await LoadActiveAsync(superAdminId, ct);

            var current = new PasswordHasher<object>().VerifyHashedPassword(new object(), admin.PasswordHash, dto.CurrentPassword ?? string.Empty);
            if (current == PasswordVerificationResult.Failed)
            {
                _audit.Add("Password.ChangeRejected", admin.SuperAdminId, admin.Email, "Wrong current password");
                await _context.SaveChangesAsync(ct);
                throw new SuperAdminAuthException(400, "WRONG_PASSWORD", "Your current password is not correct.");
            }
            if (dto.NewPassword == dto.CurrentPassword)
                throw new SuperAdminAuthException(400, "SAME_PASSWORD", "Choose a password different from the current one.");

            ValidateNewPassword(dto.NewPassword, dto.ConfirmPassword);

            admin.PasswordHash = new PasswordHasher<object>().HashPassword(new object(), dto.NewPassword);
            _audit.Add("Password.Changed", admin.SuperAdminId, admin.Email);
            await _context.SaveChangesAsync(ct);
        }

        public async Task<SuperAdminProfileDto> GetProfileAsync(int superAdminId, CancellationToken ct = default)
        {
            var admin = await LoadActiveAsync(superAdminId, ct);
            return new SuperAdminProfileDto
            {
                SuperAdminId = admin.SuperAdminId,
                Email = admin.Email,
                MfaEnabled = admin.MfaEnabled,
                MfaEnabledAt = admin.MfaEnabledAt,
                LastLoginAt = admin.LastLoginAt
            };
        }

        public async Task LogoutAsync(int superAdminId, CancellationToken ct = default)
        {
            var admin = await _context.SuperAdmins.AsNoTracking().FirstOrDefaultAsync(a => a.SuperAdminId == superAdminId, ct);
            _audit.Add("SignOut", superAdminId, admin?.Email);
            await _context.SaveChangesAsync(ct);
        }

        // ================= Helpers =================

        /// <summary>Password policy for platform owners: 12+ characters with upper, lower, digit and symbol.</summary>
        public static void ValidateNewPassword(string? password, string? confirm)
        {
            var p = password ?? string.Empty;
            var ok = p.Length >= MinPasswordLength && p.Any(char.IsUpper) && p.Any(char.IsLower) && p.Any(char.IsDigit) && p.Any(c => !char.IsLetterOrDigit(c));
            if (!ok)
                throw new SuperAdminAuthException(400, "WEAK_PASSWORD",
                    $"Use at least {MinPasswordLength} characters with upper and lower case letters, a number and a symbol.");
            if (p != confirm)
                throw new SuperAdminAuthException(400, "PASSWORD_MISMATCH", "The passwords don't match.");
        }

        private string IssueResetToken(SuperAdmin admin, DateTime expiresUtc)
        {
            var exp = new DateTimeOffset(expiresUtc).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            var payload = $"{admin.SuperAdminId}.{exp}";
            return $"{payload}.{Sign(payload, admin.PasswordHash)}";
        }

        private bool ResetTokenValid(SuperAdmin admin, string? token)
        {
            var parts = (token ?? string.Empty).Split('.');
            if (parts.Length != 3 || parts[0] != admin.SuperAdminId.ToString(CultureInfo.InvariantCulture)) return false;
            if (!long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var exp) ||
                DateTimeOffset.FromUnixTimeSeconds(exp) <= _clock.GetUtcNow()) return false;

            var expected = Sign($"{parts[0]}.{parts[1]}", admin.PasswordHash);
            return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(parts[2]));
        }

        // Binding the signature to the current password hash makes the token single-use.
        private string Sign(string payload, string passwordHash) =>
            Convert.ToHexString(HMACSHA256.HashData(_tokenKey, Encoding.UTF8.GetBytes($"{payload}|{passwordHash}"))).ToLowerInvariant();

        private async Task<SuperAdmin?> FindByEmailAsync(string normalized, CancellationToken ct) =>
            await _context.SuperAdmins.FirstOrDefaultAsync(a => a.Email.ToLower() == normalized, ct);

        private async Task<SuperAdmin> LoadActiveAsync(int id, CancellationToken ct)
        {
            var admin = await _context.SuperAdmins.FirstOrDefaultAsync(a => a.SuperAdminId == id, ct);
            if (admin == null || !admin.IsActive)
                throw new SuperAdminAuthException(401, "SESSION_INVALID", "Your session has ended. Please sign in again.");
            return admin;
        }

        private static string Normalize(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();
        private static string AttemptsKey(string email) => $"sa-reset-attempts:{email}";
        private static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code))).ToLowerInvariant();
    }
}
