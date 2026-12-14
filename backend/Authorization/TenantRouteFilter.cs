using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TalentSphereAPI.Authorization
{
    /// <summary>
    /// Centralized tenant check for every controller action. When an
    /// organization user (token with an OrganizationId) calls a route whose
    /// path names a tenant-owned record — liveClassId, studentId, courseId,
    /// batchId, assessmentId, employeeId, departmentId, teamId, goalId — the
    /// record must belong to the caller's organization, or the request is
    /// answered 404 before the action runs (no hint that it exists elsewhere).
    ///
    /// Not applied to anonymous callers (public pages, webhooks) or Super
    /// Admins (platform APIs authorize separately). Route parameters only:
    /// body values are validated by the actions themselves.
    /// </summary>
    public class TenantRouteFilter : IAsyncActionFilter
    {
        private static readonly string[] Keys =
        {
            "liveClassId", "studentId", "courseId", "batchId", "assessmentId",
            "employeeId", "departmentId", "teamId", "goalId",
        };

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var user = context.HttpContext.User;
            if (user.Identity?.IsAuthenticated == true && !Caller.IsSuperAdmin(user) && Caller.OrganizationId(user) is not null)
            {
                var guard = context.HttpContext.RequestServices.GetRequiredService<ITenantGuard>();
                var ct = context.HttpContext.RequestAborted;

                foreach (var key in Keys)
                {
                    if (!context.RouteData.Values.TryGetValue(key, out var raw) || !int.TryParse(raw?.ToString(), out var id) || id <= 0)
                        continue;

                    var owned = key switch
                    {
                        "liveClassId" => await guard.OwnsLiveClassAsync(id, ct),
                        "studentId" => await guard.OwnsStudentAsync(id, ct),
                        "courseId" => await guard.OwnsCourseAsync(id, ct),
                        "batchId" => await guard.OwnsBatchAsync(id, ct),
                        "assessmentId" => await guard.OwnsAssessmentAsync(id, ct),
                        "employeeId" => await guard.OwnsEmployeeAsync(id, ct),
                        "departmentId" => await guard.OwnsDepartmentAsync(id, ct),
                        "teamId" => await guard.OwnsTeamAsync(id, ct),
                        "goalId" => await guard.OwnsGoalAsync(id, ct),
                        _ => true
                    };

                    if (!owned)
                    {
                        context.Result = new NotFoundObjectResult(new { message = "Not found." });
                        return;
                    }
                }
            }

            await next();
        }
    }
}
