using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.StaffAttendance
{
    /// <summary>A caller that passed the staff-attendance check. EmployeeId is their own staff record, if they have one.</summary>
    public sealed record StaffAttendanceCaller(OrganizationActor Actor, int? EmployeeId);

    /// <summary>
    /// Who may see or change other staff members' attendance: the institute admin, or an HR user
    /// (HR, HR Recruiter, HR Executive) of the same institute. The Attendance permission alone is not
    /// enough, because role defaults also give it to mentors, employees and students for student attendance.
    /// This check comes on top of the permission check; it never widens access.
    /// </summary>
    public interface IStaffAttendanceAccess
    {
        /// <summary>Resolves the caller from the database and refuses anyone who is not the admin or HR of the token's institute.</summary>
        Task<StaffAttendanceCaller> RequireAsync(ClaimsPrincipal user, CancellationToken ct = default);

        /// <summary>The same rule for a caller that is already resolved.</summary>
        Task EnsureAsync(OrganizationActor actor, CancellationToken ct = default);
    }

    public class StaffAttendanceAccess : IStaffAttendanceAccess
    {
        public static readonly UserRole[] HrRoles = { UserRole.HR, UserRole.HRRecruiter, UserRole.HRExecutive };
        public const string DeniedMessage = "Only HR and the institute admin can view or change staff attendance.";
        public const string OwnRecordMessage = "You can't change your own attendance.";

        private readonly ApplicationDbContext _db;
        private readonly IOrganizationActorResolver _actors;

        public StaffAttendanceAccess(ApplicationDbContext db, IOrganizationActorResolver actors)
        {
            _db = db;
            _actors = actors;
        }

        public StaffAttendanceAccess(ApplicationDbContext db) : this(db, new OrganizationActorResolver(db)) { }

        public async Task<StaffAttendanceCaller> RequireAsync(ClaimsPrincipal user, CancellationToken ct = default)
        {
            OrganizationActor actor;
            try
            {
                actor = await _actors.ResolveAsync(user, ct);
            }
            catch (EnrollmentWorkflowException)
            {
                // Students, platform admins and users without an institute.
                throw StaffAttendanceException.Forbidden(DeniedMessage);
            }

            // The HR attendance queries take the institute from the token, so the token must name
            // the caller's own institute (the resolver reads the institute from the database).
            var claim = user.FindFirst("OrganizationId")?.Value ?? user.FindFirst("organizationId")?.Value;
            if (!int.TryParse(claim, out var claimed) || claimed != actor.OrganizationId)
                throw StaffAttendanceException.Forbidden(DeniedMessage);

            await EnsureAsync(actor, ct);

            int? employeeId = actor.UserId is int uid
                ? await _db.Employees.AsNoTracking()
                    .Where(e => e.UserId == uid && e.OrganizationId == actor.OrganizationId)
                    .Select(e => (int?)e.EmployeeId)
                    .FirstOrDefaultAsync(ct)
                : null;
            return new StaffAttendanceCaller(actor, employeeId);
        }

        public async Task EnsureAsync(OrganizationActor actor, CancellationToken ct = default)
        {
            if (actor.IsOrganizationAdmin) return;
            var role = actor.UserId is int uid
                ? await _db.Users.AsNoTracking()
                    .Where(u => u.UserId == uid && u.OrganizationId == actor.OrganizationId && !u.IsDeleted)
                    .Select(u => (UserRole?)u.Role)
                    .FirstOrDefaultAsync(ct)
                : null;
            if (role is not UserRole r || !HrRoles.Contains(r))
                throw StaffAttendanceException.Forbidden(DeniedMessage);
        }
    }

    /// <summary>
    /// Runs the staff-attendance check before model binding and the action, so nothing is read or written
    /// for a refused caller. The permission check ([HasPermission]) has already run in the authorization middleware.
    /// The checked caller is kept for the action (see <see cref="Caller"/>).
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class StaffAttendanceAccessAttribute : Attribute, IAsyncAuthorizationFilter
    {
        private const string ItemKey = "StaffAttendanceCaller";

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            if (context.Result != null) return;
            var http = context.HttpContext;
            if (http.User.Identity?.IsAuthenticated != true)
            {
                context.Result = new UnauthorizedResult();
                return;
            }

            var access = http.RequestServices.GetRequiredService<IStaffAttendanceAccess>();
            try
            {
                http.Items[ItemKey] = await access.RequireAsync(http.User, http.RequestAborted);
            }
            catch (StaffAttendanceException ex)
            {
                context.Result = new ObjectResult(new { success = false, code = ex.Code, message = ex.Message })
                {
                    StatusCode = ex.StatusCode
                };
            }
        }

        /// <summary>The caller checked by this filter for the current request.</summary>
        public static StaffAttendanceCaller Caller(HttpContext http) =>
            http.Items.TryGetValue(ItemKey, out var value) && value is StaffAttendanceCaller caller
                ? caller
                : throw new InvalidOperationException("The staff attendance access check did not run for this request.");
    }
}
