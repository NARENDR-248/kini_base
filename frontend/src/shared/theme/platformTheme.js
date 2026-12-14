/**
 * Platform (Super Admin) branding theme: colour maths, logo colour extraction and the CSS variables
 * the Super Admin layout uses. Pure functions apart from `extractLogoColors`, which needs a browser.
 *
 * Nothing here knows any particular brand's colours: everything is derived from the uploaded logo
 * or from the colours saved in Settings → Branding. Organization branding never goes through here.
 */

const HEX = /^#[0-9a-f]{6}$/i;
export const isHex = (value) => HEX.test(String(value ?? ""));

const clamp = (n, lo = 0, hi = 255) => Math.min(hi, Math.max(lo, n));
const hex2 = (n) => Math.round(clamp(n)).toString(16).padStart(2, "0");

export function hexToRgb(hex) {
  const h = String(hex).replace("#", "");
  return { r: parseInt(h.slice(0, 2), 16), g: parseInt(h.slice(2, 4), 16), b: parseInt(h.slice(4, 6), 16) };
}

export const rgbToHex = ({ r, g, b }) => `#${hex2(r)}${hex2(g)}${hex2(b)}`.toUpperCase();

export function rgbToHsl({ r, g, b }) {
  const [R, G, B] = [r / 255, g / 255, b / 255];
  const max = Math.max(R, G, B);
  const min = Math.min(R, G, B);
  const l = (max + min) / 2;
  if (max === min) return { h: 0, s: 0, l };
  const d = max - min;
  const s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
  const h = max === R ? (G - B) / d + (G < B ? 6 : 0) : max === G ? (B - R) / d + 2 : (R - G) / d + 4;
  return { h: h * 60, s, l };
}

export function hslToRgb({ h, s, l }) {
  const k = (n) => (n + h / 30) % 12;
  const a = s * Math.min(l, 1 - l);
  const f = (n) => l - a * Math.max(-1, Math.min(k(n) - 3, 9 - k(n), 1));
  return { r: f(0) * 255, g: f(8) * 255, b: f(4) * 255 };
}

const withLightness = (hex, l, minSat = 0) => {
  const hsl = rgbToHsl(hexToRgb(hex));
  return rgbToHex(hslToRgb({ ...hsl, s: Math.max(hsl.s, minSat), l }));
};

/** WCAG relative luminance (0 = black, 1 = white). */
export function luminance(hex) {
  const { r, g, b } = hexToRgb(hex);
  const lin = (c) => { const v = c / 255; return v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; };
  return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b);
}

/** WCAG contrast ratio between two colours (1 to 21). */
export function contrast(a, b) {
  const [x, y] = [luminance(a), luminance(b)].sort((m, n) => n - m);
  return (x + 0.05) / (y + 0.05);
}

const LIGHT_TEXT = "#FFFFFF";
const DARK_TEXT = "#0F172A";

/** The more readable text colour (white or near-black) on the given background. */
export const readableOn = (bg) => (contrast(bg, LIGHT_TEXT) >= contrast(bg, DARK_TEXT) ? LIGHT_TEXT : DARK_TEXT);

/** Darkens (or lightens) a colour, keeping its hue, until it reaches `ratio` contrast against `bg`. */
export function ensureContrast(fg, bg, ratio = 4.5) {
  if (contrast(fg, bg) >= ratio) return fg.toUpperCase();
  const hsl = rgbToHsl(hexToRgb(fg));
  const darker = luminance(bg) > 0.5;
  for (let step = 1; step <= 20; step += 1) {
    const l = darker ? hsl.l * (1 - step / 20) : hsl.l + (1 - hsl.l) * (step / 20);
    const candidate = rgbToHex(hslToRgb({ ...hsl, l }));
    if (contrast(candidate, bg) >= ratio) return candidate;
  }
  return darker ? DARK_TEXT : LIGHT_TEXT;
}

const rgba = (hex, alpha) => { const { r, g, b } = hexToRgb(hex); return `rgba(${r}, ${g}, ${b}, ${alpha})`; };

