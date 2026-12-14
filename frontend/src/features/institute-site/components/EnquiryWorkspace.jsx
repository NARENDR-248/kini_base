import { useEffect, useState } from "react";
import toast from "react-hot-toast";
import {
  AlarmClock, CalendarClock, CalendarPlus, Check, CheckCircle2, ChevronDown, Circle, Clock3, Copy, GraduationCap, History, Inbox, Link2, Link2Off, Loader2, Mail, Phone, Search, UserRound, X,
} from "lucide-react";
import PageHeader from "@shared/components/PageHeader";
import EnquiryAnalytics from "./EnquiryAnalytics";
import { Card, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { lifecycleError } from "@shared/services/organizationLifecycleApi";

const PAGE_SIZE = 20;
const STATUSES = [
  { value: "New", label: "New", Icon: Circle, pill: "bg-blue-50 text-blue-700 ring-blue-200 dark:bg-blue-500/10 dark:text-blue-300 dark:ring-blue-500/30" },
  { value: "InProgress", label: "In progress", Icon: Clock3, pill: "bg-amber-50 text-amber-800 ring-amber-200 dark:bg-amber-500/10 dark:text-amber-300 dark:ring-amber-500/30" },
  { value: "Resolved", label: "Resolved", Icon: CheckCircle2, pill: "bg-emerald-50 text-emerald-700 ring-emerald-200 dark:bg-emerald-500/10 dark:text-emerald-300 dark:ring-emerald-500/30" },
];
const statusOf = (v) => STATUSES.find((x) => x.value === v) ?? STATUSES[0];
const utc = (iso) => (iso ? new Date(/Z|[+-]\d\d:\d\d$/.test(iso) ? iso : `${iso}Z`) : null);
const when = (iso) => utc(iso)?.toLocaleString("en-IN", { day: "numeric", month: "short", year: "numeric", hour: "numeric", minute: "2-digit" }) ?? "";
const errorOf = (e, fallback) => lifecycleError(e, fallback).message;
const ACTIVITY = {
  StatusChanged: (a) => `Status: ${a.fromValue ?? "—"} → ${a.toValue}`,
  Assigned: (a) => (a.fromValue ? `Reassigned from ${a.fromValue} to ${a.toValue}` : `Assigned to ${a.toValue}`),
  Unassigned: (a) => `Unassigned from ${a.fromValue ?? "staff"}`,
  FollowUpScheduled: (a) => `Follow-up scheduled for ${when(a.toValue)}`,
  FollowUpDone: (a) => `Follow-up done (${when(a.toValue)})`,
  FollowUpCancelled: (a) => `Follow-up cancelled (${when(a.toValue)})`,
  AdmissionStarted: (a) => `Admission started for ${a.toValue}`,
  ApplicationLinked: (a) => `Application ${a.toValue} linked`,
  ApplicationUnlinked: (a) => `Application ${a.fromValue ?? ""} unlinked`,
  Converted: (a) => `Converted: application ${a.toValue} approved`,
};
const APPLICATION_STATUS = {
  PendingPayment: { label: "Waiting for payment proof", tone: "bg-amber-50 text-amber-800 ring-amber-200" },
  PendingApproval: { label: "Payment verified, waiting for approval", tone: "bg-blue-50 text-blue-700 ring-blue-200" },
  Approved: { label: "Approved: student account created", tone: "bg-emerald-50 text-emerald-700 ring-emerald-200" },
  Rejected: { label: "Application rejected", tone: "bg-rose-50 text-rose-700 ring-rose-200" },
  Cancelled: { label: "Application cancelled", tone: "bg-slate-100 text-slate-600 ring-slate-200" },
};
const enrollmentLink = (courseId) => `${window.location.origin}/enrollment?courseId=${encodeURIComponent(courseId)}`;

function ConversionChip({ e }) {
  if (e.convertedAt) return <span className="inline-flex items-center gap-1 rounded-full bg-emerald-50 px-2.5 py-0.5 text-xs font-bold text-emerald-700 ring-1 ring-emerald-200"><GraduationCap className="h-3 w-3" aria-hidden="true" />Converted</span>;
  if (e.admission) return <span className="inline-flex items-center gap-1 rounded-full bg-blue-50 px-2.5 py-0.5 text-xs font-bold text-blue-700 ring-1 ring-blue-200"><GraduationCap className="h-3 w-3" aria-hidden="true" />Applied · {(APPLICATION_STATUS[e.admission.status] ?? { label: e.admission.status }).label}</span>;
  if (e.conversionStartedAt) return <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-bold text-slate-700 ring-1 ring-slate-200"><GraduationCap className="h-3 w-3" aria-hidden="true" />Admission started</span>;
  return null;
}

/** Phase 7G: start the admission (share the normal enrollment link), follow the application, link one by hand. */
function AdmissionSection({ id, e, api, canEdit, busy, act }) {
  const [courses, setCourses] = useState(null);
  const [courseId, setCourseId] = useState("");
  const [search, setSearch] = useState("");
  const [results, setResults] = useState(null);
  const [linking, setLinking] = useState(false);

  useEffect(() => {
    if (!canEdit || e.convertedAt || !api.admissionCourses) return undefined;
    let alive = true;
    api.admissionCourses().then((list) => alive && setCourses(list || []), () => alive && setCourses([]));
    return () => { alive = false; };
  }, [api, canEdit, e.convertedAt]);

  const findApplications = async (term) => {
    try { setResults(await api.linkableApplications(id, term)); } catch (err) { toast.error(errorOf(err, "Applications could not be loaded.")); }
  };
  const link = e.conversionCourseId ? enrollmentLink(e.conversionCourseId) : null;
  const mail = link && `mailto:${e.email}?subject=${encodeURIComponent(`Your enrollment link: ${e.conversionCourseName ?? "course"}`)}&body=${encodeURIComponent(`Hi ${e.name},\n\nThank you for your interest. You can apply for ${e.conversionCourseName ?? "the course"} here (no account needed):\n${link}\n\nAfter you submit your payment details we will verify them and confirm your admission.`)}`;

  return (
    <section aria-label="Admission" className={`rounded-2xl border p-4 ${e.convertedAt ? "border-emerald-200 bg-emerald-50/60 dark:border-emerald-500/30 dark:bg-emerald-500/10" : "border-slate-200 dark:border-slate-700"}`}>
      <p className="flex items-center gap-2 text-sm font-bold"><GraduationCap className="h-4 w-4 text-slate-500" /> Admission</p>
      {e.convertedAt ? (
        <p className="mt-2 text-sm text-emerald-800 dark:text-emerald-200">Converted on {when(e.convertedAt)}: application <strong>{e.admission?.enrollmentNumber}</strong>{e.admission?.courseName ? ` for ${e.admission.courseName}` : ""} was approved and the student account exists.</p>
      ) : e.admission ? (
        <div className="mt-2 space-y-2 text-sm">
          <p>Application <strong>{e.admission.enrollmentNumber}</strong>{e.admission.courseName ? ` · ${e.admission.courseName}` : ""} · applied {when(e.admission.appliedAt)}</p>
          <span className={`inline-flex rounded-full px-2.5 py-0.5 text-xs font-bold ring-1 ${(APPLICATION_STATUS[e.admission.status] ?? APPLICATION_STATUS.Cancelled).tone}`}>{(APPLICATION_STATUS[e.admission.status] ?? { label: e.admission.status }).label}</span>
          <p className="text-xs text-slate-500">Payment verification and approval happen in Enrollments as usual. This enquiry is marked converted when the application is approved.</p>
        </div>
      ) : (
        <p className="mt-2 text-sm text-slate-500">{e.conversionStartedAt ? `Enrollment link for ${e.conversionCourseName ?? "the course"} shared ${when(e.conversionStartedAt)}. Waiting for the application; it links automatically when the enquirer applies with ${e.email}.` : "Share the enrollment link for a course. When the enquirer applies with this email, the application links here automatically."}</p>
      )}

      {canEdit && !e.convertedAt && !e.admission && (
        <div className="mt-3 space-y-3">
          <div className="flex flex-wrap items-center gap-2">
            <select value={courseId || e.conversionCourseId || ""} onChange={(ev) => setCourseId(ev.target.value)} aria-label="Course for the admission"
              className="min-w-[220px] flex-1 rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950">
              <option value="">{courses === null ? "Loading courses…" : courses.length ? "Choose a course" : "No published courses"}</option>
              {(courses || []).map((c) => <option key={c.courseId} value={c.courseId}>{c.title}</option>)}
            </select>
            <button type="button" disabled={Boolean(busy) || !(courseId || e.conversionCourseId) || String(courseId || e.conversionCourseId) === String(e.conversionCourseId ?? "")}
              onClick={() => act("admission", () => api.startAdmission(id, Number(courseId)), "Admission started. Share the link with the enquirer.")} className={primary}>
              <GraduationCap className="h-4 w-4" /> {e.conversionStartedAt ? "Change course" : "Start admission"}
            </button>
          </div>
          {link && (
            <div className="flex flex-wrap items-center gap-2 rounded-xl bg-slate-50 px-3 py-2 dark:bg-slate-800/60">
              <code className="min-w-0 flex-1 truncate text-xs">{link}</code>
              <button type="button" onClick={() => navigator.clipboard?.writeText(link).then(() => toast.success("Link copied"), () => toast.error("Copy failed"))} className={btn}><Copy className="h-4 w-4" /> Copy</button>
              <a href={mail} className={btn}><Mail className="h-4 w-4" /> Email the link</a>
            </div>
          )}
          <div>
            {!linking ? (
              <button type="button" onClick={() => { setLinking(true); findApplications(""); }} className="inline-flex items-center gap-1.5 text-sm font-bold text-blue-600"><Link2 className="h-4 w-4" /> Applied with a different email? Link the application</button>
            ) : (
              <div className="space-y-2">
                <form className="flex gap-2" onSubmit={(ev) => { ev.preventDefault(); findApplications(search.trim()); }}>
                  <input value={search} onChange={(ev) => setSearch(ev.target.value)} placeholder="Name, email, phone or enrollment number" aria-label="Search applications"
                    className="min-w-0 flex-1 rounded-xl border border-slate-300 px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950" />
                  <button type="submit" className={btn}><Search className="h-4 w-4" /> Find</button>
                </form>
                {results && (results.length === 0 ? <p className="text-xs text-slate-500">No matching applications that aren't already linked.</p> : (
                  <ul className="divide-y divide-slate-100 rounded-xl border border-slate-200 dark:divide-slate-800 dark:border-slate-700">
                    {results.map((r) => (
                      <li key={r.courseEnrollmentId} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 text-sm">
                        <span><strong>{r.fullName}</strong> · {r.email}{r.sameEmail && <span className="ml-1 text-xs font-bold text-emerald-700">same email</span>}<span className="block text-xs text-slate-500">{r.enrollmentNumber} · {r.courseName} · {(APPLICATION_STATUS[r.status] ?? { label: r.status }).label} · {when(r.appliedAt)}</span></span>
                        <button type="button" disabled={Boolean(busy)} onClick={() => act("link", () => api.linkApplication(id, r.courseEnrollmentId), "Application linked")} className={btn}><Link2 className="h-4 w-4" /> Link</button>
                      </li>
                    ))}
                  </ul>
                ))}
              </div>
            )}
          </div>
        </div>
      )}
      {canEdit && e.admission && (
        <button type="button" disabled={Boolean(busy)} onClick={() => act("unlink", () => api.linkApplication(id, null), "Application unlinked")} className={`${btn} mt-3`}><Link2Off className="h-4 w-4" /> Unlink this application</button>
      )}
    </section>
  );
}
const btn = "inline-flex items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-bold text-slate-700 hover:bg-slate-50 disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200";
const primary = "inline-flex items-center gap-1.5 rounded-xl bg-[#0B1F4D] px-3 py-2 text-sm font-bold text-white disabled:opacity-50";

