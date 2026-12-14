namespace TalentSphereAPI.Models.PublicAssistant
{
    /// <summary>
    /// An institute's public AI admission assistant settings. One row per institute (unique OrganizationId);
    /// no row means the defaults built from the institute's name and logo. NULL text = use the default.
    /// </summary>
    public class PublicAssistantSettings
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }

        /// <summary>Off = no launcher on the institute's pages and every public assistant call is "not found".</summary>
        public bool IsEnabled { get; set; } = true;
        public string? AssistantName { get; set; }
        public string? Subtitle { get; set; }
        public string? WelcomeMessage { get; set; }
        public string? Placeholder { get; set; }
        /// <summary>#RRGGBB. NULL = the published website theme's colour, else the product default.</summary>
        public string? PrimaryColor { get; set; }
        public string? AccentColor { get; set; }
        /// <summary>JSON array of up to six short questions shown as suggestions.</summary>
        public string? SuggestedQuestionsJson { get; set; }
        /// <summary>How admission works at this institute (eligibility, documents, steps), written by the institute.</summary>
        public string? AdmissionInfo { get; set; }
        /// <summary>Counselor callback form on/off. Off = the assistant shows the public contact details instead.</summary>
        public bool LeadCaptureEnabled { get; set; } = true;
        /// <summary>Whether module and topic names of public courses may be shown to visitors.</summary>
        public bool ShowSyllabus { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        /// <summary>"OrganizationAdmin:3" or "User:12".</summary>
        public string? UpdatedBy { get; set; }
    }

    /// <summary>A question and answer the institute wrote for its assistant. Only published ones are used.</summary>
    public class PublicAssistantFaq
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
        public bool IsPublished { get; set; } = true;
        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>
    /// One anonymous visitor's conversation with one institute's assistant. The visitor holds a random token;
    /// only its SHA-256 hash is stored. Every lookup is by (OrganizationId, TokenHash), so a token issued by
    /// one institute's assistant is unknown to every other institute's.
    /// </summary>
    public class PublicAssistantSession
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public string TokenHash { get; set; } = string.Empty;
        /// <summary>Hash of the visitor's network address (for limits only; the address itself is not stored).</summary>
        public string VisitorHash { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime LastActiveAt { get; set; }
        /// <summary>Visitor messages sent in this session.</summary>
        public int MessageCount { get; set; }
        public int LeadCount { get; set; }
        /// <summary>The latest counselor request made from this session (a get_in_touches row of the same institute).</summary>
        public int? EnquiryId { get; set; }
        public ICollection<PublicAssistantMessage> Messages { get; set; } = new List<PublicAssistantMessage>();
    }

    /// <summary>One message. Usage (requests, tokens, cost), feedback and analytics are all read from here.</summary>
    public class PublicAssistantMessage
    {
        public int Id { get; set; }
        public int SessionId { get; set; }
        public PublicAssistantSession Session { get; set; } = null!;
        /// <summary>Same as the session's; kept here so every analytics query filters on it directly.</summary>
        public int OrganizationId { get; set; }
        /// <summary>"visitor" or "assistant".</summary>
        public string Sender { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        /// <summary>Cards shown under an answer (JSON), built on the server from the institute's public data.</summary>
        public string? CardsJson { get; set; }
        public string? Intent { get; set; }
        public string? Model { get; set; }
        public int? PromptTokens { get; set; }
        public int? CompletionTokens { get; set; }
        public decimal? CostUsd { get; set; }
        /// <summary>Why the AI part did not complete (AI_UNAVAILABLE, AI_BUDGET_EXCEEDED, AI_FAILED, BLOCKED); null when it did.</summary>
        public string? FailureCode { get; set; }
        /// <summary>-1, 0 or 1 (assistant messages).</summary>
        public int Feedback { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
