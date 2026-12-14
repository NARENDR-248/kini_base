using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TalentSphereAPI.Services.ModuleProgress
{
    /// <summary>Turns a ModuleProgressException into the API's usual { success, code, message } error body.</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class ModuleProgressErrorsAttribute : Attribute, IExceptionFilter
    {
        public void OnException(ExceptionContext context)
        {
            if (context.Exception is not ModuleProgressException ex) return;
            context.Result = ToResult(ex);
            context.ExceptionHandled = true;
        }

        public static ObjectResult ToResult(ModuleProgressException ex) =>
            new(new { success = false, code = ex.Code, message = ex.Message, details = ex.Details }) { StatusCode = ex.StatusCode };
    }
}
