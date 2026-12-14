import { hsl, luminance, normalizeHex, toHex } from "./themeEngine";

/**
 * Logo colours, worked out in the browser with a <canvas>. The logo is never sent anywhere for this.
 * Pixels are grouped into buckets (4 bits per channel), transparent and near-white / near-black pixels are
 * skipped when the logo has real colours, similar buckets are merged, and the most common colours win.
 */

const MAX_SIDE = 160;

function loadImage(source) {
  return new Promise((resolve, reject) => {
    const img = new Image();
    const isFile = typeof Blob !== "undefined" && source instanceof Blob;
    const url = isFile ? URL.createObjectURL(source) : source;
    // Same-origin uploads need no CORS; a cross-origin logo without CORS headers can't be read (canvas taint).
    if (!isFile) img.crossOrigin = "anonymous";
    img.onload = () => { if (isFile) URL.revokeObjectURL(url); resolve(img); };
    img.onerror = () => { if (isFile) URL.revokeObjectURL(url); reject(new Error("The logo couldn't be read.")); };
    img.src = url;
  });
}

const distance = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);

/** Colour buckets from raw RGBA pixel data: [{ rgb: [r,g,b], count }], most common first. */
export function paletteFromPixels(data, { maxColors = 6 } = {}) {
  const buckets = new Map();
  for (let i = 0; i < data.length; i += 4) {
    if (data[i + 3] < 128) continue;   // transparent
    const r = data[i]; const g = data[i + 1]; const b = data[i + 2];
    const key = ((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4);
    const bucket = buckets.get(key) ?? { r: 0, g: 0, b: 0, count: 0 };
    bucket.r += r; bucket.g += g; bucket.b += b; bucket.count += 1;
    buckets.set(key, bucket);
  }

  let colors = [...buckets.values()].map((b) => ({ rgb: [b.r / b.count, b.g / b.count, b.b / b.count], count: b.count }));
  const total = colors.reduce((n, c) => n + c.count, 0);
  if (!total) return [];

  const isBackgroundish = (c) => { const [, s, l] = hsl(toHex(...c.rgb)); return l > 0.93 || l < 0.06 || s < 0.08; };
  const chromatic = colors.filter((c) => !isBackgroundish(c));
  // White/black/grey are usually the logo's background or text; keep them only for an all-neutral logo.
  if (chromatic.reduce((n, c) => n + c.count, 0) >= total * 0.05) colors = chromatic;

  colors.sort((a, b) => b.count - a.count);
  const merged = [];
  for (const c of colors) {
    const near = merged.find((m) => distance(m.rgb, c.rgb) < 48);
    if (near) {
      const n = near.count + c.count;
      near.rgb = near.rgb.map((v, i) => (v * near.count + c.rgb[i] * c.count) / n);
      near.count = n;
    } else merged.push({ ...c, rgb: [...c.rgb] });
  }
  merged.sort((a, b) => b.count - a.count);
  return merged.slice(0, maxColors).map((c) => ({ hex: toHex(...c.rgb), share: c.count / total }));
}

/** Reads an image File/Blob or same-origin URL → [{ hex, share }]. */
export async function extractLogoColors(source, options) {
  const img = await loadImage(source);
  const scale = Math.min(1, MAX_SIDE / Math.max(img.naturalWidth || img.width, img.naturalHeight || img.height || 1));
  const w = Math.max(1, Math.round((img.naturalWidth || img.width) * scale));
  const h = Math.max(1, Math.round((img.naturalHeight || img.height) * scale));
  const canvas = document.createElement("canvas");
  canvas.width = w; canvas.height = h;
  const ctx = canvas.getContext("2d", { willReadFrequently: true });
  ctx.drawImage(img, 0, 0, w, h);
  let data;
  try {
    data = ctx.getImageData(0, 0, w, h).data;
  } catch {
    throw new Error("This logo is stored on another site and can't be read here. Upload it again to extract colours.");
  }
  return paletteFromPixels(data, options);
}

/**
 * Seeds from a palette: primary = the most common strong colour, secondary = the next one that's clearly
 * different, accent = the most saturated remaining (or the brightest) colour.
 */
export function suggestSeeds(palette) {
  const hexes = palette.map((p) => normalizeHex(p.hex ?? p)).filter(Boolean);
  if (!hexes.length) return { primary: "#1E3A8A", secondary: "#0F766E", accent: "#F59E0B" };
  const sat = (h) => hsl(h)[1];
  const primary = hexes[0];
  const different = (h, from) => distance(hexToRgb(h), hexToRgb(from)) > 60;
  const secondary = hexes.find((h) => h !== primary && different(h, primary)) ?? primary;
  const rest = hexes.filter((h) => h !== primary && h !== secondary);
  const accent = rest.sort((a, b) => sat(b) - sat(a) || luminance(b) - luminance(a))[0] ?? secondary;
  return { primary, secondary, accent };
}

function hexToRgb(hex) {
  const h = normalizeHex(hex) ?? "#000000";
  return [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)];
}
