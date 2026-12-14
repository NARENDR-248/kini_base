using System.Diagnostics;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Services.Interview;
using TalentSphereAPI.Services.Interview.Ai;

namespace TalentSphereAPI.Services.Assistant
{
    public sealed record ToolUsage(string? Model, int? PromptTokens, int? CompletionTokens, decimal? CostUsd);

    /// <summary>Which model the Copilot uses and whether AI answers are possible right now.</summary>
    public interface IAssistantModelSettings
    {
        bool AiAvailable { get; }
        string? Model { get; }
        string? UnavailableReason { get; }
        TimeSpan AnswerTimeout { get; }
        TimeSpan PlannerTimeout { get; }
    }

    public class AssistantModelSettings : IAssistantModelSettings
    {
        private readonly KiniAssistantOptions _options;
        private readonly InterviewAiOptions _ai;
        private readonly IAiChatProvider _provider;

        public AssistantModelSettings(IOptions<KiniAssistantOptions> options, IOptions<InterviewAiOptions> ai, IAiChatProvider provider)
        {
            _options = options.Value;
            _ai = ai.Value;
            _provider = provider;
        }

        public string? Model => string.IsNullOrWhiteSpace(_options.Model) ? (string.IsNullOrWhiteSpace(_ai.Model) ? null : _ai.Model) : _options.Model;
        public bool AiAvailable => UnavailableReason == null;
        public string? UnavailableReason =>
            !_options.Enabled ? "AI answers are turned off for the Copilot."
            : Model == null ? "No AI model is configured."
            : !_provider.IsConfigured ? "The AI provider is not configured."
            : null;
        public TimeSpan AnswerTimeout => TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 5, 180));
        public TimeSpan PlannerTimeout => TimeSpan.FromSeconds(Math.Clamp(_options.PlannerTimeoutSeconds, 5, 60));
    }

    public sealed class ToolExecution
    {
        public string Tool { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;   // ok | refused | error
        public string? Code { get; init; }
        public string? Message { get; init; }
        public ToolResult? Result { get; init; }
        public Dictionary<string, object> Args { get; init; } = new();
        public long Ms { get; init; }
    }

    /// <summary>
    /// The only way the Copilot runs a tool. Each call checks, again and independently of the planner: the tool is
    /// on the caller's agent list, the caller's role may use it, the caller holds its granular permission, and then
    /// the tool itself checks ownership/assignment/tenant. The model can only name tools and fill typed arguments;
    /// it never runs SQL, URLs or anything outside this list.
    /// </summary>
    public class AssistantToolRegistry
    {
        private readonly Dictionary<string, IAssistantTool> _tools;
        private readonly IAssistantPermissionChecker _permissions;
        private readonly ILogger<AssistantToolRegistry> _logger;

        public AssistantToolRegistry(IEnumerable<IAssistantTool> tools, IAssistantPermissionChecker permissions, ILogger<AssistantToolRegistry> logger)
        {
            _tools = tools.ToDictionary(t => t.Name, StringComparer.Ordinal);
            _permissions = permissions;
            _logger = logger;
        }

        public IAssistantTool? Find(string name) => _tools.GetValueOrDefault(name);

        /// <summary>The tools this caller's agent lists and their role may use.</summary>
        public IReadOnlyList<IAssistantTool> ForAgent(AssistantAgent agent) =>
            agent.Tools.Select(Find).Where(t => t != null && t.Roles.Contains(agent.Role)).Cast<IAssistantTool>().ToList();

        public async Task<ToolExecution> ExecuteAsync(AssistantCaller caller, AssistantAgent agent, ToolCall call, CancellationToken ct)
        {
            var watch = Stopwatch.StartNew();
            var described = call.Args.Describe();
            ToolExecution Refuse(string code, string message)
            {
                _logger.LogWarning("Copilot tool {Tool} refused for {UserKey} (org {Org}): {Code}.", call.Tool, caller.UserKey, caller.OrganizationId, code);
                return new ToolExecution { Tool = call.Tool, Status = "refused", Code = code, Message = message, Args = described, Ms = watch.ElapsedMilliseconds };
            }

            var tool = Find(call.Tool);
            if (tool == null || !agent.Tools.Contains(call.Tool) || !tool.Roles.Contains(caller.Role) || agent.Role != caller.Role)
                return Refuse("TOOL_NOT_ALLOWED", "That information isn't available to your role.");
            // Students have no staff permissions; their tools are limited to their own records instead.
            if (caller.Role != CopilotRole.Student && tool.Permission != null && !await _permissions.HasAsync(caller, tool.Permission))
                return Refuse("PERMISSION_DENIED", "Your account doesn't have permission to see this information.");
            try
            {
                var result = await tool.RunAsync(caller, call.Args, ct);
                return new ToolExecution { Tool = call.Tool, Status = "ok", Result = result, Args = described, Ms = watch.ElapsedMilliseconds };
            }
            catch (AssistantToolException ex) { return Refuse(ex.Code, ex.Message); }
            catch (AssistantException ex) { return Refuse(ex.Code, ex.Message); }
            catch (InterviewException ex) { return Refuse(ex.Code, ex.StatusCode == 404 ? "I couldn't find that interview among your records." : ex.Message); }
            catch (EnrollmentWorkflowException ex) { return Refuse(ex.Code, ex.Message); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Copilot tool {Tool} failed for {UserKey} (org {Org}).", call.Tool, caller.UserKey, caller.OrganizationId);
                return new ToolExecution { Tool = call.Tool, Status = "error", Code = "TOOL_FAILED", Message = "This information couldn't be loaded right now.", Args = described, Ms = watch.ElapsedMilliseconds };
            }
        }
    }
}
