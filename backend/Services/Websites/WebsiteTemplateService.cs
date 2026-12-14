using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Websites
{
    /// <summary>A built-in institute website design. Which plans may use it is data (PlanFeatures), not code.</summary>
    public sealed record WebsiteTemplateDefinition(string Id, string Name, string Description, string FeatureCode, string PreviewImage);

    /// <summary>
    /// The website designs that exist in the frontend. The list lives with the templates themselves;
    /// who may use each one is decided only by its feature code in PlatformFeatures / PlanFeatures,
    /// which Super Admin manages in Features → Plan features.
    /// </summary>
    public static class WebsiteTemplateCatalog
    {
        public const string FeaturePrefix = "website.template.";
        public const string CustomizationAdvanced = "website.customization.advanced";
        public const string CustomizationFull = "website.customization.full";

        public static readonly IReadOnlyList<WebsiteTemplateDefinition> All = new[]
        {
            new WebsiteTemplateDefinition("modern-academy", "Modern Academy",
                "A bright, friendly layout with a large hero, course cards and upcoming batches.",
                FeaturePrefix + "modern-academy", "/website-templates/modern-academy.webp"),
            new WebsiteTemplateDefinition("professional-institute", "Professional Institute",
                "A calm, formal layout for established institutes: programmes, faculty and admissions.",
                FeaturePrefix + "professional-institute", "/website-templates/professional-institute.webp"),
            new WebsiteTemplateDefinition("tech-academy", "Tech Academy",
                "A dark, technical layout for coding and cloud courses, with tracks and batch timelines.",
                FeaturePrefix + "tech-academy", "/website-templates/tech-academy.webp"),
            new WebsiteTemplateDefinition("premium-education", "Premium Education",
                "A campus-style layout with full-width imagery, programmes and a refined look.",
                FeaturePrefix + "premium-education", "/website-templates/premium-education.webp"),
        };

        /// <summary>Used when there is no plan to check against (registration with no plans configured).</summary>
        public static WebsiteTemplateDefinition Default => All[0];

        public static WebsiteTemplateDefinition? Find(string? id) =>
            All.FirstOrDefault(t => string.Equals(t.Id, id?.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public class WebsiteTemplateOptionDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string PreviewImage { get; set; } = string.Empty;
        public bool Available { get; set; }
        /// <summary>For an unavailable template: the cheapest active plan that includes it, if any.</summary>
        public string? AvailableOn { get; set; }
    }

    public class WebsiteTemplateListDto
    {
        public int PlanId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        /// <summary>The plan's first available template (preselected on the registration page). NULL if none.</summary>
        public string? DefaultTemplate { get; set; }
        public List<WebsiteTemplateOptionDto> Templates { get; set; } = new();
    }

    public class WebsiteTemplateService
    {
        private readonly ApplicationDbContext _db;
        public WebsiteTemplateService(ApplicationDbContext db) => _db = db;

        /// <summary>Feature codes switched on for a plan (only globally active features count).</summary>
        private Task<List<string>> PlanFeatureCodesAsync(int planId, CancellationToken ct) =>
            _db.PlanFeatures.AsNoTracking()
                .Where(p => p.PlanId == planId && p.Feature!.IsActive)
                .Select(p => p.Feature!.Code)
                .ToListAsync(ct);

        private async Task<SubscriptionPlan> ActivePlanAsync(int planId, CancellationToken ct) =>
            await _db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == planId && p.Status == SubscriptionPlanStatus.Active, ct)
            ?? throw BillingException.Invalid("planId", "Choose an available plan.");

        public async Task<WebsiteTemplateListDto> ListForPlanAsync(int planId, CancellationToken ct = default)
        {
            var plan = await ActivePlanAsync(planId, ct);
            var codes = (await PlanFeatureCodesAsync(planId, ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Cheapest active plan that unlocks each template, to tell the owner what to choose instead.
            var templateCodes = WebsiteTemplateCatalog.All.Select(t => t.FeatureCode).ToList();
            var unlocks = await _db.PlanFeatures.AsNoTracking()
                .Where(p => templateCodes.Contains(p.Feature!.Code) && p.Feature.IsActive && p.Plan!.Status == SubscriptionPlanStatus.Active)
                .Select(p => new { p.Feature!.Code, p.Plan!.Name, p.Plan.SortOrder, p.Plan.MonthlyPrice })
                .ToListAsync(ct);

            var templates = WebsiteTemplateCatalog.All.Select(t => new WebsiteTemplateOptionDto
            {
                Id = t.Id,
                Name = t.Name,
                Description = t.Description,
                PreviewImage = t.PreviewImage,
                Available = codes.Contains(t.FeatureCode),
                AvailableOn = codes.Contains(t.FeatureCode) ? null : unlocks
                    .Where(u => string.Equals(u.Code, t.FeatureCode, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(u => u.SortOrder).ThenBy(u => u.MonthlyPrice).Select(u => u.Name).FirstOrDefault(),
            }).ToList();

            return new WebsiteTemplateListDto
            {
                PlanId = plan.PlanId,
                PlanName = plan.Name,
                DefaultTemplate = templates.FirstOrDefault(t => t.Available)?.Id,
                Templates = templates,
            };
        }

        /// <summary>
        /// The template id to save for a registration on this plan. Throws a field error when the choice is
        /// missing, unknown or not included in the plan. Never trusts what the browser says is allowed.
        /// </summary>
        public async Task<string> ResolveForPlanAsync(int planId, string? requested, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(requested))
                throw BillingException.Invalid("websiteTemplate", "Choose a website design for your institute.");
            var template = WebsiteTemplateCatalog.Find(requested)
                ?? throw BillingException.Invalid("websiteTemplate", "Choose one of the website designs shown.");
            await ActivePlanAsync(planId, ct);
            var codes = await PlanFeatureCodesAsync(planId, ct);
            if (!codes.Contains(template.FeatureCode, StringComparer.OrdinalIgnoreCase))
                throw BillingException.Invalid("websiteTemplate", $"{template.Name} isn't included in the plan you chose. Pick another design or another plan.");
            return template.Id;
        }
    }
}
