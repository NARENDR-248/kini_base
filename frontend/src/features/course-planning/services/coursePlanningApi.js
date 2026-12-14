import apiClient from "@shared/services/apiClient";
import { getPayload } from "@shared/services/apiServices";
import { API_ENDPOINTS } from "@/api/endpoints";

// Course planning and mentor availability. Every figure (planned / scheduled / completed classes, percentages)
// is calculated on the server; the browser only sends the syllabus structure and the availability it edits.

const C = API_ENDPOINTS.coursePlanning;
const SYLLABUS = API_ENDPOINTS.organization.courseSyllabus;

export class PlanningError extends Error {
  constructor(message, { status = 0, code = "", details = null } = {}) {
    super(message);
    this.name = "PlanningError";
    this.status = status;
    this.code = code;
    this.details = details;
  }
}

const toError = (error) => {
  const status = error?.response?.status ?? 0;
  const body = error?.response?.data || {};
  const message =
    body.message ||
    (status === 403 ? "You don't have access to this." : status === 404 ? "Not found." : "Something went wrong. Please try again.");
  return new PlanningError(message, { status, code: body.code || "", details: body.details ?? null });
};

export const call = (promise) => promise.then(getPayload).catch((error) => { throw toError(error); });
export const clean = (params) => Object.fromEntries(Object.entries(params).filter(([, v]) => v !== undefined && v !== null && v !== ""));

export const coursePlanningApi = {
  context: (mentorId) => call(apiClient.get(C.context, { params: clean({ mentorId }) })),
  summary: (courseId, batchId) => call(apiClient.get(C.summary, { params: clean({ courseId, batchId }) })),
  calendar: ({ from, to, courseId, batchId, mentorId }) => call(apiClient.get(C.calendar, { params: clean({ from, to, courseId, batchId, mentorId }) })),

  availability: (mentorId) => call(apiClient.get(C.availability, { params: clean({ mentorId }) })),
  saveAvailability: (days, { acknowledgeConflicts = false, mentorId } = {}) =>
    call(apiClient.put(C.availability, { days, acknowledgeConflicts }, { params: clean({ mentorId }) })),
  addException: (exception, { mentorId } = {}) =>
    call(apiClient.post(C.availabilityExceptions, exception, { params: clean({ mentorId }) })),
  removeException: (id) => call(apiClient.delete(C.availabilityException(id))),

  // Scheduling: the server checks availability, leave, holidays and clashes, then creates the class.
  checkClass: (schedule) => call(apiClient.post(C.checkClass, schedule)),
  scheduleClass: (schedule) => call(apiClient.post(C.classes, schedule)),
  reschedule: (id, change) => call(apiClient.put(C.rescheduleClass(id), change)),
  cancelClass: (id, reason) => call(apiClient.put(C.cancelClass(id), { reason })),
  classHistory: (id) => call(apiClient.get(C.classHistory(id))),

  // Class check-in / check-out. Start and end times come from the server clock; End Class also files the
  // completion report. Only verified sessions count as teaching hours.
  classroom: (id) => call(apiClient.get(C.classSession(id))),
  activeSession: () => call(apiClient.get(C.activeSession)),
  startClass: (id) => call(apiClient.post(C.startClass(id))),
  endClass: (id, completion) => call(apiClient.post(C.endClass(id), completion)),
  teachingHours: ({ from, to, mentorId }) => call(apiClient.get(C.teachingHours, { params: clean({ from, to, mentorId }) })),
  teachingPolicy: () => call(apiClient.get(C.teachingPolicy)),
  saveTeachingPolicy: (policy) => call(apiClient.put(C.teachingPolicy, policy)),

  // The course syllabus (existing API). Saving updates modules/topics in place by id, so classes and progress
  // that point at them keep working; removed modules that are still referenced are archived, not deleted.
  syllabus: (courseId) => call(apiClient.get(SYLLABUS(courseId))),
  saveSyllabus: (courseId, syllabus) => call(apiClient.post(SYLLABUS(courseId), syllabus)),
};
