import apiClient from "./apiClient";
import { getPayload } from "./apiServices";

// AI Interview Coach (student). The backend takes the student and the institute from the login token;
// no student or organization id is ever sent from the browser.
const BASE = "/api/v1/interviews";

export const interviewService = {
  options: () => apiClient.get(`${BASE}/options`).then(getPayload),
  start: (input) => apiClient.post(`${BASE}/sessions`, input).then(getPayload),
  history: ({ page = 1, pageSize = 10 } = {}) => apiClient.get(`${BASE}/sessions`, { params: { page, pageSize } }).then(getPayload),
  get: (sessionId) => apiClient.get(`${BASE}/sessions/${sessionId}`).then(getPayload),
  answer: (sessionId, { questionId, answer, skip = false, timeTakenSeconds }) =>
    apiClient.post(`${BASE}/sessions/${sessionId}/answers`, { questionId, answer, skip, timeTakenSeconds }).then(getPayload),
  complete: (sessionId) => apiClient.post(`${BASE}/sessions/${sessionId}/complete`).then(getPayload),
  report: (sessionId) => apiClient.get(`${BASE}/sessions/${sessionId}/report`).then(getPayload),
  /** Completed interviews over time (oldest first) with skill-dimension, area and missed-concept trends. */
  progress: ({ limit = 20 } = {}) => apiClient.get(`${BASE}/progress`, { params: { limit } }).then(getPayload),
  /** Interviews the student's mentors recommended (newest first). Mentor comments are private and never included. */
  recommendations: () => apiClient.get(`${BASE}/recommendations`).then(getPayload),
};

export default interviewService;
