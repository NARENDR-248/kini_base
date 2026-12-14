import apiClient from "./apiClient";
import { getPayload } from "./apiServices";

/**
 * Authorized signatory printed on the signed-in organization's certificates. The organization comes
 * from the token on the server, so these calls never send an organization id.
 */
const BASE = "/api/v1/organization/certificate-signatory";

const blobToDataUrl = (blob) => new Promise((resolve, reject) => {
  const reader = new FileReader();
  reader.onload = () => resolve(reader.result);
  reader.onerror = () => reject(reader.error);
  reader.readAsDataURL(blob);
});

export const certificateSignatoryService = {
  get: () => apiClient.get(BASE).then(getPayload),

  update: ({ signatoryName, signatoryTitle }) =>
    apiClient.put(BASE, { signatoryName, signatoryTitle }).then(getPayload),

  uploadSignature: (file) => {
    const form = new FormData();
    form.append("file", file);
    return apiClient.post(`${BASE}/signature`, form).then(getPayload);
  },

  removeSignature: () => apiClient.delete(`${BASE}/signature`).then(getPayload),

  /** The signature image as a data URL (ready for <img> and jsPDF), or null when none is uploaded. */
  signatureDataUrl: async () => {
    try {
      const response = await apiClient.get(`${BASE}/signature`, { responseType: "blob" });
      return await blobToDataUrl(response.data);
    } catch (error) {
      if (error?.response?.status === 404) return null;
      throw error;
    }
  },
};

/** Signatory details plus the signature image, in the shape the certificate preview uses. */
export async function loadCertificateSignatory() {
  const details = await certificateSignatoryService.get();
  const signatureUrl = details?.hasSignature ? await certificateSignatoryService.signatureDataUrl() : null;
  return {
    organizationName: details?.organizationName ?? "",
    name: details?.signatoryName ?? "",
    title: details?.signatoryTitle ?? "",
    signatureUrl,
  };
}
