import { Archive, Ban, CheckCircle2, Mail, RotateCcw, XCircle } from "lucide-react";
import { ORGANIZATION_STATUSES, superAdminOrganizationsApi } from "@shared/services/organizationLifecycleApi";

/** Shared by the organizations list and the organization details page. */
export const STATUS_TONE = {
  amber: "bg-amber-50 text-amber-700 ring-amber-200 dark:bg-amber-500/10 dark:text-amber-300 dark:ring-amber-500/30",
  emerald: "bg-emerald-50 text-emerald-700 ring-emerald-200 dark:bg-emerald-500/10 dark:text-emerald-300 dark:ring-emerald-500/30",
  rose: "bg-rose-50 text-rose-700 ring-rose-200 dark:bg-rose-500/10 dark:text-rose-300 dark:ring-rose-500/30",
  slate: "bg-slate-100 text-slate-600 ring-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:ring-slate-700",
};
export const statusMeta = (value) => ORGANIZATION_STATUSES.find((s) => s.value === value) ?? { value, label: value, tone: "slate" };

export const formatDate = (value) => {
  if (!value) return "—";
  const date = new Date(String(value).endsWith("Z") ? value : `${value}Z`);
  return Number.isNaN(date.getTime()) ? "—" : date.toLocaleDateString("en-IN", { day: "2-digit", month: "short", year: "numeric" });
};

/** What a Super Admin may do from each status (mirrors the backend's allowed transitions). */
export const ORGANIZATION_ACTIONS = {
  approve: { label: "Approve", icon: CheckCircle2, from: ["PendingApproval", "Rejected"], tone: "text-emerald-600" },
  reject: { label: "Reject", icon: XCircle, from: ["PendingApproval"], tone: "text-rose-600", needsReason: true, danger: true },
  suspend: { label: "Suspend", icon: Ban, from: ["Active"], tone: "text-rose-600", needsReason: true, danger: true },
  reactivate: { label: "Reactivate", icon: RotateCcw, from: ["Suspended", "Archived"], tone: "text-emerald-600" },
  archive: { label: "Archive", icon: Archive, from: ["Active", "Suspended", "Rejected"], tone: "text-slate-600", needsReason: true, danger: true },
  resend: { label: "Resend activation link", icon: Mail, from: ["Active"], tone: "text-blue-600", onlyIfNotActivated: true },
};

export const CONFIRM_TEXT = {
  approve: (o) => `Approve ${o.organizationName}? ${o.ownerActivated ? "They can sign in right away." : `An activation link will be emailed to ${o.email}.`}`,
  reject: (o) => `Reject the application from ${o.organizationName}? The reason is emailed to ${o.email}.`,
  suspend: (o) => `Suspend ${o.organizationName}? Everyone in this institute — admins, staff, mentors and students — loses access within a minute. No data is deleted.`,
  reactivate: (o) => o.status === "Archived"
    ? `Restore ${o.organizationName}? It becomes Active and everyone in this institute can sign in again.`
    : `Reactivate ${o.organizationName}? Everyone in this institute can sign in again.`,
  archive: (o) => `Archive ${o.organizationName}? Nobody in this institute can sign in, and it is hidden from the default list. All data is kept and it can be restored later.`,
  resend: (o) => `Send a new activation link to ${o.email}? Any earlier link stops working.`,
};

/** Runs one lifecycle action against the API. */
export const runOrganizationAction = (kind, id, reason) => ({
  approve: () => superAdminOrganizationsApi.approve(id),
  reject: () => superAdminOrganizationsApi.reject(id, reason),
  suspend: () => superAdminOrganizationsApi.suspend(id, reason),
  reactivate: () => superAdminOrganizationsApi.reactivate(id),
  archive: () => superAdminOrganizationsApi.archive(id, reason),
  resend: () => superAdminOrganizationsApi.resendActivation(id),
}[kind]());

export const ACTION_DONE = {
  approve: (n) => `${n} approved`, reject: (n) => `${n} rejected`, suspend: (n) => `${n} suspended`,
  reactivate: (n) => `${n} is active again`, archive: (n) => `${n} archived`, resend: () => "Activation link sent",
};
