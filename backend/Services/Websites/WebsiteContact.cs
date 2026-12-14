using System.Net.Mail;
using System.Text.RegularExpressions;

namespace TalentSphereAPI.Services.Websites
{
    /// <summary>
    /// Defaults and validation for an institute website's "Get in Touch" and "Contact Us" sections and
    /// its public contact form. Used when the admin saves the draft and when a visitor submits the form.
    /// </summary>
    public static class WebsiteContact
    {
        public const string DefaultGetInTouchHeading = "Get in Touch";
        public const string DefaultGetInTouchDescription = "Have questions about our programs? Our team is here to help you choose the right learning path.";
        public const string DefaultGetInTouchButton = "Talk to Our Team";
        public const string DefaultContactHeading = "Contact Us";
        public const string DefaultContactDescription = "We'd love to hear from you. Reach out to our team for course information, admissions, and support.";
        public const string DefaultSubmitText = "Send Message";

        public static readonly string[] ButtonActions = { "contact", "phone", "whatsapp", "email" };

        // Visitor form limits (server-side; the browser shows the same ones).
        public const int NameMax = 100, EmailMax = 150, PhoneMax = 20, SubjectMax = 150, MessageMin = 10, MessageMax = 2000;

        private static readonly Regex PhoneChars = new(@"^\+?[0-9\s\-()]+$", RegexOptions.Compiled);

        public static bool IsEmail(string value)
        {
            if (value.Length > EmailMax || value.Contains(' ')) return false;
            try { return new MailAddress(value).Address.Equals(value, StringComparison.OrdinalIgnoreCase) && value.Contains('.', StringComparison.Ordinal); }
            catch (FormatException) { return false; }
        }

        /// <summary>"+91 98765-43210" → "+91 98765-43210" when it has 7–15 digits (country code allowed); otherwise null.</summary>
        public static string? Phone(string value)
        {
            if (value.Length > PhoneMax || !PhoneChars.IsMatch(value)) return null;
            var digits = value.Count(char.IsDigit);
            return digits is >= 7 and <= 15 ? value : null;
        }

        /// <summary>WhatsApp number as digits with the country code ("+91 98765 43210" → "919876543210"), or null if not valid.</summary>
        public static string? WhatsApp(string value)
        {
            if (!PhoneChars.IsMatch(value)) return null;
            var digits = new string(value.Where(char.IsDigit).ToArray());
            return digits.Length is >= 10 and <= 15 ? digits : null;
        }

        /// <summary>Only https links to Google Maps.</summary>
        public static bool IsMapsUrl(string value)
        {
            if (value.Length > 500 || !Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return false;
            var host = uri.Host.ToLowerInvariant();
            return host == "maps.app.goo.gl"
                || (host == "goo.gl" && uri.AbsolutePath.StartsWith("/maps", StringComparison.OrdinalIgnoreCase))
                || host.StartsWith("maps.google.", StringComparison.Ordinal)
                || ((host == "google.com" || host == "www.google.com" || Regex.IsMatch(host, @"^(www\.)?google\.[a-z.]{2,6}$"))
                    && uri.AbsolutePath.StartsWith("/maps", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Trims, removes control characters (keeps new lines) and caps the length.</summary>
        public static string Clean(string? value, int max)
        {
            var s = new string((value ?? string.Empty).Trim().Where(c => !char.IsControl(c) || c == '\n').ToArray());
            return s.Length > max ? s[..max] : s;
        }
    }
}
