import { FONT_FAMILIES } from "./themeStyle";

/**
 * Loads only the fonts a theme uses (the registry is fixed; anything else is ignored). Fonts come from the
 * same Google Fonts CSS the app already uses (index.html). Switching to self-hosted @fontsource packages
 * later only needs this file changed. Logos and institute data are never sent with these requests.
 */

const loaded = new Set();

function familyParam(id, weights) {
  const name = FONT_FAMILIES[id];
  if (!name) return null;
  const list = [...new Set(weights.filter((w) => Number.isInteger(w) && w >= 100 && w <= 900))].sort((a, b) => a - b);
  return `family=${name.replace(/ /g, "+")}:wght@${list.join(";")}`;
}

export function loadFonts(requests) {
  if (typeof document === "undefined") return;
  const params = requests.map(([id, weights]) => familyParam(id, weights)).filter(Boolean).filter((p) => !loaded.has(p));
  if (!params.length) return;
  params.forEach((p) => loaded.add(p));
  const link = document.createElement("link");
  link.rel = "stylesheet";
  link.href = `https://fonts.googleapis.com/css2?${params.join("&")}&display=swap`;
  link.dataset.siteTheme = "font";
  document.head.appendChild(link);
}

/** The fonts for one theme's typography (heading weight + body weights incl. bold for emphasis). */
export function loadThemeFonts(typography) {
  if (!typography) return;
  loadFonts([
    [typography.headingFont, [typography.headingWeight ?? 700, 600]],
    [typography.bodyFont, [typography.bodyWeight ?? 400, 500, 700]],
  ]);
}
