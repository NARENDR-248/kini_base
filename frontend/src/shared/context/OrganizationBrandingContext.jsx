import { OrganizationBrandingContext, useLoadOrganizationBranding } from "@shared/theme/organizationBranding";

/**
 * OrganizationThemeProvider: brands everything inside it with the signed-in user's institute
 * (see shared/theme/organizationBranding.js). DashboardLayout loads the branding itself and provides it,
 * because the layout's own root element carries the theme variables; this wrapper is for any other
 * tenant screen rendered outside that layout.
 */
export default function OrganizationThemeProvider({ enabled = true, organizationId, children }) {
  const value = useLoadOrganizationBranding({ enabled, organizationId });
  return (
    <OrganizationBrandingContext.Provider value={value}>
      <div data-org-theme={value.themeStyle ? "on" : undefined} style={value.themeStyle ?? undefined} className="contents">
        {children}
      </div>
    </OrganizationBrandingContext.Provider>
  );
}
