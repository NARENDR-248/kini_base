import apiClient from "./apiClient";
import { describeRequestError } from "./requestErrors";

/**
 * Kini EduHub subscription billing (Super Admin Phase 4).
 * Platform billing of institutes only: student course fees use their own APIs.
 * All prices are computed by the server; the browser never sends an amount to charge.
 */

const anonymous = { skipAuth: true, skipAuthRedirect: true };
const body = (response) => response?.data ?? response;
const sa = "/api/v1/super-admin";
const id = (value) => encodeURIComponent(value);
const clean = (params = {}) => Object.fromEntries(Object.entries(params).filter(([, v]) => v !== undefined && v !== null && v !== ""));

/** Turns a billing error into { message, fieldErrors, code } (see requestErrors.js). */
export const billingError = (error, fallback = "Something went wrong. Please try again.") => describeRequestError(error, fallback);

/** Downloads a file response (PDF/CSV) and saves it with the given name. */
const download = async (url, params, fallbackName) => {
  try {
    const response = await apiClient.get(url, { params: clean(params), responseType: "blob" });
    const disposition = response.headers?.["content-disposition"] || "";
    const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition);
    const name = match ? decodeURIComponent(match[1]) : fallbackName;
    const href = URL.createObjectURL(response.data);
    const link = document.createElement("a");
    link.href = href;
    link.download = name;
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.setTimeout(() => URL.revokeObjectURL(href), 1000);
  } catch (error) {
    const data = error?.response?.data;
    if (data instanceof Blob) {
      try { error.response.data = JSON.parse(await data.text()); } catch { /* keep the original */ }
    }
    throw error;
  }
};

/** Loads a protected image (QR, payment screenshot) as an object URL the caller must revoke. */
const imageUrl = async (url, config = {}) => {
  const response = await apiClient.get(url, { ...config, responseType: "blob" });
  return URL.createObjectURL(response.data);
};

const multipart = (fields) => {
  const form = new FormData();
  Object.entries(fields).forEach(([key, value]) => {
    if (value !== undefined && value !== null && value !== "") form.append(key, value);
  });
  return form;
};

export const plansApi = {
  list: (includeArchived = false) => apiClient.get(`${sa}/plans`, { params: { includeArchived } }).then(body),
  suggested: () => apiClient.get(`${sa}/plans/suggested`).then(body),
  get: (planId) => apiClient.get(`${sa}/plans/${id(planId)}`).then(body),
  create: (payload) => apiClient.post(`${sa}/plans`, payload).then(body),
  update: (planId, payload) => apiClient.put(`${sa}/plans/${id(planId)}`, payload).then(body),
  activate: (planId) => apiClient.post(`${sa}/plans/${id(planId)}/activate`).then(body),
  deactivate: (planId) => apiClient.post(`${sa}/plans/${id(planId)}/deactivate`).then(body),
  archive: (planId) => apiClient.post(`${sa}/plans/${id(planId)}/archive`).then(body),
  duplicate: (planId) => apiClient.post(`${sa}/plans/${id(planId)}/duplicate`).then(body),
};

export const subscriptionsAdminApi = {
  list: (params) => apiClient.get(`${sa}/subscriptions`, { params: clean(params) }).then(body),
  get: (subscriptionId) => apiClient.get(`${sa}/subscriptions/${id(subscriptionId)}`).then(body),
  byOrganization: (organizationId) => apiClient.get(`${sa}/subscriptions/by-organization/${id(organizationId)}`).then(body),
  history: (subscriptionId) => apiClient.get(`${sa}/subscriptions/${id(subscriptionId)}/history`).then(body),
  assign: (organizationId, planId, billingCycle) => apiClient.post(`${sa}/subscriptions`, { organizationId, planId, billingCycle }).then(body),
  renew: (subscriptionId, billingCycle) => apiClient.post(`${sa}/subscriptions/${id(subscriptionId)}/renew`, { billingCycle }).then(body),
  upgrade: (subscriptionId, planId, billingCycle) => apiClient.post(`${sa}/subscriptions/${id(subscriptionId)}/upgrade`, { planId, billingCycle }).then(body),
  downgrade: (subscriptionId, planId) => apiClient.post(`${sa}/subscriptions/${id(subscriptionId)}/downgrade`, { planId, billingCycle: "Monthly" }).then(body),
  cancel: (subscriptionId, reason) => apiClient.post(`${sa}/subscriptions/${id(subscriptionId)}/cancel`, { reason }).then(body),
  suspend: (subscriptionId, reason) => apiClient.post(`${sa}/subscriptions/${id(subscriptionId)}/suspend`, { reason }).then(body),
  reactivate: (subscriptionId) => apiClient.post(`${sa}/subscriptions/${id(subscriptionId)}/reactivate`).then(body),
  extendTrial: (subscriptionId, days) => apiClient.post(`${sa}/subscriptions/${id(subscriptionId)}/extend-trial`, { days }).then(body),
};

export const platformPaymentsApi = {
  list: (params) => apiClient.get(`${sa}/payments`, { params: clean(params) }).then(body),
  get: (paymentId) => apiClient.get(`${sa}/payments/${id(paymentId)}`).then(body),
  proofUrl: (paymentId) => imageUrl(`${sa}/payments/${id(paymentId)}/proof`),
  verify: (paymentId) => apiClient.post(`${sa}/payments/${id(paymentId)}/verify`, { bankTransactionConfirmed: true }).then(body),
  reject: (paymentId, reason) => apiClient.post(`${sa}/payments/${id(paymentId)}/reject`, { reason }).then(body),
};

