using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using TalentSphereAPI.Services.Interview;

namespace TalentSphereAPI.Services.Assistant
{
    /// <summary>Kini AI Copilot settings (section "KiniAssistant"). The OpenRouter key, base URL and retry come from InterviewCoach:Ai.</summary>
    public class KiniAssistantOptions
    {
        public const string Section = "KiniAssistant";

        /// <summary>AI answers on/off. Live-data answers to the suggested questions keep working when this is off.</summary>
        public bool Enabled { get; set; } = true;
        /// <summary>Model for the Copilot; falls back to InterviewCoach:Ai:Model when empty.</summary>
        public string? Model { get; set; }
        public int TimeoutSeconds { get; set; } = 60;
        public int PlannerTimeoutSeconds { get; set; } = 25;
        public int MaxAnswerTokens { get; set; } = 2000;
        public int MaxPlannerTokens { get; set; } = 700;
        public double Temperature { get; set; } = 0.2;
        public int MaxInputChars { get; set; } = 2000;
        /// <summary>Earlier messages sent with a question, newest first.</summary>
        public int HistoryMessages { get; set; } = 8;
        public int MaxToolCalls { get; set; } = 4;
        /// <summary>AI tokens a caller may use per UTC day; 0 = no limit.</summary>
        public int DailyTokensPerUser { get; set; } = 60000;
        /// <summary>AI tokens one organization may use per UTC day; 0 = no limit.</summary>
        public int DailyTokensPerOrganization { get; set; } = 600000;
        /// <summary>Conversations not updated for this many days are deleted (soft); 0 = keep.</summary>
        public int RetentionDays { get; set; } = 90;
    }

    public enum CopilotRole { Student, Mentor, Organization }

    /// <summary>A refusal or failure with an HTTP status and a stable code.</summary>
    public class AssistantException : Exception
    {
        public int StatusCode { get; }
        public string Code { get; }
        public AssistantException(int statusCode, string code, string message) : base(message)
        {
            StatusCode = statusCode;
            Code = code;
        }
    }

    /// <summary>
    /// The signed-in caller, resolved on the server from the token and the database. Nothing here comes from the
    /// request body, the page or the model.
    /// </summary>
    public sealed record AssistantCaller(CopilotRole Role, int OrganizationId, string UserKey, int? UserId, int? StudentId, int? MentorId, ClaimsPrincipal Principal)
    {
        public string RoleName => Role switch { CopilotRole.Student => "Student", CopilotRole.Mentor => "Mentor", _ => "OrganizationAdmin" };
        public InterviewStudent AsStudent() => new(StudentId ?? throw new AssistantException(403, "NOT_A_STUDENT", "Only students can do this."), OrganizationId);
        public InterviewMentor AsMentor() => new(MentorId ?? throw new AssistantException(403, "NOT_A_MENTOR", "Only mentors can do this."), OrganizationId);
    }

    public interface IAssistantCallerResolver
    {
        /// <summary>Who is calling, or 403 for roles the Copilot does not serve.</summary>
        Task<AssistantCaller> ResolveAsync(ClaimsPrincipal user, CancellationToken ct = default);
    }

    /// <summary>Reuses the existing identity checks: the Interview Coach guard (students, mentors) and the organization actor resolver.</summary>
    public class AssistantCallerResolver : IAssistantCallerResolver
    {
        private readonly IInterviewAccessGuard _guard;
        private readonly IOrganizationActorResolver _organizations;

        public AssistantCallerResolver(IInterviewAccessGuard guard, IOrganizationActorResolver organizations)
        {
            _guard = guard;
            _organizations = organizations;
        }

