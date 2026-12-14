using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Websites
{
    /// <summary>
    /// An institute's website theme (Branding &amp; Theme): colour tokens and typography. Stored as JSON in
    /// OrganizationWebsites.ThemeDraftJson / ThemePublishedJson, one row per institute (never shared).
    /// Mode "default" means "use the template's own look" (what every site had before themes existed).
    /// </summary>
    public class WebsiteTheme
    {
        public const string ModeCustom = "custom";
        public const string ModeDefault = "default";

        public int Version { get; set; } = 1;
        public string Mode { get; set; } = ModeCustom;
        /// <summary>logo | manual | preset: where the colours came from (shown in the dashboard).</summary>
        public string Source { get; set; } = "logo";
        /// <summary>Enterprise preset id, when the theme started from one.</summary>
        public string? Preset { get; set; }
        public ThemeSeeds Seeds { get; set; } = new();
        /// <summary>Colours found in the logo (in the browser; the logo is never sent anywhere for this).</summary>
        public List<string> LogoPalette { get; set; } = new();
        /// <summary>Design tokens by name (see <see cref="ThemeTokens.All"/>), all #RRGGBB.</summary>
        public Dictionary<string, string> Colors { get; set; } = new();
        /// <summary>NULL = keep the template's own fonts.</summary>
        public WebsiteTypography? Typography { get; set; }
        /// <summary>Corner radius in px for buttons and cards (Enterprise). NULL = template default.</summary>
        public int? Radius { get; set; }

        public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        public static WebsiteTheme? Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { return JsonSerializer.Deserialize<WebsiteTheme>(json, Json); }
            catch (JsonException) { return null; }
        }

        public string ToJson() => JsonSerializer.Serialize(this, Json);

        public bool IsDefault => Mode == ModeDefault;

        public static WebsiteTheme Default() => new() { Mode = ModeDefault, Source = "default" };
    }

    public class ThemeSeeds
    {
        public string? Primary { get; set; }
        public string? Secondary { get; set; }
        public string? Accent { get; set; }
    }

    public class WebsiteTypography
    {
        /// <summary>Standard combination id (Basic plans choose only these).</summary>
        public string? Combo { get; set; }
        public string HeadingFont { get; set; } = "poppins";
        public string BodyFont { get; set; } = "inter";
        public int HeadingWeight { get; set; } = 700;
        public int BodyWeight { get; set; } = 400;
        /// <summary>Body text size in px (14–18).</summary>
        public double BaseSize { get; set; } = 16;
        /// <summary>Heading size ratio between steps (1.125–1.333). 1.25 keeps the template's sizes.</summary>
        public double Scale { get; set; } = 1.25;
        public double LineHeight { get; set; } = 1.6;
        /// <summary>Heading letter spacing in em (−0.02 to 0.05).</summary>
        public double LetterSpacing { get; set; }
    }

    /// <summary>Token names (CSS variables are --site-kebab-case on the public site).</summary>
    public static class ThemeTokens
    {
        public const string Primary = "primary", PrimaryHover = "primaryHover", PrimaryLight = "primaryLight", Secondary = "secondary",
            Accent = "accent", AccentLight = "accentLight", Background = "background", Surface = "surface", SurfaceSecondary = "surfaceSecondary",
            TextPrimary = "textPrimary", TextSecondary = "textSecondary", Border = "border", ButtonBackground = "buttonBackground",
            ButtonHover = "buttonHover", ButtonText = "buttonText", LinkColor = "linkColor", HeaderBackground = "headerBackground",
            FooterBackground = "footerBackground";

        public static readonly string[] All =
        {
            Primary, PrimaryHover, PrimaryLight, Secondary, Accent, AccentLight, Background, Surface, SurfaceSecondary,
            TextPrimary, TextSecondary, Border, ButtonBackground, ButtonHover, ButtonText, LinkColor, HeaderBackground, FooterBackground,
        };

        /// <summary>
        /// WCAG AA pairs every saved palette must pass (text 4.5:1). Header, footer and primary sections use white
        /// text in every template, so those backgrounds must carry white text.
        /// </summary>
        public static readonly (string Fg, string Bg, double Min, string Message)[] ContrastRules =
        {
            (TextPrimary, Background, 4.5, "Main text must be readable on the page background"),
            (TextPrimary, Surface, 4.5, "Main text must be readable on cards"),
            (TextSecondary, Surface, 4.5, "Secondary text must be readable on cards"),
            (TextSecondary, Background, 4.5, "Secondary text must be readable on the page background"),
            (ButtonText, ButtonBackground, 4.5, "Button text must be readable on the button"),
            (ButtonText, ButtonHover, 4.5, "Button text must be readable on the button's hover colour"),
            (LinkColor, Background, 4.5, "Links must be readable on the page background"),
            ("#FFFFFF", Primary, 4.5, "White text must be readable on the primary colour"),
            ("#FFFFFF", HeaderBackground, 4.5, "White text must be readable on the header"),
            ("#FFFFFF", FooterBackground, 4.5, "White text must be readable on the footer"),
            (AccentLight, HeaderBackground, 4.5, "The light accent must be readable on the header"),
        };
    }

    public record ThemeFont(string Id, string Family, string Fallback, int[] Weights);
    public record ThemeFontCombo(string Id, string Name, string HeadingFont, string BodyFont);
    public record ThemePreset(string Id, string Name, string Primary, string Secondary, string Accent, string Combo);

    /// <summary>The only fonts, combinations and presets a theme may use (validated on save and publish).</summary>
    public static class ThemeRegistry
    {
        private const string Sans = "ui-sans-serif, system-ui, -apple-system, 'Segoe UI', sans-serif";

        public static readonly ThemeFont[] HeadingFonts =
        {
            new("poppins", "Poppins", Sans, new[] { 500, 600, 700, 800 }),
            new("manrope", "Manrope", Sans, new[] { 500, 600, 700, 800 }),
            new("dm-sans", "DM Sans", Sans, new[] { 500, 600, 700, 800 }),
            new("montserrat", "Montserrat", Sans, new[] { 500, 600, 700, 800 }),
            new("plus-jakarta-sans", "Plus Jakarta Sans", Sans, new[] { 500, 600, 700, 800 }),
        };

        public static readonly ThemeFont[] BodyFonts =
        {
            new("inter", "Inter", Sans, new[] { 300, 400, 500 }),
            new("open-sans", "Open Sans", Sans, new[] { 300, 400, 500 }),
            new("roboto", "Roboto", Sans, new[] { 300, 400, 500 }),
            new("lato", "Lato", Sans, new[] { 300, 400 }),
            new("dm-sans", "DM Sans", Sans, new[] { 300, 400, 500 }),
        };

        public static readonly ThemeFontCombo[] Combos =
        {
            new("poppins-inter", "Poppins + Inter", "poppins", "inter"),
            new("manrope-open-sans", "Manrope + Open Sans", "manrope", "open-sans"),
            new("dm-sans-inter", "DM Sans + Inter", "dm-sans", "inter"),
        };

        public static readonly ThemePreset[] Presets =
        {
            new("ocean", "Ocean", "#0B4F8A", "#0E7490", "#F59E0B", "poppins-inter"),
            new("forest", "Forest", "#14532D", "#3F6212", "#EAB308", "manrope-open-sans"),
            new("royal", "Royal", "#4C1D95", "#1E1B4B", "#F472B6", "dm-sans-inter"),
            new("sunset", "Sunset", "#9A3412", "#7C2D12", "#FBBF24", "poppins-inter"),
            new("graphite", "Graphite", "#1F2937", "#111827", "#22D3EE", "manrope-open-sans"),
        };

        public static readonly double[] Scales = { 1.125, 1.2, 1.25, 1.333 };

        public static ThemeFont? Heading(string? id) => HeadingFonts.FirstOrDefault(f => f.Id == id);
        public static ThemeFont? Body(string? id) => BodyFonts.FirstOrDefault(f => f.Id == id);
        public static ThemeFontCombo? Combo(string? id) => Combos.FirstOrDefault(c => c.Id == id);
        public static ThemePreset? Preset(string? id) => Presets.FirstOrDefault(p => p.Id == id);
    }

    /// <summary>
    /// Colour maths: WCAG contrast and the palette derived from three seed colours. The browser has the same
    /// algorithm (themeEngine.js) for the live preview; the server's result is the one saved.
    /// </summary>
    public static class ThemeColors
    {
        private static readonly Regex HexPattern = new("^#?([0-9a-fA-F]{6}|[0-9a-fA-F]{3})$", RegexOptions.Compiled);
        public const string White = "#FFFFFF";
        public const string Ink = "#0B1220";

        /// <summary>"#abc" / "abc" / "#aabbcc" → "#AABBCC"; null when not a hex colour.</summary>
        public static string? Normalize(string? value)
        {
            if (value == null) return null;
            var m = HexPattern.Match(value.Trim());
            if (!m.Success) return null;
            var h = m.Groups[1].Value;
            if (h.Length == 3) h = string.Concat(h.Select(c => $"{c}{c}"));
            return "#" + h.ToUpperInvariant();
        }

        public static (double R, double G, double B) Rgb(string hex)
        {
            var h = Normalize(hex) ?? "#000000";
            return (Convert.ToInt32(h.Substring(1, 2), 16), Convert.ToInt32(h.Substring(3, 2), 16), Convert.ToInt32(h.Substring(5, 2), 16));
        }

        public static string Hex(double r, double g, double b) =>
            "#" + string.Concat(new[] { r, g, b }.Select(v => ((int)Math.Round(Math.Clamp(v, 0, 255))).ToString("X2")));

        public static double Luminance(string hex)
        {
            var (r, g, b) = Rgb(hex);
            static double Channel(double c) { c /= 255; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
            return 0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);
        }

        public static double Contrast(string a, string b)
        {
            var la = Luminance(a); var lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        /// <summary>Weighted mix; t = share of <paramref name="b"/> (0..1).</summary>
        public static string Mix(string a, string b, double t)
        {
            var (r1, g1, b1) = Rgb(a); var (r2, g2, b2) = Rgb(b);
            return Hex(r1 + (r2 - r1) * t, g1 + (g2 - g1) * t, b1 + (b2 - b1) * t);
        }

        public static (double H, double S, double L) Hsl(string hex)
        {
            var (r, g, b) = Rgb(hex); r /= 255; g /= 255; b /= 255;
            var max = Math.Max(r, Math.Max(g, b)); var min = Math.Min(r, Math.Min(g, b));
            var l = (max + min) / 2; double h = 0, s = 0;
            if (max != min)
            {
                var d = max - min;
                s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
                h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
                h /= 6;
            }
            return (h, s, l);
        }

        public static string FromHsl(double h, double s, double l)
        {
            l = Math.Clamp(l, 0, 1);
            if (s == 0) return Hex(l * 255, l * 255, l * 255);
            static double Hue(double p, double q, double t)
            {
                if (t < 0) t += 1; if (t > 1) t -= 1;
                if (t < 1.0 / 6) return p + (q - p) * 6 * t;
                if (t < 0.5) return q;
                if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
                return p;
            }
            var q2 = l < 0.5 ? l * (1 + s) : l + s - l * s; var p2 = 2 * l - q2;
            return Hex(Hue(p2, q2, h + 1.0 / 3) * 255, Hue(p2, q2, h) * 255, Hue(p2, q2, h - 1.0 / 3) * 255);
        }

        public static string Lightness(string hex, double delta)
        {
            var (h, s, l) = Hsl(hex);
            return FromHsl(h, s, Math.Round(Math.Clamp(l + delta, 0, 1), 4));
        }

        /// <summary>Darkens (or lightens) <paramref name="color"/> in small steps until it reaches <paramref name="min"/>:1 against <paramref name="against"/>.</summary>
        public static string EnsureContrast(string color, string against, double min, bool lighten = false)
        {
            var c = color;
            for (var i = 0; i < 60 && Contrast(c, against) < min; i++) c = Lightness(c, lighten ? 0.02 : -0.02);
            return Contrast(c, against) >= min ? c : (lighten ? White : "#000000");
        }

        /// <summary>White or near-black, whichever reads better on <paramref name="background"/>.</summary>
        public static string TextOn(string background) => Contrast(White, background) >= Contrast(Ink, background) ? White : Ink;

        /// <summary>The full token palette from three seed colours (each result meets <see cref="ThemeTokens.ContrastRules"/>).</summary>
        public static Dictionary<string, string> Derive(string seedPrimary, string seedSecondary, string seedAccent)
        {
            var p = Normalize(seedPrimary) ?? "#1E3A8A";
            var s = Normalize(seedSecondary) ?? p;
            var a = Normalize(seedAccent) ?? s;

            var primary = EnsureContrast(p, White, 4.5);
            var header = EnsureContrast(Mix(primary, "#000000", 0.35), White, 4.5);
            var footer = EnsureContrast(Mix(EnsureContrast(s, White, 4.5), "#000000", 0.5), White, 4.5);
            var background = Mix(primary, White, 0.97);
            var surfaceSecondary = Mix(primary, White, 0.93);
            var textPrimary = EnsureContrast(Mix(primary, "#000000", 0.78), surfaceSecondary, 7);
            var textSecondary = EnsureContrast(Mix(textPrimary, White, 0.38), surfaceSecondary, 4.6);

            var button = a;
            var buttonText = TextOn(button);
            if (Contrast(buttonText, button) < 4.5) { button = EnsureContrast(button, White, 4.5); buttonText = White; }
            var buttonHover = Lightness(button, buttonText == White ? -0.08 : 0.08);
            if (Contrast(buttonText, buttonHover) < 4.5) buttonHover = buttonText == White ? EnsureContrast(buttonHover, White, 4.5) : EnsureContrast(buttonHover, Ink, 4.5, lighten: true);

            var darkest = new[] { header, footer, primary }.OrderByDescending(Luminance).First();   // the lightest dark surface
            var accentLight = EnsureContrast(a, darkest, 4.5, lighten: true);

            return new Dictionary<string, string>
            {
                [ThemeTokens.Primary] = primary,
                [ThemeTokens.PrimaryHover] = Lightness(primary, -0.08),
                [ThemeTokens.PrimaryLight] = Mix(primary, White, 0.9),
                [ThemeTokens.Secondary] = s,
                [ThemeTokens.Accent] = a,
                [ThemeTokens.AccentLight] = accentLight,
                [ThemeTokens.Background] = background,
                [ThemeTokens.Surface] = White,
                [ThemeTokens.SurfaceSecondary] = surfaceSecondary,
                [ThemeTokens.TextPrimary] = textPrimary,
                [ThemeTokens.TextSecondary] = textSecondary,
                [ThemeTokens.Border] = Mix(primary, White, 0.82),
                [ThemeTokens.ButtonBackground] = button,
                [ThemeTokens.ButtonHover] = buttonHover,
                [ThemeTokens.ButtonText] = buttonText,
                [ThemeTokens.LinkColor] = EnsureContrast(primary, background, 4.5),
                [ThemeTokens.HeaderBackground] = header,
                [ThemeTokens.FooterBackground] = footer,
            };
        }

        /// <summary>Contrast failures for a palette: token name → message (empty when every rule passes).</summary>
        public static Dictionary<string, string> CheckContrast(IReadOnlyDictionary<string, string> colors)
        {
            var errors = new Dictionary<string, string>();
            string Value(string key) => key.StartsWith('#') ? key : colors[key];
            foreach (var (fg, bg, min, message) in ThemeTokens.ContrastRules)
            {
                var ratio = Contrast(Value(fg), Value(bg));
                if (ratio < min)
                {
                    var field = $"colors.{(fg.StartsWith('#') ? bg : fg)}";
                    errors.TryAdd(field, $"{message} (now {ratio.ToString("0.0", CultureInfo.InvariantCulture)}:1, needs {min.ToString("0.0", CultureInfo.InvariantCulture)}:1).");
                }
            }
            return errors;
        }
    }

    /// <summary>What the institute's plan allows (decided by the server from PlanFeatures).</summary>
    public record ThemeCapabilities(bool AdvancedPalette, bool FullTypography, bool Presets, bool ExtendedControls)
    {
        /// <summary>basic | professional | enterprise, for the dashboard's wording only.</summary>
        public string Tier => Presets ? "enterprise" : AdvancedPalette ? "professional" : "basic";

        public static ThemeCapabilities From(bool advanced, bool full) => new(advanced, advanced, full, full);
    }

    /// <summary>Validates a submitted theme and reduces it to what the plan allows. Server-side only.</summary>
    public static class ThemeRules
    {
        public const int MaxLogoColors = 8;

        public static WebsiteTypography TypographyFor(ThemeFontCombo combo) => new()
        {
            Combo = combo.Id, HeadingFont = combo.HeadingFont, BodyFont = combo.BodyFont,
        };

        /// <summary>
        /// Returns the theme to store, or throws a 400 with field errors. Basic: colours are always derived from
        /// the seeds (logo colours) and fonts are a standard combination. Professional: every token and full
        /// typography. Enterprise: also presets and corner radius.
        /// </summary>
        public static WebsiteTheme Normalize(WebsiteTheme? input, ThemeCapabilities caps)
        {
            if (input == null) throw new BillingException(400, "VALIDATION_ERROR", "Send a theme.");
            if (input.IsDefault) return WebsiteTheme.Default();
            if (input.Mode != WebsiteTheme.ModeCustom) throw Invalid("mode", "Mode must be custom or default.");

            var errors = new Dictionary<string, string>();
            var theme = new WebsiteTheme { Mode = WebsiteTheme.ModeCustom };

            // Logo palette: at most 8 hex colours.
            foreach (var c in (input.LogoPalette ?? new()).Take(MaxLogoColors))
            {
                var hex = ThemeColors.Normalize(c);
                if (hex == null) { errors["logoPalette"] = "Logo colours must be hex values like #1E3A8A."; break; }
                if (!theme.LogoPalette.Contains(hex)) theme.LogoPalette.Add(hex);
            }

            // Seeds.
            var seeds = input.Seeds ?? new ThemeSeeds();
            string? Seed(string? value, string field)
            {
                var hex = ThemeColors.Normalize(value);
                if (hex == null) errors[$"seeds.{field}"] = "Choose a colour (hex like #1E3A8A).";
                return hex;
            }
            theme.Seeds = new ThemeSeeds { Primary = Seed(seeds.Primary, "primary"), Secondary = Seed(seeds.Secondary, "secondary"), Accent = Seed(seeds.Accent, "accent") };

            // Preset (Enterprise).
            if (!string.IsNullOrEmpty(input.Preset))
            {
                if (!caps.Presets) errors["preset"] = "Theme presets are included in the Enterprise plan.";
                else if (ThemeRegistry.Preset(input.Preset) == null) errors["preset"] = "Unknown preset.";
                else theme.Preset = input.Preset;
            }
            theme.Source = input.Source is "logo" or "manual" or "preset" ? input.Source : "logo";
            if (!caps.AdvancedPalette)
            {
                theme.Source = "logo";
                if (theme.LogoPalette.Count > 0)
                    foreach (var (value, field) in new[] { (theme.Seeds.Primary, "primary"), (theme.Seeds.Secondary, "secondary"), (theme.Seeds.Accent, "accent") })
                        if (value != null && !theme.LogoPalette.Contains(value))
                            errors[$"seeds.{field}"] = "Your plan uses colours from your logo. Upgrade to Professional to choose any colour.";
            }

            // Radius (Enterprise).
            if (input.Radius != null)
            {
                if (!caps.ExtendedControls) errors["radius"] = "Corner radius is included in the Enterprise plan.";
                else if (input.Radius < 0 || input.Radius > 24) errors["radius"] = "Use 0 to 24 px.";
                else theme.Radius = input.Radius;
            }

            // Typography.
            theme.Typography = NormalizeTypography(input.Typography, caps, errors);

            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted theme settings.", errors);

            // Colours: derived for Basic; validated tokens (missing ones derived) for Professional and up.
            var derived = ThemeColors.Derive(theme.Seeds.Primary!, theme.Seeds.Secondary!, theme.Seeds.Accent!);
            if (!caps.AdvancedPalette || input.Colors == null || input.Colors.Count == 0)
            {
                theme.Colors = derived;
                return theme;
            }

            var colors = new Dictionary<string, string>();
            foreach (var key in ThemeTokens.All)
            {
                if (input.Colors.TryGetValue(key, out var raw) && raw != null)
                {
                    var hex = ThemeColors.Normalize(raw);
                    if (hex == null) errors[$"colors.{key}"] = "Use a hex colour like #1E3A8A.";
                    else colors[key] = hex;
                }
                else colors[key] = derived[key];
            }
            foreach (var key in input.Colors.Keys.Where(k => !ThemeTokens.All.Contains(k)))
                errors[$"colors.{key}"] = "Unknown colour token.";
            if (errors.Count == 0)
                foreach (var (field, message) in ThemeColors.CheckContrast(colors)) errors[field] = message;
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Some colours don't meet WCAG AA contrast. Adjust the highlighted colours.", errors);
            theme.Colors = colors;
            return theme;
        }

        private static WebsiteTypography? NormalizeTypography(WebsiteTypography? t, ThemeCapabilities caps, Dictionary<string, string> errors)
        {
            if (t == null) return null;   // keep the template's fonts

            if (!caps.FullTypography)
            {
                var combo = ThemeRegistry.Combo(t.Combo);
                if (combo == null) { errors["typography.combo"] = "Choose one of the standard font combinations."; return null; }
                return TypographyFor(combo);   // weights and sizes stay at the defaults
            }

            // A standard combination sets both fonts; custom fonts are sent with Combo = null.
            var chosen = ThemeRegistry.Combo(t.Combo);
            if (!string.IsNullOrEmpty(t.Combo) && chosen == null) errors["typography.combo"] = "Unknown font combination.";
            var result = new WebsiteTypography { Combo = chosen?.Id };
            var heading = ThemeRegistry.Heading(chosen?.HeadingFont ?? t.HeadingFont);
            var body = ThemeRegistry.Body(chosen?.BodyFont ?? t.BodyFont);
            if (heading == null) errors["typography.headingFont"] = "Choose a heading font from the list.";
            if (body == null) errors["typography.bodyFont"] = "Choose a body font from the list.";
            if (heading != null && !heading.Weights.Contains(t.HeadingWeight)) errors["typography.headingWeight"] = $"{heading.Family} is available in {string.Join(", ", heading.Weights)}.";
            if (body != null && !body.Weights.Contains(t.BodyWeight)) errors["typography.bodyWeight"] = $"{body.Family} is available in {string.Join(", ", body.Weights)}.";
            if (t.BaseSize < 14 || t.BaseSize > 18) errors["typography.baseSize"] = "Use 14 to 18 px.";
            if (!ThemeRegistry.Scales.Any(s => Math.Abs(s - t.Scale) < 0.0005)) errors["typography.scale"] = "Choose a heading scale from the list.";
            if (t.LineHeight < 1.3 || t.LineHeight > 1.9) errors["typography.lineHeight"] = "Use 1.3 to 1.9.";
            if (t.LetterSpacing < -0.02 || t.LetterSpacing > 0.05) errors["typography.letterSpacing"] = "Use −0.02 to 0.05 em.";
            result.HeadingFont = heading?.Id ?? "poppins";
            result.BodyFont = body?.Id ?? "inter";
            result.HeadingWeight = t.HeadingWeight;
            result.BodyWeight = t.BodyWeight;
            result.BaseSize = Math.Round(t.BaseSize, 1);
            result.Scale = t.Scale;
            result.LineHeight = Math.Round(t.LineHeight, 2);
            result.LetterSpacing = Math.Round(t.LetterSpacing, 3);
            return result;
        }

        private static BillingException Invalid(string field, string message) =>
            new(400, "VALIDATION_ERROR", message, new Dictionary<string, string> { [field] = message });
    }
}
