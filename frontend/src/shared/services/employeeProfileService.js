import { API_ENDPOINTS } from "@/api/endpoints";
import apiClient from "./apiClient";
import { cleanPayload, getListPayload, getPayload } from "./apiServices";
import { normalizeIndianMobile } from "@shared/utils/indianMobile";

const body = (payload) => cleanPayload(payload);

const get = (endpoint, config) => apiClient.get(endpoint, config).then(getPayload);
const getBinary = (endpoint) => apiClient.get(endpoint, { responseType: "blob" });
const list = (endpoint, config) => apiClient.get(endpoint, config).then(getListPayload);
const put = (endpoint, payload) => apiClient.put(endpoint, body(payload)).then(getPayload);

const toFormData = (payload = {}) => {
  if (payload instanceof FormData) return payload;
  const formData = new FormData();
  Object.entries(payload).forEach(([key, value]) => {
    if (value === undefined || value === null) return;
    if (Array.isArray(value)) {
      value.forEach((item) => formData.append(`${key}[]`, item));
      return;
    }
    formData.append(key, value);
  });
  return formData;
};

// Profile forms edit the mobile as `phone`, the API reads `PhoneNumber`. The form value
// wins over a stale `phoneNumber` copied in from the loaded profile.
const toPersonalPayload = (payload = {}) => {
  const { phone, ...rest } = payload;
  const phoneNumber = phone !== undefined ? phone : rest.phoneNumber;
  return phoneNumber === undefined ? rest : { ...rest, phoneNumber: normalizeIndianMobile(phoneNumber) };
};

export const employeeProfileService = {
  getProfile: () => get(API_ENDPOINTS.employeeProfile.base),
  updatePersonal: (payload) => put(API_ENDPOINTS.employeeProfile.personal, toPersonalPayload(payload)),
  updateBank: (payload) => put(API_ENDPOINTS.employeeProfile.bank, payload),
  updateEducation: (payload) => put(API_ENDPOINTS.employeeProfile.education, payload),
  updateExperience: (payload) => put(API_ENDPOINTS.employeeProfile.experience, payload),
  getDepartments: () => list(API_ENDPOINTS.employeeProfile.departments),
  getDocumentTypes: () => list(API_ENDPOINTS.employeeProfile.documentTypes),
  uploadDocument: (payload) => apiClient.post(
    API_ENDPOINTS.employeeProfile.documents,
    toFormData(payload),
    { headers: { "Content-Type": "multipart/form-data" } },
  ).then(getPayload),
  deleteDocument: (documentId) => apiClient.delete(API_ENDPOINTS.employeeProfile.documentById(documentId)).then(getPayload),
  downloadDocument: (documentId) => getBinary(API_ENDPOINTS.employeeProfile.documentDownload(documentId)),
  downloadPdf: () => getBinary(API_ENDPOINTS.employeeProfile.pdf),
};

export default employeeProfileService;