function StatusPill({ value }) {
  const st = statusOf(value);
  return <span className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-bold ring-1 ${st.pill}`}><st.Icon className="h-3 w-3" aria-hidden="true" />{st.label}</span>;
}

function FollowUpChip({ e }) {
  if (!e.nextFollowUpAt) return null;
  return e.followUpOverdue
    ? <span className="inline-flex items-center gap-1 rounded-full bg-rose-50 px-2.5 py-0.5 text-xs font-bold text-rose-700 ring-1 ring-rose-200 dark:bg-rose-500/10 dark:text-rose-300"><AlarmClock className="h-3 w-3" aria-hidden="true" />Overdue · {when(e.nextFollowUpAt)}</span>
    : <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-bold text-slate-700 ring-1 ring-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:ring-slate-700"><CalendarClock className="h-3 w-3" aria-hidden="true" />Follow-up · {when(e.nextFollowUpAt)}</span>;
}

/** The opened enquiry: message, reply, status, assignee, follow-ups and history. */
function EnquiryDetail({ id, api, canAssign, canEdit, assignees, onChanged }) {
  const [detail, setDetail] = useState(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState("");
  const [form, setForm] = useState({ dueAt: "", note: "" });
  const [formErrors, setFormErrors] = useState({});

  useEffect(() => {
    let alive = true;
    api.detail(id).then((d) => alive && setDetail(d), (e) => alive && setError(errorOf(e, "This enquiry could not be loaded.")));
    return () => { alive = false; };
  }, [api, id]);

  const act = async (key, call, success) => {
    setBusy(key);
    try {
      const d = await call();
      setDetail(d);
      if (success) toast.success(success);
      onChanged();
      return true;
    } catch (e) {
      const fields = e?.response?.data?.errors;
      if (fields) setFormErrors(fields);
      toast.error(errorOf(e, "The change could not be saved."));
      return false;
    } finally {
      setBusy("");
    }
  };

  if (error) return <p className="px-5 py-4 text-sm text-rose-600">{error}</p>;
  if (!detail) return <div className="grid place-items-center px-5 py-6"><Loader2 className="h-5 w-5 animate-spin text-slate-400" /></div>;
  const e = detail.enquiry;
  const pending = detail.followUps.filter((f) => f.status === "Pending");
  const closed = detail.followUps.filter((f) => f.status !== "Pending");

  const addFollowUp = async (ev) => {
    ev.preventDefault();
    setFormErrors({});
    if (!form.dueAt) { setFormErrors({ dueAt: "Choose a date and time." }); return; }
    const ok = await act("follow", () => api.addFollowUp(id, { dueAt: new Date(form.dueAt).toISOString(), note: form.note.trim() }), "Follow-up scheduled");
    if (ok) setForm({ dueAt: "", note: "" });
  };

  return (
    <div className="grid gap-5 border-t border-slate-100 px-5 py-4 dark:border-slate-800 lg:grid-cols-[1.2fr_1fr]">
      <div className="space-y-4">
        <p className="whitespace-pre-line text-sm leading-relaxed text-slate-700 dark:text-slate-200">{e.message}</p>
        <div className="flex flex-wrap gap-2">
          <a href={`mailto:${e.email}?subject=${encodeURIComponent(`Re: ${e.subject}`)}`} className={primary}><Mail className="h-4 w-4" /> Reply by email</a>
          {e.phone && <a href={`tel:${e.phone.replace(/[^\d+]/g, "")}`} className={btn}><Phone className="h-4 w-4" /> Call {e.phone}</a>}
        </div>

        <div className="flex flex-wrap items-center gap-2 border-t border-slate-100 pt-4 dark:border-slate-800">
          <span className="w-24 text-sm font-bold">Status</span>
          <div role="radiogroup" aria-label="Enquiry status" className="inline-flex flex-wrap rounded-xl border border-slate-200 p-1 dark:border-slate-700">
            {STATUSES.map((st) => {
              const on = e.status === st.value;
              return (
                <button key={st.value} type="button" role="radio" aria-checked={on} disabled={!canEdit || Boolean(busy)}
                  onClick={() => !on && act("status", () => api.setStatus(id, st.value), `Marked as ${st.label.toLowerCase()}`)}
                  className={`inline-flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-sm font-bold transition disabled:cursor-not-allowed ${on ? "bg-[#0B1F4D] text-white" : "text-slate-600 hover:bg-slate-50 disabled:opacity-60 dark:text-slate-300 dark:hover:bg-slate-800"}`}>
                  <st.Icon className="h-3.5 w-3.5" aria-hidden="true" />{st.label}
                </button>
              );
            })}
          </div>
          {busy === "status" && <Loader2 className="h-4 w-4 animate-spin text-slate-400" />}
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <span className="w-24 text-sm font-bold">Assigned to</span>
          {canAssign ? (
            <select value={e.assignedEmployeeId ?? ""} disabled={Boolean(busy)} aria-label="Assign to staff member"
              onChange={(ev) => act("assign", () => api.assign(id, ev.target.value ? Number(ev.target.value) : null), ev.target.value ? "Assigned" : "Unassigned")}
              className="min-w-[220px] rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950">
              <option value="">Unassigned (institute admin)</option>
              {assignees.map((a) => <option key={a.employeeId} value={a.employeeId}>{a.name}{a.role ? ` · ${a.role}` : ""}</option>)}
            </select>
          ) : <span className="text-sm">{e.assignedToName ?? "You"}</span>}
          {e.assignedAt && <span className="text-xs text-slate-500">since {when(e.assignedAt)}</span>}
          {busy === "assign" && <Loader2 className="h-4 w-4 animate-spin text-slate-400" />}
          {canAssign && assignees.length === 0 && <span className="text-xs text-slate-500">No staff with a login yet: add employees to assign enquiries.</span>}
        </div>

        <section aria-label="Follow-ups" className="rounded-2xl border border-slate-200 p-4 dark:border-slate-700">
          <p className="flex items-center gap-2 text-sm font-bold"><CalendarClock className="h-4 w-4 text-slate-500" /> Follow-ups</p>
          {pending.length === 0 && closed.length === 0 && <p className="mt-2 text-sm text-slate-500">No follow-ups yet.</p>}
          <ul className="mt-2 space-y-2">
            {pending.map((f) => (
              <li key={f.id} className={`rounded-xl border px-3 py-2.5 text-sm ${f.overdue ? "border-rose-200 bg-rose-50/60 dark:border-rose-500/30 dark:bg-rose-500/10" : "border-slate-200 dark:border-slate-700"}`}>
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <span>
                    <span className={`block font-bold ${f.overdue ? "text-rose-700 dark:text-rose-300" : ""}`}>{f.overdue ? "Overdue · " : ""}{when(f.dueAt)}</span>
                    <span className="block text-slate-600 dark:text-slate-300">{f.note}</span>
                    <span className="block text-xs text-slate-500">by {f.createdByName}</span>
                  </span>
                  {canEdit && (
                    <span className="flex gap-1.5">
                      <button type="button" disabled={Boolean(busy)} onClick={() => act(`done-${f.id}`, () => api.closeFollowUp(id, f.id, { action: "done" }), "Follow-up done")} className={btn}><Check className="h-4 w-4" /> Done</button>
                      <button type="button" disabled={Boolean(busy)} onClick={() => act(`cancel-${f.id}`, () => api.closeFollowUp(id, f.id, { action: "cancel" }), "Follow-up cancelled")} className={btn} aria-label="Cancel follow-up"><X className="h-4 w-4" /></button>
                    </span>
                  )}
                </div>
              </li>
            ))}
            {closed.map((f) => (
              <li key={f.id} className="rounded-xl bg-slate-50 px-3 py-2 text-sm text-slate-500 dark:bg-slate-800/50">
                <span className="font-semibold">{f.status === "Done" ? "Done" : "Cancelled"}</span> · {when(f.dueAt)} · {f.outcome || f.note}
                {f.closedByName && <span className="text-xs"> ({f.closedByName}, {when(f.closedAt)})</span>}
              </li>
            ))}
          </ul>
          {canEdit && (
            <form onSubmit={addFollowUp} className="mt-3 grid gap-2 sm:grid-cols-[auto_1fr_auto] sm:items-start">
              <label className="text-xs font-bold text-slate-600 dark:text-slate-300">Date and time
                <input type="datetime-local" value={form.dueAt} onChange={(ev) => setForm((f) => ({ ...f, dueAt: ev.target.value }))}
                  className="mt-1 block w-full rounded-xl border border-slate-300 px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950" />
                {formErrors.dueAt && <span className="mt-1 block font-medium text-rose-600">{formErrors.dueAt}</span>}
              </label>
              <label className="text-xs font-bold text-slate-600 dark:text-slate-300">What to follow up on
                <input value={form.note} maxLength={1000} onChange={(ev) => setForm((f) => ({ ...f, note: ev.target.value }))} placeholder="e.g. Call to share batch timings"
                  className="mt-1 block w-full rounded-xl border border-slate-300 px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950" />
                {formErrors.note && <span className="mt-1 block font-medium text-rose-600">{formErrors.note}</span>}
              </label>
              <button type="submit" disabled={Boolean(busy)} className={`${primary} sm:mt-5`}><CalendarPlus className="h-4 w-4" /> {busy === "follow" ? "Saving…" : "Schedule"}</button>
            </form>
          )}
        </section>

        <AdmissionSection id={id} e={e} api={api} canEdit={canEdit} busy={busy} act={act} />
      </div>

      <section aria-label="History" className="rounded-2xl bg-slate-50 p-4 dark:bg-slate-800/40">
        <p className="flex items-center gap-2 text-sm font-bold"><History className="h-4 w-4 text-slate-500" /> History</p>
        <ol className="mt-3 space-y-3 border-l-2 border-slate-200 pl-4 dark:border-slate-700">
          {detail.activity.map((a) => (
            <li key={a.id} className="relative text-sm">
              <span className="absolute -left-[21px] top-1.5 h-2.5 w-2.5 rounded-full bg-slate-400" aria-hidden="true" />
              <span className="block font-medium text-slate-800 dark:text-slate-100">{(ACTIVITY[a.type] ?? ((x) => x.type))(a)}</span>
              {a.note && a.type.startsWith("FollowUp") && <span className="block text-slate-600 dark:text-slate-300">{a.note}</span>}
              <span className="block text-xs text-slate-500">{a.actorName} · {when(a.createdAt)}</span>
            </li>
          ))}
          <li className="relative text-sm">
            <span className="absolute -left-[21px] top-1.5 h-2.5 w-2.5 rounded-full bg-blue-500" aria-hidden="true" />
            <span className="block font-medium text-slate-800 dark:text-slate-100">Received from the website</span>
            <span className="block text-xs text-slate-500">{e.name} · {when(e.createdAt)}</span>
          </li>
        </ol>
      </section>
    </div>
  );
}

/**
 * Phase 7D: website enquiries with status, assignment, follow-ups and history. Used by Organization → Website
 * Enquiries (all of the institute's, can assign) and Employee → My Enquiries (only the employee's own).
 */
export default function EnquiryWorkspace({ api, canAssign, canEdit, title, subtitle, actions, emptyText }) {
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState("");
  const [status, setStatus] = useState("");
  const [followUp, setFollowUp] = useState("");
  const [conversion, setConversion] = useState("");
  const [assignedTo, setAssignedTo] = useState("");
  const [assignees, setAssignees] = useState([]);
  const key = `${page}|${query}|${status}|${followUp}|${assignedTo}|${conversion}`;
  const [state, setState] = useState({ key: null, error: "", data: null });
  const [open, setOpen] = useState(null);
  const [retry, setRetry] = useState(0);

  useEffect(() => {
    if (!canAssign || !api.assignees) return undefined;
    let alive = true;
    api.assignees().then((list) => alive && setAssignees(list || []), () => {});
    return () => { alive = false; };
  }, [api, canAssign]);

  useEffect(() => {
    let alive = true;
    api.list({ page, pageSize: PAGE_SIZE, search: query || undefined, status: status || undefined, followUp: followUp || undefined, assignedTo: assignedTo || undefined, conversion: conversion || undefined }).then(
      (data) => alive && setState({ key, error: "", data }),
      (e) => alive && setState({ key, error: errorOf(e, "Enquiries could not be loaded."), data: null }));
    return () => { alive = false; };
  }, [api, key, page, query, status, followUp, assignedTo, conversion, retry]);
  const reload = () => setRetry((n) => n + 1);
  const loading = state.key !== key;

  const data = state.data;
  const counts = data?.counts ?? {};
  const fu = data?.followUpCounts ?? {};
  const cv = data?.conversionCounts ?? {};
  const all = STATUSES.reduce((n, x) => n + (counts[x.value] ?? 0), 0);
  const tabs = [{ value: "", label: "All", n: all }, ...STATUSES.map((x) => ({ value: x.value, label: x.label, n: counts[x.value] ?? 0 }))];
  const pages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;
  const filtersOn = Boolean(query || followUp || assignedTo || status || conversion);
  const reset = (fn) => { fn(); setPage(1); setOpen(null); };

  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <PageHeader title={title} subtitle={subtitle} actions={actions} />
      <EnquiryAnalytics api={api} refreshKey={retry} />

      <div role="tablist" aria-label="Enquiry status" className="flex gap-2 overflow-x-auto">
        {tabs.map((t) => {
          const on = status === t.value;
          return (
            <button key={t.value || "all"} type="button" role="tab" aria-selected={on} onClick={() => reset(() => setStatus(t.value))}
              className={`inline-flex shrink-0 items-center gap-2 rounded-xl px-4 py-2.5 text-sm font-bold transition ${on ? "bg-[#0B1F4D] text-white" : "border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"}`}>
              {t.label}
              <span className={`grid h-5 min-w-5 place-items-center rounded-full px-1.5 text-[11px] ${on ? "bg-[#F59E0B] text-white" : "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300"}`}>{t.n}</span>
            </button>
          );
        })}
      </div>

      <Card>
        <div className="flex flex-wrap items-center gap-2">
          <form className="flex min-w-[240px] flex-1 items-center gap-2" onSubmit={(ev) => { ev.preventDefault(); reset(() => setQuery(search.trim())); }}>
            <label className="flex min-w-0 flex-1 items-center gap-2 rounded-xl border border-slate-300 px-3 dark:border-slate-700">
              <Search className="h-4 w-4 text-slate-400" aria-hidden="true" />
              <input value={search} onChange={(ev) => setSearch(ev.target.value)} aria-label="Search enquiries" placeholder="Search name, email, phone, subject or message" className="min-w-0 flex-1 bg-transparent py-2.5 text-sm outline-none" />
            </label>
            <button type="submit" className="rounded-xl bg-[#0B1F4D] px-4 py-2.5 text-sm font-bold text-white">Search</button>
          </form>
          {[["overdue", `Overdue follow-ups (${fu.overdue ?? 0})`, "rose"], ["upcoming", `Upcoming (${fu.upcoming ?? 0})`, "slate"]].map(([v, label, tone]) => (
            <button key={v} type="button" aria-pressed={followUp === v} onClick={() => reset(() => setFollowUp(followUp === v ? "" : v))}
              className={`inline-flex items-center gap-1.5 rounded-xl border px-3 py-2.5 text-sm font-bold ${followUp === v ? (tone === "rose" ? "border-rose-400 bg-rose-50 text-rose-700" : "border-[#0B1F4D] bg-slate-100 text-slate-900") : "border-slate-200 text-slate-700 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-200"}`}>
              {v === "overdue" ? <AlarmClock className="h-4 w-4" /> : <CalendarClock className="h-4 w-4" />}{label}
            </button>
          ))}
          {[["converted", `Converted (${cv.converted ?? 0})`], ["started", `In admission (${cv.started ?? 0})`]].map(([v, label]) => (
            <button key={v} type="button" aria-pressed={conversion === v} onClick={() => reset(() => setConversion(conversion === v ? "" : v))}
              className={`inline-flex items-center gap-1.5 rounded-xl border px-3 py-2.5 text-sm font-bold ${conversion === v ? "border-emerald-500 bg-emerald-50 text-emerald-800" : "border-slate-200 text-slate-700 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-200"}`}>
              <GraduationCap className="h-4 w-4" />{label}
            </button>
          ))}
          {canAssign && (
            <select value={assignedTo} onChange={(ev) => reset(() => setAssignedTo(ev.target.value))} aria-label="Filter by assigned staff"
              className="rounded-xl border border-slate-300 bg-white px-3 py-2.5 text-sm dark:border-slate-700 dark:bg-slate-950">
              <option value="">Anyone</option>
              <option value="unassigned">Unassigned</option>
              {assignees.map((a) => <option key={a.employeeId} value={a.employeeId}>{a.name}</option>)}
            </select>
          )}
          {filtersOn && <button type="button" onClick={() => reset(() => { setSearch(""); setQuery(""); setFollowUp(""); setAssignedTo(""); setStatus(""); setConversion(""); })} className="rounded-xl px-3 py-2.5 text-sm font-bold text-blue-600">Clear filters</button>}
          {data && <span className="ml-auto text-sm text-slate-500">{data.total} {data.total === 1 ? "enquiry" : "enquiries"}</span>}
        </div>
      </Card>

      {state.error && !loading ? <ErrorPanel message={state.error} onRetry={reload} />
        : !data ? <LoadingPanel text="Loading enquiries…" />
          : data.items.length === 0 ? (
            <Card>
              <div className="grid place-items-center gap-2 py-10 text-center">
                <span className="grid h-12 w-12 place-items-center rounded-2xl bg-slate-100 text-slate-500 dark:bg-slate-800"><Inbox className="h-6 w-6" aria-hidden="true" /></span>
                <p className="font-bold">{filtersOn ? "No enquiries match these filters" : "No enquiries yet"}</p>
                {!filtersOn && <p className="max-w-md text-sm text-slate-500">{emptyText ?? "Turn on Contact Us and its form in Website settings and publish. Messages from your website will appear here."}</p>}
              </div>
            </Card>
          ) : (
            <ul className={`space-y-2 ${loading ? "opacity-60" : ""}`}>
              {data.items.map((e) => {
                const expanded = open === e.id;
                return (
                  <li key={e.id} className={`rounded-2xl border bg-white shadow-sm dark:bg-slate-900 ${e.followUpOverdue ? "border-rose-200 dark:border-rose-500/30" : "border-slate-200 dark:border-slate-800"}`}>
                    <button type="button" onClick={() => setOpen(expanded ? null : e.id)} aria-expanded={expanded}
                      className="flex w-full flex-wrap items-start gap-x-4 gap-y-2 px-5 py-4 text-left">
                      <span className="min-w-0 flex-1">
                        <span className="block font-bold text-slate-900 dark:text-white">{e.subject}</span>
                        <span className="block text-sm text-slate-500">{e.name} · {e.email}{e.phone ? ` · ${e.phone}` : ""}</span>
                        {!expanded && <span className="mt-1 line-clamp-1 block text-sm text-slate-600 dark:text-slate-300">{e.message}</span>}
                        <span className="mt-2 flex flex-wrap gap-1.5">
                          {canAssign && (e.assignedToName
                            ? <span className="inline-flex items-center gap-1 rounded-full bg-indigo-50 px-2.5 py-0.5 text-xs font-bold text-indigo-700 ring-1 ring-indigo-200 dark:bg-indigo-500/10 dark:text-indigo-300"><UserRound className="h-3 w-3" aria-hidden="true" />{e.assignedToName}</span>
                            : <span className="inline-flex items-center gap-1 rounded-full bg-slate-50 px-2.5 py-0.5 text-xs font-semibold text-slate-500 ring-1 ring-slate-200 dark:bg-slate-800 dark:ring-slate-700">Unassigned</span>)}
                          <FollowUpChip e={e} />
                          <ConversionChip e={e} />
                        </span>
                      </span>
                      <span className="flex items-center gap-3 text-xs text-slate-500"><StatusPill value={e.status} />{when(e.createdAt)}<ChevronDown className={`h-4 w-4 transition ${expanded ? "rotate-180" : ""}`} aria-hidden="true" /></span>
                    </button>
                    {expanded && <EnquiryDetail id={e.id} api={api} canAssign={canAssign} canEdit={canEdit} assignees={assignees} onChanged={reload} />}
                  </li>
                );
              })}
            </ul>
          )}

      {data && pages > 1 && (
        <div className="flex items-center justify-end gap-2 text-sm">
          <button type="button" disabled={page <= 1 || loading} onClick={() => setPage((p) => p - 1)} className="rounded-xl border px-3 py-2 font-bold disabled:opacity-50 dark:border-slate-700">Previous</button>
          <span className="text-slate-500">Page {page} of {pages}</span>
          <button type="button" disabled={page >= pages || loading} onClick={() => setPage((p) => p + 1)} className="rounded-xl border px-3 py-2 font-bold disabled:opacity-50 dark:border-slate-700">Next</button>
        </div>
      )}
    </div>
  );
}
