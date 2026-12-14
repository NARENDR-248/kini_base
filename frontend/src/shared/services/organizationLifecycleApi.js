import apiClient from "./apiClient";
import { describeRequestError } from "./requestErrors";

/**
 * Institute lifecycle (Super Admin Phases 2–3).
 *  - publicOrganizationApi: "Register your institute" and the owner's activation link (no login).
 *  - superAdminOrganizationsApi: list/filter/export, add, edit, approve, reject, suspend,
 *    reactivate, archive, details tabs and logo (Super Admin session).
 */

const anonymous = { skipAuth: true, skipAuthRedirect: true };
const bodyOf = (response) => response?.data?.data ?? response?.data ?? response;
// Paged results are { data: [...], totalRecords, ... }: keep the whole body.
const pageOf = (response) => response?.data ?? response;

/** Turns a lifecycle error into { message, fieldErrors } for forms (see requestErrors.js). */
export const lifecycleError = (error, fallback = "Something went wrong. Please try again.") => describeRequestError(error, fallback);

export const publicOrganizationApi = {
  register: (payload) => apiClient.post("/api/v1/public/organizations/register", payload, anonymous).then(bodyOf),
  inspectActivation: (token) => apiClient.post("/api/v1/public/organizations/activation/inspect", { token }, anonymous).then(bodyOf),
  completeActivation: (token, password, confirmPassword) =>
    apiClient.post("/api/v1/public/organizations/activation/complete", { token, password, confirmPassword }, anonymous).then(bodyOf),
};

const base = "/api/v1/super-admin/organizations";

