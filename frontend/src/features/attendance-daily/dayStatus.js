/** HRMS Phase 1, Step 5: labels and colours for the daily statuses the server stores (AttendanceRuleEngine). */

export const DAY_STATUS = {
  Present: { label: "Present", tone: "green" },
  Late: { label: "Late", tone: "amber" },
  HalfDay: { label: "Half day", tone: "amber" },
  Absent: { label: "Absent", tone: "red" },
  Incomplete: { label: "Incomplete", tone: "red" },
  Leave: { label: "On leave", tone: "blue" },
  WeeklyOff: { label: "Week off", tone: "slate" },
  Holiday: { label: "Holiday", tone: "slate" },
  NotEmployed: { label: "Not employed", tone: "slate" },
  Pending: { label: "Not checked in yet", tone: "slate" },
  NoRecord: { label: "No record", tone: "slate" },
  NoClass: { label: "No class", tone: "slate" },
};

/** The order of the count cards on the board. */
export const BOARD_STATUSES = ["Present", "Late", "HalfDay", "Absent", "Incomplete", "Leave", "WeeklyOff", "Holiday", "Pending", "NoRecord"];

export const OVERRIDE_STATUSES = ["Present", "Late", "HalfDay", "Absent", "Leave"];

export const statusLabel = (status) => DAY_STATUS[status]?.label ?? status ?? "—";
export const statusTone = (status) => DAY_STATUS[status]?.tone ?? "slate";

export const ORIGIN = {
  Live: { label: "Live", hint: "Today, before the day closes. Not saved yet." },
  Preview: { label: "Not processed", hint: "Worked out now from the punches; not saved." },
  Final: { label: "Final", hint: "Saved by daily processing." },
  Override: { label: "HR override", hint: "Set by HR with a reason." },
};

export const workedText = (minutes) => {
  if (!minutes) return "—";
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  return h ? `${h}h ${String(m).padStart(2, "0")}m` : `${m}m`;
};

/** yyyy-MM-dd, shifted by a number of days, in local time. */
export const shiftDate = (iso, days) => {
  const [y, m, d] = iso.split("-").map(Number);
  const date = new Date(y, m - 1, d + days);
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
};
