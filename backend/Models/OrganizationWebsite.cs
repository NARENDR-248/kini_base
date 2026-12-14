namespace TalentSphereAPI.Models
{
    /// <summary>Whether an institute's public website can be seen. Nothing is public until Published.</summary>
    public enum WebsiteStatus { Draft, Published, Offline }

    /// <summary>
    /// An institute's public website settings (Phase 6B). One row per institute, created at registration
    /// with the template the owner chose, always as Draft. It becomes visible only after the institute is
    /// approved and an Institute Admin publishes it. KINI's own site at "/" does not use this table.
    /// </summary>
    public class OrganizationWebsite
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }

        /// <summary>Template id from <c>WebsiteTemplateCatalog</c> (e.g. "modern-academy"). Kept even if a later plan doesn't include it.</summary>
        public string TemplateCode { get; set; } = string.Empty;

        public WebsiteStatus Status { get; set; } = WebsiteStatus.Draft;

        /// <summary>Content being edited (JSON; sections, texts, banner). NULL until the admin edits it.</summary>
        public string? DraftJson { get; set; }

        /// <summary>Content visitors see, copied from the draft on publish.</summary>
        public string? PublishedJson { get; set; }
        public DateTime? PublishedAt { get; set; }
        public int? PublishedBy { get; set; }

        // ---- Branding & Theme (colours + typography). Kept apart from the content draft so a theme can be
        // saved and published on its own. NULL = never set = the template's own look (unchanged). ----

        /// <summary>Theme being edited (JSON, see <c>WebsiteTheme</c>). Never shown to visitors.</summary>
        public string? ThemeDraftJson { get; set; }

        /// <summary>Theme visitors see, copied from the theme draft on "Publish Theme".</summary>
        public string? ThemePublishedJson { get; set; }
        public DateTime? ThemeUpdatedAt { get; set; }
        public DateTime? ThemePublishedAt { get; set; }
        public int? ThemePublishedBy { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    }

    /// <summary>
    /// Phase 6C.2 (decision D5): a testimonial the institute adds to its website. Shown only when published.
    /// The institute is responsible for having the person's permission; Kini EduHub never invents quotes.
    /// </summary>
    public class OrganizationTestimonial
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public string AuthorName { get; set; } = string.Empty;
        /// <summary>e.g. "Full Stack .NET, 2025 batch".</summary>
        public string? AuthorDetail { get; set; }
        public string Quote { get; set; } = string.Empty;
        public bool IsPublished { get; set; }
        public int SortOrder { get; set; }
        public int? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    }

    /// <summary>A website address an institute used before; visits to it are sent to the institute's current one.</summary>
    public class OrganizationSlugRedirect
    {
        public int Id { get; set; }
        public string OldSlug { get; set; } = string.Empty;
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
