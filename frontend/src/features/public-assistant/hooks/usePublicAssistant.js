import { useCallback, useEffect, useRef, useState } from "react";
import { assistantError, publicAssistantApi } from "@shared/services/publicAssistantApi";

const storageKey = (slug) => `kini:public-assistant:${slug || "main"}`;
const readToken = (slug) => { try { return sessionStorage.getItem(storageKey(slug)); } catch { return null; } };
const writeToken = (slug, token) => { try { sessionStorage.setItem(storageKey(slug), token); } catch { /* storage unavailable: the session lasts until the page closes */ } };

let localKey = 0;
const nextKey = () => `local-${++localKey}`;

/**
 * One institute's public assistant: its configuration, the visitor's session and the conversation.
 * `slug` is the institute website address (undefined on the main site); the server works out the institute
 * from it. The session token is kept per institute, so a visitor's chat on one institute's site is never
 * sent to another's.
 */
export function usePublicAssistant(slug, open) {
  const [config, setConfig] = useState(null);
  const [status, setStatus] = useState("idle");   // idle | loading | ready | error
  const [error, setError] = useState("");
  const [messages, setMessages] = useState([]);
  const [quickReplies, setQuickReplies] = useState([]);
  const [sending, setSending] = useState(false);
  const token = useRef(null);
  const alive = useRef(true);

  useEffect(() => {
    alive.current = true;
    return () => { alive.current = false; };
  }, []);

  // Configuration first: no launcher is shown until the server says this institute's assistant is on.
  useEffect(() => {
    let current = true;
    publicAssistantApi.config(slug).then(
      (result) => { if (current) setConfig(result?.enabled ? result : null); },
      () => { if (current) setConfig(null); },
    );
    return () => { current = false; };
  }, [slug]);

  const load = useCallback(async () => {
    try {
      const session = await publicAssistantApi.session(slug, readToken(slug));
      if (!alive.current) return;
      token.current = session.sessionToken;
      writeToken(slug, session.sessionToken);
      setMessages((session.messages || []).map((m) => ({ ...m, cards: m.cards || [] })));
      setStatus("ready");
    } catch (e) {
      if (!alive.current) return;
      const failure = assistantError(e, "The chat couldn't start. Please check your connection and try again.");
      setError(failure.status === 429 ? failure.message : failure.status === 404 ? "This assistant isn't available right now." : "The chat couldn't start. Please check your connection and try again.");
      setStatus("error");
    }
  }, [slug]);

  // The session starts the first time the panel is opened (until then `status` stays "idle", shown as loading).
  const started = useRef(false);
  useEffect(() => {
    if (!open || !config || started.current) return;
    started.current = true;
    load();
  }, [open, config, load]);

  const retry = useCallback(() => {
    setStatus("loading");
    setError("");
    load();
  }, [load]);

  const ask = useCallback(async (payload, visitorText) => {
    const request = async () => publicAssistantApi.chat(slug, { ...payload, sessionToken: token.current });
    let reply;
    try {
      reply = await request();
    } catch (e) {
      // The session ended (a day passed): start a new one and ask again, once.
      if (assistantError(e).code !== "SESSION_NOT_FOUND") throw e;
      const session = await publicAssistantApi.session(slug, null);
      token.current = session.sessionToken;
      writeToken(slug, session.sessionToken);
      reply = await request();
    }
    return { reply, visitorText };
  }, [slug]);

  const submit = useCallback(async (payload, visitorText) => {
    if (sending || status !== "ready") return;
    setSending(true);
    setQuickReplies([]);
    setMessages((list) => [...list.filter((m) => m.sender !== "error"), { key: nextKey(), sender: "visitor", content: visitorText }]);
    try {
      const { reply } = await ask(payload, visitorText);
      if (!alive.current) return;
      setMessages((list) => [...list, { ...reply.message, cards: reply.message.cards || [] }]);
      setQuickReplies(reply.quickReplies || []);
    } catch (e) {
      if (!alive.current) return;
      const failure = assistantError(e, "I couldn't answer just now.");
      const limited = failure.status === 429 || failure.status === 400;
      setMessages((list) => [...list, {
        key: nextKey(), sender: "error",
        content: limited ? failure.message : failure.status === 404 ? "This assistant isn't available right now." : "I couldn't answer just now. Please check your connection.",
        // A refused question (limit or invalid) cannot be sent again as it is; a network failure can.
        retryable: !limited && failure.status !== 404, payload, visitorText,
      }]);
    } finally {
      if (alive.current) setSending(false);
    }
  }, [ask, sending, status]);

  /** Sends a failed question again: the failed attempt is taken out of the list first. */
  const resend = useCallback((failed) => {
    setMessages((current) => current.slice(0, current.findLastIndex((m) => m.sender === "visitor")));
    submit(failed.payload, failed.visitorText);
  }, [submit]);

  const send = useCallback((text) => submit({ text }, text), [submit]);
  const runAction = useCallback((action) => submit({ actionId: action.id }, action.label), [submit]);

  const rate = useCallback(async (message, value) => {
    const previous = message.feedback || 0;
    setMessages((list) => list.map((m) => (m.id === message.id ? { ...m, feedback: value } : m)));
    try {
      await publicAssistantApi.feedback(slug, { sessionToken: token.current, messageId: message.id, value });
    } catch {
      if (alive.current) setMessages((list) => list.map((m) => (m.id === message.id ? { ...m, feedback: previous } : m)));
    }
  }, [slug]);

  /** Rejects with { message, fields } so the form can show the server's per-field messages. */
  const submitLead = useCallback(async (payload) => {
    try {
      await publicAssistantApi.lead(slug, { ...payload, sessionToken: token.current });
    } catch (e) {
      throw assistantError(e, "Your request couldn't be sent. Please try again.");
    }
  }, [slug]);

  return { config, status, error, messages, quickReplies, sending, send, runAction, rate, submitLead, resend, retry };
}
