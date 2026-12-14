namespace TalentSphereAPI.Services.Assistant
{
    /// <summary>Shared argument checks for Copilot tools.</summary>
    public abstract class AssistantToolBase : IAssistantTool
    {
        public abstract string Name { get; }
        public abstract string Description { get; }
        public abstract IReadOnlyCollection<CopilotRole> Roles { get; }
        public virtual string? Permission => null;
        public abstract Task<ToolResult> RunAsync(AssistantCaller caller, ToolArgs args, CancellationToken ct);

        protected static readonly CopilotRole[] StudentOnly = { CopilotRole.Student };
        protected static readonly CopilotRole[] MentorOnly = { CopilotRole.Mentor };
        protected static readonly CopilotRole[] OrganizationOnly = { CopilotRole.Organization };
        protected static readonly CopilotRole[] MentorAndOrganization = { CopilotRole.Mentor, CopilotRole.Organization };

        protected static int RequireId(int? value, string name)
        {
            if (value is not > 0) throw new AssistantToolException("INVALID_ARGUMENT", $"Tell me which {name} you mean.");
            return value.Value;
        }

        protected static string? CleanTopic(string? topic)
        {
            if (string.IsNullOrWhiteSpace(topic)) return null;
            var t = topic.Trim();
            if (t.Length > 80) throw new AssistantToolException("INVALID_ARGUMENT", "That topic is too long; use a few words.");
            return t;
        }

        protected static int Count(int? requested, int fallback, int max)
        {
            if (requested == null) return fallback;
            if (requested < 1 || requested > max) throw new AssistantToolException("INVALID_ARGUMENT", $"Choose between 1 and {max}.");
            return requested.Value;
        }

        protected static string Difficulty(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Intermediate";
            foreach (var d in new[] { "Beginner", "Intermediate", "Advanced" })
                if (string.Equals(d, value.Trim(), StringComparison.OrdinalIgnoreCase)) return d;
            throw new AssistantToolException("INVALID_ARGUMENT", "Difficulty must be Beginner, Intermediate or Advanced.");
        }

        /// <summary>
        /// The reporting period: [From, To] in UTC days, defaulting to this month so far. At most 366 days.
        /// Returns an exclusive end so "To" includes the whole day.
        /// </summary>
        protected static (DateTime From, DateTime ToExclusive, string Label) Period(ToolArgs args, DateTime nowUtc)
        {
            var today = nowUtc.Date;
            var from = args.From?.Date ?? new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var to = args.To?.Date ?? today;
            if (to > today) to = today;
            if (from > to) throw new AssistantToolException("INVALID_ARGUMENT", "The start date must be on or before the end date.");
            if ((to - from).TotalDays > 366) throw new AssistantToolException("INVALID_ARGUMENT", "Choose a period of one year or less.");
            if (from.Year < 2000) throw new AssistantToolException("INVALID_ARGUMENT", "That start date is not valid.");
            return (DateTime.SpecifyKind(from, DateTimeKind.Utc), DateTime.SpecifyKind(to.AddDays(1), DateTimeKind.Utc), $"{from:d MMM yyyy} – {to:d MMM yyyy}");
        }

        protected static string Name2(string? first, string? last) => $"{first} {last}".Trim();
    }
}
