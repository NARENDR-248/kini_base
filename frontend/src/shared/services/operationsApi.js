import apiClient from "./apiClient";
import { describeRequestError } from "./requestErrors";

/**
 * Super Admin Phase 6: support tickets, announcements, platform notifications, reports and
 * platform settings. Organization and permissions always come from the signed-in token on the
 * server; nothing here sends an organization id for the caller's own data.
 */

const sa = "/api/v1/super-admin";
const body = (response) => response?.data ?? response;
const id = (v) => encodeURIComponent(v);
const clean = (params = {}) => Object.fromEntries(Object.entries(params).filter(([, v]) => v !== undefined && v !== null && v !== ""));

export const operationsError = (error, fallback = "Something went wrong. Please try again.") => describeRequestError(error, fallback);

/** Saves a file response with the server's file name. Error bodies (JSON in a Blob) are parsed for messages. */
export const downloadFile = async (url, params, fallbackName) => {
  try {
    const response = await apiClient.get(url, { params: clean(params), responseType: "blob" });
    const disposition = response.headers?.["content-disposition"] || "";
    const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition);
    const name = match ? decodeURIComponent(match[1]) : fallbackName;
    const href = URL.createObjectURL(response.data);
    const link = document.createElement("a");
    link.href = href;
    link.download = name;
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.setTimeout(() => URL.revokeObjectURL(href), 1000);
  } catch (error) {
    const data = error?.response?.data;
    if (data instanceof Blob) {
      try { error.response.data = JSON.parse(await data.text()); } catch { /* keep the original */ }
    }
    throw error;
  }
};

const form = (fields, files = []) => {
  const f = new FormData();
  Object.entries(fields).forEach(([key, value]) => {
    if (value !== undefined && value !== null && value !== "") f.append(key, value);
  });
  files.forEach((file) => f.append("files", file));
  return f;
};

// ---------------- Support (Super Admin) ----------------
export const supportApi = {
  list: (params) => apiClient.get(`${sa}/support-tickets`, { params: clean(params) }).then(body),
  stats: () => apiClient.get(`${sa}/support-tickets/stats`).then(body),
  agents: () => apiClient.get(`${sa}/support-tickets/agents`).then(body),
  get: (ticketId) => apiClient.get(`${sa}/support-tickets/${id(ticketId)}`).then(body),
  assign: (ticketId, assigneeId, note) => apiClient.post(`${sa}/support-tickets/${id(ticketId)}/assign`, { assigneeId, note }).then(body),
  reply: (ticketId, text, requestInfo, files) => apiClient.post(`${sa}/support-tickets/${id(ticketId)}/reply`, form({ body: text, requestInfo }, files)).then(body),
  internalNote: (ticketId, text, files) => apiClient.post(`${sa}/support-tickets/${id(ticketId)}/internal-note`, form({ body: text }, files)).then(body),
  status: (ticketId, status, note) => apiClient.put(`${sa}/support-tickets/${id(ticketId)}/status`, { status, note }).then(body),
  priority: (ticketId, priority, note) => apiClient.put(`${sa}/support-tickets/${id(ticketId)}/priority`, { priority, note }).then(body),
  attachment: (ticketId, attachmentId, name) => downloadFile(`${sa}/support-tickets/${id(ticketId)}/attachments/${id(attachmentId)}`, {}, name),
};

// ---------------- Support (organization admin) ----------------
const org = "/api/v1/organization/support-tickets";
export const organizationSupportApi = {
  options: () => apiClient.get(`${org}/options`).then(body),
  list: (params) => apiClient.get(org, { params: clean(params) }).then(body),
  create: (fields, files) => apiClient.post(org, form(fields, files)).then(body),
  get: (ticketId) => apiClient.get(`${org}/${id(ticketId)}`).then(body),
  reply: (ticketId, text, files) => apiClient.post(`${org}/${id(ticketId)}/reply`, form({ body: text }, files)).then(body),
  reopen: (ticketId, reason) => apiClient.post(`${org}/${id(ticketId)}/reopen`, { reason }).then(body),
  close: (ticketId) => apiClient.post(`${org}/${id(ticketId)}/close`).then(body),
  attachment: (ticketId, attachmentId, name) => downloadFile(`${org}/${id(ticketId)}/attachments/${id(attachmentId)}`, {}, name),
};

