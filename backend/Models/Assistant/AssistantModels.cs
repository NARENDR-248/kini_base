namespace TalentSphereAPI.Models.Assistant
{
    /// <summary>
    /// One Kini Copilot conversation. It belongs to one caller in one role in one organization:
    /// UserKey is "Student:{studentId}", "Mentor:{mentorId}" or "OrganizationAdmin:{organizationId}".
    /// Every read filters on all three (OrganizationId, Role, UserKey), so a conversation never crosses
    /// users, roles or institutes.
    /// </summary>
    public class AssistantConversation
    {
        public int AssistantConversationId { get; set; }
        public int OrganizationId { get; set; }
        public Organization Organization { get; set; } = null!;
        public string Role { get; set; } = string.Empty;
        public string UserKey { get; set; } = string.Empty;
        /// <summary>Users.UserId when the caller has one (students and mentors); null for organization admins.</summary>
        public int? UserId { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime? DeletedAt { get; set; }
        public ICollection<AssistantMessage> Messages { get; set; } = new List<AssistantMessage>();
    }

    /// <summary>
    /// One message. Tool calls are recorded by name, validated arguments, status and time only: the data a tool
    /// returned is not stored again (it is live Kini data and is fetched fresh, with access checks, each time).
    /// </summary>
    public class AssistantMessage
    {
        public int AssistantMessageId { get; set; }
        public int AssistantConversationId { get; set; }
        public AssistantConversation Conversation { get; set; } = null!;
        /// <summary>"user" or "assistant".</summary>
        public string Sender { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        /// <summary>Tables, figures and links built from tool data (JSON), shown under the text.</summary>
        public string? BlocksJson { get; set; }
        public string? ToolCallsJson { get; set; }
        /// <summary>The page the user was on, as a known page type (never a raw URL).</summary>
        public string? PageType { get; set; }
        public string? Model { get; set; }
        public int? PromptTokens { get; set; }
        public int? CompletionTokens { get; set; }
        public decimal? CostUsd { get; set; }
        /// <summary>-1, 0 or 1.</summary>
        public int Feedback { get; set; }
        /// <summary>Why the AI part did not complete (AI_UNAVAILABLE, AI_BUDGET_EXCEEDED, STOPPED, …); null when it did.</summary>
        public string? FailureCode { get; set; }
        /// <summary>Set when the answer was regenerated; superseded answers are left out of the conversation.</summary>
        public DateTime? SupersededAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