        public async Task<AssistantCaller> ResolveAsync(ClaimsPrincipal user, CancellationToken ct = default)
        {
            try
            {
                if (user.IsInRole("Student"))
                {
                    var s = await _guard.StudentAsync(user, ct);
                    return new AssistantCaller(CopilotRole.Student, s.OrganizationId, $"Student:{s.StudentId}", UserIdOf(user), s.StudentId, null, user);
                }
                if (user.IsInRole("Mentor"))
                {
                    var m = await _guard.MentorAsync(user, ct);
                    return new AssistantCaller(CopilotRole.Mentor, m.OrganizationId, $"Mentor:{m.MentorId}", UserIdOf(user), null, m.MentorId, user);
                }
                if (user.IsInRole("OrganizationAdmin"))
                {
                    var actor = await _organizations.ResolveAsync(user, ct);
                    if (!actor.IsOrganizationAdmin)
                        throw new AssistantException(403, "ROLE_NOT_SUPPORTED", "The Kini Copilot is available to students, mentors and organization admins.");
                    return new AssistantCaller(CopilotRole.Organization, actor.OrganizationId, $"OrganizationAdmin:{actor.OrganizationId}", null, null, null, user);
                }
            }
            catch (InterviewException ex)
            {
                throw new AssistantException(ex.StatusCode, ex.Code, ex.Message);
            }
            catch (EnrollmentWorkflowException ex)
            {
                throw new AssistantException(ex.StatusCode, ex.Code, ex.Message);
            }
            throw new AssistantException(403, "ROLE_NOT_SUPPORTED", "The Kini Copilot is available to students, mentors and organization admins.");
        }

        private static int? UserIdOf(ClaimsPrincipal user) =>
            int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0 ? id : null;
    }

    /// <summary>Granular permissions ([HasPermission] modules), checked again for every tool call.</summary>
    public interface IAssistantPermissionChecker
    {
        Task<bool> HasAsync(AssistantCaller caller, string permission);
    }

    /// <summary>Uses the app's own "Permission:{module}:{action}" policies, so the rules are the same as the pages'.</summary>
    public class AssistantPermissionChecker : IAssistantPermissionChecker
    {
        private readonly IAuthorizationService _authorization;
        public AssistantPermissionChecker(IAuthorizationService authorization) => _authorization = authorization;

        public async Task<bool> HasAsync(AssistantCaller caller, string permission) =>
            (await _authorization.AuthorizeAsync(caller.Principal, null, "Permission:" + permission)).Succeeded;
    }

    // ── Response blocks: tables, figures and links built from tool data, never from the model ─────────────

    public sealed class AssistantStat
    {
        public string Label { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string? Hint { get; set; }
    }

    public sealed class AssistantBar
    {
        public string Label { get; set; } = string.Empty;
        /// <summary>0–100.</summary>
        public decimal Value { get; set; }
    }

    public sealed class AssistantLink
    {
        public string Label { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
    }

    public sealed class AssistantBlock
    {
        /// <summary>stats | table | bars | links | draft | notice</summary>
        public string Type { get; set; } = string.Empty;
        public string? Title { get; set; }
        public List<AssistantStat>? Stats { get; set; }
        public List<string>? Columns { get; set; }
        public List<List<string>>? Rows { get; set; }
        public List<AssistantBar>? Bars { get; set; }
        public List<AssistantLink>? Links { get; set; }
        public string? Text { get; set; }
        public string? Note { get; set; }

        public static AssistantBlock StatsBlock(string title, params AssistantStat[] stats) => new() { Type = "stats", Title = title, Stats = stats.ToList() };
        public static AssistantBlock TableBlock(string title, IEnumerable<string> columns, IEnumerable<IEnumerable<string>> rows, string? note = null) =>
            new() { Type = "table", Title = title, Columns = columns.ToList(), Rows = rows.Select(r => r.ToList()).ToList(), Note = note };
        public static AssistantBlock BarsBlock(string title, IEnumerable<AssistantBar> bars, string? note = null) => new() { Type = "bars", Title = title, Bars = bars.ToList(), Note = note };
        public static AssistantBlock NoticeBlock(string text) => new() { Type = "notice", Text = text };
        public static AssistantBlock DraftBlock(string title, string text, string note) => new() { Type = "draft", Title = title, Text = text, Note = note };
    }

