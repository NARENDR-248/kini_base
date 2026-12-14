import { useEffect } from "react";
import apiClient from "@shared/services/apiClient";

const EVERY_MS = 60_000;

/**
 * Phase 7I: while a student uses the portal, ask the server about once a minute (and whenever the tab comes
 * back into view) whether this device's session is still the active one. If another device signed in, the
 * server answers 401 with X-Session-Status and apiClient signs this device out with the reason.
 */
export default function useStudentSessionHeartbeat(enabled) {
  useEffect(() => {
    if (!enabled) return undefined;
    let busy = false;
    const check = () => {
      if (busy || document.visibilityState !== "visible") return;
      busy = true;
      apiClient.get("/api/Auth/session").catch(() => {}).finally(() => { busy = false; });
    };
    const timer = window.setInterval(check, EVERY_MS);
    const onVisible = () => { if (document.visibilityState === "visible") check(); };
    document.addEventListener("visibilitychange", onVisible);
    return () => {
      window.clearInterval(timer);
      document.removeEventListener("visibilitychange", onVisible);
    };
  }, [enabled]);
}
