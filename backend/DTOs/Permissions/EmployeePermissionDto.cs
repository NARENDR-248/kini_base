namespace TalentSphereAPI.DTOs.Permissions
{
    public class EmployeePermissionDto
    {
        public int EmployeeId { get; set; }

        public int PermissionId { get; set; }

        public string Module { get; set; } = string.Empty;

        public bool CanView { get; set; }

        public bool CanAdd { get; set; }

        public bool CanEdit { get; set; }

        public bool CanDelete { get; set; }

        public bool CanAccess { get; set; }

        /// <summary>Where the values come from: Employee, InstituteRole, RoleDefault or None (no access).</summary>
        public string Source { get; set; } = EmployeePermissionSources.None;
    }

    public static class EmployeePermissionSources
    {
        public const string Employee = "Employee";
        public const string InstituteRole = "InstituteRole";
        public const string RoleDefault = "RoleDefault";
        public const string None = "None";
    }
}