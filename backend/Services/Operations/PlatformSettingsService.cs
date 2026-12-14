using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Operations
{
    public class SlaPolicyDto
    {
        public string Priority { get; set; } = string.Empty;
        public int FirstResponseMinutes { get; set; }
        public int ResolutionMinutes { get; set; }
        public bool RoundTheClock { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class PlatformSettingsDto
    {
        public GeneralSettings General { get; set; } = new();
        public SupportSettings Support { get; set; } = new();
        public NotificationSettings Notifications { get; set; } = new();
        public BrandingSettings Branding { get; set; } = new();
        public MaintenanceSettings Maintenance { get; set; } = new();
        public List<SlaPolicyDto> SlaPolicies { get; set; } = new();
        public Dictionary<string, string> Stamps { get; set; } = new();
    }

    /// <summary>What every signed-in user may see: name, support contacts, branding and an active maintenance notice.</summary>
    public class PlatformPublicInfoDto
    {
        public string PlatformName { get; set; } = "Kini EduHub";
        public string SupportEmail { get; set; } = string.Empty;
        public string SupportPhone { get; set; } = string.Empty;
        public BrandingSettings Branding { get; set; } = new();

        /// <summary>True when a logo is available at /api/v1/platform/logo (the storage path is never exposed).</summary>
        public bool HasLogo { get; set; }

        /// <summary>Changes whenever the logo is replaced, so clients can cache-bust /api/v1/platform/logo. Not the storage path.</summary>
        public string? LogoVersion { get; set; }

        public MaintenanceSettings? Maintenance { get; set; }
    }

    /// <summary>
    /// Platform settings sections (general, support, notifications, branding, maintenance) and SLA
    /// policies. Secrets (SMTP, API keys, connection strings) are never stored or returned here.
    /// </summary>
    public class PlatformSettingsService
    {
        public static readonly string[] Sections = { "general", "support", "notifications", "branding", "maintenance" };
        private static readonly Regex HexColor = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);
        private static readonly string[] Priorities = Enum.GetNames<SupportTicketPriority>();

        private readonly ApplicationDbContext _db;
        private readonly IPlatformAuditLogger? _audit;
        private readonly TimeProvider _clock;

        public PlatformSettingsService(ApplicationDbContext db, IPlatformAuditLogger? audit = null, TimeProvider? clock = null)
        {
            _db = db;
            _audit = audit;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        public async Task<T> GetSectionAsync<T>(string key, CancellationToken ct = default) where T : new()
        {
            var row = await _db.PlatformSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key, ct);
            return Parse<T>(row?.ValueJson);
        }

        private static T Parse<T>(string? json) where T : new()
        {
            if (string.IsNullOrWhiteSpace(json)) return new T();
            try { return JsonSerializer.Deserialize<T>(json, OperationsJson.Options) ?? new T(); }
            catch (JsonException) { return new T(); }
        }

        public async Task<PlatformSettingsDto> GetAllAsync(CancellationToken ct = default)
        {
            var rows = await _db.PlatformSettings.AsNoTracking().ToListAsync(ct);
            string? J(string k) => rows.FirstOrDefault(r => r.Key == k)?.ValueJson;
            return new PlatformSettingsDto
            {
                General = Parse<GeneralSettings>(J("general")),
                Support = Parse<SupportSettings>(J("support")),
                Notifications = Parse<NotificationSettings>(J("notifications")),
                Branding = Parse<BrandingSettings>(J("branding")),
                Maintenance = Parse<MaintenanceSettings>(J("maintenance")),
                SlaPolicies = await SlaPoliciesAsync(ct),
                Stamps = rows.ToDictionary(r => r.Key, r => r.ConcurrencyStamp),
            };
        }

        public async Task<PlatformPublicInfoDto> PublicInfoAsync(CancellationToken ct = default)
        {
            var general = await GetSectionAsync<GeneralSettings>("general", ct);
            var maintenance = await GetSectionAsync<MaintenanceSettings>("maintenance", ct);
            var branding = await GetSectionAsync<BrandingSettings>("branding", ct);
            var hasLogo = branding.LogoPath != null;
            var logoVersion = hasLogo
                ? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(branding.LogoPath!)))[..12].ToLowerInvariant()
                : null;
            branding.LogoPath = null;
            var now = Now;
            var active = maintenance.NoticeEnabled && !string.IsNullOrWhiteSpace(maintenance.Message)
                         && (maintenance.EndsAt == null || maintenance.EndsAt > now);
            return new PlatformPublicInfoDto
            {
                PlatformName = general.PlatformName,
                SupportEmail = general.SupportEmail,
                SupportPhone = general.SupportPhone,
                Branding = branding,
                HasLogo = hasLogo,
                LogoVersion = logoVersion,
                Maintenance = active ? maintenance : null,
            };
        }

        public async Task<List<SlaPolicyDto>> SlaPoliciesAsync(CancellationToken ct = default)
        {
            var rows = await _db.PlatformSupportSlaPolicies.AsNoTracking().ToListAsync(ct);
            return Enum.GetValues<SupportTicketPriority>().Reverse().Select(p =>
            {
                var r = rows.FirstOrDefault(x => x.Priority == p);
                var d = DefaultSla(p);
                return new SlaPolicyDto
                {
                    Priority = p.ToString(),
                    FirstResponseMinutes = r?.FirstResponseMinutes ?? d.FirstResponseMinutes,
                    ResolutionMinutes = r?.ResolutionMinutes ?? d.ResolutionMinutes,
                    RoundTheClock = r?.RoundTheClock ?? d.RoundTheClock,
                    IsActive = r?.IsActive ?? true,
                };
            }).ToList();
        }

        public static PlatformSupportSlaPolicy DefaultSla(SupportTicketPriority p) => p switch
        {
            SupportTicketPriority.Critical => new() { Priority = p, FirstResponseMinutes = 60, ResolutionMinutes = 480, RoundTheClock = true },
            SupportTicketPriority.High => new() { Priority = p, FirstResponseMinutes = 240, ResolutionMinutes = 1440 },
            SupportTicketPriority.Medium => new() { Priority = p, FirstResponseMinutes = 720, ResolutionMinutes = 4320 },
            _ => new() { Priority = p, FirstResponseMinutes = 1440, ResolutionMinutes = 7200 },
        };

        public async Task<PlatformSupportSlaPolicy> SlaForAsync(SupportTicketPriority p, CancellationToken ct = default) =>
            await _db.PlatformSupportSlaPolicies.AsNoTracking().FirstOrDefaultAsync(x => x.Priority == p && x.IsActive, ct) ?? DefaultSla(p);

        /// <summary>Replaces one settings section after validation. Optimistic concurrency via stamp.</summary>
        public async Task<PlatformSettingsDto> UpdateSectionAsync(string key, JsonElement value, string? stamp, int actorId, CancellationToken ct = default)
        {
            key = (key ?? string.Empty).Trim().ToLowerInvariant();
            if (!Sections.Contains(key)) throw BillingException.NotFound("Settings section");

            var row = await _db.PlatformSettings.FirstOrDefaultAsync(s => s.Key == key, ct);

            string json;
            switch (key)
            {
                case "general": json = Serialize(Validate(Read<GeneralSettings>(value))); break;
                case "support": json = Serialize(Validate(Read<SupportSettings>(value))); break;
                case "notifications": json = Serialize(Validate(Read<NotificationSettings>(value))); break;
                case "branding":
                    var branding = Validate(Read<BrandingSettings>(value));
                    branding.LogoPath = Parse<BrandingSettings>(row?.ValueJson).LogoPath; // the logo is only changed by upload
                    json = Serialize(branding);
                    break;
                default: json = Serialize(Validate(Read<MaintenanceSettings>(value))); break;
            }

            if (row == null)
            {
                row = new PlatformSetting { Key = key };
                _db.PlatformSettings.Add(row);
            }
            else if (!string.IsNullOrEmpty(stamp) && stamp != row.ConcurrencyStamp)
                throw new BillingException(409, "CONCURRENCY_CONFLICT", "These settings were changed by someone else. Reload and try again.");

            row.ValueJson = json;
            row.UpdatedAt = Now;
            row.UpdatedBy = actorId;
            row.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            _audit?.Add("PlatformSettings.Updated", actorId, null, $"Section: {key}", "PlatformSettings", key);
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException) { throw new BillingException(409, "CONCURRENCY_CONFLICT", "These settings were changed by someone else. Reload and try again."); }
            return await GetAllAsync(ct);
        }

        /// <summary>Stores the uploaded platform logo path (relative to private storage) in the branding section.</summary>
        public async Task<string?> SetLogoAsync(string? storagePath, int actorId, CancellationToken ct = default)
        {
            var row = await _db.PlatformSettings.FirstOrDefaultAsync(s => s.Key == "branding", ct);
            if (row == null) { row = new PlatformSetting { Key = "branding" }; _db.PlatformSettings.Add(row); }
            var branding = Parse<BrandingSettings>(row.ValueJson);
            var previous = branding.LogoPath;
            branding.LogoPath = storagePath;
            row.ValueJson = Serialize(branding);
            row.UpdatedAt = Now;
            row.UpdatedBy = actorId;
            row.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            _audit?.Add(storagePath == null ? "PlatformSettings.LogoRemoved" : "PlatformSettings.LogoUpdated", actorId, null, null, "PlatformSettings", "branding");
            await _db.SaveChangesAsync(ct);
            return previous;
        }

        public async Task<List<SlaPolicyDto>> UpdateSlaAsync(List<SlaPolicyDto> input, int actorId, CancellationToken ct = default)
        {
            if (input == null || input.Count == 0) throw BillingException.Invalid("slaPolicies", "Send at least one policy.");
            foreach (var dto in input)
            {
                if (!Enum.TryParse<SupportTicketPriority>(dto.Priority, true, out var p))
                    throw BillingException.Invalid("priority", "Unknown priority.");
                if (dto.FirstResponseMinutes is < 5 or > 43200)
                    throw BillingException.Invalid($"{p}.firstResponseMinutes", "First response must be between 5 minutes and 30 days.");
                if (dto.ResolutionMinutes < dto.FirstResponseMinutes || dto.ResolutionMinutes > 129600)
                    throw BillingException.Invalid($"{p}.resolutionMinutes", "Resolution must be at least the first-response time and at most 90 days.");
                var row = await _db.PlatformSupportSlaPolicies.FirstOrDefaultAsync(x => x.Priority == p, ct);
                if (row == null) { row = new PlatformSupportSlaPolicy { Priority = p }; _db.PlatformSupportSlaPolicies.Add(row); }
                row.FirstResponseMinutes = dto.FirstResponseMinutes;
                row.ResolutionMinutes = dto.ResolutionMinutes;
                row.RoundTheClock = dto.RoundTheClock;
                row.IsActive = dto.IsActive;
                row.UpdatedAt = Now;
                row.UpdatedBy = actorId;
            }
            _audit?.Add("PlatformSettings.SlaUpdated", actorId, null, string.Join(", ", input.Select(i => $"{i.Priority}: {i.FirstResponseMinutes}/{i.ResolutionMinutes} min")),
                "PlatformSettings", "sla");
            await _db.SaveChangesAsync(ct);
            return await SlaPoliciesAsync(ct);
        }

        private static T Read<T>(JsonElement value) where T : new()
        {
            // A missing or non-object body is a client error, not a server failure.
            if (value.ValueKind != JsonValueKind.Object) throw BillingException.Invalid("value", "Send the settings as an object.");
            try { return value.Deserialize<T>(OperationsJson.Options) ?? new T(); }
            catch (JsonException) { throw BillingException.Invalid("settings", "The settings could not be read."); }
        }

        private static string Serialize<T>(T value) => JsonSerializer.Serialize(value, OperationsJson.Options);

        private static GeneralSettings Validate(GeneralSettings s)
        {
            s.PlatformName = OperationsText.Clean(s.PlatformName, 100);
            if (s.PlatformName.Length < 2) throw BillingException.Invalid("platformName", "Enter the platform name.");
            s.SupportEmail = OperationsText.Clean(s.SupportEmail, 150);
            if (s.SupportEmail.Length > 0 && !OperationsText.IsEmail(s.SupportEmail)) throw BillingException.Invalid("supportEmail", "Enter a valid email address.");
            s.SupportPhone = OperationsText.Clean(s.SupportPhone, 30);
            if (s.SupportPhone.Length > 0 && !Regex.IsMatch(s.SupportPhone, @"^[+0-9 ()-]{6,30}$")) throw BillingException.Invalid("supportPhone", "Enter a valid phone number.");
            s.Website = OperationsText.Clean(s.Website, 200);
            if (s.Website.Length > 0 && !Regex.IsMatch(s.Website, @"^(https?://)?[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+(/[^\s]*)?$"))
                throw BillingException.Invalid("website", "Enter a website like www.pirnav.com.");
            s.BusinessAddress = OperationsText.Clean(s.BusinessAddress, 500);
            s.DefaultCurrency = OperationsText.Clean(s.DefaultCurrency, 3).ToUpperInvariant();
            if (!Regex.IsMatch(s.DefaultCurrency, "^[A-Z]{3}$")) throw BillingException.Invalid("defaultCurrency", "Use a 3-letter currency code, e.g. INR.");
            s.DefaultTimeZone = OperationsText.Clean(s.DefaultTimeZone, 60);
            if (!ValidZone(s.DefaultTimeZone)) throw BillingException.Invalid("defaultTimeZone", "Unknown time zone.");
            s.LogoPath = null; // the logo is uploaded separately, never set from JSON
            return s;
        }

        private static SupportSettings Validate(SupportSettings s)
        {
            s.Categories = (s.Categories ?? new()).Select(c => OperationsText.Clean(c, 60)).Where(c => c.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(40).ToList();
            if (s.Categories.Count == 0) throw BillingException.Invalid("categories", "Keep at least one ticket category.");
            if (!Priorities.Contains(s.DefaultPriority)) throw BillingException.Invalid("defaultPriority", "Choose Low, Medium, High or Critical.");
            if (s.MaxAttachmentMb is < 1 or > 20) throw BillingException.Invalid("maxAttachmentMb", "Use 1 to 20 MB.");
            if (s.OrganizationReopenDays is < 0 or > 90) throw BillingException.Invalid("organizationReopenDays", "Use 0 to 90 days.");
            var bh = s.BusinessHours ??= new BusinessHours();
            if (!ValidZone(bh.TimeZone)) throw BillingException.Invalid("businessHours.timeZone", "Unknown time zone.");
            bh.Days = (bh.Days ?? new()).Where(d => d is >= 0 and <= 6).Distinct().OrderBy(d => d).ToList();
            if (bh.Days.Count == 0) throw BillingException.Invalid("businessHours.days", "Choose at least one working day.");
            if (!TimeSpan.TryParse(bh.Start, out var st) || !TimeSpan.TryParse(bh.End, out var en) || en <= st || en > TimeSpan.FromHours(24))
                throw BillingException.Invalid("businessHours", "The end time must be after the start time (HH:mm).");
            var esc = s.Escalation ??= new EscalationSettings();
            if (esc.WarnBeforeDueMinutes is < 0 or > 1440) throw BillingException.Invalid("escalation.warnBeforeDueMinutes", "Use 0 to 1440 minutes.");
            esc.NotifyRoleOnOverdue = OperationsText.Clean(esc.NotifyRoleOnOverdue, 40).ToUpperInvariant();
            return s;
        }

        private static NotificationSettings Validate(NotificationSettings s)
        {
            s.RenewalReminderDays = (s.RenewalReminderDays ?? new()).Where(d => d is >= 1 and <= 90).Distinct().OrderByDescending(d => d).Take(8).ToList();
            return s;
        }

        private static BrandingSettings Validate(BrandingSettings s)
        {
            if (!HexColor.IsMatch(s.PrimaryColor ?? "")) throw BillingException.Invalid("primaryColor", "Use a colour like #0B2A5B.");
            if (!HexColor.IsMatch(s.SecondaryColor ?? "")) throw BillingException.Invalid("secondaryColor", "Use a colour like #F97316.");
            s.AccentColor = OptionalColor(s.AccentColor, "accentColor");
            s.BackgroundColor = OptionalColor(s.BackgroundColor, "backgroundColor");
            s.PrimaryColor = s.PrimaryColor.ToUpperInvariant();
            s.SecondaryColor = s.SecondaryColor.ToUpperInvariant();
            s.FooterText = OperationsText.Clean(s.FooterText, 300);
            s.LogoPath = null;
            return s;
        }

        private static string? OptionalColor(string? value, string field)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var v = value.Trim();
            if (!HexColor.IsMatch(v)) throw BillingException.Invalid(field, "Use a colour like #1F96B5.");
            return v.ToUpperInvariant();
        }

        private static MaintenanceSettings Validate(MaintenanceSettings s)
        {
            s.Message = OperationsText.Clean(s.Message, 500);
            if (s.NoticeEnabled && s.Message.Length < 5) throw BillingException.Invalid("message", "Write the notice users will see.");
            if (s.StartsAt != null && s.EndsAt != null && s.EndsAt <= s.StartsAt) throw BillingException.Invalid("endsAt", "The end must be after the start.");
            return s;
        }

        private static bool ValidZone(string? id)
        {
            try { TimeZoneInfo.FindSystemTimeZoneById(id ?? ""); return true; }
            catch (Exception) { return false; }
        }
    }
}
