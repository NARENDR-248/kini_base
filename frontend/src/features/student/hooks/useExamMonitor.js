import { useEffect, useRef } from "react";
import assessmentService from "@/services/assessmentService";
import { getStoredAuthToken } from "@shared/services/apiClient";

const FLUSH_MS = 5000;

/**
 * Phase 7J: records what happens on the exam page (tab hidden, window left, fullscreen exit, copy/cut/paste,
 * right-click, reload, leaving the page) and sends it in small batches for mentor review. Copy, cut, paste and
 * right-click are also blocked inside the exam. Nothing here decides anything about the student; the server
 * only flags an attempt for a human to look at (or submits it if the exam is configured to).
 */
export default function useExamMonitor(attemptId, active, { onAutoSubmitted, finishedRef } = {}) {
  const queue = useRef([]);
  const sending = useRef(false);
  const autoSubmitted = useRef(onAutoSubmitted);
  useEffect(() => { autoSubmitted.current = onAutoSubmitted; }, [onAutoSubmitted]);

  useEffect(() => {
    if (!attemptId || !active) return undefined;

    const push = (type, detail) => {
      const last = queue.current[queue.current.length - 1];
      if (last && last.type === type && !detail) last.count += 1;
      else queue.current.push({ type, count: 1, clientTime: new Date().toISOString(), detail });
    };

    const flush = async () => {
      if (sending.current || queue.current.length === 0) return;
      sending.current = true;
      const batch = queue.current.splice(0, 50);
      try {
        const result = await assessmentService.recordExamEvents(attemptId, batch);
        if (result?.autoSubmitted) autoSubmitted.current?.();
      } catch {
        // Keep the events for the next try unless the attempt is closed (409/404).
      } finally {
        sending.current = false;
      }
    };

    // Leaving the page: send what's left even though the page is going away.
    const flushOnExit = () => {
      if (queue.current.length === 0) return;
      const token = getStoredAuthToken();
      const base = import.meta.env.VITE_API_BASE_URL || "";
      fetch(`${base}/api/StudentAssessment/${encodeURIComponent(attemptId)}/events`, {
        method: "POST",
        keepalive: true,
        headers: { "Content-Type": "application/json", ...(token ? { Authorization: `Bearer ${token}` } : {}) },
        body: JSON.stringify({ events: queue.current.splice(0, 50) }),
      }).catch(() => {});
    };

    // A reload of this exam in the same tab (the page was already open once).
    const loadedKey = `exam-open-${attemptId}`;
    if (sessionStorage.getItem(loadedKey)) push("Reload");
    sessionStorage.setItem(loadedKey, "1");

    const onVisibility = () => { if (document.visibilityState === "hidden") push("TabHidden"); };
    const onBlur = () => { if (document.visibilityState === "visible") push("WindowBlur"); };
    const onFullscreen = () => push(document.fullscreenElement ? "FullscreenEnter" : "FullscreenExit");
    const block = (type) => (e) => { e.preventDefault(); push(type); };
    const onCopy = block("Copy"), onCut = block("Cut"), onPaste = block("Paste"), onMenu = block("ContextMenu");
    const onPageHide = () => flushOnExit();   // a refresh is recorded as "Reload" when the page opens again

    document.addEventListener("visibilitychange", onVisibility);
    window.addEventListener("blur", onBlur);
    document.addEventListener("fullscreenchange", onFullscreen);
    document.addEventListener("copy", onCopy);
    document.addEventListener("cut", onCut);
    document.addEventListener("paste", onPaste);
    document.addEventListener("contextmenu", onMenu);
    window.addEventListener("pagehide", onPageHide);
    const timer = window.setInterval(flush, FLUSH_MS);

    return () => {
      document.removeEventListener("visibilitychange", onVisibility);
      window.removeEventListener("blur", onBlur);
      document.removeEventListener("fullscreenchange", onFullscreen);
      document.removeEventListener("copy", onCopy);
      document.removeEventListener("cut", onCut);
      document.removeEventListener("paste", onPaste);
      document.removeEventListener("contextmenu", onMenu);
      window.removeEventListener("pagehide", onPageHide);
      window.clearInterval(timer);
      // Left the exam inside the app without finishing (another page of the portal).
      // finishedRef is a plain value ref (not a DOM node): its value at cleanup time is exactly what we want.
      // eslint-disable-next-line react-hooks/exhaustive-deps
      if (finishedRef && !finishedRef.current) push("NavigateAway");
      flushOnExit();
    };
  }, [attemptId, active, finishedRef]);
}

/** Forget the "already open" marker once the attempt is finished (so a new attempt doesn't count as a reload). */
export const clearExamReloadMarker = (attemptId) => {
  try { sessionStorage.removeItem(`exam-open-${attemptId}`); } catch { /* ignore */ }
};
