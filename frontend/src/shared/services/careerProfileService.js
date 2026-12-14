import apiClient from "./apiClient";
import { getPayload } from "./apiServices";

// AI Career Intelligence (Phase 1): the signed-in student's career profile.
// The backend takes the student and the institute from the login token; no id is ever sent.
const ENDPOINT = "/api/career/profile";

export const careerProfileService = {
  /** Resolves to the profile, or null when the student hasn't created one yet (404). */
  get: () =>
    apiClient
      .get(ENDPOINT)
      .then(getPayload)
      .catch((error) => {
        if (error?.response?.status === 404 && error.response.data?.code === "CAREER_PROFILE_NOT_FOUND") return null;
        throw error;
      }),
  create: (profile) => apiClient.post(ENDPOINT, profile).then(getPayload),
  update: (profile) => apiClient.put(ENDPOINT, profile).then(getPayload),
  completion: () => apiClient.get(`${ENDPOINT}/completion`).then(getPayload),
};

export default careerProfileService;
