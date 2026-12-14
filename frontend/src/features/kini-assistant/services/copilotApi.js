import apiClient, { NGROK_HEADERS, getStoredAuthToken } from "@shared/services/apiClient";
import { getPayload } from "@shared/services/apiServices";

// Kini AI Copilot (students, mentors, organization admins). The server works out the caller's role,
// organization and records from the login token; the browser only sends the message, the current
// route (a hint for page suggestions) and, for a clicked suggestion, its id.
const BASE = "/api/v1/assistant";

export class CopilotError extends Error {
  constructor(message, { status = 0, code = "" } = {}) {
    super(message);
    this.name = "CopilotError";
    this.status = status;
    this.code = code;
  }
}

const toCopilotError = (error) => {
  if (error instanceof CopilotError) return error;
  const status = error?.response?.status ?? 0;
  const body = error?.response?.data || {};
  const message =
    status === 429 ? "You're sending messages quickly. Please wait a moment and try again."
      : body.message || error?.message || "The assistant couldn't be reached. Please try again.";
  return new CopilotError(message, { status, code: body.code || "" });
};

const call = (promise) => promise.then(getPayload).catch((error) => { throw toCopilotError(error); });

export const copilotApi = {
  profile: (route) => call(apiClient.get(`${BASE}/profile`, { params: { route } })),
  conversations: () => call(apiClient.get(`${BASE}/conversations`)),
  create: () => call(apiClient.post(`${BASE}/conversations`)),
  conversation: (id) => call(apiClient.get(`${BASE}/conversations/${id}`)),
  remove: (id) => call(apiClient.delete(`${BASE}/conversations/${id}`)),
  feedback: (messageId, value) => call(apiClient.put(`${BASE}/messages/${messageId}/feedback`, { value })),
};

/**
 * Reads a server-sent event stream (fetch, so it can POST and be aborted) and calls onEvent(name, data)
 * for each event. Resolves when the stream ends; rejects with CopilotError for HTTP errors, or with the
 * AbortError when the signal is aborted (the server keeps what was written so far).
 */
export async function streamCopilot(path, body, { onEvent, signal, fetchImpl = globalThis.fetch } = {}) {
  const token = getStoredAuthToken();
  const response = await fetchImpl(`${import.meta.env.VITE_API_BASE_URL || ""}${BASE}${path}`, {
    method: "POST",
    headers: {
      Accept: "text/event-stream",
      "Content-Type": "application/json",
      ...NGROK_HEADERS,
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    body: JSON.stringify(body ?? {}),
    signal,
  });

  if (!response.ok || !String(response.headers.get("content-type") || "").includes("text/event-stream")) {
    let data = {};
    try { data = (await response.json()) || {}; } catch { /* not JSON */ }
    const message = response.status === 429
      ? "You're sending messages quickly. Please wait a moment and try again."
      : response.status === 401
        ? "Your session has expired. Please sign in again."
        : data.message || "The assistant couldn't answer right now. Please try again.";
    throw new CopilotError(message, { status: response.status, code: data.code || "" });
  }

  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  let buffer = "";
  const flush = (chunk) => {
    let name = "message";
    const data = [];
    for (const line of chunk.split("\n")) {
      if (line.startsWith("event:")) name = line.slice(6).trim();
      else if (line.startsWith("data:")) data.push(line.slice(5).replace(/^ /, ""));
    }
    if (!data.length) return;
    let parsed;
    try { parsed = JSON.parse(data.join("\n")); } catch { return; }
    onEvent?.(name, parsed);
  };

  for (;;) {
    const { value, done } = await reader.read();
    if (done) break;
    buffer += decoder.decode(value, { stream: true }).replace(/\r\n/g, "\n");
    let index;
    while ((index = buffer.indexOf("\n\n")) >= 0) {
      flush(buffer.slice(0, index));
      buffer = buffer.slice(index + 2);
    }
  }
  if (buffer.trim()) flush(buffer);
}

export const sendCopilotMessage = (conversationId, input, options) =>
  streamCopilot(`/conversations/${conversationId}/messages`, input, options);

export const regenerateCopilotMessage = (conversationId, messageId, route, options) =>
  streamCopilot(`/conversations/${conversationId}/messages/${messageId}/regenerate`, { route }, options);

export default copilotApi;
