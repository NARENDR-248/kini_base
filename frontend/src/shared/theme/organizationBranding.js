import { createContext, useContext, useEffect, useMemo, useState } from "react";
import { organizationBrandingService } from "@shared/services/organizationBrandingService";
import { resolvePhotoUrl } from "@shared/services/profilePhotoService";
import { ORGANIZATION_LOGO_CHANGED } from "@shared/hooks/useOrganizationLogo";
import { themeVariables } from "@shared/theme/platformTheme";

/**
 * Tenant (institute) branding for the Organization, Mentor, Student and Employee portals: the logo,
 * name, tagline and colours of the signed-in user's own organization, from
 * GET /api/v1/organization/branding (organization resolved from the token on the server).
 *
 * Platform areas (Super Admin, the Pirnav site) never use this; they keep Pirnav branding.
 *
 * The last branding is cached per organization id, so a refresh does not flash the default theme, and
 * a cache entry is only ever read back for the same organization: signing in to another institute
 * never shows the previous institute's branding.
 */
export const ORGANIZATION_BRANDING_CHANGED = "kini:organization-branding-changed";
const CACHE_PREFIX = "kini.orgBranding.";

export const OrganizationBrandingContext = createContext(null);

export function readCachedBranding(organizationId) {
  if (organizationId == null || String(organizationId).trim() === "") return null;
  try {
    const cached = JSON.parse(localStorage.getItem(CACHE_PREFIX + organizationId) || "null");
    return cached && String(cached.organizationId) === String(organizationId) ? cached : null;
  } catch {
    return null;
  }
}

export function rememberBranding(branding) {
  try {
    // Keep only the current organization's entry.
    Object.keys(localStorage)
      .filter((key) => key.startsWith(CACHE_PREFIX) && key !== CACHE_PREFIX + branding?.organizationId)
      .forEach((key) => localStorage.removeItem(key));
    if (branding?.organizationId != null) localStorage.setItem(CACHE_PREFIX + branding.organizationId, JSON.stringify(branding));
  } catch { /* storage unavailable */ }
}

export function forgetBranding() {
  try {
    Object.keys(localStorage).filter((key) => key.startsWith(CACHE_PREFIX)).forEach((key) => localStorage.removeItem(key));
  } catch { /* storage unavailable */ }
}

/** The CSS variables for a branding, or null when the portals should keep the default theme. */
export const organizationThemeVariables = (branding) =>
  branding?.configured && branding?.applyToPortals ? themeVariables(branding) : null;

/** Tell the open portal (and other tabs' listeners in this window) that the branding was saved or reset. */
export function announceOrganizationBranding(branding) {
  rememberBranding(branding);
  window.dispatchEvent(new CustomEvent(ORGANIZATION_BRANDING_CHANGED, { detail: { branding } }));
}

/**
 * Loads the branding when `enabled` (a tenant portal). `organizationId` is the signed-in user's
 * organization, used only to pick the cache entry; the server decides which branding is returned.
 * Returns the value the OrganizationBrandingContext carries.
 */
export function useLoadOrganizationBranding({ enabled, organizationId }) {
  const [state, setState] = useState(() => ({ key: organizationId, branding: enabled ? readCachedBranding(organizationId) : null }));
  // A different organization (or a portal that should not be branded) never shows stale branding.
  const branding = enabled && state.key === organizationId ? state.branding : null;

  useEffect(() => {
    if (!enabled) return undefined;
    let alive = true;
    const controller = new AbortController();
    queueMicrotask(() => { if (alive) setState({ key: organizationId, branding: readCachedBranding(organizationId) }); });
    organizationBrandingService.get({ signal: controller.signal }).then(
      (next) => {
        if (!alive || !next) return;
        // Ignore a response for another organization than the signed-in one.
        if (organizationId != null && String(next.organizationId) !== String(organizationId)) return;
        rememberBranding(next);
        setState({ key: organizationId, branding: next });
      },
      () => { /* API unavailable: keep the cached branding of this organization, or the default theme */ },
    );
    const onChange = (event) => {
      const next = event.detail?.branding;
      if (next && (organizationId == null || String(next.organizationId) === String(organizationId))) setState({ key: organizationId, branding: next });
    };
    // The admin replaced or removed the logo in this window: show it at once (the server already has it).
    const onLogo = (event) => {
      const logoUrl = event.detail?.logoUrl ?? "";
      setState((current) => {
        if (current.key !== organizationId || !current.branding) return current;
        const next = { ...current.branding, logoUrl: logoUrl || null };
        rememberBranding(next);
        return { key: organizationId, branding: next };
      });
    };
    window.addEventListener(ORGANIZATION_BRANDING_CHANGED, onChange);
    window.addEventListener(ORGANIZATION_LOGO_CHANGED, onLogo);
    return () => {
      alive = false;
      controller.abort();
      window.removeEventListener(ORGANIZATION_BRANDING_CHANGED, onChange);
      window.removeEventListener(ORGANIZATION_LOGO_CHANGED, onLogo);
    };
  }, [enabled, organizationId]);

  return useMemo(() => ({
    branding,
    logoUrl: branding?.logoUrl ? resolvePhotoUrl(branding.logoUrl) : "",
    organizationName: branding?.organizationName ?? "",
    tagline: branding?.tagline ?? "",
    themeStyle: organizationThemeVariables(branding),
  }), [branding]);
}

const EMPTY = Object.freeze({ branding: null, logoUrl: "", organizationName: "", tagline: "", themeStyle: null });

/** The branding of the portal being shown; empty (no logo, default theme) outside a tenant portal. */
export const useOrganizationBranding = () => useContext(OrganizationBrandingContext) ?? EMPTY;
