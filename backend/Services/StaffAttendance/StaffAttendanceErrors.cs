using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TalentSphereAPI.Services.StaffAttendance
{
    /// <summary>A refusal from the staff attendance services, shown to the user as-is.</summary>
    public class StaffAttendanceException : Exception
    {
        public int StatusCode { get; }
        public string Code { get; }
        public object? Details { get; }

        public StaffAttendanceException(int statusCode, string code, string message, object? details = null) : base(message)
        {
            StatusCode = statusCode;
            Code = code;
            Details = details;
        }

        public static StaffAttendanceException NotFound(string what) => new(404, "NOT_FOUND", $"{what} was not found.");
        public static StaffAttendanceException Forbidden(string message) => new(403, "FORBIDDEN", message);
        public static StaffAttendanceException Invalid(string code, string message, object? details = null) => new(400, code, message, details);
        public static StaffAttendanceException Conflict(string code, string message, object? details = null) => new(409, code, message, details);
    }

    /// <summary>Turns staff attendance and organization-access refusals into the API's { success, code, message } body.</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class StaffAttendanceErrorsAttribute : Attribute, IExceptionFilter
    {
        public void OnException(ExceptionContext context)
        {
            switch (context.Exception)
            {
                case StaffAttendanceException ex:
                    context.Result = new ObjectResult(new { success = false, code = ex.Code, message = ex.Message, details = ex.Details }) { StatusCode = ex.StatusCode };
                    context.ExceptionHandled = true;
                    break;
                case EnrollmentWorkflowException ex:
                    context.Result = new ObjectResult(new { success = false, code = ex.Code, message = ex.Message }) { StatusCode = ex.StatusCode };
                    context.ExceptionHandled = true;
                    break;
            }
        }
    }
}
