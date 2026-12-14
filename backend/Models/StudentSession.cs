namespace TalentSphereAPI.Models
{
    /// <summary>
    /// Phase 7I: one student sign-in (one device). A student has at most one ACTIVE session: the one named in
    /// Users.ActiveStudentSessionId. Every student request is checked against it, so a newer sign-in, a sign-out,
    /// an admin's force logout, a password change or account deletion ends access at once.
    /// </summary>
    public class StudentSession
    {
        public long Id { get; set; }
        /// <summary>Random 32-character id carried in the student's token ("sid" claim).</summary>
        public string SessionId { get; set; } = string.Empty;
        public int UserId { get; set; }
        public int? OrganizationId { get; set; }
        /// <summary>SHA-256 of the server-issued device id (the browser keeps the plain id). Never used as a security boundary.</summary>
        public string DeviceIdHash { get; set; } = string.Empty;
        public string DeviceType { get; set; } = "Unknown";
        public string? Browser { get; set; }
        public string? OperatingSystem { get; set; }
        public string? UserAgent { get; set; }
        public string? IpAddress { get; set; }
        /// <summary>Short fingerprint of the password hash at sign-in; a different one later means the password changed.</summary>
        public string PasswordStamp { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime LastActivityAt { get; set; }
        public DateTime? EndedAt { get; set; }
        /// <summary>See <see cref="StudentSessionEndReasons"/>.</summary>
        public string? EndReason { get; set; }
        /// <summary>"Student", "System", "OrganizationAdmin:3" or "User:12".</summary>
        public string? EndedBy { get; set; }
    }

    public static class StudentSessionEndReasons
    {
        public const string Replaced = "Replaced";
        public const string Logout = "Logout";
        public const string Idle = "Idle";
        public const string ForcedByAdmin = "ForcedByAdmin";
        public const string PasswordChanged = "PasswordChanged";
        public const string AccountDeleted = "AccountDeleted";
    }

    /// <summary>Phase 7I: sign-in history for existing student accounts (successful and failed), for the admin's review.</summary>
    public class StudentLoginEvent
    {
        public long Id { get; set; }
        public int UserId { get; set; }
        public int? OrganizationId { get; set; }
        /// <summary>"Success" or "Failed".</summary>
        public string Outcome { get; set; } = "Success";
        /// <summary>Why it failed ("WrongPassword", "Google"…), or "ReplacedOtherDevice" on a success that signed another device out.</summary>
        public string? Detail { get; set; }
        /// <summary>Set when the sign-in looks unusual (many devices in a short time, repeated failures).</summary>
        public bool Suspicious { get; set; }
        public string? SuspiciousReason { get; set; }
        public string? DeviceIdHash { get; set; }
        public string DeviceType { get; set; } = "Unknown";
        public string? Browser { get; set; }
        public string? OperatingSystem { get; set; }
        public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
