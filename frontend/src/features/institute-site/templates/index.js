import { lazy } from "react";

/**
 * Institute website templates by id. The ids match the backend catalogue (WebsiteTemplateCatalog);
 * which plan may use which is decided by the backend, never here.
 */
export const WEBSITE_TEMPLATES = {
  "modern-academy": { name: "Modern Academy", Component: lazy(() => import("./ModernAcademy")) },
  "professional-institute": { name: "Professional Institute", Component: lazy(() => import("./ProfessionalInstitute")) },
  "tech-academy": { name: "Tech Academy", Component: lazy(() => import("./TechAcademy")) },
  "premium-education": { name: "Premium Education", Component: lazy(() => import("./PremiumEducation")) },
};

export const websiteTemplatePreviewPath = (id) => `/website-templates/${encodeURIComponent(id)}/preview`;