const hueGap = (a, b) => { const d = Math.abs(a - b) % 360; return d > 180 ? 360 - d : d; };
const distance = (a, b) => {
  const [x, y] = [hexToRgb(a), hexToRgb(b)];
  return Math.sqrt((x.r - y.r) ** 2 + (x.g - y.g) ** 2 + (x.b - y.b) ** 2);
};

// ------------------------------------------------ extraction ------------------------------------------------

/**
 * Groups raw RGBA pixels into dominant colours. Transparent pixels and the near-white background most
 * logos sit on are ignored. Returns up to `max` colours, most common first, each with its `share` (0–1).
 */
export function dominantColors(pixels, { max = 6 } = {}) {
  const buckets = new Map();
  let counted = 0;
  for (let i = 0; i < pixels.length; i += 4) {
    const [r, g, b, a] = [pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]];
    if (a < 128) continue;
    if (r > 236 && g > 236 && b > 236) continue; // paper-white background
    const key = ((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4);
    const bucket = buckets.get(key) ?? { n: 0, r: 0, g: 0, b: 0 };
    bucket.n += 1; bucket.r += r; bucket.g += g; bucket.b += b;
    buckets.set(key, bucket);
    counted += 1;
  }
  if (counted === 0) return [];

  const merged = [];
  [...buckets.values()].sort((x, y) => y.n - x.n).forEach((bk) => {
    const hex = rgbToHex({ r: bk.r / bk.n, g: bk.g / bk.n, b: bk.b / bk.n });
    const near = merged.find((m) => distance(m.hex, hex) < 48);
    if (near) {
      // Weighted average keeps the merged colour true to the pixels it covers.
      const [p, q] = [hexToRgb(near.hex), hexToRgb(hex)];
      const total = near.n + bk.n;
      near.hex = rgbToHex({ r: (p.r * near.n + q.r * bk.n) / total, g: (p.g * near.n + q.g * bk.n) / total, b: (p.b * near.n + q.b * bk.n) / total });
      near.n = total;
    } else {
      merged.push({ hex, n: bk.n });
    }
  });

  return merged
    .filter((m) => m.n / counted >= 0.01) // anti-aliasing specks
    .sort((x, y) => y.n - x.n)
    .slice(0, max)
    .map((m) => ({ hex: m.hex, share: m.n / counted }));
}

/** Loads an image URL into a small canvas and returns its dominant colours. Browser only. */
export async function extractLogoColors(src, { size = 96 } = {}) {
  const img = await new Promise((resolve, reject) => {
    const image = new Image();
    image.crossOrigin = "anonymous"; // the platform logo comes from the API origin
    image.onload = () => resolve(image);
    image.onerror = () => reject(new Error("The logo could not be read."));
    image.src = src;
  });
  const scale = Math.min(1, size / Math.max(img.naturalWidth, img.naturalHeight));
  const w = Math.max(1, Math.round(img.naturalWidth * scale));
  const h = Math.max(1, Math.round(img.naturalHeight * scale));
  const canvas = document.createElement("canvas");
  canvas.width = w;
  canvas.height = h;
  const ctx = canvas.getContext("2d", { willReadFrequently: true });
  if (!ctx) throw new Error("This browser can't read image colours.");
  ctx.drawImage(img, 0, 0, w, h);
  return dominantColors(ctx.getImageData(0, 0, w, h).data);
}

// ------------------------------------------------ suggestions ------------------------------------------------

/**
 * Turns a logo's dominant colours into a theme:
 * - secondary: the logo's deepest colour (sidebar background), darkened when the logo has no dark colour;
 * - primary:   its most vivid colour that stands apart from the secondary (active menu, buttons, links);
 * - accent:    another distinct colour from the logo, or a lighter shade of the primary;
 * - background: a very light tint of the primary for the page behind the cards.
 * Returns null when the logo has no usable colour (e.g. it is all white or transparent).
 */
