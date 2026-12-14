using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;

namespace TalentSphereAPI.Services.Staff
{
    /// <summary>
    /// "Is this the caller's own employee record?" answered by role and employee identity, never by comparing
    /// raw token ids. An organization admin's token carries the OrganizationId as its NameIdentifier, so
    /// comparing that number with Employees.UserId could match an unrelated employee; only employee-role
    /// tokens (HR, Mentor and the legacy staff roles) can own an employee record.
    /// </summary>
    public static class StaffIdentity
    {
        /// <summary>The caller's EmployeeId in this organization, or null when the caller is not an employee.</summary>
        public static async Task<int?> CurrentEmployeeIdAsync(
            ApplicationDbContext db, ClaimsPrincipal? user, int organizationId, CancellationToken ct = default)
        {
            if (user?.Identity?.IsAuthenticated != true) return null;
            if (!StaffAccessGuard.IsEmployeeRole(user.FindFirst(ClaimTypes.Role)?.Value)) return null;
            if (!int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId)) return null;

            // The login must be an employee-role user of this organization, linked to an employee here.
            return await (
                from e in db.Employees.AsNoTracking()
                join u in db.Users.AsNoTracking() on e.UserId equals u.UserId
                where e.UserId == userId &&
                      e.OrganizationId == organizationId &&
                      u.OrganizationId == organizationId &&
                      !e.IsDeleted && !u.IsDeleted
                select (int?)e.EmployeeId)
                .FirstOrDefaultAsync(ct);
        }
    }
}