    public static class Stat
    {
        public static AssistantStat Of(string label, object? value, string? hint = null) =>
            new() { Label = label, Value = value switch { null => "—", decimal d => Fmt(d), double f => Fmt((decimal)f), _ => value.ToString() ?? "—" }, Hint = hint };
        public static string Fmt(decimal d) => d == Math.Round(d) ? d.ToString("0") : d.ToString("0.#");
        public static string Money(decimal amount, string currency = "INR") => $"{(currency == "INR" ? "₹" : currency + " ")}{amount:#,0.##}";
        public static string Pct(decimal? d) => d == null ? "—" : $"{Fmt(Math.Round(d.Value, 1))}%";
        public static string Date(DateTime? d) => d?.ToString("d MMM yyyy") ?? "—";
    }

    // ── Tools ───────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Arguments a tool may receive. The planner can only fill these fields; each tool validates the ones it uses
    /// and ignores the rest. Ids here are requests, not proof of access: tools check ownership themselves.
    /// </summary>
    public sealed class ToolArgs
    {
        public int? StudentId { get; set; }
        public int? SessionId { get; set; }
        public int? CourseId { get; set; }
        public string? Topic { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int? Count { get; set; }
        public string? Difficulty { get; set; }

        public ToolArgs Copy() => (ToolArgs)MemberwiseClone();

        /// <summary>For the audit record: only the fields that were set.</summary>
        public Dictionary<string, object> Describe()
        {
            var d = new Dictionary<string, object>();
            if (StudentId != null) d["studentId"] = StudentId;
            if (SessionId != null) d["sessionId"] = SessionId;
            if (CourseId != null) d["courseId"] = CourseId;
            if (Topic != null) d["topic"] = Topic;
            if (From != null) d["from"] = From.Value.ToString("yyyy-MM-dd");
            if (To != null) d["to"] = To.Value.ToString("yyyy-MM-dd");
            if (Count != null) d["count"] = Count;
            if (Difficulty != null) d["difficulty"] = Difficulty;
            return d;
        }
    }

    /// <summary>A tool refused the call (bad argument, not found, not assigned…). The message is safe to show.</summary>
    public class AssistantToolException : Exception
    {
        public string Code { get; }
        public AssistantToolException(string code, string message) : base(message) => Code = code;
    }

    public sealed class ToolResult
    {
        /// <summary>Compact data for the AI model: only what an answer needs, no contact details or payment references.</summary>
        public object? Data { get; set; }
        /// <summary>What the user sees under the answer. May show names the caller is allowed to see.</summary>
        public List<AssistantBlock> Blocks { get; } = new();
        public List<AssistantLink> Links { get; } = new();
        /// <summary>A plain summary used when the AI is not available.</summary>
        public string Summary { get; set; } = string.Empty;
        /// <summary>Extra instruction for the written answer (for example "write this as a feedback draft").</summary>
        public string? AnswerHint { get; set; }
        /// <summary>True when the tool's purpose is AI writing (drafts): without the AI it can only show its data.</summary>
        public bool NeedsAi { get; set; }
        /// <summary>AI tokens the tool itself used (draft generation), recorded with the answer.</summary>
        public ToolUsage? Usage { get; set; }
    }

    public interface IAssistantTool
    {
        string Name { get; }
        /// <summary>What the planner reads to choose the tool, including which arguments it takes.</summary>
        string Description { get; }
        IReadOnlyCollection<CopilotRole> Roles { get; }
        /// <summary>"Module:action" checked for staff callers (mentors); organization admins pass these checks in their organization.</summary>
        string? Permission { get; }
        Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct);
    }

    // ── Page context ────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The page the user is on, mapped to a known type. Only a hint: ids from it go through the same tool checks.</summary>
    public sealed record PageContext(string Type, int? EntityId)
    {
        public static readonly PageContext None = new("none", null);

