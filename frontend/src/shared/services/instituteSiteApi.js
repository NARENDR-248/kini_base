import apiClient from "./apiClient";

/**
 * Phase 6B.4: an institute's public website by its address. The server finds the institute by slug and
 * returns { status: "online", site } | { status: "redirect", redirectTo } | { status: "unavailable", name, message };
 * an unknown or unpublished address is a 404.
 */
const anonymous = { skipAuth: true, skipAuthRedirect: true };
const body = (response) => response?.data ?? response;

export const instituteSiteApi = {
  get: (slug) => apiClient.get(`/api/v1/public/sites/${encodeURIComponent(slug)}`, anonymous).then(body),
  /** The website's Contact Us form; the server works out the institute from the address. */
  enquire: (slug, payload) => apiClient.post(`/api/v1/public/sites/${encodeURIComponent(slug)}/enquiries`, payload, anonymous).then(body),
};

/** Phase 6D: is a website address free? { address, available, message, suggestion }. Used while registering. */
export const siteAddressApi = {
  check: (address) => apiClient.get("/api/v1/public/site-address-availability", { params: { address }, ...anonymous }).then(body),
};

/** Super Admin: website address and status for one institute. */
const sa = (id) => `/api/v1/super-admin/organizations/${encodeURIComponent(id)}/website`;
export const superAdminWebsiteApi = {
  get: (id) => apiClient.get(sa(id)).then(body),
  setAddress: (id, slug) => apiClient.put(`${sa(id)}/address`, { slug }).then(body),
  takeOffline: (id, reason) => apiClient.post(`${sa(id)}/offline`, { reason }).then(body),
  restore: (id) => apiClient.post(`${sa(id)}/restore`, {}).then(body),
};

/** Phase 6C: the signed-in Institute Admin's own website (the institute comes from the token). */
const own = "/api/v1/organization/website";
export const organizationWebsiteApi = {
  get: () => apiClient.get(own).then(body),
  saveDraft: (input) => apiClient.put(own, input).then(body),
  setAddress: (slug) => apiClient.put(`${own}/address`, { slug }).then(body),
  uploadBanner: (file) => {
    const form = new FormData();
    form.append("file", file);
    return apiClient.post(`${own}/banner`, form).then(body);
  },
  removeBanner: () => apiClient.delete(`${own}/banner`).then(body),
  preview: () => apiClient.get(`${own}/preview`).then(body),
  publish: () => apiClient.post(`${own}/publish`, {}).then(body),
  unpublish: () => apiClient.post(`${own}/unpublish`, {}).then(body),
  /** Messages from this institute's Contact Us form: { items, total, page, pageSize }. */
  enquiries: (params) => apiClient.get(`${own}/enquiries`, { params }).then(body),
  /** New | InProgress | Resolved, for one of this institute's enquiries. */
  setEnquiryStatus: (id, status) => apiClient.put(`${own}/enquiries/${encodeURIComponent(id)}/status`, { status }).then(body),
  // Phase 7D: detail (follow-ups + history), assignment and follow-ups.
  enquiry: (id) => apiClient.get(`${own}/enquiries/${encodeURIComponent(id)}`).then(body),
  enquiryAssignees: () => apiClient.get(`${own}/enquiries/assignees`).then(body),
  assignEnquiry: (id, employeeId) => apiClient.put(`${own}/enquiries/${encodeURIComponent(id)}/assignee`, { employeeId }).then(body),
  addEnquiryFollowUp: (id, payload) => apiClient.post(`${own}/enquiries/${encodeURIComponent(id)}/follow-ups`, payload).then(body),
  closeEnquiryFollowUp: (id, followUpId, payload) => apiClient.put(`${own}/enquiries/${encodeURIComponent(id)}/follow-ups/${encodeURIComponent(followUpId)}`, payload).then(body),
  enquiryAnalytics: (range) => apiClient.get(`${own}/enquiries/analytics`, { params: { range } }).then(body),
  // Phase 7G: enquiry -> admission (the enquirer applies through the normal enrollment link).
  admissionCourses: () => apiClient.get(`${own}/enquiries/admission-courses`).then(body),
  startAdmission: (id, courseId) => apiClient.post(`${own}/enquiries/${encodeURIComponent(id)}/admission`, { courseId }).then(body),
  linkableApplications: (id, search) => apiClient.get(`${own}/enquiries/${encodeURIComponent(id)}/admission/applications`, { params: { search: search || undefined } }).then(body),
  linkApplication: (id, courseEnrollmentId) => apiClient.put(`${own}/enquiries/${encodeURIComponent(id)}/admission/application`, { courseEnrollmentId }).then(body),
  // Phase 6C.2: live data like courses (not part of the draft). Published testimonials and opted-in active
  // mentors show on a published website straight away.
  testimonials: () => apiClient.get(`${own}/testimonials`).then(body),
  addTestimonial: (input) => apiClient.post(`${own}/testimonials`, input).then(body),
  updateTestimonial: (id, input) => apiClient.put(`${own}/testimonials/${encodeURIComponent(id)}`, input).then(body),
  deleteTestimonial: (id) => apiClient.delete(`${own}/testimonials/${encodeURIComponent(id)}`).then(body),
  mentors: () => apiClient.get(`${own}/mentors`).then(body),
  updateMentor: (id, input) => apiClient.put(`${own}/mentors/${encodeURIComponent(id)}`, input).then(body),
};

/**
 * Branding & Theme (the signed-in institute's own; the server takes the institute from the token).
 * GET → { draft, published, hasUnpublishedChanges, version, tier, canEditPalette, canEditTypography,
 * canUsePresets, canUseExtendedControls, registry, logoUrl, template }.
 */
const theme = `${own}/theme`;
export const organizationWebsiteThemeApi = {
  get: () => apiClient.get(theme).then(body),
  saveDraft: (draft, version) => apiClient.put(theme, { theme: draft, version }).then(body),
  publish: (version) => apiClient.post(`${theme}/publish`, { version }).then(body),
  restoreDefault: (version) => apiClient.post(`${theme}/restore-default`, { version }).then(body),
};

/** Phase 7D: a staff member's own assigned website enquiries ("Website Enquiries" permission). */
const mine = "/api/v1/employee/website-enquiries";
export const myEnquiriesApi = {
  list: (params) => apiClient.get(mine, { params }).then(body),
  detail: (id) => apiClient.get(`${mine}/${encodeURIComponent(id)}`).then(body),
  setStatus: (id, status) => apiClient.put(`${mine}/${encodeURIComponent(id)}/status`, { status }).then(body),
  addFollowUp: (id, payload) => apiClient.post(`${mine}/${encodeURIComponent(id)}/follow-ups`, payload).then(body),
  closeFollowUp: (id, followUpId, payload) => apiClient.put(`${mine}/${encodeURIComponent(id)}/follow-ups/${encodeURIComponent(followUpId)}`, payload).then(body),
  analytics: (range) => apiClient.get(`${mine}/analytics`, { params: { range } }).then(body),
  admissionCourses: () => apiClient.get(`${mine}/admission-courses`).then(body),
  startAdmission: (id, courseId) => apiClient.post(`${mine}/${encodeURIComponent(id)}/admission`, { courseId }).then(body),
  linkableApplications: (id, search) => apiClient.get(`${mine}/${encodeURIComponent(id)}/admission/applications`, { params: { search: search || undefined } }).then(body),
  linkApplication: (id, courseEnrollmentId) => apiClient.put(`${mine}/${encodeURIComponent(id)}/admission/application`, { courseEnrollmentId }).then(body),
};
