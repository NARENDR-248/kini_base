import { describe, expect, it } from "vitest";
import { contrast, dominantColors, ensureContrast, readableOn, suggestTheme, themeVariables } from "../../src/shared/theme/platformTheme";

// Builds RGBA pixel data: [[hex, count], ...] plus optional transparent / white padding.
const pixels = (parts) => {
  const out = [];
  for (const [hex, count, alpha = 255] of parts) {
    const n = parseInt(hex.slice(1), 16);
    for (let i = 0; i < count; i += 1) out.push((n >> 16) & 255, (n >> 8) & 255, n & 255, alpha);
  }
  return Uint8ClampedArray.from(out);
};

describe("dominantColors", () => {
  it("ignores transparent and white background pixels and ranks colours by area", () => {
    const colors = dominantColors(pixels([["#FFFFFF", 500], ["#000000", 300, 0], ["#0F2D56", 300], ["#1F96B5", 150]]));
    expect(colors.map((c) => c.hex)).toEqual(["#0F2D56", "#1F96B5"]);
    expect(colors[0].share).toBeCloseTo(300 / 450, 2);
  });

  it("merges near-identical shades (anti-aliasing) into one colour", () => {
    const colors = dominantColors(pixels([["#1F96B5", 100], ["#2299B8", 100]]));
    expect(colors).toHaveLength(1);
  });

  it("returns nothing for an all-white or transparent logo", () => {
    expect(dominantColors(pixels([["#FFFFFF", 50], ["#123456", 50, 0]]))).toEqual([]);
  });
});

describe("suggestTheme", () => {
  it("uses the deepest logo colour for the sidebar and the most vivid one as primary", () => {
    const theme = suggestTheme([{ hex: "#0F2D56", share: 0.6 }, { hex: "#1F96B5", share: 0.4 }]);
    expect(theme.secondaryColor).toBe("#0F2D56");
    expect(theme.primaryColor).toBe("#1F96B5");
    expect(theme.backgroundColor).toMatch(/^#[0-9A-F]{6}$/);
  });

  it("follows a different logo: red and black give a black sidebar and red primary", () => {
    const theme = suggestTheme([{ hex: "#D62828", share: 0.5 }, { hex: "#111111", share: 0.3 }, { hex: "#F4A261", share: 0.2 }]);
    expect(theme.secondaryColor).toBe("#111111");
    expect(theme.primaryColor).toBe("#D62828");
    expect(theme.accentColor).toBe("#F4A261");
  });

  it("darkens a light-only logo for the sidebar so it can carry white text", () => {
    const theme = suggestTheme([{ hex: "#7DD3FC", share: 1 }]);
    expect(readableOn(theme.secondaryColor)).toBe("#FFFFFF");
  });

  it("keeps the logo's own colour as primary when the sidebar is a darkened shade of it", () => {
    const theme = suggestTheme([{ hex: "#6A6B6E", share: 0.78 }, { hex: "#0C7489", share: 0.22 }]);
    expect(theme.primaryColor).toBe("#0C7489");
    expect(readableOn(theme.secondaryColor)).toBe("#FFFFFF");
    expect(contrast(theme.primaryColor, theme.secondaryColor)).toBeGreaterThan(1.5);
  });

  it("gives no suggestion when the logo has no colours", () => {
    expect(suggestTheme([])).toBeNull();
  });
});

describe("themeVariables", () => {
  it("picks readable text for every surface", () => {
    const vars = themeVariables({ primaryColor: "#FDE047", secondaryColor: "#0F2D56", accentColor: "#22C55E", backgroundColor: "#F8FAFC" });
    expect(vars["--pb-on-primary"]).toBe("#0F172A");   // dark text on yellow
    expect(vars["--pb-on-sidebar"]).toBe("#FFFFFF");   // white text on navy
    expect(contrast(vars["--pb-link"], "#FFFFFF")).toBeGreaterThanOrEqual(4.5); // yellow links are darkened
  });

  it("keeps the active menu visible when the primary matches the sidebar", () => {
    const vars = themeVariables({ primaryColor: "#0F2D56", secondaryColor: "#0F2D56", accentColor: "#F59E0B" });
    expect(vars["--pb-active"]).toBe("#F59E0B");
  });

  it("returns null (default theme) for missing or invalid colours", () => {
    expect(themeVariables(null)).toBeNull();
    expect(themeVariables({ primaryColor: "teal", secondaryColor: "#0F2D56" })).toBeNull();
  });

  it("ensureContrast keeps colours that already pass", () => {
    expect(ensureContrast("#0F2D56", "#FFFFFF")).toBe("#0F2D56");
  });
});
