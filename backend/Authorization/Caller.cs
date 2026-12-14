using System.Security.Claims;

namespace TalentSphereAPI.Authorization
{
    /// <summary>
    /// Who is calling, read from the validated JWT. Note the token's
    /// NameIdentifier means different things per role: a Users.UserId for
    /// user roles, the OrganizationId for "OrganizationAdmin", a SuperAdminId
    /// for "SuperAdmin". Use these helpers instead of reading it directly.
    /// </summary>
    public static class Caller
    {
        public const string SuperAdminRole = "SuperAdmin";
        public const string OrganizationAdminRole = "OrganizationAdmin";

        public static string? Role(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Role);

        public static bool IsSuperAdmin(ClaimsPrincipal user) => user.IsInRole(SuperAdminRole);

        public static bool IsOrganizationAdmin(ClaimsPrincipal user) => user.IsInRole(OrganizationAdminRole);

        /// <summary>The caller's Users.UserId, or null for organization admins and Super Admins.</summary>
        public static int? UserId(ClaimsPrincipal user)
        {
            if (IsSuperAdmin(user) || IsOrganizationAdmin(user)) return null;
            return int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0 ? id : null;
        }

        /// <summary>The organization in the caller's token (never one sent by the browser).</summary>
        public static int? OrganizationId(ClaimsPrincipal user) =>
            int.TryParse(user.FindFirstValue("OrganizationId") ?? user.FindFirstValue("organizationId"), out var id) && id > 0 ? id : null;
    }
}
