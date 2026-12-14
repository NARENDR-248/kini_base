import { useEffect, useState } from "react";
import { platformInfoApi } from "@shared/services/operationsApi";

/**
 * The GLOBAL platform logo (Super Admin → Settings → Branding), not an
 * organization's logo. The backend is the source of truth: /api/v1/platform/info
 * says whether a logo exists and gives a version that changes with each upload,
 * and /api/v1/platform/logo serves the image. The last known URL is remembered
 * so the sidebar doesn't flash the default logo on refresh.
 */
export const PLATFORM_LOGO_CHANGED = "kini:platform-logo-changed";
/** PIRNAV, the platform owner. Used when no logo is uploaded in Branding (never an organization's logo). */
export const DEFAULT_PLATFORM_LOGO = "/assets/pirnav-logo.png";
export const PLATFORM_OWNER = "PIRNAV";
const CACHE_KEY = "kini.platformLogoUrl";

export function platformLogoUrl(info) {
  if (!info?.hasLogo) return "";
  return `${import.meta.env.VITE_API_BASE_URL ?? ""}/api/v1/platform/logo?v=${encodeURIComponent(info.logoVersion ?? Date.now())}`;
}

function remember(url) {
  try {
    if (url) localStorage.setItem(CACHE_KEY, url);
    else localStorage.removeItem(CACHE_KEY);
  } catch { /* storage unavailable */ }
}

function cached() {
  try { return localStorage.getItem(CACHE_KEY) || ""; } catch { return ""; }
}

/** Re-read the platform info and tell every listener (the sidebar) the current logo URL. */
export async function refreshPlatformLogo() {
  const url = platformLogoUrl(await platformInfoApi.info());
  remember(url);
  window.dispatchEvent(new CustomEvent(PLATFORM_LOGO_CHANGED, { detail: { url } }));
  return url;
}

/** The platform logo as an <img> src, or "" when none is set (use the default logo then). */
export default function usePlatformLogo({ enabled = true } = {}) {
  const [url, setUrl] = useState(() => (enabled ? cached() : ""));

  useEffect(() => {
    if (!enabled) return undefined;
    let alive = true;
    platformInfoApi.info().then(
      (info) => { if (!alive) return; const next = platformLogoUrl(info); remember(next); setUrl(next); },
      () => { /* keep the cached or default logo */ },
    );
    const onChange = (event) => setUrl(event.detail?.url || "");
    window.addEventListener(PLATFORM_LOGO_CHANGED, onChange);
    return () => { alive = false; window.removeEventListener(PLATFORM_LOGO_CHANGED, onChange); };
  }, [enabled]);

  return enabled ? url : "";
}
