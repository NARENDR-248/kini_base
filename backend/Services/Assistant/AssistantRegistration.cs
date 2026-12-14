namespace TalentSphereAPI.Services.Assistant
{
    public static class AssistantRegistration
    {
        /// <summary>
        /// Kini AI Copilot services. Reuses the Interview Coach's OpenRouter provider (key, base URL, retry), which
        /// must be registered too. Each tool is registered as itself (so tools can compose) and as IAssistantTool.
        /// </summary>
        public static IServiceCollection AddKiniAssistant(this IServiceCollection services, IConfiguration configuration)
        {
            services.Configure<KiniAssistantOptions>(configuration.GetSection(KiniAssistantOptions.Section));
            services.AddScoped<IAssistantModelSettings, AssistantModelSettings>();
            services.AddScoped<IAssistantCallerResolver, AssistantCallerResolver>();
            services.AddScoped<IAssistantPermissionChecker, AssistantPermissionChecker>();
            services.AddScoped<AssistantToolRegistry>();
            services.AddScoped<IAssistantService, AssistantService>();
            foreach (var type in ToolTypes)
            {
                services.AddScoped(type);
                services.AddScoped(sp => (IAssistantTool)sp.GetRequiredService(type));
            }
            return services;
        }

        public static IReadOnlyList<Type> ToolTypes { get; } = typeof(AssistantRegistration).Assembly.GetTypes()
            .Where(t => typeof(IAssistantTool).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
            .OrderBy(t => t.Name)
            .ToList();
    }
}
