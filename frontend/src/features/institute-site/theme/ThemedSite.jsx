import { useEffect, useMemo } from "react";
import { themeAttributes, themeVariables } from "./themeStyle";
import { loadThemeFonts } from "./themeFonts";
import "./site-theme.css";

/**
 * Applies an institute's theme to everything inside it (CSS variables scoped to this element). With no theme
 * (or the default theme) it renders its children unchanged, so the template's own look stays.
 */
export default function ThemedSite({ theme, children }) {
  const style = useMemo(() => themeVariables(theme), [theme]);
  const attrs = useMemo(() => themeAttributes(theme), [theme]);
  useEffect(() => { loadThemeFonts(theme?.mode !== "default" ? theme?.typography : null); }, [theme]);
  if (!attrs["data-site-theme"]) return children;
  return <div className="site-theme" style={style} {...attrs}>{children}</div>;
}
