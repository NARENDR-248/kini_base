using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.SuperAdmin;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Interfaces;

namespace TalentSphereAPI.Services
{
    /// <summary>Sign-in failure with an HTTP status and a stable code. Messages are safe to show.</summary>
    public class SuperAdminAuthException : Exception
    {
        public int StatusCode { get; }
        public string Code { get; }

        public SuperAdminAuthException(int statusCode, string code, string message) : base(message)
        {
            StatusCode = statusCode;
            Code = code;
        }
    }

    public class SuperAdminAuthService : ISuperAdminAuthService
    {
        public const int MaxFailedAttempts = 5;
        public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
        public const string Issuer = "Kini EduHub";

        private const string InvalidCredentials = "Invalid email or password.";

        private readonly ApplicationDbContext _context;
        private readonly IJwtService _jwtService;
        private readonly IMfaSecretProtector _protector;
        private readonly IPlatformAuditLogger _audit;
        private readonly TimeProvider _clock;

        public SuperAdminAuthService(
            ApplicationDbContext context,
            IJwtService jwtService,
            IMfaSecretProtector protector,
            IPlatformAuditLogger audit,
            TimeProvider? clock = null)
        {
            _context = context;
            _jwtService = jwtService;
            _protector = protector;
            _audit = audit;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

        public async Task<SuperAdminLoginResultDto> LoginAsync(SuperAdminLoginDto dto, CancellationToken ct = default)
        {
            var email = (dto.Email ?? string.Empty).Trim();
            var admin = string.IsNullOrEmpty(email)
                ? null
                : await _context.SuperAdmins.FirstOrDefaultAsync(a => a.Email == email, ct);

            if (admin == null)
            {
                // Same answer as a wrong password: never reveal which emails exist.
                _audit.Add("SignIn.Failed", null, email, "Unknown email", actorType: "Anonymous");
                await _context.SaveChangesAsync(ct);
                throw new SuperAdminAuthException(401, "INVALID_CREDENTIALS", InvalidCredentials);
            }

            if (admin.LockoutUntil is { } until && until > UtcNow)
            {
                _audit.Add("SignIn.Blocked", admin.SuperAdminId, admin.Email, "Account temporarily locked");
                await _context.SaveChangesAsync(ct);
                throw Locked(until);
            }

            var passwordOk = !string.IsNullOrEmpty(admin.PasswordHash) &&
                new PasswordHasher<object>().VerifyHashedPassword(new object(), admin.PasswordHash, dto.Password ?? string.Empty)
                    != PasswordVerificationResult.Failed;

            if (!passwordOk)
            {
                await RegisterFailureAsync(admin, "Wrong password", ct);
                throw new SuperAdminAuthException(401, "INVALID_CREDENTIALS", InvalidCredentials);
            }

            if (!admin.IsActive)
            {
                _audit.Add("SignIn.Refused", admin.SuperAdminId, admin.Email, "Account is inactive");
                await _context.SaveChangesAsync(ct);
                throw new SuperAdminAuthException(403, "ACCOUNT_INACTIVE", "This account is inactive.");
            }

            if (admin.MfaEnabled)
            {
                // Password counts only once the code is also right; keep the failure counter as is.
                _audit.Add("SignIn.PasswordAccepted", admin.SuperAdminId, admin.Email, "Waiting for authenticator code");
                await _context.SaveChangesAsync(ct);
                return new SuperAdminLoginResultDto
                {
                    MfaRequired = true,
                    ChallengeToken = _jwtService.GenerateSuperAdminMfaChallengeToken(admin),
                    Email = admin.Email,
                    Message = "Enter the 6-digit code from your authenticator app."
                };
            }

            ResetFailures(admin);
            _audit.Add("SignIn.MfaSetupRequired", admin.SuperAdminId, admin.Email, "Signed in with password; two-step sign-in not set up yet");
            await _context.SaveChangesAsync(ct);
            return new SuperAdminLoginResultDto
            {
                MfaSetupRequired = true,
                Token = _jwtService.GenerateSuperAdminToken(admin, SuperAdminPolicies.ScopeMfaSetup),
                Email = admin.Email,
                Message = "Set up two-step sign-in to continue."
            };
        }

        public async Task<SuperAdminLoginResultDto> VerifyMfaAsync(int superAdminId, string code, CancellationToken ct = default)
        {
            var admin = await LoadActiveAsync(superAdminId, ct);

            if (admin.LockoutUntil is { } until && until > UtcNow)
                throw Locked(until);

            if (!admin.MfaEnabled)
                throw new SuperAdminAuthException(409, "MFA_NOT_ENABLED", "Two-step sign-in is not set up for this account.");

            var secret = _protector.Unprotect(admin.MfaSecretEncrypted)
                ?? throw new SuperAdminAuthException(409, "MFA_SECRET_UNREADABLE",
                    "Your authenticator setup can't be read. Ask the platform owner to reset two-step sign-in.");

            var step = Totp.Verify(secret, code, _clock.GetUtcNow(), admin.MfaLastUsedStep);
            if (step == null)
            {
                await RegisterFailureAsync(admin, "Wrong authenticator code", ct);
                throw new SuperAdminAuthException(401, "INVALID_CODE", "That code is not valid. Check your authenticator app and try again.");
            }

            admin.MfaLastUsedStep = step;
            ResetFailures(admin);
            admin.LastLoginAt = UtcNow;
            _audit.Add("SignIn.Succeeded", admin.SuperAdminId, admin.Email, "Password and authenticator code");
            await _context.SaveChangesAsync(ct);

            return FullSession(admin, "Login successful.");
        }

        public async Task<SuperAdminMfaSetupDto> BeginMfaSetupAsync(int superAdminId, CancellationToken ct = default)
        {
            var admin = await LoadActiveAsync(superAdminId, ct);

            if (admin.MfaEnabled)
                throw new SuperAdminAuthException(409, "MFA_ALREADY_ENABLED", "Two-step sign-in is already set up.");

            var secret = Totp.NewSecret();
            admin.MfaSecretEncrypted = _protector.Protect(secret);
            admin.MfaLastUsedStep = null;
            _audit.Add("Mfa.SetupStarted", admin.SuperAdminId, admin.Email);
            await _context.SaveChangesAsync(ct);

            return new SuperAdminMfaSetupDto
            {
                SecretKey = Totp.ToBase32(secret),
                OtpAuthUri = Totp.OtpAuthUri(Issuer, admin.Email, secret)
            };
        }

        public async Task<SuperAdminLoginResultDto> EnableMfaAsync(int superAdminId, string code, CancellationToken ct = default)
        {
            var admin = await LoadActiveAsync(superAdminId, ct);

            if (admin.MfaEnabled)
                throw new SuperAdminAuthException(409, "MFA_ALREADY_ENABLED", "Two-step sign-in is already set up.");

            var secret = _protector.Unprotect(admin.MfaSecretEncrypted)
                ?? throw new SuperAdminAuthException(409, "MFA_SETUP_NOT_STARTED", "Start the setup again to get a new QR code.");

            var step = Totp.Verify(secret, code, _clock.GetUtcNow(), null);
            if (step == null)
            {
                _audit.Add("Mfa.SetupCodeRejected", admin.SuperAdminId, admin.Email);
                await _context.SaveChangesAsync(ct);
                throw new SuperAdminAuthException(400, "INVALID_CODE", "That code is not valid. Check the time on your phone and try the newest code.");
            }

            admin.MfaEnabled = true;
            admin.MfaEnabledAt = UtcNow;
            admin.MfaLastUsedStep = step;
            admin.LastLoginAt = UtcNow;
            _audit.Add("Mfa.Enabled", admin.SuperAdminId, admin.Email, "Authenticator app confirmed");
            await _context.SaveChangesAsync(ct);

            return FullSession(admin, "Two-step sign-in is on.");
        }

        private SuperAdminLoginResultDto FullSession(SuperAdmin admin, string message) => new()
        {
            Token = _jwtService.GenerateSuperAdminToken(admin, SuperAdminPolicies.ScopeFull),
            Email = admin.Email,
            Message = message
        };

        private async Task<SuperAdmin> LoadActiveAsync(int superAdminId, CancellationToken ct)
        {
            var admin = await _context.SuperAdmins.FirstOrDefaultAsync(a => a.SuperAdminId == superAdminId, ct);
            if (admin == null || !admin.IsActive)
                throw new SuperAdminAuthException(401, "SESSION_INVALID", "Your session has ended. Please sign in again.");
            return admin;
        }

        private async Task RegisterFailureAsync(SuperAdmin admin, string reason, CancellationToken ct)
        {
            admin.FailedLoginCount++;
            var locked = admin.FailedLoginCount >= MaxFailedAttempts;
            if (locked)
            {
                admin.LockoutUntil = UtcNow.Add(LockoutDuration);
                admin.FailedLoginCount = 0;
            }

            _audit.Add(locked ? "SignIn.LockedOut" : "SignIn.Failed", admin.SuperAdminId, admin.Email,
                locked ? $"{reason}; locked for {LockoutDuration.TotalMinutes:0} minutes" : reason);
            await _context.SaveChangesAsync(ct);

            if (locked) throw Locked(admin.LockoutUntil!.Value);
        }

        private static void ResetFailures(SuperAdmin admin)
        {
            admin.FailedLoginCount = 0;
            admin.LockoutUntil = null;
        }

        private SuperAdminAuthException Locked(DateTime until)
        {
            var minutes = Math.Max(1, (int)Math.Ceiling((until - UtcNow).TotalMinutes));
            return new SuperAdminAuthException(423, "ACCOUNT_LOCKED",
                $"Too many failed attempts. Try again in {minutes} minute{(minutes == 1 ? "" : "s")}.");
        }
    }
}
