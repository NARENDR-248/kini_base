import apiClient from "./apiClient";
import { getPayload } from "./apiServices";

// AI Interview Coach for mentors. The mentor comes from the login token; the backend checks on every request
// that the student is assigned to that mentor.
const BASE = "/api/v1/mentor/interviews";

export const mentorInterviewService = {
  students: () => apiClient.get(`${BASE}/students`).then(getPayload),
  studentSessions: (studentId, { page = 1, pageSize = 10 } = {}) =>
    apiClient.get(`${BASE}/students/${studentId}/sessions`, { params: { page, pageSize } }).then(getPayload),
  studentProgress: (studentId, { limit = 20 } = {}) => apiClient.get(`${BASE}/students/${studentId}/progress`, { params: { limit } }).then(getPayload),
  session: (sessionId) => apiClient.get(`${BASE}/sessions/${sessionId}`).then(getPayload),
  report: (sessionId) => apiClient.get(`${BASE}/sessions/${sessionId}/report`).then(getPayload),
  review: (sessionId) => apiClient.get(`${BASE}/sessions/${sessionId}/review`).then(getPayload),
  saveReview: (sessionId, { comment, isReviewed, recommendedMode, recommendedDifficulty, recommendedTopic }) =>
    apiClient.put(`${BASE}/sessions/${sessionId}/review`, { comment, isReviewed, recommendedMode, recommendedDifficulty, recommendedTopic }).then(getPayload),
};

export default mentorInterviewService;
