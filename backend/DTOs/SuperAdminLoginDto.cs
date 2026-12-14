namespace TalentSphereAPI.DTOs.SuperAdmin
{
    public class SuperAdminLoginDto
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    /// <summary>
    /// Outcome of the password step. Exactly one of: MfaRequired (send the code
    /// with ChallengeToken as Bearer to /login/mfa), MfaSetupRequired (Token can
    /// only set up the authenticator), or a full Token.
    /// </summary>
    public class SuperAdminLoginResultDto
    {
        public bool Success { get; set; } = true;
        public string Message { get; set; } = string.Empty;
        public string? Token { get; set; }
        public bool MfaRequired { get; set; }
        public bool MfaSetupRequired { get; set; }
        public string? ChallengeToken { get; set; }
        public string Email { get; set; } = string.Empty;
    }

    public class SuperAdminMfaCodeDto
    {
        public string Code { get; set; } = string.Empty;
    }

    public class SuperAdminMfaSetupDto
    {
        /// <summary>For manual entry when the QR code can't be scanned.</summary>
        public string SecretKey { get; set; } = string.Empty;

        /// <summary>otpauth:// link to show as a QR code.</summary>
        public string OtpAuthUri { get; set; } = string.Empty;
    }

    public class SuperAdminAuditLogDto
    {
        public long Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Action { get; set; } = string.Empty;
        public string ActorType { get; set; } = string.Empty;
        public int? ActorId { get; set; }
        public string? ActorEmail { get; set; }
        public string? TargetType { get; set; }
        public string? TargetId { get; set; }
        public string? Details { get; set; }
        public string? IpAddress { get; set; }
    }
}