export const superAdminOrganizationsApi = {
  list: (params) => apiClient.get(base, { params }).then(pageOf),
  get: (id) => apiClient.get(`${base}/${encodeURIComponent(id)}`).then(bodyOf),
  create: (payload) => apiClient.post(base, payload).then(bodyOf),
  approve: (id) => apiClient.post(`${base}/${encodeURIComponent(id)}/approve`).then(bodyOf),
  reject: (id, reason) => apiClient.post(`${base}/${encodeURIComponent(id)}/reject`, { reason }).then(bodyOf),
  suspend: (id, reason) => apiClient.post(`${base}/${encodeURIComponent(id)}/suspend`, { reason }).then(bodyOf),
  reactivate: (id) => apiClient.post(`${base}/${encodeURIComponent(id)}/reactivate`).then(bodyOf),
  resendActivation: (id) => apiClient.post(`${base}/${encodeURIComponent(id)}/resend-activation`).then(bodyOf),
  update: (id, payload) => apiClient.put(`${base}/${encodeURIComponent(id)}`, payload).then(bodyOf),
  archive: (id, reason) => apiClient.post(`${base}/${encodeURIComponent(id)}/archive`, { reason }).then(bodyOf),
  statistics: (id) => apiClient.get(`${base}/${encodeURIComponent(id)}/statistics`).then(bodyOf),
  activity: (id, params) => apiClient.get(`${base}/${encodeURIComponent(id)}/activity`, { params }).then(pageOf),
  /** tab: branches | students | mentors | employees | courses | batches */
  tab: (id, tab, params) => apiClient.get(`${base}/${encodeURIComponent(id)}/${encodeURIComponent(tab)}`, { params }).then(pageOf),
  uploadLogo: (id, file) => {
    const body = new FormData();
    body.append("file", file);
    return apiClient.post(`${base}/${encodeURIComponent(id)}/logo`, body).then(bodyOf);
  },
  removeLogo: (id) => apiClient.delete(`${base}/${encodeURIComponent(id)}/logo`).then(bodyOf),
  /** The institute's own YOUPI merchant for student fees (key and secret are write-only). */
  youpiMerchant: (id) => apiClient.get(`${base}/${encodeURIComponent(id)}/youpi-merchant`).then(bodyOf),
  linkYoupiMerchant: (id, { merchantId, merchantKey, webhookSecret }) =>
    apiClient.put(`${base}/${encodeURIComponent(id)}/youpi-merchant`, { merchantId, merchantKey, webhookSecret }).then(bodyOf),
  setYoupiMerchantEnabled: (id, enabled) =>
    apiClient.post(`${base}/${encodeURIComponent(id)}/youpi-merchant/enabled`, { enabled }).then(bodyOf),
  /** Downloads the CSV for the given list filters. */
  exportCsv: async (params) => {
    try {
      const response = await apiClient.get(`${base}/export`, { params, responseType: "blob" });
      const url = URL.createObjectURL(response.data);
      const link = document.createElement("a");
      link.href = url;
      link.download = `organizations-${new Date().toISOString().slice(0, 10)}.csv`;
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (error) {
      // Error bodies arrive as a Blob because of responseType; turn them back into JSON.
      const data = error?.response?.data;
      if (data instanceof Blob) {
        try { error.response.data = JSON.parse(await data.text()); } catch { /* keep the original */ }
      }
      throw error;
    }
  },
};

export const ORGANIZATION_STATUSES = [
  { value: "PendingApproval", label: "Pending approval", tone: "amber" },
  { value: "Active", label: "Active", tone: "emerald" },
  { value: "Suspended", label: "Suspended", tone: "rose" },
  { value: "Rejected", label: "Rejected", tone: "slate" },
  { value: "Archived", label: "Archived", tone: "slate" },
];

export const ORGANIZATION_TYPES = ["Training Institute", "Coaching Centre", "School", "College", "University", "Corporate Training", "Online Academy", "Other"];
export const TIME_ZONES = ["Asia/Kolkata", "Asia/Dubai", "Asia/Singapore", "Europe/London", "America/New_York", "America/Los_Angeles", "Australia/Sydney", "UTC"];
export const CURRENCIES = ["INR", "USD", "AED", "SGD", "GBP", "EUR", "AUD"];

// Institute details form: empty value and the same rules the backend checks.
export const EMPTY_ORGANIZATION = {
  organizationName: "",
  ownerName: "",
  email: "",
  phone: "",
  website: "",
  gstNumber: "",
  city: "",
  state: "",
  address: "",
  // Super Admin form only (Phase 3)
  organizationCode: "",
  organizationType: "",
  description: "",
  alternatePhone: "",
  pinCode: "",
  country: "India",
  timeZone: "Asia/Kolkata",
  currency: "INR",
};

/** Organization from the API → form value (nulls become empty strings). */
export const organizationToForm = (org = {}) =>
  Object.fromEntries(Object.entries(EMPTY_ORGANIZATION).map(([key, empty]) => [key, org[key] ?? empty]));

/** Mirrors the backend rules (OrganizationLifecycleService). */
export const validateOrganization = (form) => {
  const errors = {};
  const digits = String(form.phone || "").replace(/\D/g, "");
  if (form.organizationName.trim().length < 2) errors.organizationName = "Enter the institute name.";
  if (form.ownerName.trim().length < 2) errors.ownerName = "Enter the owner's full name.";
  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.email.trim())) errors.email = "Enter a valid official email address.";
  if (digits.length < 10 || digits.length > 15) errors.phone = "Enter a valid mobile number.";
  if (form.gstNumber.trim() && form.gstNumber.trim().length !== 15) errors.gstNumber = "A GST number has 15 characters.";
  if (form.website.trim() && !/^https?:\/\/\S+$/i.test(form.website.trim())) errors.website = "Start with https://";
  const alt = String(form.alternatePhone || "").replace(/\D/g, "");
  if (alt && (alt.length < 10 || alt.length > 15)) errors.alternatePhone = "Enter a valid phone number.";
  const pin = String(form.pinCode || "").replace(/\D/g, "");
  if (pin && (pin.length < 4 || pin.length > 10)) errors.pinCode = "Enter a valid PIN code.";
  const code = String(form.organizationCode || "").trim();
  if (code && !/^[A-Za-z0-9][A-Za-z0-9-]{1,29}$/.test(code)) errors.organizationCode = "Use 2 to 30 letters, numbers or dashes.";
  if (String(form.description || "").length > 1000) errors.description = "Keep the description under 1000 characters.";
  return errors;
};
