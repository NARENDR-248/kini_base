// Small helpers shared by the course planning panels.

export const PRIMARY = "#08788B";

/** Module colours for calendar blocks and syllabus chips, picked by module number so they stay stable. */
export const MODULE_COLORS = [
  { bg: "#E6F4F6", border: "#08788B", text: "#065F6E" },
  { bg: "#EEF2FF", border: "#6366F1", text: "#4338CA" },
  { bg: "#FEF3C7", border: "#D97706", text: "#92400E" },
  { bg: "#FCE7F3", border: "#DB2777", text: "#9D174D" },
  { bg: "#DCFCE7", border: "#16A34A", text: "#166534" },
  { bg: "#E0F2FE", border: "#0284C7", text: "#075985" },
  { bg: "#F3E8FF", border: "#9333EA", text: "#6B21A8" },
  { bg: "#FFE4E6", border: "#E11D48", text: "#9F1239" },
];
export const moduleColor = (number) => MODULE_COLORS[((Number(number) || 1) - 1) % MODULE_COLORS.length];

export const MODULE_STATUS = {
  NotStarted: { label: "Not started", cls: "bg-slate-100 text-slate-600" },
  Scheduled: { label: "Scheduled", cls: "bg-sky-50 text-sky-700" },
  InProgress: { label: "In progress", cls: "bg-amber-50 text-amber-700" },
  Completed: { label: "Completed", cls: "bg-emerald-50 text-emerald-700" },
};

/** Monday-first week, matching the availability panel. 0 = Sunday … 6 = Saturday (server convention). */
export const WEEK_DAYS = [
  { day: 1, short: "Mon", label: "Monday" },
  { day: 2, short: "Tue", label: "Tuesday" },
  { day: 3, short: "Wed", label: "Wednesday" },
  { day: 4, short: "Thu", label: "Thursday" },
  { day: 5, short: "Fri", label: "Friday" },
  { day: 6, short: "Sat", label: "Saturday" },
  { day: 0, short: "Sun", label: "Sunday" },
];

export const toMinutes = (hhmm) => {
  const [h, m] = String(hhmm || "0:0").split(":").map(Number);
  return (h || 0) * 60 + (m || 0);
};

export const fromMinutes = (minutes) => `${String(Math.floor(minutes / 60) % 24).padStart(2, "0")}:${String(minutes % 60).padStart(2, "0")}`;
export const plusMinutes = (time, minutes) => fromMinutes(Math.max(0, Math.min(toMinutes(time) + minutes, 23 * 60 + 59)));

export const formatTime = (hhmm) => {
  if (!hhmm) return "";
  const total = toMinutes(hhmm);
  const h = Math.floor(total / 60);
  const m = total % 60;
  const suffix = h >= 12 ? "PM" : "AM";
  const hour = h % 12 || 12;
  return `${hour}:${String(m).padStart(2, "0")} ${suffix}`;
};

export const formatHours = (minutes) => {
  if (minutes == null) return "—";
  if (minutes === 0) return "0 h";
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  if (!h) return `${m}m`;
  return m ? `${h}h ${m}m` : `${h} h`;
};

export const isoDate = (date) => {
  const d = new Date(date);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
};

/** Monday of the week containing `date`. */
export const startOfWeek = (date) => {
  const d = new Date(date);
  d.setHours(0, 0, 0, 0);
  const offset = (d.getDay() + 6) % 7;
  d.setDate(d.getDate() - offset);
  return d;
};

export const addDays = (date, n) => {
  const d = new Date(date);
  d.setDate(d.getDate() + n);
  return d;
};

let keySeed = 0;
export const newKey = () => `new-${Date.now()}-${keySeed++}`;

/**
 * Dates shown by a calendar view around `anchor`: one day, the Monday–Sunday week, or the month's full weeks
 * (at most 42 days, within the server's 62-day limit).
 */
export const calendarRange = (view, anchor) => {
  const a = new Date(anchor);
  a.setHours(0, 0, 0, 0);
  if (view === "day") return { from: a, to: a, days: [a] };
  if (view === "month") {
    const first = new Date(a.getFullYear(), a.getMonth(), 1);
    const last = new Date(a.getFullYear(), a.getMonth() + 1, 0);
    const from = startOfWeek(first);
    const to = addDays(startOfWeek(last), 6);
    const days = [];
    for (let d = from; d <= to; d = addDays(d, 1)) days.push(d);
    return { from, to, days };
  }
  const from = startOfWeek(a);
  return { from, to: addDays(from, 6), days: Array.from({ length: 7 }, (_, i) => addDays(from, i)) };
};

export const shiftAnchor = (view, anchor, direction) => {
  if (view === "day") return addDays(anchor, direction);
  if (view === "month") { const d = new Date(anchor); return new Date(d.getFullYear(), d.getMonth() + direction, 1); }
  return addDays(anchor, 7 * direction);
};
