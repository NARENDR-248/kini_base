namespace TalentSphereAPI.Models
{
    public class User : BaseEntity
    {
        public int UserId { get; set; }

        // NULL for platform-level users such as SuperAdmin.
        // Organization users must have an OrganizationId.
        public int? OrganizationId { get; set; }

        public Organization? Organization { get; set; }

        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        public string? Email { get; set; }

        public string PasswordHash { get; set; } = string.Empty;

        public UserRole Role { get; set; }

        public string? Phone { get; set; }

        public bool IsEmailVerified { get; set; }

        public bool IsPhoneVerified { get; set; }

        public DateTime CreatedDate { get; set; }
            = DateTime.UtcNow;

        /// <summary>
        /// Phase 7I (students only): the one session allowed to use this account. A new sign-in replaces it, so a
        /// token naming any other session is refused. NULL when the student is signed out everywhere.
        /// </summary>
        public string? ActiveStudentSessionId { get; set; }

        /// <summary>HRMS Phase 1 (D8): the staff session in use when the institute requires one active session.</summary>
        public string? ActiveStaffSessionId { get; set; }
    }
}