using TalentSphereAPI.Models;

public class Employee : BaseEntity
{
    public int EmployeeId { get; set; }

    public int OrganizationId { get; set; }

    // Link Employee to the login/permission User
    public int? UserId { get; set; }

    public User? User { get; set; }

    public Organization Organization { get; set; } = null!;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string EmployeeType { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string? ProfilePhotoUrl { get; set; }
    public ICollection<EmployeePermission> EmployeePermissions { get; set; }
    = new List<EmployeePermission>();
    public string? GoogleSubjectId { get; set; }

    // HRMS Phase 1: last working day (days after it are not scheduled; access is governed by Status).
    public DateOnly? ExitDate { get; set; }

    // HRMS Phase 1 (D7): "Office" (shift rules) or "TeachingOnly" (verified teaching days decide payable days).
    public string AttendanceMode { get; set; } = TalentSphereAPI.Models.StaffAttendance.AttendanceModes.Office;
}