export const platformInvoicesApi = {
  list: (params) => apiClient.get(`${sa}/invoices`, { params: clean(params) }).then(body),
  get: (invoiceId) => apiClient.get(`${sa}/invoices/${id(invoiceId)}`).then(body),
  download: (invoiceId, number) => download(`${sa}/invoices/${id(invoiceId)}/download`, {}, `${number || "invoice"}.pdf`),
  email: (invoiceId) => apiClient.post(`${sa}/invoices/${id(invoiceId)}/email`).then(body),
  /** Opens the PDF in a new tab for printing (object URL; the tab must be opened from a click). */
  print: async (invoiceId) => {
    const tab = window.open("", "_blank");
    try {
      const url = await imageUrl(`${sa}/invoices/${id(invoiceId)}/download`);
      if (tab) tab.location.href = url; else window.location.assign(url);
      window.setTimeout(() => URL.revokeObjectURL(url), 60_000);
    } catch (error) {
      tab?.close();
      throw error;
    }
  },
  exportCsv: (params) => download(`${sa}/invoices/export`, params, "subscription-invoices.csv"),
};

export const revenueApi = {
  get: (months = 12) => apiClient.get(`${sa}/revenue`, { params: { months } }).then(body),
};

export const paymentSettingsApi = {
  get: () => apiClient.get(`${sa}/payment-settings`).then(body),
  update: (payload) => apiClient.put(`${sa}/payment-settings`, payload).then(body),
  uploadQr: (file) => apiClient.post(`${sa}/payment-settings/qr`, multipart({ file })).then(body),
  qrUrl: (version = 0) => imageUrl(`${sa}/payment-settings/qr`, { params: { v: version } }),
};

const org = "/api/v1/organization/subscription";
export const organizationSubscriptionApi = {
  get: () => apiClient.get(org).then(body),
  renew: (billingCycle) => apiClient.post(`${org}/renew`, { billingCycle }).then(body),
  checkout: (planId, billingCycle) => apiClient.post(`${org}/checkout`, { planId, billingCycle }).then(body),
  downgrade: (planId) => apiClient.post(`${org}/downgrade`, { planId, billingCycle: "Monthly" }).then(body),
  submitPayment: (orderId, { utr, amount, paidOn, screenshot }) =>
    apiClient.post(`${org}/orders/${id(orderId)}/payment`, multipart({ utr, amount, paidOn, screenshot })).then(body),
  cancelOrder: (orderId) => apiClient.post(`${org}/orders/${id(orderId)}/cancel`).then(body),
  youpiAvailability: () => apiClient.get(`${org}/youpi-availability`).then(body),
  youpiCheckout: (orderId) => apiClient.post(`${org}/orders/${id(orderId)}/youpi-checkout`).then(body),
  payments: (params) => apiClient.get(`${org}/payments`, { params: clean(params) }).then(body),
  invoices: (params) => apiClient.get(`${org}/invoices`, { params: clean(params) }).then(body),
  downloadInvoice: (invoiceId, number) => download(`${org}/invoices/${id(invoiceId)}/download`, {}, `${number || "invoice"}.pdf`),
  qrUrl: () => imageUrl(`${org}/qr`),
};

/** Guest checkout: the private checkout key travels in a header, never in the URL. */
const keyHeader = (key) => ({ ...anonymous, headers: { "X-Checkout-Key": key } });
export const publicSubscriptionApi = {
  plans: () => apiClient.get("/api/v1/public/subscription-plans", anonymous).then(body),
  start: (payload) => apiClient.post("/api/v1/public/subscription-checkout", payload, anonymous).then(body),
  status: (key) => apiClient.get("/api/v1/public/subscription-checkout/status", keyHeader(key)).then(body),
  submitPayment: (key, { utr, amount, paidOn, screenshot }) =>
    apiClient.post("/api/v1/public/subscription-checkout/payment", multipart({ utr, amount, paidOn, screenshot }), keyHeader(key)).then(body),
  qrUrl: (key) => imageUrl("/api/v1/public/subscription-checkout/qr", keyHeader(key)),
  youpiAvailability: (key) => apiClient.get("/api/v1/public/subscription-checkout/youpi-availability", keyHeader(key)).then(body),
  youpiCheckout: (key) => apiClient.post("/api/v1/public/subscription-checkout/youpi", null, keyHeader(key)).then(body),
};

/**
 * The guest checkout key is kept in this browser only (never in the address bar), so the
 * applicant can come back to the status page. The server stops accepting it after 30 days.
 */
const CHECKOUT_KEY = "kini.subscriptionCheckout";
export const checkoutKeyStore = {
  save: (key) => { try { localStorage.setItem(CHECKOUT_KEY, key); } catch { /* storage blocked */ } },
  read: () => { try { return localStorage.getItem(CHECKOUT_KEY); } catch { return null; } },
  clear: () => { try { localStorage.removeItem(CHECKOUT_KEY); } catch { /* storage blocked */ } },
};
