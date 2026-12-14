import apiClient from "./apiClient";

/**
 * Phase 6B: institute website designs for "Choose Your Default Landing Page" at registration.
 * Availability per plan is decided by the backend (Super Admin's plan features); the browser only shows it.
 */
const anonymous = { skipAuth: true, skipAuthRedirect: true };
const body = (response) => response?.data ?? response;

export const websiteTemplatesApi = {
  /** { planId, planName, defaultTemplate, templates: [{ id, name, description, previewImage, available, availableOn }] } */
  forPlan: (planId) => apiClient.get("/api/v1/public/website-templates", { params: { planId }, ...anonymous }).then(body),
};
