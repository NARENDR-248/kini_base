/**
 * Website theme colour engine (Branding & Theme). Same algorithm as the server's ThemeColors (WebsiteTheme.cs):
 * the browser uses it for the live preview, the server's result is what gets saved.
 */

export const TOKENS = [
  "primary", "primaryHover", "primaryLight", "secondary", "accent", "accentLight", "background", "surface", "surfaceSecondary",
  "textPrimary", "textSecondary", "border", "buttonBackground", "buttonHover", "buttonText", "linkColor", "headerBackground", "footerBackground",
];

export const TOKEN_LABELS = {
  primary: "Primary", primaryHover: "Primary hover", primaryLight: "Primary light", secondary: "Secondary", accent: "Accent",
  accentLight: "Accent on dark", background: "Background", surface: "Surface", surfaceSecondary: "Surface secondary",
  textPrimary: "Text primary", textSecondary: "Text secondary", border: "Border", buttonBackground: "Button background",
  buttonHover: "Button hover", buttonText: "Button text", linkColor: "Link colour", headerBackground: "Header background",
  footerBackground: "Footer background",
};

const WHITE = "#FFFFFF";
const INK = "#0B1220";

/** WCAG AA pairs every palette must pass (must match ThemeTokens.ContrastRules on the server). */
export const CONTRAST_RULES = [
  ["textPrimary", "background", 4.5, "Main text on the page background"],
  ["textPrimary", "surface", 4.5, "Main text on cards"],
  ["textSecondary", "surface", 4.5, "Secondary text on cards"],
  ["textSecondary", "background", 4.5, "Secondary text on the page background"],
  ["buttonText", "buttonBackground", 4.5, "Button text on the button"],
  ["buttonText", "buttonHover", 4.5, "Button text on the hover colour"],
  ["linkColor", "background", 4.5, "Links on the page background"],
  [WHITE, "primary", 4.5, "White text on the primary colour"],
  [WHITE, "headerBackground", 4.5, "White text on the header"],
  [WHITE, "footerBackground", 4.5, "White text on the footer"],
  ["accentLight", "headerBackground", 4.5, "Light accent on the header"],
];

/** "#abc" / "abc" / "#aabbcc" → "#AABBCC"; null when not a hex colour. */
export function normalizeHex(value) {
  const m = /^#?([0-9a-f]{6}|[0-9a-f]{3})$/i.exec(String(value ?? "").trim());
  if (!m) return null;
  let h = m[1];
  if (h.length === 3) h = h.split("").map((c) => c + c).join("");
  return `#${h.toUpperCase()}`;
}

export function rgb(hex) {
  const h = normalizeHex(hex) ?? "#000000";
  return [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)];
}

// Math.round in C# is banker's rounding; Math.Round(x) with MidpointRounding.ToEven. Use the same here.
const roundEven = (x) => {
  const r = Math.round(x);
  return Math.abs(x % 1) === 0.5 && r % 2 !== 0 ? r - 1 : r;
};

export function toHex(r, g, b) {
  return `#${[r, g, b].map((v) => roundEven(Math.min(255, Math.max(0, v))).toString(16).padStart(2, "0")).join("").toUpperCase()}`;
}

export function luminance(hex) {
  const ch = (c) => { c /= 255; return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4; };
  const [r, g, b] = rgb(hex);
  return 0.2126 * ch(r) + 0.7152 * ch(g) + 0.0722 * ch(b);
}

export function contrast(a, b) {
  const la = luminance(a); const lb = luminance(b);
  return (Math.max(la, lb) + 0.05) / (Math.min(la, lb) + 0.05);
}

/** t = share of b (0..1). */
export function mix(a, b, t) {
  const [r1, g1, b1] = rgb(a); const [r2, g2, b2] = rgb(b);
  return toHex(r1 + (r2 - r1) * t, g1 + (g2 - g1) * t, b1 + (b2 - b1) * t);
}

export function hsl(hex) {
  let [r, g, b] = rgb(hex); r /= 255; g /= 255; b /= 255;
  const max = Math.max(r, g, b); const min = Math.min(r, g, b);
  const l = (max + min) / 2; let h = 0; let s = 0;
  if (max !== min) {
    const d = max - min;
    s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
    h = max === r ? (g - b) / d + (g < b ? 6 : 0) : max === g ? (b - r) / d + 2 : (r - g) / d + 4;
    h /= 6;
  }
  return [h, s, l];
}