        private static readonly (CopilotRole Role, Regex Pattern, string Type)[] Pages =
        {
            (CopilotRole.Student, new(@"^/student/interview-coach/session/(\d+)/report/?$"), "interview-report"),
            (CopilotRole.Student, new(@"^/student/interview-coach(/.*)?$"), "interview-coach"),
            (CopilotRole.Student, new(@"^/student/courses(/.*)?$"), "student-courses"),
            (CopilotRole.Student, new(@"^/student/assessments(/.*)?$"), "student-assessments"),
            (CopilotRole.Student, new(@"^/student/(certificates)/?$"), "student-certificates"),
            (CopilotRole.Student, new(@"^/student/(payments)/?$"), "student-payments"),
            (CopilotRole.Student, new(@"^/student/(dashboard)/?$"), "student-dashboard"),
            (CopilotRole.Mentor, new(@"^/mentor/interview-coach/sessions/(\d+)/?$"), "mentor-interview-review"),
            (CopilotRole.Mentor, new(@"^/mentor/interview-coach/students/(\d+)/?$"), "mentor-student"),
            (CopilotRole.Mentor, new(@"^/mentor/students/(\d+)/?$"), "mentor-student"),
            (CopilotRole.Mentor, new(@"^/mentor/batches/\d+/students/(\d+)/?$"), "mentor-student"),
            (CopilotRole.Mentor, new(@"^/mentor/(assessments|assignments)/?$"), "mentor-assessments"),
            (CopilotRole.Mentor, new(@"^/mentor/(students|interview-coach)/?$"), "mentor-students"),
            (CopilotRole.Mentor, new(@"^/mentor/(dashboard)/?$"), "mentor-dashboard"),
            (CopilotRole.Organization, new(@"^/organization/(finance|revenue|invoices)(/.*)?$"), "org-payments"),
            (CopilotRole.Organization, new(@"^/organization/(approvals)/?$"), "org-approvals"),
            (CopilotRole.Organization, new(@"^/organization/courses(/.*)?$"), "org-courses"),
            (CopilotRole.Organization, new(@"^/organization/(mentors|tutors)(/.*)?$"), "org-mentors"),
            (CopilotRole.Organization, new(@"^/organization/students(/.*)?$"), "org-students"),
            (CopilotRole.Organization, new(@"^/organization/(dashboard)/?$"), "org-dashboard"),
        };

        public static PageContext From(CopilotRole role, string? route)
        {
            if (string.IsNullOrWhiteSpace(route) || route.Length > 200) return None;
            var path = route.Split('?', '#')[0];
            foreach (var (r, pattern, type) in Pages)
            {
                if (r != role) continue;
                var m = pattern.Match(path);
                if (!m.Success) continue;
                int? id = m.Groups.Count > 1 && int.TryParse(m.Groups[1].Value, out var v) && v > 0 ? v : null;
                return new PageContext(type, id);
            }
            return None;
        }
    }

    // ── Wire format ─────────────────────────────────────────────────────────────────────────────────────────

    public sealed class AssistantSendInput
    {
        public string? Text { get; set; }
        /// <summary>The route the user is on (a hint for suggestions and defaults).</summary>
        public string? Route { get; set; }
        /// <summary>Set when the user clicked a suggestion; it runs that suggestion's fixed tool plan.</summary>
        public string? SuggestionId { get; set; }
    }

    public sealed class AssistantFeedbackInput
    {
        /// <summary>-1, 0 or 1.</summary>
        public int Value { get; set; }
    }

    public sealed class AssistantSuggestionDto
    {
        public string Id { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
    }

    public sealed class AssistantProfileDto
    {
        public string Role { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public string Accent { get; set; } = string.Empty;
        public string Welcome { get; set; } = string.Empty;
        public string Placeholder { get; set; } = string.Empty;
        public string PageType { get; set; } = "none";
        public List<AssistantSuggestionDto> Suggestions { get; set; } = new();
        public List<AssistantSuggestionDto> PageSuggestions { get; set; } = new();
        public bool AiAvailable { get; set; }
        public string? AiUnavailableReason { get; set; }
        public int MaxInputChars { get; set; }
    }

    public sealed class AssistantMessageDto
    {
        public int Id { get; set; }
        public string Sender { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public List<AssistantBlock> Blocks { get; set; } = new();
        public List<string> Tools { get; set; } = new();
        public int Feedback { get; set; }
        public string? FailureCode { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public sealed class AssistantConversationDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime UpdatedAt { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<AssistantMessageDto>? Messages { get; set; }
    }
}
