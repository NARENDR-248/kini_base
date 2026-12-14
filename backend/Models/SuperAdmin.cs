namespace TalentSphereAPI.Models
{
    /// <summary>Platform owner account (table SuperAdmins). Separate from organization Users.</summary>
    public class SuperAdmin
    {
        public int SuperAdminId { get; set; }

        public string Email { get; set; } = string.Empty;

        public string PasswordHash { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        // ---- Two-step sign-in (authenticator app, TOTP) ----

        /// <summary>Authenticator secret, encrypted (never stored or returned in plain text).</summary>
        public string? MfaSecretEncrypted { get; set; }

        /// <summary>True once the admin confirmed a code; until then only MFA setup is allowed.</summary>
        public bool MfaEnabled { get; set; }

        public DateTime? MfaEnabledAt { get; set; }

        /// <summary>Last accepted 30-second step, so one code cannot be replayed.</summary>
        public long? MfaLastUsedStep { get; set; }

        // ---- Lockout ----

        public int FailedLoginCount { get; set; }

        public DateTime? LockoutUntil { get; set; }

        public DateTime? LastLoginAt { get; set; }

        // Phase 5: platform user management (roles live in PlatformUserRoles)
        public string? FullName { get; set; }
        public DateTime? CreatedAt { get; set; }
    }
}
