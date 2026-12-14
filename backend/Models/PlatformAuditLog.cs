namespace TalentSphereAPI.Models
{
    /// <summary>
    /// Append-only record of platform (Super Admin) activity — table PlatformAuditLogs.
    /// Never stores passwords, codes or secrets.
    /// </summary>
    public class PlatformAuditLog
    {
        public long PlatformAuditLogId { get; set; }

        /// <summary>"SuperAdmin" or "Anonymous" (e.g. a failed sign-in).</summary>
        public string ActorType { get; set; } = "SuperAdmin";

        public int? ActorId { get; set; }

        /// <summary>Email used, for sign-in events (helps spot attacks on one account).</summary>
        public string? ActorEmail { get; set; }

        /// <summary>Stable action code, e.g. "SignIn.Succeeded", "Mfa.Enabled".</summary>
        public string Action { get; set; } = string.Empty;

        public string? TargetType { get; set; }

        public string? TargetId { get; set; }

        /// <summary>Short human-readable detail; no secrets.</summary>
        public string? Details { get; set; }

        public string? IpAddress { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
