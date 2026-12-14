/**
 * Turns any failed request (or a script error thrown while sending one) into a message
 * that says what actually happened: network failure, timeout, cancelled, 401, 403, 404,
 * 409, 5xx or a page error. Field errors and the server's own message are kept.
 * In development every failure is also logged with its method, URL, status and code.
 */

const apiBase = () => import.meta.env.VITE_API_BASE_URL || window.location.origin;

export const requestErrorKind = (error) => {
  if (!error) return "unknown";
  if (error.response) {
    const s = error.response.status;
    if (s === 401) return "unauthenticated";
    if (s === 403) return "forbidden";
    if (s === 404) return "not-found";
    if (s === 402) return "subscription";
    if (s === 409) return "conflict";
    if (s === 429) return "rate-limited";
    if (s >= 500) return "server";
    return "client";
  }
  if (error.code === "ERR_CANCELED") return "cancelled";
  if (error.code === "ECONNABORTED" || error.code === "ETIMEDOUT" || /timeout/i.test(error.message || "")) return "timeout";
  if (error.code === "ERR_UNEXPECTED_HTML") return "html";
  if (error.code === "ERR_NETWORK" || error.message === "Network Error") return "network";
  if (error.isAxiosError) return "network";
  return "script";
};

const DEFAULTS = {
  unauthenticated: "Your session has expired. Please sign in again.",
  forbidden: "You don't have permission to do this.",
  "not-found": "The requested record was not found.",
  subscription: "Your subscription doesn't allow this right now. Renew from My Subscription.",
  conflict: "This conflicts with an existing record.",
  "rate-limited": "Too many attempts. Please wait a few minutes and try again.",
  cancelled: "The request was cancelled.",
  html: "The server returned a web page instead of data (a proxy or tunnel error). Check the API address.",
};

/** { message, fieldErrors, code, kind, status } for forms and toasts. */
export const describeRequestError = (error, fallback = "Something went wrong. Please try again.") => {
  const kind = requestErrorKind(error);
  const status = error?.response?.status;
  const data = error?.response?.data ?? {};
  const serverMessage = typeof data === "string" ? "" : data.message || data.Message || data.title || "";
  let message;
  switch (kind) {
    case "network":
      message = `Can't reach the server at ${apiBase()}. Check that the backend is running and the page can connect, then try again.`;
      break;
    case "timeout":
      message = "The server took too long to respond. The action may still have completed, so refresh the page before trying again.";
      break;
    case "server":
      message = `${serverMessage || fallback} (server error ${status}${data.traceId ? `, reference ${data.traceId}` : ""}).`;
      break;
    case "script":
      message = `${fallback} (page error: ${error?.message || "unknown"}).`;
      break;
    default:
      message = serverMessage || DEFAULTS[kind] || fallback;
  }

  if (import.meta.env.DEV) {
    const cfg = error?.config ?? {};
    console.error("[Request failed]", {
      kind, status, code: error?.code ?? data.code, method: cfg.method?.toUpperCase(),
      url: cfg.url ? `${cfg.baseURL || ""}${cfg.url}` : undefined, message: error?.message, response: data,
    });
  }
  return { message, fieldErrors: (typeof data === "object" && data.errors) || {}, code: data.code || error?.code, kind, status };
};
