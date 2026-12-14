namespace TalentSphereAPI.Models
{
    public class Organization
    {
        public int OrganizationId { get; set; }

        public string OrganizationName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string Phone { get; set; } = string.Empty;

        public string Industry { get; set; } = string.Empty;

        public string Country { get; set; } = string.Empty;

        public string Website { get; set; } = string.Empty;

        public string PasswordHash { get; set; } = string.Empty;

        public string? GoogleSubjectId { get; set; }

        public DateTime CreatedDate { get; set; }
            = DateTime.UtcNow;

        // Public URL path of the organization logo, e.g.
        // /uploads/organization-logos/1_<guid>.png (served from wwwroot). Null = no logo.
        [System.ComponentModel.DataAnnotations.MaxLength(500)]
        public string? LogoUrl { get; set; }

        // Authorized signatory printed on this organization's certificates. The signature image is a
        // private file (App_Data, served only to the organization's signed-in users), never a public URL.
        [System.ComponentModel.DataAnnotations.MaxLength(120)]
        public string? CertificateSignatoryName { get; set; }

        [System.ComponentModel.DataAnnotations.MaxLength(120)]
        public string? CertificateSignatoryTitle { get; set; }

        [System.ComponentModel.DataAnnotations.MaxLength(300)]
        public string? CertificateSignaturePath { get; set; }

        // Phase 6B: the institute's public website address (/institute/{slug}). Unique; set by the
        // institute or Super Admin, never assigned automatically. NULL = no public address yet.
        [System.ComponentModel.DataAnnotations.MaxLength(30)]
        public string? Slug { get; set; }

        // ---- Platform lifecycle (Super Admin Phase 2) ----

        /// <summary>Only Active organizations can sign in or appear publicly. Existing rows are Active.</summary>
        public OrganizationStatus Status { get; set; } = OrganizationStatus.Active;

        /// <summary>Reason given with the latest reject/suspend (shown to the owner).</summary>
        public string? StatusReason { get; set; }

        public DateTime? StatusChangedAt { get; set; }

        public DateTime? ApprovedAt { get; set; }

        public string? OwnerName { get; set; }

        public string? City { get; set; }

        public string? State { get; set; }

        public string? Address { get; set; }

        public string? GstNumber { get; set; }

        /// <summary>SHA-256 of the single-use owner activation link token (never the token itself).</summary>
        public string? ActivationTokenHash { get; set; }

        public DateTime? ActivationTokenExpiresAt { get; set; }

        // ---- Organization profile (Super Admin Phase 3) ----

        /// <summary>Short unique code, e.g. "ORG-0001" (unique when set).</summary>
        public string? OrganizationCode { get; set; }
        public string? OrganizationType { get; set; }
        public string? Description { get; set; }
        public string? AlternatePhone { get; set; }
        public string? PinCode { get; set; }
        public string TimeZone { get; set; } = "Asia/Kolkata";
        public string Currency { get; set; } = "INR";

        /// <summary>When the organization was archived (Status = Archived). Data is kept.</summary>
        public DateTime? ArchivedAt { get; set; }

        // ---- Subscription billing (Super Admin Phase 4) ----

        /// <summary>Legacy (pre-subscription organizations, full access) or Enforced. New organizations are Enforced.</summary>
        public OrganizationSubscriptionPolicy SubscriptionPolicy { get; set; } = OrganizationSubscriptionPolicy.Enforced;

        // UPI settings for public enrollment live in OrganizationPaymentSettings.
        public OrganizationPaymentSetting? PaymentSetting { get; set; }

        // ==============================
        // Existing relationships
        // ==============================

        public ICollection<Branch>? Branches { get; set; }

        public ICollection<Department>? Departments { get; set; }

        public ICollection<Subscription> Subscriptions { get; set; }
            = new List<Subscription>();

        // ==============================
        // Tenant-owned data
        // ==============================

        public ICollection<User> Users { get; set; }
            = new List<User>();

        public ICollection<Employee> Employees { get; set; }
            = new List<Employee>();

        public ICollection<Mentor> Mentors { get; set; }
            = new List<Mentor>();

        public ICollection<Student> Students { get; set; }
            = new List<Student>();

        public ICollection<Course> Courses { get; set; }
            = new List<Course>();

        public ICollection<Batch> Batches { get; set; }
            = new List<Batch>();

        public ICollection<Notification> Notifications { get; set; }
    = new List<Notification>();
    }
}