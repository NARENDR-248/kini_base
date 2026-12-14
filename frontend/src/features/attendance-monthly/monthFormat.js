/** HRMS Phase 1, Step 6: month helpers and labels for monthly attendance statements. */

const NAMES = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

export const currentMonth = () => {
  const d = new Date();
  return { year: d.getFullYear(), month: d.getMonth() + 1 };
};

export const monthLabel = ({ year, month }) => `${NAMES[month - 1] ?? month} ${year}`;

export const shiftMonth = ({ year, month }, delta) => {
  const d = new Date(year, month - 1 + delta, 1);
  return { year: d.getFullYear(), month: d.getMonth() + 1 };
};

export const sameMonth = (a, b) => a.year === b.year && a.month === b.month;

/** "2027-03" for an <input type="month">, and back. */
export const monthValue = ({ year, month }) => `${year}-${String(month).padStart(2, "0")}`;
export const parseMonthValue = (value) => {
  const [y, m] = String(value || "").split("-").map(Number);
  return y && m ? { year: y, month: m } : null;
};

/** Days are numbers like 10.5; show at most two decimals and no trailing zeros. */
export const days = (value) => (Number(value) || 0).toLocaleString("en-IN", { maximumFractionDigits: 2 });

export const hoursText = (minutes) => {
  const m = Number(minutes) || 0;
  if (!m) return "0 h";
  const h = Math.floor(m / 60);
  return m % 60 ? `${h} h ${m % 60} m` : `${h} h`;
};

export const MONTH_STATE = {
  Open: { label: "Month in progress", tone: "slate" },
  Closed: { label: "Provisional", tone: "amber" },
  Locked: { label: "Locked", tone: "green" },
};

export const DAY_ORIGIN = {
  Final: { label: "Saved", hint: "Saved by daily processing or month finalization." },
  Override: { label: "HR override", hint: "Set by HR with a reason." },
  Preview: { label: "Preview", hint: "Worked out now from punches and leave; not saved yet." },
  Live: { label: "Live", hint: "Today, before the day closes." },
  Upcoming: { label: "Upcoming", hint: "A future day. Never counted as absent." },
  NoRecord: { label: "Undecided", hint: "Employment data is missing (no joining date)." },
};

export const ROLE_FILTERS = [
  { value: "", label: "All staff" },
  { value: "HR", label: "HR" },
  { value: "Mentor", label: "Mentors" },
];

export const STATUS_FILTERS = [
  { value: "", label: "Any status" },
  { value: "Unresolved", label: "Unresolved employment data" },
  { value: "Provisional", label: "Provisional" },
  { value: "Locked", label: "Locked" },
  { value: "Incomplete", label: "Has incomplete days" },
  { value: "Absent", label: "Has absences" },
  { value: "Pending", label: "Has unsaved or pending days" },
];

export const ISSUE_LABEL = {
  NoJoiningDate: "No joining date",
  InactiveWithoutExitDate: "Inactive, no exit date",
};
