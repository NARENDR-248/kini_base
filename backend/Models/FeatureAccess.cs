namespace TalentSphereAPI.Models
{
    // =====================================================================
    // Super Admin Phase 5: feature entitlements, usage limits and platform
    // (Kini EduHub staff) roles and permissions.
    //
    // Not to be confused with Phase 3's organization-scoped Roles/Competencies
    // (skills catalogue) or with organization module permissions
    // (Permissions / RolePermissions / EmployeePermissions), which stay as they are.
    // =====================================================================

    public enum FeatureCategory { Academic, Administration, HR, Advanced, Website }

    /// <summary>A platform module that plans can include. Code is stable; Name is display only.</summary>
    public class PlatformFeature
    {
        public int FeatureId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public FeatureCategory Category { get; set; }
        public string? Description { get; set; }

        /// <summary>Always available to every organization (e.g. the organization dashboard).</summary>
        public bool IsCore { get; set; }

        /// <summary>Global switch: an inactive feature is off for everyone (core features excepted).</summary>
        public bool IsActive { get; set; } = true;

        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class PlanFeature
    {
        public int PlanFeatureId { get; set; }
        public int PlanId { get; set; }
        public SubscriptionPlan? Plan { get; set; }
        public int FeatureId { get; set; }
        public PlatformFeature? Feature { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public enum FeatureOverrideMode { Enable, Disable }

    /// <summary>
    /// Per-organization exception to its plan. Never lifts organization suspension,
    /// read-only subscription status, tenant isolation or user permissions.
    /// "Reset to plan" deletes the row; FeatureChangeHistory keeps the trail.
    /// </summary>
    public class OrganizationFeatureOverride
    {
        public int OverrideId { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public int FeatureId { get; set; }
        public PlatformFeature? Feature { get; set; }
        public FeatureOverrideMode Mode { get; set; }

        /// <summary>Temporary access: ignored after this time (UTC).</summary>
        public DateTime? ExpiresAt { get; set; }
        public string Reason { get; set; } = string.Empty;
        public int? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>
    /// Per-organization limit overrides. Each column: NULL = use the plan's limit,
    /// -1 = unlimited, n = n. Storage and concurrent classes are display only (D9).
    /// </summary>
    public class OrganizationUsageLimit
    {
        public const int Unlimited = -1;

        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public int? MaxStudents { get; set; }
        public int? MaxMentors { get; set; }
        public int? MaxEmployees { get; set; }
        public int? MaxBranches { get; set; }
        public int? MaxCourses { get; set; }
        public int? MaxBatches { get; set; }
        public int? MaxStorageMb { get; set; }
        public int? MaxConcurrentClasses { get; set; }
        public string? Reason { get; set; }
        public int? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    }

    /// <summary>Who changed which feature, plan mapping, override or limit, from what to what, and why.</summary>
    public class FeatureChangeHistory
    {
        public long Id { get; set; }
        public string ChangeType { get; set; } = string.Empty;   // Feature, PlanFeature, Override, Limit
        public int? FeatureId { get; set; }
        public string? FeatureCode { get; set; }
        public int? PlanId { get; set; }
        public int? OrganizationId { get; set; }
        public string? PreviousValue { get; set; }
        public string? NewValue { get; set; }
        public string? Reason { get; set; }
        public int? ChangedBy { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    // ---------------- Platform (Kini EduHub staff) authorization ----------------

    public class PlatformRole
    {
        public const string SuperAdminCode = "SUPER_ADMIN";

        public int RoleId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }

        /// <summary>Built-in role: can't be deleted; SUPER_ADMIN's permissions can't be edited.</summary>
        public bool IsSystem { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    }

    public class PlatformPermission
    {
        public int PermissionId { get; set; }
        /// <summary>module.action, e.g. payments.verify.</summary>
        public string Code { get; set; } = string.Empty;
        public string Module { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    public class PlatformRolePermission
    {
        public int RoleId { get; set; }
        public PlatformRole? Role { get; set; }
        public int PermissionId { get; set; }
        public PlatformPermission? Permission { get; set; }
    }

    /// <summary>Roles of a platform user (a row of SuperAdmins).</summary>
    public class PlatformUserRole
    {
        public int SuperAdminId { get; set; }
        public SuperAdmin? SuperAdmin { get; set; }
        public int RoleId { get; set; }
        public PlatformRole? Role { get; set; }
        public DateTime AssignedAt { get; set; }
        public int? AssignedBy { get; set; }
    }
}
