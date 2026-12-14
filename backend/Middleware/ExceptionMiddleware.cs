using System.Net;
using System.Text.Json;

namespace TalentSphereAPI.Middleware
{
    public class ExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionMiddleware> _logger;

        public ExceptionMiddleware(
            RequestDelegate next,
            ILogger<ExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, ex.Message);

                // Phase 6: tell the organization admin and platform staff once per day per resource.
                if (ex is TalentSphereAPI.Services.Access.UsageLimitExceededException limit
                    && TalentSphereAPI.Authorization.Caller.OrganizationId(context.User) is int orgId
                    && context.RequestServices.GetService<TalentSphereAPI.Services.Operations.IPlatformEventPublisher>() is { } events)
                {
                    var e = new TalentSphereAPI.Services.Operations.PlatformEvent(TalentSphereAPI.Enums.NotificationType.UsageLimitReached,
                        $"Usage limit reached: {limit.Resource}", $"Organization #{orgId} reached its {limit.Resource.ToString().ToLowerInvariant()} limit ({limit.Limit}).",
                        null, TalentSphereAPI.Enums.ReferenceType.Organization, orgId, $"limit:{orgId}:{limit.Resource}:{DateTime.UtcNow:yyyyMMdd}");
                    await events.OrganizationAsync(orgId, e with
                    {
                        Message = $"Your plan allows {limit.Limit} {limit.Resource.ToString().ToLowerInvariant()}. Upgrade your plan to add more.",
                        Link = "/organization/subscription",
                    });
                    await events.StaffAsync(e with { Link = $"/super-admin/organizations/{orgId}" }, TalentSphereAPI.Services.Access.PlatformPermissionCodes.FeaturesView);
                }

                await HandleExceptionAsync(context, ex);
            }
        }

        private static Task HandleExceptionAsync(
            HttpContext context,
            Exception exception)
        {
            context.Response.ContentType = "application/json";

            // Phase 5: a usage limit refused the save. Nothing was created; existing records are untouched.
            if (exception is TalentSphereAPI.Services.Access.UsageLimitExceededException limit)
            {
                context.Response.StatusCode = (int)HttpStatusCode.Conflict;
                return context.Response.WriteAsync(JsonSerializer.Serialize(new
                {
                    success = false, code = "USAGE_LIMIT_REACHED", resource = limit.Resource.ToString(), limit = limit.Limit,
                    used = limit.Used, upgrade = "/organization/subscription", message = limit.Message
                }));
            }

            context.Response.StatusCode =
                (int)HttpStatusCode.InternalServerError;

            var response = new
            {
                Success = false,
                Message = "An unexpected error occurred.",
                Error = exception.Message
            };

            return context.Response.WriteAsync(
                JsonSerializer.Serialize(response));
        }
    }
}