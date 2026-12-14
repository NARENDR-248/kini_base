namespace TalentSphereAPI.Models
{
    /// <summary>
    /// Phase 7J: something the exam page noticed during an attempt (tab hidden, fullscreen exit, copy and so on),
    /// or a server event (resume, device change, auto-submit). For mentor review only; no single event decides anything.
    /// </summary>
    public class AssessmentAttemptEvent
    {
        public long Id { get; set; }
        public int StudentAssessmentId { get; set; }
        public int AssessmentId { get; set; }
        public int StudentId { get; set; }
        public int? OrganizationId { get; set; }
        /// <summary>See <see cref="AssessmentEventTypes"/>.</summary>
        public string Type { get; set; } = string.Empty;
        /// <summary>Repeats of the same event sent together.</summary>
        public int Count { get; set; } = 1;
        public bool Suspicious { get; set; }
        public string? Detail { get; set; }
        /// <summary>The browser's own clock, for information only (never trusted).</summary>
        public DateTime? ClientTime { get; set; }
        public DateTime OccurredAt { get; set; }
    }

    public static class AssessmentEventTypes
    {
        // From the exam page (suspicious unless noted)
        public const string TabHidden = "TabHidden";
        public const string WindowBlur = "WindowBlur";
        public const string FullscreenExit = "FullscreenExit";
        public const string Copy = "Copy";
        public const string Cut = "Cut";
        public const string Paste = "Paste";
        public const string ContextMenu = "ContextMenu";
        public const string Reload = "Reload";
        public const string NavigateAway = "NavigateAway";
        public const string FullscreenEnter = "FullscreenEnter";   // not suspicious
        // Recorded by the server
        public const string Started = "Started";
        public const string Resumed = "Resumed";
        public const string DeviceChanged = "DeviceChanged";
        public const string Submitted = "Submitted";
        public const string AutoSubmitted = "AutoSubmitted";
        public const string LateAnswersIgnored = "LateAnswersIgnored";
        public const string Reviewed = "Reviewed";

        public static readonly HashSet<string> FromBrowser = new() { TabHidden, WindowBlur, FullscreenExit, Copy, Cut, Paste, ContextMenu, Reload, NavigateAway, FullscreenEnter };
        public static readonly HashSet<string> SuspiciousTypes = new() { TabHidden, WindowBlur, FullscreenExit, Copy, Cut, Paste, ContextMenu, Reload, NavigateAway, DeviceChanged };
    }
}
