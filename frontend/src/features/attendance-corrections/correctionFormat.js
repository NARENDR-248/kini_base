import { punchTime } from "@shared/utils/punchTime";
import { statusLabel } from "@features/attendance-daily/dayStatus";

/** HRMS Phase 2: labels shared by the staff and reviewer correction screens. */
export const CORRECTION_TYPES = [
  { value: "MissedCheckIn", label: "Missed check-in", hint: "You were at work but no check-in was recorded." },
  { value: "MissedCheckOut", label: "Missed check-out", hint: "You checked in but the check-out is missing." },
  { value: "PunchTime", label: "Wrong punch time", hint: "A recorded time is wrong." },
  { value: "DayStatus", label: "Day status", hint: "The day's decided status is wrong (for example Absent instead of Present)." },
];

/** The statuses staff may ask for (the server checks the same list). */
export const REQUESTABLE_DAY_STATUSES = ["Present", "Late", "HalfDay", "Absent"];

export const typeLabel = (type) => CORRECTION_TYPES.find((t) => t.value === type)?.label ?? type;

export const STATUS_TONE = { Pending: "amber", Approved: "green", Rejected: "red", Withdrawn: "slate", Cancelled: "slate" };

/** "HH:mm" or a full date-time from the server, shown as a time. */
export const timeText = (value) => {
  if (!value) return "—";
  // The institute's local clock, read from the text (never shifted by the browser's time zone).
  return punchTime(/^\d{2}:\d{2}/.test(value) ? `T${value}` : value);
};

/** One line for a set of values: "In 09:20 AM · Out 06:30 PM · Present". */
export const valuesText = (v = {}) => {
  const parts = [];
  if (v.checkIn || v.checkOut) parts.push(`In ${timeText(v.checkIn)} · Out ${timeText(v.checkOut)}`);
  if (v.dayStatus) parts.push(statusLabel(v.dayStatus));
  return parts.length ? parts.join(" · ") : "No record";
};

export const SOURCE_LABEL = {
  Correction: "Approved correction",
  HrEdit: "HR edited the record",
  HrMark: "HR marked the day",
  DayOverride: "HR set the day's status",
  Recompute: "Decided again by the rules",
};

/** A change-log snapshot (JSON text) as display values. */
export const snapshotOf = (json) => {
  try {
    const s = JSON.parse(json || "{}");
    return { checkIn: s.checkIn, checkOut: s.checkOut, dayStatus: s.dayStatus };
  } catch {
    return {};
  }
};

export const localDateTime = (utc) => {
  if (!utc) return "";
  const d = new Date(/[zZ]|[+-]\d{2}:\d{2}$/.test(utc) ? utc : `${utc}Z`);
  return Number.isNaN(d.getTime()) ? "" : d.toLocaleString("en-IN", { day: "2-digit", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" });
};

export const ALLOWED_FILE_TYPES = ["application/pdf", "image/jpeg", "image/png"];
export const MAX_FILES = 3;
export const MAX_FILE_BYTES = 5 * 1024 * 1024;
