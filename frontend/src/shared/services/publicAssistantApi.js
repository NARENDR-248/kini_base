import apiClient from "./apiClient";

/**
 * An institute's public AI admission assistant. The server finds the institute from the website address
 * (`slug`); with no slug it is the institute of the main site. No call sends an institute id.
 */
const anonymous = { skipAuth: true, skipAuthRedirect: true };
const body = (response) => response?.data ?? response;
const base = (slug) => (slug ? `/api/v1/public/sites/${encodeURIComponent(slug)}/assistant` : "/api/v1/public/assistant");

export const publicAssistantApi = {
  /** { enabled, slug, instituteName, assistantName, subtitle, welcomeMessage, placeholder, primaryColor, accentColor, logoUrl, suggestedQuestions, quickActions, leadCapture, maxInputChars, courses } */
  config: (slug) => apiClient.get(`${base(slug)}/config`, anonymous).then(body),
  /** Starts a session or resumes the one for `sessionToken`: { sessionToken, messages }. */
  session: (slug, sessionToken) => apiClient.post(`${base(slug)}/sessions`, { sessionToken: sessionToken || null }, anonymous).then(body),
  /** { message: { id, sender, content, cards, feedback, createdAt }, quickReplies } */
  chat: (slug, payload) => apiClient.post(`${base(slug)}/chat`, payload, anonymous).then(body),
  lead: (slug, payload) => apiClient.post(`${base(slug)}/leads`, payload, anonymous).then(body),
  feedback: (slug, payload) => apiClient.post(`${base(slug)}/feedback`, payload, anonymous).then(body),
};

/** Settings → AI Assistant for the signed-in institute (the server takes the institute from the token). */
const own = "/api/v1/organization/ai-assistant";
export const organizationAssistantApi = {
  settings: () => apiClient.get(`${own}/settings`).then(body),
  saveSettings: (input) => apiClient.put(`${own}/settings`, input).then(body),
  faqs: () => apiClient.get(`${own}/faqs`).then(body),
  addFaq: (input) => apiClient.post(`${own}/faqs`, input).then(body),
  updateFaq: (id, input) => apiClient.put(`${own}/faqs/${encodeURIComponent(id)}`, input).then(body),
  deleteFaq: (id) => apiClient.delete(`${own}/faqs/${encodeURIComponent(id)}`).then(body),
  conversations: (params) => apiClient.get(`${own}/conversations`, { params }).then(body),
  conversation: (id) => apiClient.get(`${own}/conversations/${encodeURIComponent(id)}`).then(body),
  leads: (params) => apiClient.get(`${own}/leads`, { params }).then(body),
  analytics: (range) => apiClient.get(`${own}/analytics`, { params: { range } }).then(body),
};

/** The server's message and per-field errors from a failed call. */
export const assistantError = (error, fallback = "Something went wrong. Please try again.") => ({
  status: error?.response?.status ?? 0,
  code: error?.response?.data?.code ?? null,
  message: error?.response?.data?.message || fallback,
  fields: error?.response?.data?.errors || {},
});
