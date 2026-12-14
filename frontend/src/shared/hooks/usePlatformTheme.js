import { useEffect, useState } from "react";
import { platformInfoApi } from "@shared/services/operationsApi";
import { themeVariables } from "@shared/theme/platformTheme";

/**
 * The Super Admin layout theme from Settings → Branding (platform-wide, never an organization's branding).
 * /api/v1/platform/info is the source of truth; the last known branding is cached so a refresh doesn't
 * flash the default colours. Returns the CSS variables to put on the layout, or null for the default theme
 * (nothing saved yet, "Apply to the Super Admin layout" switched off, or invalid colours).
 */
export const PLATFORM_BRANDING_CHANGED = "kini:platform-branding-changed";
const CACHE_KEY = "kini.platformBranding";

/** The branding to theme with, or null when the Super Admin layout should keep its default look. */
export const themedBranding = (info) => (info?.branding?.applyToSuperAdmin ? info.branding : null);

function remember(branding) {
  try {
    if (branding) localStorage.setItem(CACHE_KEY, JSON.stringify(branding));
    else localStorage.removeItem(CACHE_KEY);
  } catch { /* storage unavailable */ }
}

function cached() {
  try { return JSON.parse(localStorage.getItem(CACHE_KEY) || "null"); } catch { return null; }
}

/** Re-reads the saved branding and tells the layout to re-theme (call after saving Branding). */
export async function refreshPlatformBranding() {
  const branding = themedBranding(await platformInfoApi.info());
  remember(branding);
  window.dispatchEvent(new CustomEvent(PLATFORM_BRANDING_CHANGED, { detail: { branding } }));
  return branding;
}

export default function usePlatformTheme({ enabled = true } = {}) {
  const [branding, setBranding] = useState(() => (enabled ? cached() : null));

  useEffect(() => {
    if (!enabled) return undefined;
    let alive = true;
    platformInfoApi.info().then(
      (info) => { if (!alive) return; const next = themedBranding(info); remember(next); setBranding(next); },
      () => { /* offline or API down: keep the cached (or default) theme */ },
    );
    const onChange = (event) => setBranding(event.detail?.branding ?? null);
    window.addEventListener(PLATFORM_BRANDING_CHANGED, onChange);
    return () => { alive = false; window.removeEventListener(PLATFORM_BRANDING_CHANGED, onChange); };
  }, [enabled]);

  return enabled ? themeVariables(branding) : null;
}
