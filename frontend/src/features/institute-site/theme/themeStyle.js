import { TOKENS } from "./themeEngine";

/**
 * Turns a published (or draft) website theme into CSS variables on the site's wrapper element. Every template
 * colour is written as var(--site-token, original-hex), so a site with no theme looks exactly as before and
 * nothing outside the wrapper (KINI's own pages, the dashboards) is affected.
 */

export const FONT_FAMILIES = {
  poppins: "Poppins", manrope: "Manrope", "dm-sans": "DM Sans", montserrat: "Montserrat", "plus-jakarta-sans": "Plus Jakarta Sans",
  inter: "Inter", "open-sans": "Open Sans", roboto: "Roboto", lato: "Lato",
};
const FALLBACK = "ui-sans-serif, system-ui, -apple-system, 'Segoe UI', sans-serif";

export const fontStack = (id) => (FONT_FAMILIES[id] ? `'${FONT_FAMILIES[id]}', ${FALLBACK}` : FALLBACK);

const kebab = (s) => s.replace(/[A-Z]/g, (c) => `-${c.toLowerCase()}`);

// Tailwind v4 default sizes (rem) and how many steps each is above "base"; scale 1.25 and 16px keep them unchanged.
const SIZES = [["xs", 0.75, 0], ["sm", 0.875, 0], ["base", 1, 0], ["lg", 1.125, 1], ["xl", 1.25, 2], ["2xl", 1.5, 3],
  ["3xl", 1.875, 4], ["4xl", 2.25, 5], ["5xl", 3, 6], ["6xl", 3.75, 7], ["7xl", 4.5, 8]];

/** Inline style object of CSS custom properties for a theme (empty for none / the default theme). */
export function themeVariables(theme) {
  if (!theme || theme.mode === "default" || !theme.colors) return {};
  const vars = {};
  for (const token of TOKENS) if (theme.colors[token]) vars[`--site-${kebab(token)}`] = theme.colors[token];

  const t = theme.typography;
  if (t) {
    const body = fontStack(t.bodyFont);
    vars["--site-font-heading"] = fontStack(t.headingFont);
    vars["--site-font-body"] = body;
    vars["--font-sans"] = body;   // Tailwind's font-sans inside the site
    vars["--site-heading-weight"] = String(t.headingWeight ?? 700);
    vars["--site-body-weight"] = String(t.bodyWeight ?? 400);
    vars["--site-line-height"] = String(t.lineHeight ?? 1.6);
    vars["--site-letter-spacing"] = `${t.letterSpacing ?? 0}em`;
    const base = (t.baseSize ?? 16) / 16;
    const ratio = (t.scale ?? 1.25) / 1.25;
    for (const [name, rem, step] of SIZES) vars[`--text-${name}`] = `${+(rem * base * ratio ** step).toFixed(4)}rem`;
  }
  if (Number.isFinite(theme.radius)) {
    const r = theme.radius;
    vars["--radius-md"] = `${Math.round(r * 0.5)}px`;
    vars["--radius-lg"] = `${Math.round(r * 0.75)}px`;
    vars["--radius-xl"] = `${r}px`;
    vars["--radius-2xl"] = `${Math.round(r * 1.33)}px`;
    vars["--radius-3xl"] = `${Math.round(r * 2)}px`;
  }
  return vars;
}

/** Data attributes that switch on the typography rules in site-theme.css. */
export function themeAttributes(theme) {
  if (!theme || theme.mode === "default" || !theme.colors) return {};
  return { "data-site-theme": "on", ...(theme.typography ? { "data-site-type": "on" } : {}) };
}

/** Modern Academy's own colours, shown while the institute uses its template's default look. */
export const TEMPLATE_COLORS = {
  primary: "#103957", primaryHover: "#0C2E47", primaryLight: "#E7EEF4", secondary: "#092B45", accent: "#FF981A",
  accentLight: "#FFB13B", background: "#F5F7FA", surface: "#FFFFFF", surfaceSecondary: "#EEF2F6", textPrimary: "#172B45",
  textSecondary: "#68778A", border: "#E6EBF0", buttonBackground: "#FF981A", buttonHover: "#FFB13B", buttonText: "#092B45",
  linkColor: "#103957", headerBackground: "#092B45", footerBackground: "#092B45",
};

export const DEVICES = {
  desktop: { label: "Desktop", width: "100%" },
  tablet: { label: "Tablet", width: "620px" },
  mobile: { label: "Mobile", width: "360px" },
};
