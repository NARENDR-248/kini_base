using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.Permissions;
using TalentSphereAPI.Interfaces;
using TalentSphereAPI.Models;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;
using Microsoft.EntityFrameworkCore;
namespace TalentSphereAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class PermissionController : ControllerBase
    {
        private readonly IPermissionRepository _repository;
        private readonly INotificationService _notificationService;
        private readonly TalentSphereAPI.Data.ApplicationDbContext _db;
        private readonly IEntitlementService _entitlements;

        public PermissionController(
    IPermissionRepository repository,
    INotificationService notificationService,
    TalentSphereAPI.Data.ApplicationDbContext db,
    IEntitlementService entitlements)
        {
            _repository = repository;
            _notificationService = notificationService;
            _db = db;
            _entitlements = entitlements;
        }

        // Phase 5: organization module → platform feature. A module can only be granted when the
        // organization's plan (or an override) includes its feature.
        private static readonly Dictionary<string, string> ModuleFeatures = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Employees"] = FeatureCodes.Employees, ["Courses"] = FeatureCodes.Courses, ["Batches"] = FeatureCodes.Batches,
            ["Attendance"] = FeatureCodes.StudentAttendance, ["Assessments"] = FeatureCodes.Assessments, ["Reports"] = FeatureCodes.RevenueReports,
            ["LiveClass"] = FeatureCodes.LiveClasses, ["Leave Management"] = FeatureCodes.HrLeave, ["Performance"] = FeatureCodes.HrAppraisals,
            ["Resources"] = FeatureCodes.HrDashboard, ["Announcements"] = FeatureCodes.HrDashboard, ["Calendar"] = FeatureCodes.HrHolidays,
            ["OrganizationPaymentSettings"] = FeatureCodes.FeesPayments, ["Payment Verification"] = FeatureCodes.PaymentVerification,
            ["Enrollment Approval"] = "admin.enrollment-approvals",
        };

        /// <summary>403 result when any granted module belongs to a feature the organization doesn't have.</summary>
        private async Task<IActionResult?> RefuseDisabledModulesAsync(int organizationId, IEnumerable<(int PermissionId, bool Granted)> rows)
        {
            var grantedIds = rows.Where(r => r.Granted).Select(r => r.PermissionId).Distinct().ToList();
            if (grantedIds.Count == 0) return null;
            var modules = await _db.Permissions.AsNoTracking().Where(p => grantedIds.Contains(p.PermissionId)).Select(p => p.Module).ToListAsync();
            var entitlements = await _entitlements.GetAsync(organizationId);
            var blocked = modules.Where(m => ModuleFeatures.TryGetValue(m, out var f) && !entitlements.IsEnabled(f)).ToList();
            return blocked.Count == 0 ? null : StatusCode(403, new
            {
                Success = false, Code = "FEATURE_DISABLED",
                Message = $"These modules aren't included in your plan and can't be granted: {string.Join(", ", blocked)}."
            });
        }
        // ============================================================
        // GET ALL PERMISSION MODULES
        // ============================================================
        [Authorize(Roles = "OrganizationAdmin")]
        [HttpGet("modules")]
        public async Task<IActionResult> GetModules()
        {
            var permissions =
                await _repository.GetAllPermissionsAsync();

            return Ok(permissions);
        }

        // ============================================================
        // ROLE-BASED PERMISSIONS
        // ============================================================

        [Authorize(Roles = "OrganizationAdmin,Mentor,Employee,HR,HRRecruiter,HRExecutive,OperationAssociate")]
        [HttpGet("roles/{role}")]
        public async Task<IActionResult> GetRolePermissions(
    UserRole role)
        {
            var organizationId = GetOrganizationId();

            var currentRole =
                User.FindFirst(ClaimTypes.Role)?.Value;

            if (string.IsNullOrWhiteSpace(currentRole))
            {
                return Unauthorized(new
                {
                    Success = false,
                    Message = "User role was not found in the authenticated token."
                });
            }

            // Organization Admin can view any role.
            if (!currentRole.Equals(
                    "OrganizationAdmin",
                    StringComparison.OrdinalIgnoreCase))
            {
                // Employee users can only read their own role permissions.
                if (!role.ToString().Equals(
                        currentRole,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return Forbid();
                }
            }

            var permissions =
                await _repository.GetRolePermissionsAsync(
                    role,
                    organizationId);

            return Ok(permissions);
        }

        [Authorize(Roles = "OrganizationAdmin")]
        [HttpPut("roles/{role}")]
        public async Task<IActionResult> UpdateRolePermissions(
            UserRole role,
            [FromBody] List<UpdateRolePermissionDto> permissions)
        {
            var organizationId = GetOrganizationId();

            // Platform roles belong to Kini EduHub, never to an organization.
            if (role == UserRole.SuperAdmin)
                return StatusCode(403, new { Success = false, Code = "PLATFORM_ROLE", Message = "Platform roles can't be managed by an organization." });

            if (await RefuseDisabledModulesAsync(organizationId,
                    permissions.Select(p => (p.PermissionId, p.CanView || p.CanAdd || p.CanEdit || p.CanDelete || p.CanAccess))) is { } refused)
                return refused;

            var result =
                await _repository.UpdateRolePermissionsAsync(
                    role,
                    organizationId,
                    permissions);

            if (!result)
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Unable to update role permissions."
                });
            }

            return Ok(new
            {
                Success = true,
                Message = "Role permissions updated successfully."
            });
        }

        // ============================================================
        // EMPLOYEE-ID BASED PERMISSIONS
        // ============================================================

        // GET permissions for a specific Employee ID
        //
        // Example:
        // GET /api/Permission/employees/8
        //
        [HttpGet("employees/{employeeId:int}")]
        public async Task<IActionResult> GetEmployeePermissions(
            int employeeId)
        {
            var organizationId = GetOrganizationId();

            var permissions =
                await _repository.GetEmployeePermissionsAsync(
                    employeeId,
                    organizationId);

            // If employee doesn't belong to this organization,
            // repository returns an empty list.
            if (permissions.Count == 0)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Employee not found."
                });
            }

            return Ok(permissions);
        }

        // UPDATE permissions for a specific Employee ID
        //
        // Example:
        // PUT /api/Permission/employees/8
        //
        // Phase 5 security fix: previously any signed-in user of the organization (even a student)
        // could change staff permissions. Now only the Organization Admin and HR, and never their own.
        [HttpPut("employees/{employeeId:int}")]
        [Authorize(Roles = "OrganizationAdmin,Organization,HR")]
        public async Task<IActionResult> UpdateEmployeePermissions(
            int employeeId,
            [FromBody] List<UpdateEmployeePermissionDto> permissions)
        {
            var organizationId = GetOrganizationId();

            if (!Caller.IsOrganizationAdmin(User) && Caller.UserId(User) is int me
                && await _db.Employees.AnyAsync(e => e.EmployeeId == employeeId && e.UserId == me))
                return StatusCode(403, new { Success = false, Code = "SELF_ESCALATION", Message = "You can't change your own permissions. Ask your Organization Admin." });

            if (await RefuseDisabledModulesAsync(organizationId,
                    permissions.Select(p => (p.PermissionId, p.CanView || p.CanAdd || p.CanEdit || p.CanDelete || p.CanAccess))) is { } refused)
                return refused;

            try
            {
                var result =
                    await _repository.UpdateEmployeePermissionsAsync(
                        employeeId,
                        organizationId,
                        permissions);

                if (!result)
                {
                    return NotFound(new
                    {
                        Success = false,
                        Message = "Employee not found."
                    });
                }

                // ============================================================
                // ORGANIZATION NOTIFICATION - PERMISSION CHANGED
                // ============================================================

                try
                {
                    await _notificationService
                        .CreateOrganizationNotificationAsync(
                            organizationId,
                            "Employee Permissions Changed",
                            $"Permissions for employee ID {employeeId} have been updated.",
                            NotificationType.PermissionChanged,
                            employeeId,
                            ReferenceType.Employee);
                }
                catch
                {
                    // Permission update is already completed.
                    // Notification failure must not undo the permission update.
                }

                return Ok(new
                {
                    Success = true,
                    Message =
                        "Employee permissions updated successfully."
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = ex.Message
                });
            }
        }

        // GET a specific employee/module permission
        //
        // Example:
        // GET /api/Permission/employees/8/modules/2
        //
        [HttpGet("employees/{employeeId:int}/modules/{permissionId:int}")]
        public async Task<IActionResult> GetEmployeePermission(
            int employeeId,
            int permissionId)
        {
            var organizationId = GetOrganizationId();

            var permission =
                await _repository.GetEmployeePermissionAsync(
                    employeeId,
                    permissionId,
                    organizationId);

            if (permission == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message =
                        "Employee or permission module not found."
                });
            }

            return Ok(permission);
        }

        // ============================================================
        // ORGANIZATION ID
        // ============================================================

        private int GetOrganizationId()
        {
            var organizationClaim =
                User.FindFirst("OrganizationId")?.Value;

            if (!int.TryParse(
                    organizationClaim,
                    out var organizationId) ||
                organizationId <= 0)
            {
                throw new UnauthorizedAccessException(
                    "OrganizationId was not found in the authenticated token.");
            }

            return organizationId;
        }
    }
}