// ---------------- Announcements ----------------
export const announcementsApi = {
  list: (params) => apiClient.get(`${sa}/announcements`, { params: clean(params) }).then(body),
  stats: () => apiClient.get(`${sa}/announcements/stats`).then(body),
  options: () => apiClient.get(`${sa}/announcements/options`).then(body),
  get: (announcementId) => apiClient.get(`${sa}/announcements/${id(announcementId)}`).then(body),
  history: (announcementId) => apiClient.get(`${sa}/announcements/${id(announcementId)}/history`).then(body),
  create: (payload) => apiClient.post(`${sa}/announcements`, payload).then(body),
  update: (announcementId, payload) => apiClient.put(`${sa}/announcements/${id(announcementId)}`, payload).then(body),
  publish: (announcementId) => apiClient.post(`${sa}/announcements/${id(announcementId)}/publish`).then(body),
  unpublish: (announcementId) => apiClient.post(`${sa}/announcements/${id(announcementId)}/unpublish`).then(body),
  archive: (announcementId) => apiClient.post(`${sa}/announcements/${id(announcementId)}/archive`).then(body),
  attach: (announcementId, file) => {
    const f = new FormData();
    f.append("file", file);
    return apiClient.post(`${sa}/announcements/${id(announcementId)}/attachment`, f).then(body);
  },
  detach: (announcementId) => apiClient.delete(`${sa}/announcements/${id(announcementId)}/attachment`).then(body),
  attachment: (announcementId, name) => downloadFile(`${sa}/announcements/${id(announcementId)}/attachment`, {}, name),
};

/** Announcements for whoever is signed in (the server decides the audience). */
export const announcementFeedApi = {
  feed: (unreadOnly = false) => apiClient.get("/api/v1/announcements/feed", { params: { unreadOnly }, skipAuthRedirect: true }).then(body),
  read: (announcementId) => apiClient.post(`/api/v1/announcements/${id(announcementId)}/read`).then(body),
  attachment: (announcementId, name) => downloadFile(`/api/v1/announcements/${id(announcementId)}/attachment`, {}, name),
};

// ---------------- My notifications (platform staff and organization admins) ----------------
export const myNotificationsApi = {
  list: (params) => apiClient.get("/api/v1/notifications/me", { params: clean(params) }).then(body),
  unreadCount: () => apiClient.get("/api/v1/notifications/me/unread-count", { skipAuthRedirect: true }).then(body),
  read: (notificationId) => apiClient.put(`/api/v1/notifications/me/${id(notificationId)}/read`).then(body),
  readAll: () => apiClient.put("/api/v1/notifications/me/read-all").then(body),
  preferences: () => apiClient.get("/api/v1/notifications/me/preferences").then(body),
  savePreferences: (rows) => apiClient.put("/api/v1/notifications/me/preferences", rows).then(body),
};

// ---------------- Reports ----------------
export const reportsApi = {
  options: () => apiClient.get(`${sa}/reports/options`).then(body),
  get: (section, filters) => apiClient.get(`${sa}/reports/${id(section)}`, { params: clean(filters) }).then(body),
  export: (type, format, filters) => downloadFile(`${sa}/reports/export`, { ...filters, type, format }, `kini-${type}-report.${format}`),
};

// ---------------- Platform settings ----------------
export const platformSettingsApi = {
  get: () => apiClient.get(`${sa}/platform-settings`).then(body),
  update: (section, value, stamp) => apiClient.put(`${sa}/platform-settings/${id(section)}`, { value, stamp }).then(body),
  updateSla: (policies) => apiClient.put(`${sa}/platform-settings/sla`, policies).then(body),
  uploadLogo: (file) => {
    const f = new FormData();
    f.append("file", file);
    return apiClient.post(`${sa}/platform-settings/logo`, f).then(body);
  },
  removeLogo: () => apiClient.delete(`${sa}/platform-settings/logo`).then(body),
};

export const platformInfoApi = {
  info: () => apiClient.get("/api/v1/platform/info", { skipAuth: true, skipAuthRedirect: true }).then(body),
};

/** Phase 6A.2: "Book a demo" and questions from the public /platform page (no sign-in). */
export const platformEnquiryApi = {
  create: (payload) => apiClient.post("/api/v1/public/platform/enquiries", payload, { skipAuth: true, skipAuthRedirect: true }).then(body),
};

/** Super Admin: Kini EduHub's own leads from /platform (never an institute's website enquiries). */
export const platformLeadsApi = {
  list: (params) => apiClient.get(`${sa}/leads`, { params: clean(params) }).then(body),
};
