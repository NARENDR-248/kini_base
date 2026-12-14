import apiClient from "./apiClient";
import { getPayload } from "./apiServices";

// Portal branding of the signed-in user's organization. The backend takes the organization from the
// token; no organization id is ever sent. GET works for every role of the institute; PUT/DELETE are
// for the institute's admin.
const ENDPOINT = "/api/v1/organization/branding";

export const organizationBrandingService = {
  get: (config) => apiClient.get(ENDPOINT, { skipAuthRedirect: true, ...config }).then(getPayload),
  save: (branding) => apiClient.put(ENDPOINT, branding).then(getPayload),
  reset: () => apiClient.delete(ENDPOINT).then(getPayload),
};
