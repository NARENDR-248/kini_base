import { formatDateTime, money } from "./billingFormat";

/** Labels and tones for Phase 6 screens (used with StatusPill from BillingUi). */

export const TICKET_STATUS = {
  Open: { label: "Open", tone: "info" },
  Assigned: { label: "Assigned", tone: "info" },
  InProgress: { label: "In progress", tone: "warning" },
  WaitingForOrganization: { label: "Waiting for organization", tone: "neutral" },
  Resolved: { label: "Resolved", tone: "good" },
  Closed: { label: "Closed", tone: "neutral" },
  Reopened: { label: "Reopened", tone: "critical" },
};

export const TICKET_PRIORITY = {
  Low: { label: "Low", tone: "neutral" },
  Medium: { label: "Medium", tone: "info" },
  High: { label: "High", tone: "warning" },
  Critical: { label: "Critical", tone: "critical" },
};

export const SLA_STATUS = {
  OnTrack: { label: "On track", tone: "good" },
  Pending: { label: "Pending", tone: "info" },
  AtRisk: { label: "At risk", tone: "warning" },
  Overdue: { label: "Overdue", tone: "critical" },
  Paused: { label: "Paused", tone: "neutral" },
  Met: { label: "Met", tone: "good" },
  Breached: { label: "Breached", tone: "critical" },
  Closed: { label: "Closed", tone: "neutral" },
};

export const ANNOUNCEMENT_STATUS = {
  Draft: { label: "Draft", tone: "neutral" },
  Scheduled: { label: "Scheduled", tone: "info" },
  Published: { label: "Published", tone: "good" },
  Expired: { label: "Expired", tone: "warning" },
  Unpublished: { label: "Unpublished", tone: "neutral" },
  Archived: { label: "Archived", tone: "neutral" },
};

export const ANNOUNCEMENT_TYPE_LABEL = {
  GeneralInformation: "General information",
  Maintenance: "Maintenance",
  PlatformUpdate: "Platform update",
  NewFeature: "New feature",
  SecurityNotice: "Security notice",
  SubscriptionReminder: "Subscription reminder",
  PaymentReminder: "Payment reminder",
  ImportantNotice: "Important notice",
};

export const AUDIENCE_LABEL = {
  OrganizationAdmins: "Organization admins",
  Mentors: "Mentors",
  Employees: "Employees",
  HR: "HR users",
  Students: "Students",
  PlatformStaff: "Platform staff",
};

export const MODULES = ["Login", "Students", "Mentors", "Courses", "Batches", "Live classes", "Attendance", "Assessments",
  "Student payments", "Subscription and billing", "Invoices", "HR", "Reports", "Settings", "Other"];

/** "1 h 25 min", "3 d 4 h", or "—". */
export const duration = (minutes) => {
  if (minutes === null || minutes === undefined || Number.isNaN(Number(minutes))) return "—";
  const m = Math.round(Number(minutes));
  if (m < 60) return `${m} min`;
  if (m < 1440) return `${Math.floor(m / 60)} h${m % 60 ? ` ${m % 60} min` : ""}`;
  return `${Math.floor(m / 1440)} d${Math.floor((m % 1440) / 60) ? ` ${Math.floor((m % 1440) / 60)} h` : ""}`;
};

export const bytes = (n) => (n >= 1024 * 1024 ? `${(n / 1024 / 1024).toFixed(1)} MB` : `${Math.max(1, Math.round(n / 1024))} KB`);

export const ALLOWED_UPLOAD = ".pdf,.png,.jpg,.jpeg";

/** Client-side check mirroring the server (the server re-checks the content). */
export const uploadError = (file, maxMb) => {
  if (!/\.(pdf|png|jpe?g)$/i.test(file.name)) return `${file.name}: only PDF, PNG, JPG or JPEG files are allowed.`;
  if (file.size > maxMb * 1024 * 1024) return `${file.name}: must be ${maxMb} MB or smaller.`;
  return "";
};

/** Formats a report value by the server-declared format. */
export function formatValue(value, format) {
  if (value === null || value === undefined || value === "") return "—";
  switch (format) {
    case "currency": return money(Number(value));
    case "percent": return `${Number(value).toLocaleString("en-IN", { maximumFractionDigits: 1 })}%`;
    case "minutes": return duration(value);
    case "date": return formatDateTime(value);
    case "number": return Number(value).toLocaleString("en-IN");
    default: return String(value);
  }
}

