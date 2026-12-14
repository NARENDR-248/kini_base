import apiClient from "@shared/services/apiClient";
import { API_ENDPOINTS } from "@/api/endpoints";
import { call, clean } from "./coursePlanningApi";

// Teaching records: the mentor's corrections and additional work, and the institute's overview and reviews.
const T = API_ENDPOINTS.teaching;

export const teachingApi = {
  myCorrections: () => call(apiClient.get(T.myCorrections)),
  requestCorrection: (liveClassId, body) => call(apiClient.post(T.requestCorrection(liveClassId), body)),
  withdrawCorrection: (id) => call(apiClient.delete(T.myCorrection(id))),
  myWork: ({ from, to }) => call(apiClient.get(T.myWork, { params: { from, to } })),
  addWork: (body) => call(apiClient.post(T.myWork, body)),
  withdrawWork: (id) => call(apiClient.delete(T.myWorkItem(id))),

  overview: (filters) => call(apiClient.get(T.overview, { params: clean(filters) })),
  mentorDay: (query) => call(apiClient.get(T.mentorDay, { params: clean(query) })),
  reviewQueue: () => call(apiClient.get(T.reviewQueue)),
  /** kind: "session" | "correction" | "work" */
  review: (kind, id, decision) => call(apiClient.put(T.review[kind](id), decision)),
};
