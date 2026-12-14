import { useCallback, useEffect, useState } from "react";

// Labels and helpers shared by the mentor's teaching-hours tab and the institute's teaching page.

export const FLAG_TEXT = {
  LATE_START: "Started late",
  SHORT_CLASS: "Shorter than the minimum duration",
  MISSED_CHECKOUT: "Missed check-out",
  NO_ATTENDANCE: "No student attendance",
  DEVICE_CHANGED: "Ended on a different device",
};

export const VERIFICATION = {
  Verified: { text: "Verified", cls: "bg-emerald-50 text-emerald-700" },
  Pending: { text: "Pending verification", cls: "bg-slate-100 text-slate-700" },
  Flagged: { text: "Flagged for review", cls: "bg-amber-50 text-amber-800" },
  Rejected: { text: "Rejected", cls: "bg-rose-50 text-rose-700" },
};

export const REVIEW_STATUS = {
  Pending: { text: "Waiting for review", cls: "bg-amber-50 text-amber-800" },
  Approved: { text: "Approved", cls: "bg-emerald-50 text-emerald-700" },
  Rejected: { text: "Rejected", cls: "bg-rose-50 text-rose-700" },
  Withdrawn: { text: "Withdrawn", cls: "bg-slate-100 text-slate-600" },
};

export const OUTCOME = {
  Scheduled: { text: "Upcoming", cls: "bg-sky-50 text-sky-700" },
  InProgress: { text: "In progress", cls: "bg-amber-50 text-amber-800" },
  Completed: { text: "Completed", cls: "bg-emerald-50 text-emerald-700" },
  PartiallyCompleted: { text: "Partly completed", cls: "bg-teal-50 text-teal-700" },
  Missed: { text: "Missed", cls: "bg-rose-50 text-rose-700" },
  Cancelled: { text: "Cancelled", cls: "bg-slate-100 text-slate-600" },
};

export const ACTIVITIES = {
  AssessmentEvaluation: "Assessment evaluation",
  DoubtClarification: "Doubt clarification",
  ContentPreparation: "Content preparation",
  Other: "Other academic work",
};

export const localTime = (utc) => (utc ? new Date(utc).toLocaleTimeString([], { hour: "numeric", minute: "2-digit" }) : "—");

/** "HH:mm" on this device's clock, for time inputs. */
export const timeInput = (utc) => {
  if (!utc) return "";
  const d = new Date(utc);
  return `${String(d.getHours()).padStart(2, "0")}:${String(d.getMinutes()).padStart(2, "0")}`;
};

export const dayLabel = (iso) => new Date(`${iso}T00:00:00`).toLocaleDateString(undefined, { weekday: "short", day: "numeric", month: "short" });

/**
 * Loads `run(request)` whenever the request changes (or reload() is called). The previous data stays available
 * while the next answer loads, so filters don't make the page jump. Pass null to load nothing.
 */
export function useLoad(request, run) {
  const [nonce, setNonce] = useState(0);
  const body = request ? JSON.stringify(request) : null;
  const key = body ? `${nonce}|${body}` : null;
  const [state, setState] = useState({ key: null, data: null, error: null });
  useEffect(() => {
    if (!key) return undefined;
    let active = true;
    run(JSON.parse(body)).then(
      (data) => active && setState({ key, data, error: null }),
      (error) => active && setState({ key, data: null, error }),
    );
    return () => { active = false; };
  }, [key, body, run]);
  const reload = useCallback(() => setNonce((n) => n + 1), []);
  return { data: state.data, error: state.key === key ? state.error : null, loading: Boolean(key) && state.key !== key, reload };
}
