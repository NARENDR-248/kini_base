using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Operations
{
    // =====================================================================
    // Super Admin Phase 6: shared types for support, announcements,
    // notifications, reports and platform settings.
    // =====================================================================

    /// <summary>A signed-in Kini EduHub staff member, with permissions loaded from the database.</summary>
    public sealed record PlatformActor(int SuperAdminId, string Name, string Email, PlatformAccess Access)
    {
        public bool Has(string permission) => Access.Has(permission);
    }

    /// <summary>A signed-in organization admin. OrganizationId always comes from the token.</summary>
    public sealed record OrgAdminActor(int OrganizationId, string Name, string Email);

    /// <summary>Anyone reading the announcement feed. Audience and organization come from the token.</summary>
    public sealed record FeedViewer(string ReaderType, int ReaderId, int? OrganizationId, string Audience);

    public static class OperationsJson
    {
        public static readonly JsonSerializerOptions Options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() },
        };
    }

    public static class Audiences
    {
        public const string OrganizationAdmins = "OrganizationAdmins";
        public const string Mentors = "Mentors";
        public const string Employees = "Employees";
        public const string HR = "HR";
        public const string Students = "Students";
        public const string PlatformStaff = "PlatformStaff";
        public static readonly string[] All = { OrganizationAdmins, Mentors, Employees, HR, Students, PlatformStaff };

        /// <summary>Maps a token role to an announcement audience. Unknown roles see nothing.</summary>
        public static string? ForRole(string? role) => role switch
        {
            "SuperAdmin" => PlatformStaff,
            "OrganizationAdmin" or "Organization" => OrganizationAdmins,
            "Mentor" => Mentors,
            "Student" => Students,
            "HR" or "HRRecruiter" or "HRExecutive" => HR,
            "Employee" or "OperationAssociate" => Employees,
            _ => null,
        };
    }

    // ---------------- Settings sections (stored as JSON in PlatformSettings) ----------------

    public class GeneralSettings
    {
        public string PlatformName { get; set; } = "Kini EduHub";
        public string SupportEmail { get; set; } = string.Empty;
        public string SupportPhone { get; set; } = string.Empty;

        /// <summary>Platform owner's public website, printed on subscription invoices. Optional.</summary>
        public string Website { get; set; } = string.Empty;

        public string BusinessAddress { get; set; } = string.Empty;
        public string DefaultCurrency { get; set; } = "INR";
        public string DefaultTimeZone { get; set; } = "Asia/Kolkata";
        public string? LogoPath { get; set; }
    }

    public class BusinessHours
    {
        public string TimeZone { get; set; } = "Asia/Kolkata";

        /// <summary>Days of week the support desk works (0 = Sunday … 6 = Saturday).</summary>
        public List<int> Days { get; set; } = new() { 1, 2, 3, 4, 5, 6 };

        public string Start { get; set; } = "09:00";
        public string End { get; set; } = "18:00";
    }

    public class EscalationSettings
    {
        /// <summary>A ticket counts as "at risk" this many minutes before a due time.</summary>
        public int WarnBeforeDueMinutes { get; set; } = 30;

        /// <summary>Platform role whose members are notified when a ticket becomes overdue.</summary>
        public string NotifyRoleOnOverdue { get; set; } = "PLATFORM_ADMIN";
    }

    public class SupportSettings
    {
        public List<string> Categories { get; set; } = new();
        public string DefaultPriority { get; set; } = "Medium";
        public int MaxAttachmentMb { get; set; } = 5;
        public BusinessHours BusinessHours { get; set; } = new();
        public EscalationSettings Escalation { get; set; } = new();

        /// <summary>An organization can reopen a resolved ticket for this many days.</summary>
        public int OrganizationReopenDays { get; set; } = 14;
    }

    public class NotificationSettings
    {
        public bool InAppEnabled { get; set; } = true;
        public bool EmailEnabled { get; set; } = true;
        public List<int> RenewalReminderDays { get; set; } = new() { 30, 15, 7, 3, 1 };
        public bool SupportEmailToAssignee { get; set; } = true;
        public bool SupportEmailToOrganization { get; set; } = true;
    }

    public class BrandingSettings
    {
        public string? LogoPath { get; set; }
        public string PrimaryColor { get; set; } = "#0B2A5B";
        public string SecondaryColor { get; set; } = "#F97316";

        /// <summary>Highlight colour for the Super Admin layout (badges, header accents). Optional.</summary>
        public string? AccentColor { get; set; }

        /// <summary>Page background behind the Super Admin cards. Optional.</summary>
        public string? BackgroundColor { get; set; }

        /// <summary>
        /// When true the Super Admin layout (sidebar, header, buttons, tabs, links) uses these colours.
        /// False for branding saved before this existed, so the current look doesn't change on its own.
        /// Never applies to organization portals or institute websites.
        /// </summary>
        public bool ApplyToSuperAdmin { get; set; }

        public string FooterText { get; set; } = string.Empty;
    }

    /// <summary>A notice banner only. There is deliberately no lockout switch.</summary>
    public class MaintenanceSettings
    {
        public bool NoticeEnabled { get; set; }
        public string Message { get; set; } = string.Empty;
        public DateTime? StartsAt { get; set; }
        public DateTime? EndsAt { get; set; }
    }

    // ---------------- SLA (business hours) ----------------

    /// <summary>
    /// Business-hours arithmetic for SLA due times. All inputs and outputs are UTC; the
    /// working calendar is evaluated in the configured time zone.
    /// The clock starts when a ticket is created (or reopened), pauses while the ticket waits
    /// for the organization, and stops at the first public reply (first response) or at
    /// Resolved (resolution).
    /// </summary>
    public static class SupportSla
    {
        private const int MaxDays = 400;

        public static TimeZoneInfo Zone(string? id)
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(id) ? "Asia/Kolkata" : id); }
            catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"); }
            catch (InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
        }

        public static (TimeSpan Start, TimeSpan End) Window(BusinessHours bh)
        {
            var start = TimeSpan.TryParse(bh.Start, out var s) ? s : TimeSpan.FromHours(9);
            var end = TimeSpan.TryParse(bh.End, out var e) ? e : TimeSpan.FromHours(18);
            return end > start ? (start, end) : (TimeSpan.FromHours(9), TimeSpan.FromHours(18));
        }

        /// <summary>Adds working minutes to a UTC instant.</summary>
        public static DateTime AddMinutes(DateTime startUtc, int minutes, BusinessHours bh, bool roundTheClock)
        {
            startUtc = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc);
            if (minutes <= 0) return startUtc;
            if (roundTheClock || bh.Days.Count == 0) return startUtc.AddMinutes(minutes);

            var zone = Zone(bh.TimeZone);
            var (open, close) = Window(bh);
            var local = TimeZoneInfo.ConvertTimeFromUtc(startUtc, zone);
            double remaining = minutes;
            for (var i = 0; i < MaxDays && remaining > 0; i++)
            {
                var day = local.Date;
                if (bh.Days.Contains((int)day.DayOfWeek))
                {
                    var from = local.TimeOfDay < open ? day + open : local;
                    var to = day + close;
                    if (from < to)
                    {
                        var available = (to - from).TotalMinutes;
                        if (remaining <= available)
                            return ToUtc(from.AddMinutes(remaining), zone);
                        remaining -= available;
                    }
                }
                local = day.AddDays(1);
            }
            return startUtc.AddMinutes(minutes); // calendar misconfigured: fall back to wall-clock time
        }

        /// <summary>Working minutes between two UTC instants (0 when to &lt;= from).</summary>
        public static double MinutesBetween(DateTime fromUtc, DateTime toUtc, BusinessHours bh, bool roundTheClock)
        {
            if (toUtc <= fromUtc) return 0;
            if (roundTheClock || bh.Days.Count == 0) return (toUtc - fromUtc).TotalMinutes;
            var zone = Zone(bh.TimeZone);
            var (open, close) = Window(bh);
            var a = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc), zone);
            var b = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(toUtc, DateTimeKind.Utc), zone);
            double total = 0;
            for (var day = a.Date; day <= b.Date && (day - a.Date).TotalDays < MaxDays; day = day.AddDays(1))
            {
                if (!bh.Days.Contains((int)day.DayOfWeek)) continue;
                var s = Max(day + open, a);
                var e = Min(day + close, b);
                if (e > s) total += (e - s).TotalMinutes;
            }
            return total;
        }

        private static DateTime ToUtc(DateTime local, TimeZoneInfo zone) =>
            TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zone);

        private static DateTime Max(DateTime x, DateTime y) => x > y ? x : y;
        private static DateTime Min(DateTime x, DateTime y) => x < y ? x : y;
    }

    // ---------------- Text and file helpers ----------------

    public static class OperationsText
    {
        /// <summary>Trims, normalizes line breaks and removes control characters (keeps \n and \t).</summary>
        public static string Clean(string? value, int max)
        {
            var s = (value ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            var sb = new StringBuilder(s.Length);
            foreach (var c in s)
                if (c == '\n' || c == '\t' || !char.IsControl(c)) sb.Append(c);
            var result = sb.ToString();
            return result.Length > max ? result[..max] : result;
        }

        /// <summary>Display name of an uploaded file: no path, no control or reserved characters.</summary>
        public static string SafeFileName(string? name, string fallback)
        {
            var n = Path.GetFileName((name ?? string.Empty).Replace('\\', '/'));
            var sb = new StringBuilder();
            foreach (var c in n)
                if (!char.IsControl(c) && "<>:\"/\\|?*".IndexOf(c) < 0) sb.Append(c);
            var s = sb.ToString().Trim().TrimStart('.');
            if (s.Length == 0) s = fallback;
            return s.Length > 150 ? s[^150..] : s;
        }

        public static bool IsEmail(string? value) =>
            !string.IsNullOrWhiteSpace(value) && value.Length <= 150 && System.Net.Mail.MailAddress.TryCreate(value.Trim(), out var a) && a.Address == value.Trim();

        public static readonly HashSet<string> AllowedUploadExtensions = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".png", ".jpg", ".jpeg" };

        /// <summary>The declared extension must be allowed and agree with the detected content type.</summary>
        public static bool ExtensionMatches(string fileName, string detectedContentType)
        {
            var ext = Path.GetExtension(fileName);
            if (!AllowedUploadExtensions.Contains(ext)) return false;
            return detectedContentType switch
            {
                "application/pdf" => ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase),
                "image/png" => ext.Equals(".png", StringComparison.OrdinalIgnoreCase),
                "image/jpeg" => ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase),
                _ => false,
            };
        }

        public static BillingException Invalid(string field, string message) => BillingException.Invalid(field, message);
    }
}
