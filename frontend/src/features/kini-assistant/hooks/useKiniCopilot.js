import { useCallback, useEffect, useRef, useState } from "react";
import { useLocation } from "react-router-dom";
import { copilotApi, regenerateCopilotMessage, sendCopilotMessage } from "../services/copilotApi";

let localId = 0;
const tempId = () => `local-${++localId}`;

const fromServer = (m) => ({
  id: m.id,
  sender: m.sender,
  content: m.content || "",
  blocks: m.blocks || [],
  tools: m.tools || [],
  feedback: m.feedback || 0,
  failureCode: m.failureCode || null,
  createdAt: m.createdAt,
  status: "done",
});

/**
 * Server-backed Kini AI Copilot state for students, mentors and organization admins. Conversations live on
 * the server (per user, role and organization); answers stream in and can be stopped. `unsupported` is set
 * when the server says this account isn't served by the Copilot, so the caller can fall back.
 */
export function useKiniCopilot({ enabled = true, open = false } = {}) {
  const location = useLocation();
  const route = `${location.pathname}${location.search}`;
  const [profile, setProfile] = useState(null);
  const [profileError, setProfileError] = useState("");
  const [unsupported, setUnsupported] = useState(false);
  const [conversations, setConversations] = useState([]);
  const [activeId, setActiveId] = useState(null);
  const [messages, setMessages] = useState([]);
  const [input, setInput] = useState("");
  const [isStreaming, setIsStreaming] = useState(false);
  const [statusText, setStatusText] = useState("");
  const [loadingConversation, setLoadingConversation] = useState(false);
  const [notice, setNotice] = useState("");
  const controllerRef = useRef(null);
  const routeRef = useRef(route);
  routeRef.current = route;

  // Profile: the role's title, accent and suggestions, plus page suggestions for the current route.
  useEffect(() => {
    if (!enabled || (!open && profile)) return undefined;
    let cancelled = false;
    copilotApi.profile(route)
      .then((data) => { if (!cancelled) { setProfile(data); setProfileError(""); } })
      .catch((error) => {
        if (cancelled) return;
        if (error.status === 403) setUnsupported(true);
        else setProfileError(error.message);
      });
    return () => { cancelled = true; };
    // eslint-disable-next-line react-hooks/exhaustive-deps -- refresh on route change while open, once otherwise
  }, [enabled, open, route]);

  const refreshConversations = useCallback(async () => {
    try { setConversations(await copilotApi.conversations()); } catch { /* the list is secondary */ }
  }, []);

  useEffect(() => {
    if (enabled && open && profile) refreshConversations();
  }, [enabled, open, profile, refreshConversations]);

  useEffect(() => () => controllerRef.current?.abort(), []);

  const openConversation = useCallback(async (id) => {
    if (isStreaming) return;
    setLoadingConversation(true);
    setNotice("");
    try {
      const data = await copilotApi.conversation(id);
      setActiveId(data.id);
      setMessages((data.messages || []).map(fromServer));
    } catch (error) {
      setNotice(error.message);
    } finally {
      setLoadingConversation(false);
    }
  }, [isStreaming]);

  const newConversation = useCallback(() => {
    if (isStreaming) return;
    setActiveId(null);
    setMessages([]);
    setNotice("");
    setInput("");
  }, [isStreaming]);

  const deleteConversation = useCallback(async (id = activeId) => {
    if (!id || isStreaming) return;
    try {
      await copilotApi.remove(id);
      setConversations((list) => list.filter((c) => c.id !== id));
      if (id === activeId) { setActiveId(null); setMessages([]); }
    } catch (error) {
      setNotice(error.message);
    }
  }, [activeId, isStreaming]);

  /** Runs one streamed turn into the assistant placeholder `placeholderId`. */
  const runTurn = useCallback(async (conversationId, placeholderId, start) => {
    const controller = new AbortController();
    controllerRef.current = controller;
    setIsStreaming(true);
    setStatusText("Thinking");
    const patch = (fn) => setMessages((list) => list.map((m) => (m.id === placeholderId ? { ...m, ...fn(m) } : m)));
    let finished = false;
    try {
      await start(conversationId, {
        signal: controller.signal,
        onEvent: (name, data) => {
          if (name === "start") {
            setMessages((list) => list.map((m) => (m.pendingUser === placeholderId ? { ...m, id: data.userMessageId, pendingUser: undefined } : m)));
            if (data.title) setConversations((list) => [{ id: conversationId, title: data.title, updatedAt: new Date().toISOString() }, ...list.filter((c) => c.id !== conversationId)]);
          } else if (name === "status") {
            setStatusText(data.text || "");
          } else if (name === "tool") {
            patch((m) => ({ running: { ...(m.running || {}), [data.name]: data.status } }));
          } else if (name === "blocks") {
            patch(() => ({ blocks: data.blocks || [] }));
          } else if (name === "delta") {
            setStatusText("");
            patch((m) => ({ content: m.content + (data.text || "") }));
          } else if (name === "done") {
            finished = true;
            setMessages((list) => list.map((m) => (m.id === placeholderId ? fromServer(data.message) : m)));
          } else if (name === "error") {
            finished = true;
            patch(() => ({ status: "error", error: data.message || "Something went wrong while answering." }));
          }
        },
      });
      if (!finished) patch(() => ({ status: "error", error: "The answer was interrupted. Please try again." }));
    } catch (error) {
      if (error?.name === "AbortError") {
        // Stopped by the user. The server saved what was written; reload to get real ids.
        try {
          const data = await copilotApi.conversation(conversationId);
          setMessages((data.messages || []).map(fromServer));
        } catch {
          patch((m) => ({ status: "done", failureCode: "STOPPED", content: m.content || "_Stopped._" }));
        }
      } else {
        patch(() => ({ status: "error", error: error?.message || "The assistant couldn't answer right now." }));
      }
    } finally {
      controllerRef.current = null;
      setIsStreaming(false);
      setStatusText("");
    }
  }, []);

  const send = useCallback(async ({ text, suggestion } = {}) => {
    const typed = String(text ?? input).trim();
    if ((!typed && !suggestion) || isStreaming) return;
    const max = profile?.maxInputChars || 2000;
    if (typed.length > max) { setNotice(`Messages can be up to ${max} characters.`); return; }
    setNotice("");

    let conversationId = activeId;
    if (!conversationId) {
      try {
        const created = await copilotApi.create();
        conversationId = created.id;
        setActiveId(created.id);
      } catch (error) {
        setNotice(error.message);
        return;
      }
    }
    const placeholderId = tempId();
    setInput("");
    setMessages((list) => [
      ...list,
      { id: tempId(), pendingUser: placeholderId, sender: "user", content: typed || suggestion.label, status: "done" },
      { id: placeholderId, sender: "assistant", content: "", blocks: [], tools: [], status: "streaming" },
    ]);
    await runTurn(conversationId, placeholderId, (id, options) =>
      sendCopilotMessage(id, { text: typed || null, suggestionId: suggestion?.id || null, route: routeRef.current }, options));
  }, [activeId, input, isStreaming, profile?.maxInputChars, runTurn]);

  const stop = useCallback(() => controllerRef.current?.abort(), []);

  const latestAnswerId = [...messages].reverse().find((m) => m.sender === "assistant")?.id;

  const regenerate = useCallback(async (message) => {
    if (isStreaming || !activeId || typeof message?.id !== "number" || message.id !== latestAnswerId) return;
    const placeholderId = tempId();
    setMessages((list) => [...list.filter((m) => m.id !== message.id), { id: placeholderId, sender: "assistant", content: "", blocks: [], tools: [], status: "streaming" }]);
    await runTurn(activeId, placeholderId, (id, options) => regenerateCopilotMessage(id, message.id, routeRef.current, options));
  }, [activeId, isStreaming, latestAnswerId, runTurn]);

  const rate = useCallback(async (message, value) => {
    if (typeof message?.id !== "number") return;
    const next = message.feedback === value ? 0 : value;
    setMessages((list) => list.map((m) => (m.id === message.id ? { ...m, feedback: next } : m)));
    try {
      await copilotApi.feedback(message.id, next);
    } catch (error) {
      setMessages((list) => list.map((m) => (m.id === message.id ? { ...m, feedback: message.feedback } : m)));
      setNotice(error.message);
    }
  }, []);

  return {
    profile, profileError, unsupported, conversations, activeId, messages, input, setInput,
    isStreaming, statusText, loadingConversation, notice, setNotice, latestAnswerId,
    send, stop, regenerate, rate, openConversation, newConversation, deleteConversation, refreshConversations,
  };
}

export default useKiniCopilot;
