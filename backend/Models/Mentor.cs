using TalentSphereAPI.Models;

public class Mentor : BaseEntity
{
    public int MentorId { get; set; }

    // ==========================================
    // Organization / Tenant
    // ==========================================

    public int OrganizationId { get; set; }

    public Organization Organization { get; set; } = null!;

    // ==========================================
    // Employee Relationship
    // ==========================================

    public int EmployeeId { get; set; }

    // ==========================================
    // Mentor Information
    // ==========================================

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public bool Status { get; set; }

    public DateTime CreatedDate { get; set; }

    // Phase 6C.2: the institute's public website. Off until the institute switches it on; only the name,
    // title and bio are ever shown (never email or phone).
    public bool ShowOnWebsite { get; set; }

    [System.ComponentModel.DataAnnotations.MaxLength(100)]
    public string? PublicTitle { get; set; }

    [System.ComponentModel.DataAnnotations.MaxLength(500)]
    public string? PublicBio { get; set; }

    // ==========================================
    // Navigation Properties
    // ==========================================

    public ICollection<Course> Courses { get; set; }
        = new List<Course>();

    public ICollection<Batch> Batches { get; set; }
        = new List<Batch>();

    public ICollection<Notification> Notifications { get; set; }
        = new List<Notification>();

    public ICollection<Notification> CreatedNotifications { get; set; }
        = new List<Notification>();
}