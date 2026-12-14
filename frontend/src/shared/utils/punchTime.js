/**
 * HRMS Phase 1: a punch time as the server sends it, the institute's local clock without a zone
 * ("2026-12-13T03:33:36.92"), shown as "03:33 AM". Read from the text, so the browser's own time zone never shifts it.
 */
export const punchTime = (value) => {
  const m = /T(\d{2}):(\d{2})/.exec(String(value || ""));
  if (!m) return "--:--";
  const h = Number(m[1]);
  return `${String(h % 12 || 12).padStart(2, "0")}:${m[2]} ${h < 12 ? "AM" : "PM"}`;
};
