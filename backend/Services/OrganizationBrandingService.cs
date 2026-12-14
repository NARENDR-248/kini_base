using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Tenancy;

namespace TalentSphereAPI.Services
{
    public class OrganizationBrandingInput
    {
        public string? PrimaryColor { get; set; }
        public string? SecondaryColor { get; set; }
        public string? AccentColor { get; set; }
        public string? BackgroundColor { get; set; }
        public string? Tagline { get; set; }
        public bool ApplyToPortals { get; set; } = true;
    }

    /// <summary>What a portal needs to brand itself. Colours are null when the institute has none saved.</summary>
    public class OrganizationBrandingDto
    {
        public int OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string? LogoUrl { get; set; }
        public string? Tagline { get; set; }
        public bool Configured { get; set; }
        public bool ApplyToPortals { get; set; }
        public string? PrimaryColor { get; set; }
        public string? SecondaryColor { get; set; }
        public string? AccentColor { get; set; }
        public string? BackgroundColor { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class OrganizationBrandingException : Exception
    {
        public int StatusCode { get; }
        public IReadOnlyDictionary<string, string> Errors { get; }

        public OrganizationBrandingException(int statusCode, string message, IReadOnlyDictionary<string, string>? errors = null)
            : base(message)
        {
            StatusCode = statusCode;
            Errors = errors ?? new Dictionary<string, string>();
        }
    }

    /// <summary>
    /// Portal branding of the signed-in user's organization. The organization always comes from the token
    /// (ITenantContext), so a user can read and an admin can change only their own institute's branding.
    /// </summary>
    public class OrganizationBrandingService
    {
        public const int TaglineMaxLength = 120;
        private static readonly Regex Hex = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;

        public OrganizationBrandingService(ApplicationDbContext db, ITenantContext tenant)
        {
            _db = db;
            _tenant = tenant;
        }

        public async Task<OrganizationBrandingDto> GetAsync(CancellationToken ct = default)
        {
            var organizationId = _tenant.OrganizationId;
            var org = await _db.Organizations.AsNoTracking()
                .Where(o => o.OrganizationId == organizationId)
                .Select(o => new { o.OrganizationId, o.OrganizationName, o.LogoUrl })
                .FirstOrDefaultAsync(ct)
                ?? throw new OrganizationBrandingException(404, "Organization not found.");
            var row = await _db.OrganizationBrandings.AsNoTracking()
                .FirstOrDefaultAsync(b => b.OrganizationId == organizationId, ct);
            return new OrganizationBrandingDto
            {
                OrganizationId = org.OrganizationId,
                OrganizationName = org.OrganizationName,
                LogoUrl = org.LogoUrl,
                Tagline = row?.Tagline,
                Configured = row != null,
                ApplyToPortals = row?.ApplyToPortals ?? true, // the default for a first save; unconfigured portals stay unthemed
                PrimaryColor = row?.PrimaryColor,
                SecondaryColor = row?.SecondaryColor,
                AccentColor = row?.AccentColor,
                BackgroundColor = row?.BackgroundColor,
                UpdatedAt = row?.UpdatedAt,
            };
        }

        public async Task<OrganizationBrandingDto> SaveAsync(OrganizationBrandingInput input, int? userId, CancellationToken ct = default)
        {
            var organizationId = _tenant.OrganizationId;
            var errors = new Dictionary<string, string>();
            var primary = Color(input.PrimaryColor, "primaryColor", required: true, errors);
            var secondary = Color(input.SecondaryColor, "secondaryColor", required: true, errors);
            var accent = Color(input.AccentColor, "accentColor", required: false, errors);
            var background = Color(input.BackgroundColor, "backgroundColor", required: false, errors);
            var tagline = string.IsNullOrWhiteSpace(input.Tagline) ? null : input.Tagline.Trim();
            if (tagline != null && tagline.Length > TaglineMaxLength)
                errors["tagline"] = $"Tagline can be at most {TaglineMaxLength} characters.";
            if (errors.Count > 0)
                throw new OrganizationBrandingException(400, errors.Values.First(), errors);

            if (!await _db.Organizations.AnyAsync(o => o.OrganizationId == organizationId, ct))
                throw new OrganizationBrandingException(404, "Organization not found.");

            var row = await _db.OrganizationBrandings.FirstOrDefaultAsync(b => b.OrganizationId == organizationId, ct);
            if (row == null)
            {
                row = new OrganizationBranding { OrganizationId = organizationId };
                _db.OrganizationBrandings.Add(row);
            }
            row.PrimaryColor = primary!;
            row.SecondaryColor = secondary!;
            row.AccentColor = accent;
            row.BackgroundColor = background;
            row.Tagline = tagline;
            row.ApplyToPortals = input.ApplyToPortals;
            row.UpdatedAt = DateTime.UtcNow;
            row.UpdatedBy = userId;
            await _db.SaveChangesAsync(ct);
            return await GetAsync(ct);
        }

        /// <summary>Removes the saved colours; the portals return to the default theme. The logo is not touched.</summary>
        public async Task<bool> ResetAsync(CancellationToken ct = default)
        {
            var organizationId = _tenant.OrganizationId;
            var row = await _db.OrganizationBrandings.FirstOrDefaultAsync(b => b.OrganizationId == organizationId, ct);
            if (row == null) return false;
            _db.OrganizationBrandings.Remove(row);
            await _db.SaveChangesAsync(ct);
            return true;
        }

        private static string? Color(string? value, string field, bool required, Dictionary<string, string> errors)
        {
            var text = value?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                if (required) errors[field] = $"{Label(field)} is required.";
                return null;
            }
            if (!Hex.IsMatch(text))
            {
                errors[field] = $"{Label(field)} must be a colour like #1A2B3C.";
                return null;
            }
            return text.ToUpperInvariant();
        }

        private static string Label(string field) => field switch
        {
            "primaryColor" => "Primary colour",
            "secondaryColor" => "Secondary colour",
            "accentColor" => "Accent colour",
            _ => "Background colour",
        };
    }
}