export function fromHsl(h, s, l) {
  l = Math.min(1, Math.max(0, l));
  if (s === 0) return toHex(l * 255, l * 255, l * 255);
  const hue = (p, q, t) => {
    if (t < 0) t += 1; if (t > 1) t -= 1;
    if (t < 1 / 6) return p + (q - p) * 6 * t;
    if (t < 0.5) return q;
    if (t < 2 / 3) return p + (q - p) * (2 / 3 - t) * 6;
    return p;
  };
  const q = l < 0.5 ? l * (1 + s) : l + s - l * s; const p = 2 * l - q;
  return toHex(hue(p, q, h + 1 / 3) * 255, hue(p, q, h) * 255, hue(p, q, h - 1 / 3) * 255);
}

export function lightness(hex, delta) {
  const [h, s, l] = hsl(hex);
  return fromHsl(h, s, Math.round(Math.min(1, Math.max(0, l + delta)) * 10000) / 10000);
}

export function ensureContrast(color, against, min, lighten = false) {
  let c = color;
  for (let i = 0; i < 60 && contrast(c, against) < min; i++) c = lightness(c, lighten ? 0.02 : -0.02);
  return contrast(c, against) >= min ? c : (lighten ? WHITE : "#000000");
}

/** White or near-black, whichever reads better on the background. */
export const textOn = (bg) => (contrast(WHITE, bg) >= contrast(INK, bg) ? WHITE : INK);

/** The full token palette from three seed colours; every result passes CONTRAST_RULES. */
export function derivePalette(seedPrimary, seedSecondary, seedAccent) {
  const p = normalizeHex(seedPrimary) ?? "#1E3A8A";
  const s = normalizeHex(seedSecondary) ?? p;
  const a = normalizeHex(seedAccent) ?? s;

  const primary = ensureContrast(p, WHITE, 4.5);
  const header = ensureContrast(mix(primary, "#000000", 0.35), WHITE, 4.5);
  const footer = ensureContrast(mix(ensureContrast(s, WHITE, 4.5), "#000000", 0.5), WHITE, 4.5);
  const background = mix(primary, WHITE, 0.97);
  const surfaceSecondary = mix(primary, WHITE, 0.93);
  const textPrimary = ensureContrast(mix(primary, "#000000", 0.78), surfaceSecondary, 7);
  const textSecondary = ensureContrast(mix(textPrimary, WHITE, 0.38), surfaceSecondary, 4.6);

  let button = a;
  let buttonText = textOn(button);
  if (contrast(buttonText, button) < 4.5) { button = ensureContrast(button, WHITE, 4.5); buttonText = WHITE; }
  let buttonHover = lightness(button, buttonText === WHITE ? -0.08 : 0.08);
  if (contrast(buttonText, buttonHover) < 4.5) buttonHover = buttonText === WHITE ? ensureContrast(buttonHover, WHITE, 4.5) : ensureContrast(buttonHover, INK, 4.5, true);

  const lightestDark = [header, footer, primary].sort((x, y) => luminance(y) - luminance(x))[0];

  return {
    primary,
    primaryHover: lightness(primary, -0.08),
    primaryLight: mix(primary, WHITE, 0.9),
    secondary: s,
    accent: a,
    accentLight: ensureContrast(a, lightestDark, 4.5, true),
    background,
    surface: WHITE,
    surfaceSecondary,
    textPrimary,
    textSecondary,
    border: mix(primary, WHITE, 0.82),
    buttonBackground: button,
    buttonHover,
    buttonText,
    linkColor: ensureContrast(primary, background, 4.5),
    headerBackground: header,
    footerBackground: footer,
  };
}

/** [{ token, label, ratio, min, ok }] for every contrast rule. */
export function contrastReport(colors) {
  const value = (k) => (k.startsWith("#") ? k : colors[k]);
  return CONTRAST_RULES.map(([fg, bg, min, label]) => {
    const ratio = contrast(value(fg), value(bg));
    return { token: fg.startsWith("#") ? bg : fg, fg: value(fg), bg: value(bg), label, ratio, min, ok: ratio >= min };
  });
}

/** Best readable text colour (and its ratio) for any background, for the palette swatches. */
export function autoText(bg) {
  const fg = textOn(bg);
  return { color: fg, ratio: contrast(fg, bg) };
}
