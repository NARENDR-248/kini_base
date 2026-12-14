import apiClient from "@shared/services/apiClient";
import { getPayload } from "@shared/services/apiServices";
import { API_ENDPOINTS } from "@/api/endpoints";

// Module-based course progress. Every percentage and status comes from the server, which works it out
// from the batch's approved syllabus version, class completion reports and attendance. The browser
// never sends a percentage; it only sends what happened in a class (status, covered topics, remarks).

const P = API_ENDPOINTS.moduleProgress;
const L = API_ENDPOINTS.liveClasses;

export class ModuleProgressError extends Error {
  constructor(message, { status = 0, code = "", details = null } = {}) {
    super(message);
    this.name = "ModuleProgressError";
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
  return new ModuleProgressError(message, { status, code: body.code || "", details: body.details ?? null });
};

const call = (promise) => promise.then(getPayload).catch((error) => { throw toError(error); });

export const moduleProgressApi = {
  mine: () => call(apiClient.get(P.mine)),
  batch: (batchId) => call(apiClient.get(P.batch(batchId))),
  organization: (courseId) => call(apiClient.get(P.organization, { params: courseId ? { courseId } : {} })),

  moduleOptions: (batchId, classType) => call(apiClient.get(L.moduleOptions, { params: { batchId, classType } })),
  reportContext: (liveClassId) => call(apiClient.get(L.completionReport(liveClassId))),
  submitReport: (liveClassId, { status, topicIds, remarks }) =>
    call(apiClient.post(L.completionReport(liveClassId), { status, topicIds, remarks })),

  syllabusVersions: (courseId) => call(apiClient.get(P.syllabusVersions(courseId))),
  createSyllabusVersion: (courseId, notes) => call(apiClient.post(P.syllabusVersions(courseId), { notes })),
  updateSyllabusVersion: (courseId, versionId, moduleIds, notes) =>
    call(apiClient.put(P.syllabusVersion(courseId, versionId), { moduleIds, notes })),
  submitSyllabusVersion: (courseId, versionId) => call(apiClient.post(`${P.syllabusVersion(courseId, versionId)}/submit`)),
  approveSyllabusVersion: (courseId, versionId) => call(apiClient.post(`${P.syllabusVersion(courseId, versionId)}/approve`)),

  assignBatchVersion: (batchId, syllabusVersionId) => call(apiClient.put(P.batchSyllabusVersion(batchId), { syllabusVersionId })),
  assignModuleMentor: (batchId, moduleId, mentorId) => call(apiClient.put(P.moduleMentor(batchId, moduleId), { mentorId })),
  closeBatch: (batchId, { force = false, reason = "" } = {}) => call(apiClient.post(P.closeBatch(batchId), { force, reason })),
};

export const CLASS_TYPES = [
  { value: "Regular", label: "Regular class" },
  { value: "Revision", label: "Revision class" },
];

export const REPORT_STATUSES = [
  { value: "FullyCompleted", label: "Fully completed", hint: "Every mandatory topic of the module has now been taught." },
  { value: "PartiallyCompleted", label: "Partially completed", hint: "Some topics were covered; the module stays open for more classes." },
  { value: "NotConducted", label: "Not conducted", hint: "The class did not take place. Nothing is counted." },
];

export const MODULE_STATUS_LABELS = { Pending: "Pending", InProgress: "In progress", Completed: "Completed" };

export const formatPercent = (value) => `${Number.isFinite(Number(value)) ? Number(value).toFixed(Number(value) % 1 === 0 ? 0 : 1) : 0}%`;

export default moduleProgressApi;
