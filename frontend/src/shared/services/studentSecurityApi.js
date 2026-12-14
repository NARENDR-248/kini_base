import apiClient from "./apiClient";

/**
 * Phase 7I: Organization → Students → Login Security. The server works out the institute from the sign-in;
 * every list is that institute's students only.
 */
const base = "/api/v1/organization/student-security";
const body = (response) => response?.data?.data ?? response?.data;

export const studentSecurityApi = {
  summary: () => apiClient.get(`${base}/summary`).then(body),
  /** view: "active" | "history"; { items, total, page, pageSize } */
  sessions: (params) => apiClient.get(`${base}/sessions`, { params }).then(body),
  /** suspicious: true for flagged only; outcome: "Success" | "Failed" */
  events: (params) => apiClient.get(`${base}/events`, { params }).then(body),
  revoke: (id) => apiClient.post(`${base}/sessions/${encodeURIComponent(id)}/revoke`, {}).then(body),
};