export function suggestTheme(colors) {
  const usable = (colors ?? []).filter((c) => isHex(c.hex));
  if (usable.length === 0) return null;
  const info = usable.map((c) => ({ ...c, ...rgbToHsl(hexToRgb(c.hex)), lum: luminance(c.hex) }));

  const darkest = [...info].sort((a, b) => a.lum - b.lum)[0];
  const secondaryFromLogo = darkest.lum <= 0.08;
  // A logo without a dark colour gets a deep shade of its darkest one; that logo colour stays
  // available as the primary, so the primary is always a real logo colour when the logo has one.
  const secondary = secondaryFromLogo ? darkest.hex : withLightness(darkest.hex, 0.14, 0.35);

  const vivid = (c) => c.s * (1 - Math.abs(c.l - 0.5) * 1.4) + c.share * 0.35;
  const distinct = info.filter((c) => c.s > 0.2 && (secondaryFromLogo ? distance(c.hex, secondary) > 70 : true));
  const primaryInfo = [...distinct].sort((a, b) => vivid(b) - vivid(a))[0];
  const primary = primaryInfo ? primaryInfo.hex : withLightness(secondary, 0.45, 0.55);
  const primaryHsl = rgbToHsl(hexToRgb(primary));

  const accentInfo = distinct
    .filter((c) => c.hex !== primary && hueGap(c.h, primaryHsl.h) > 25 && distance(c.hex, primary) > 60)
    .sort((a, b) => vivid(b) - vivid(a))[0];
  const accent = accentInfo ? accentInfo.hex : withLightness(primary, Math.min(0.62, primaryHsl.l + 0.15));

  const background = rgbToHex(hslToRgb({ h: primaryHsl.h, s: Math.min(0.35, primaryHsl.s), l: 0.975 }));
  return { primaryColor: primary, secondaryColor: secondary, accentColor: accent, backgroundColor: background };
}

// ------------------------------------------------ CSS variables ------------------------------------------------

/**
 * The CSS custom properties for a saved (or previewed) branding. Foreground colours are computed from
 * contrast, so text stays readable whatever colours the logo gives. Returns null for invalid input,
 * which callers treat as "keep the default theme".
 */
export function themeVariables(branding) {
  if (!branding || !isHex(branding.primaryColor) || !isHex(branding.secondaryColor)) return null;
  const primary = branding.primaryColor.toUpperCase();
  const sidebar = branding.secondaryColor.toUpperCase();
  const accent = isHex(branding.accentColor) ? branding.accentColor.toUpperCase() : primary;
  const background = isHex(branding.backgroundColor) ? branding.backgroundColor.toUpperCase() : "#F8FAFC";
  const onSidebar = readableOn(sidebar);
  // The active menu item must stand out from the sidebar; fall back to the accent when the primary doesn't.
  const active = contrast(primary, sidebar) >= 1.8 ? primary : contrast(accent, sidebar) >= 1.8 ? accent : onSidebar;
  const primaryHsl = rgbToHsl(hexToRgb(primary));
  const primaryHover = rgbToHex(hslToRgb({ ...primaryHsl, l: primaryHsl.l > 0.5 ? primaryHsl.l - 0.08 : Math.max(0, primaryHsl.l - 0.07) }));

  return {
    "--pb-primary": primary,
    "--pb-primary-hover": primaryHover,
    "--pb-primary-soft": rgba(primary, 0.12),
    "--pb-on-primary": readableOn(primary),
    "--pb-secondary": sidebar,
    "--pb-on-secondary": readableOn(sidebar),
    "--pb-accent": accent,
    "--pb-on-accent": readableOn(accent),
    "--pb-background": background,
    "--pb-link": ensureContrast(primary, "#FFFFFF", 4.5),
    "--pb-sidebar": sidebar,
    "--pb-on-sidebar": onSidebar,
    "--pb-on-sidebar-muted": rgba(onSidebar, 0.82),
    "--pb-sidebar-hover": rgba(onSidebar, 0.1),
    "--pb-sidebar-border": rgba(onSidebar, 0.12),
    "--pb-active": active,
    "--pb-on-active": readableOn(active),
  };
}
