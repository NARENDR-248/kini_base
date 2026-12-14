namespace TalentSphereAPI.Models
{
    /// <summary>
    /// An institute's portal branding: the colours its Organization, Mentor, Student and Employee portals use.
    /// One row per organization (unique OrganizationId); no row means the portals keep the default theme.
    /// The logo itself stays on Organizations.LogoUrl (Settings → Organization logo).
    /// Platform (Pirnav) branding lives in PlatformSettings and never comes from here.
    /// </summary>
    public class OrganizationBranding
    {
        public int OrganizationBrandingId { get; set; }

        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }

        /// <summary>#RRGGBB: active menu items, primary buttons, links.</summary>
        public string PrimaryColor { get; set; } = string.Empty;

        /// <summary>#RRGGBB: sidebar background.</summary>
        public string SecondaryColor { get; set; } = string.Empty;

        /// <summary>#RRGGBB: header accent and highlights. NULL = the primary colour.</summary>
        public string? AccentColor { get; set; }

        /// <summary>#RRGGBB: page background behind the cards. NULL = the default page colour.</summary>
        public string? BackgroundColor { get; set; }

        /// <summary>Optional line shown under the institute name in the portals.</summary>
        public string? Tagline { get; set; }

        /// <summary>false keeps the saved colours but shows the default theme in the portals.</summary>
        public bool ApplyToPortals { get; set; } = true;

        public DateTime UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }
    }
}
