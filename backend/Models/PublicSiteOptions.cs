namespace TalentSphereAPI.Models
{
    /// <summary>
    /// Bound from the "PublicSite" configuration section: the institute whose public website is served
    /// at the main site (today KINI's landing pages at "/"). Its public course catalogue
    /// (GET /api/v1/courses/public) lists only this institute's courses, never other institutes'.
    /// Other institutes get their own sites (Phase 6B), each scoped to its own institute.
    /// </summary>
    public class PublicSiteOptions
    {
        public const string SectionName = "PublicSite";

        /// <summary>
        /// Organization served by the main public site. Defaults to 1 (KINI, the original institute).
        /// Set PublicSite:OrganizationId to change it; the server decides, never the browser.
        /// </summary>
        public int OrganizationId { get; set; } = 1;
    }
}
