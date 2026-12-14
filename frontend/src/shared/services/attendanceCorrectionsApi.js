import apiClient from "./apiClient";

/**
 * HRMS Phase 2: attendance correction requests (staff), the review queue (HR and the institute admin),
 * evidence files and the change history. The server takes the institute and the person from the sign-in.
 */
const base = "/api/hr/attendance/corrections";
const body = (response) => response?.data?.data ?? response?.data;
const id = (value) => encodeURIComponent(value);

export const correctionsApi = {
  submit: (dto) => apiClient.post(base, dto).then(body),
  mine: () => apiClient.get(`${base}/my`).then(body),
  withdraw: (requestId) => apiClient.post(`${base}/${id(requestId)}/withdraw`, {}).then(body),
  queue: () => apiClient.get(`${base}/queue`).then(body),
  get: (requestId) => apiClient.get(`${base}/${id(requestId)}`).then(body),
  approve: (requestId, { note, replaceOverride = false } = {}) =>
    apiClient.post(`${base}/${id(requestId)}/approve`, { note: note || undefined, replaceOverride }).then(body),
  reject: (requestId, note) => apiClient.post(`${base}/${id(requestId)}/reject`, { note }).then(body),
  attachments: (requestId) => apiClient.get(`${base}/${id(requestId)}/attachments`).then(body),
  upload: (requestId, file) => {
    const form = new FormData();
    form.append("file", file);
    return apiClient.post(`${base}/${id(requestId)}/attachments`, form).then(body);
  },
  /** Resolves to the file as a Blob. */
  download: (requestId, attachmentId) =>
    apiClient.get(`${base}/${id(requestId)}/attachments/${id(attachmentId)}`, { responseType: "blob" }).then((r) => r.data),
  changes: ({ employeeId, from, to }) => apiClient.get("/api/hr/attendance/changes", { params: { employeeId, from, to } }).then(body),
};

/** The signed-in staff member's own notifications (their staff record). */
export const staffNotificationsApi = {
  list: ({ pageNumber = 1, pageSize = 50, isRead } = {}) =>
    apiClient.get("/api/v1/notifications/employee/me", { params: { pageNumber, pageSize, isRead } }).then((r) => r?.data ?? []),
  unreadCount: () => apiClient.get("/api/v1/notifications/employee/me/unread-count").then((r) => r?.data?.count ?? 0),
  markRead: (notificationId) => apiClient.put(`/api/v1/notifications/${id(notificationId)}/read`, {}),
  markAllRead: () => apiClient.put("/api/v1/notifications/employee/me/read-all", {}),
  remove: (notificationId) => apiClient.delete(`/api/v1/notifications/${id(notificationId)}`),
};
