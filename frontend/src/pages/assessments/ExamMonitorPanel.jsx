import { useEffect, useState } from "react";
import toast from "react-hot-toast";
import {
  AlertTriangle, ArrowLeft, CalendarDays, Check, CheckCircle2, CircleHelp, Clock, FileText, Flag, History, ListChecks, Loader2,
  LoaderCircle, MessageSquareText, Monitor, RefreshCw, RotateCcw, Send, Settings as SettingsIcon, ShieldCheck,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import ModalHero from "@shared/components/ModalHero";
import assessmentService from "../../services/assessmentService";
import { getApiErrorMessage } from "@shared/services/apiServices";

const REFRESH_MS = 15000;
const EVENT_LABELS = {
  TabHidden: "Switched tab / minimised",
  WindowBlur: "Left the window",
  FullscreenExit: "Left fullscreen",
  FullscreenEnter: "Entered fullscreen",
  Copy: "Tried to copy",
  Cut: "Tried to cut",
  Paste: "Tried to paste",
  ContextMenu: "Right-clicked",
  Reload: "Reloaded the page",
  NavigateAway: "Left the exam page",
  Started: "Started the exam",
  Resumed: "Opened the exam again",
  DeviceChanged: "Continued on another device",
  Submitted: "Submitted",
  AutoSubmitted: "Submitted automatically",
  LateAnswersIgnored: "Late answers ignored",
  Reviewed: "Reviewed",
};
const REVIEW = {
  None: { label: "No concerns", cls: "bg-[#E3EEFF] text-[#1554C0] dark:bg-blue-500/15 dark:text-blue-300", icon: Check },
  NeedsReview: { label: "Needs review", cls: "bg-[#FDEBC8] text-[#8A5A00] dark:bg-amber-500/15 dark:text-amber-300", icon: AlertTriangle },
  Flagged: { label: "Flagged", cls: "bg-[#FDE2E2] text-[#C81E1E] dark:bg-rose-500/15 dark:text-rose-300", icon: Flag },
  Cleared: { label: "Cleared", cls: "bg-[#DDF6E8] text-[#0B7A47] dark:bg-emerald-500/15 dark:text-emerald-300", icon: Check },
};
function ReviewPill({ status }) {
  const review = REVIEW[status] ?? REVIEW.None;
  const Icon = review.icon;
  return <span className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-2.5 py-1 text-[13px] font-bold ${review.cls}`}><Icon className="h-3.5 w-3.5" aria-hidden="true" />{review.label}</span>;
}

const AVATAR_COLORS = ["#F43F5E", "#2563EB", "#10B981", "#8B5CF6", "#F59E0B", "#0EA5E9", "#EC4899"];
const avatarColor = (name) => {
  const key = String(name ?? "");
  let hash = 0;
  for (let i = 0; i < key.length; i += 1) hash = (hash * 31 + key.charCodeAt(i)) >>> 0;
  return AVATAR_COLORS[hash % AVATAR_COLORS.length];
};
function Avatar({ name, large = false }) {
  const initials = String(name ?? "").trim().split(/\s+/).filter(Boolean).slice(0, 2).map((part) => part[0]).join("").toUpperCase() || "?";
  return <span aria-hidden="true" style={{ backgroundColor: avatarColor(name) }} className={`grid shrink-0 place-items-center rounded-full font-bold text-white ${large ? "h-10 w-10 text-sm" : "h-9 w-9 text-xs"}`}>{initials}</span>;
}

const SOFT_BUTTON = "inline-flex h-[36px] items-center gap-1.5 whitespace-nowrap rounded-lg border border-[#DCE4EE] bg-white px-3.5 text-[14px] font-bold text-[#0F2A4A] shadow-[0_1px_3px_rgba(15,42,74,.06)] transition hover:bg-[#F3F8FF] disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200";
const PRIMARY_BUTTON = "inline-flex h-[36px] items-center gap-1.5 whitespace-nowrap rounded-lg bg-[#1668E3] px-4 text-[14px] font-bold text-white shadow-[0_8px_18px_-10px_rgba(22,104,227,.9)] transition hover:bg-[#125AC8] disabled:opacity-50";
const SCROLL = "min-h-0 flex-1 space-y-3 overflow-y-auto overscroll-contain p-3 sm:p-4";
const CARD = "rounded-xl border border-[#E2E8F0] bg-white dark:border-slate-700 dark:bg-slate-900";
const utc = (iso) => (iso ? new Date(/Z|[+-]\d\d:\d\d$/.test(iso) ? iso : `${iso}Z`) : null);
const time = (iso) => utc(iso)?.toLocaleString("en-IN", { day: "numeric", month: "short", hour: "numeric", minute: "2-digit", second: "2-digit" }) ?? "—";
const mmss = (s) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`;
const submittedBy = (a) => (a.submittedBy === "Timer" ? "Timer" : a.submittedBy === "Violations" ? "Violation limit" : "Student");

function Settings({ assessmentId, onSaved }) {
  const [form, setForm] = useState(null);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  useEffect(() => {
    let alive = true;
    assessmentService.getExamSecurity(assessmentId).then((s) => alive && setForm({
      maxAttempts: s.maxAttempts ?? "", shuffleQuestions: Boolean(s.shuffleQuestions), shuffleOptions: Boolean(s.shuffleOptions),
      suspiciousThreshold: s.suspiciousThreshold ?? 5, autoSubmitAfterViolations: s.autoSubmitAfterViolations ?? "",
    }), () => {});
    return () => { alive = false; };
  }, [assessmentId]);
  if (!form) return <p className="p-4 text-sm text-slate-500">Loading settings…</p>;
  const set = (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.type === "checkbox" ? e.target.checked : e.target.value }));
  const save = async () => {
    setBusy(true);
    setErrors({});
    try {
      await assessmentService.saveExamSecurity(assessmentId, {
        maxAttempts: form.maxAttempts === "" ? null : Number(form.maxAttempts),
        shuffleQuestions: form.shuffleQuestions, shuffleOptions: form.shuffleOptions,
        suspiciousThreshold: Number(form.suspiciousThreshold),
        autoSubmitAfterViolations: form.autoSubmitAfterViolations === "" ? null : Number(form.autoSubmitAfterViolations),
      });
      toast.success("Exam security settings saved. They apply to attempts started from now on.");
      onSaved?.();
    } catch (e) {
      setErrors(e?.response?.data?.errors || e?.response?.data?.Errors || {});
      toast.error(getApiErrorMessage(e, "Settings could not be saved."));
    } finally {
      setBusy(false);
    }
  };
  const input = "mt-1 h-[36px] w-full rounded-lg border border-slate-300 px-3 text-sm font-normal dark:border-slate-700 dark:bg-slate-950";
  const err = (k) => errors[k] && <span className="mt-1 block text-xs text-rose-600">{errors[k]}</span>;
  return (
    <div className="grid gap-3 rounded-xl border border-slate-200 p-3 dark:border-slate-700 md:grid-cols-2 lg:grid-cols-3">
      <label className="text-[14px] font-semibold">Maximum attempts
        <input type="number" min="1" max="20" value={form.maxAttempts} onChange={set("maxAttempts")} placeholder="No limit (retake after a fail)" className={input} />{err("maxAttempts")}
      </label>
      <label className="text-[14px] font-semibold">Flag for review after
        <input type="number" min="1" max="100" value={form.suspiciousThreshold} onChange={set("suspiciousThreshold")} className={input} />
        <span className="mt-1 block text-xs font-normal text-slate-500">suspicious events (tab switches, fullscreen exits…)</span>{err("suspiciousThreshold")}
      </label>
      <label className="text-[14px] font-semibold">Submit automatically after
        <input type="number" min="1" max="200" value={form.autoSubmitAfterViolations} onChange={set("autoSubmitAfterViolations")} placeholder="Never (recommended)" className={input} />
        <span className="mt-1 block text-xs font-normal text-slate-500">suspicious events. Leave empty to only flag for review.</span>{err("autoSubmitAfterViolations")}
      </label>
      <label className="flex items-center gap-2 text-[14px] font-semibold"><input type="checkbox" checked={form.shuffleQuestions} onChange={set("shuffleQuestions")} className="h-4 w-4" /> Shuffle question order</label>
      <label className="flex items-center gap-2 text-[14px] font-semibold"><input type="checkbox" checked={form.shuffleOptions} onChange={set("shuffleOptions")} className="h-4 w-4" /> Shuffle answer options</label>
      <div className="flex items-end justify-end lg:col-span-1">
        <button type="button" disabled={busy} onClick={save} className={PRIMARY_BUTTON}>{busy ? "Saving…" : "Save settings"}</button>
      </div>
    </div>
  );
}

function Timeline({ attemptId, onBack, onReviewed }) {
  const [data, setData] = useState(null);
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState("");
  const [reload, setReload] = useState(0);
  useEffect(() => {
    let alive = true;
    assessmentService.getAttemptTimeline(attemptId).then((d) => alive && setData(d), (e) => alive && toast.error(getApiErrorMessage(e, "Timeline could not be loaded.")));
    return () => { alive = false; };
  }, [attemptId, reload]);
  const review = async (action) => {
    setBusy(action);
    try {
      await assessmentService.reviewAttempt(attemptId, action, note.trim());
      toast.success(action === "flag" ? "Attempt flagged" : "Attempt cleared");
      setNote("");
      setReload((n) => n + 1);
      onReviewed?.();
    } catch (e) {
      toast.error(getApiErrorMessage(e, "The review could not be saved."));
    } finally {
      setBusy("");
    }
  };
  if (!data) return <div className="grid place-items-center p-10"><Loader2 className="h-6 w-6 animate-spin text-slate-400" /></div>;
  const a = data.attempt;
  const inProgress = a.status === "InProgress";
  const passed = String(a.result).toLowerCase() === "pass";
  return (
    <>
    <div className={SCROLL}>
      <button type="button" onClick={onBack} className="inline-flex items-center gap-1.5 text-[15px] font-bold text-[#1554C0] hover:underline dark:text-blue-300"><ArrowLeft className="h-4 w-4" aria-hidden="true" /> All Attempts</button>

      <div className="flex flex-wrap items-center gap-x-6 gap-y-2.5 rounded-xl border border-[#D5E3F7] bg-[#F3F8FF] px-4 py-2.5 dark:border-slate-700 dark:bg-slate-800/50">
        <div className="flex min-w-0 items-center gap-3">
          <Avatar name={a.studentName} large />
          <div className="min-w-0">
            <p className="text-base font-extrabold leading-tight text-[#0F2A4A] dark:text-white">{a.studentName} <span className="text-sm font-medium text-[#334155] dark:text-slate-300">· Attempt {a.attemptNo}</span></p>
            {a.email && <p className="truncate text-[13px] text-[#334155] dark:text-slate-400">{a.email}</p>}
          </div>
        </div>
        <Fact icon={CircleHelp} tone="bg-[#DCE9FD] text-[#1668E3]" value={a.answered} label="Answered" />
        {inProgress
          ? <Fact icon={Clock} tone="bg-[#DCE9FD] text-[#1668E3]" value={mmss(a.remainingSeconds)} label="Time left" />
          : <>
            <Fact icon={CheckCircle2} tone={passed ? "bg-[#D5F3E1] text-[#12925A]" : "bg-[#FDE2E2] text-[#C81E1E]"} value={a.score} label={`Marks (${a.result})`} />
            <Fact icon={Send} tone="bg-[#E4E8FB] text-[#3B4FC4]" value="Submitted" label={`by ${submittedBy(a)}`} small />
          </>}
        <span className="ml-auto"><ReviewPill status={a.reviewStatus} /></span>
      </div>

      {a.reviewNote && <p className="rounded-lg bg-[#F6F8FB] px-3 py-2 text-[13px] text-[#0F2A4A] dark:bg-slate-800/60 dark:text-slate-200"><strong>Note:</strong> {a.reviewNote} <span className="text-[#475569] dark:text-slate-400">({a.reviewedBy}, {time(a.reviewedAt)})</span></p>}

      <section className={`${CARD} p-3`}>
        <h3 className="flex items-center gap-2 text-[15px] font-extrabold text-[#0F2A4A] dark:text-white"><CalendarDays className="h-4 w-4 text-[#1668E3]" aria-hidden="true" />Attempt Timeline</h3>
        {data.events.length === 0 ? <p className="py-6 text-center text-sm text-[#475569]">No activity recorded for this attempt.</p> : (
          <ol className="relative mt-2 space-y-1 pl-7 before:absolute before:bottom-4 before:left-[7px] before:top-4 before:w-px before:bg-[#BFD3F2]">
            {data.events.map((e) => {
              const done = e.type === "Submitted" || e.type === "AutoSubmitted";
              const RowIcon = e.suspicious ? AlertTriangle : done ? CheckCircle2 : CalendarDays;
              return (
                <li key={e.id} className="relative">
                  <span aria-hidden="true" className={`absolute -left-[24px] top-1/2 h-2 w-2 -translate-y-1/2 rounded-full ${e.suspicious ? "bg-amber-500" : "bg-[#1668E3]"}`} />
                  <div className={`flex flex-wrap items-center min-h-[38px] gap-x-4 gap-y-0.5 rounded-lg px-3 py-1.5 text-[15px] ${e.suspicious ? "bg-[#FFF7E6] dark:bg-amber-500/10" : done ? "bg-[#E7F0FD] dark:bg-blue-500/10" : "bg-[#F6F8FB] dark:bg-slate-800/50"}`}>
                    <span className="inline-flex shrink-0 items-center gap-2 sm:w-44text-[#0F2A4A] dark:text-slate-200"><RowIcon className={`h-4 w-4 shrink-0 ${e.suspicious ? "text-amber-600" : "text-[#1668E3]"}`} aria-hidden="true" />{time(e.occurredAt)}</span>
                    <span className="min-w-[9rem] flex-1 text-[#0F2A4A] dark:text-slate-100">
                      <span className={e.suspicious ? "font-bold text-[#8A5A00] dark:text-amber-300" : done ? "font-bold" : ""}>{EVENT_LABELS[e.type] ?? e.type}</span>
                      {e.count > 1 && <span className="text-[#475569]"> ×{e.count}</span>}
                      {e.detail && <span className="block text-xs text-[#475569] dark:text-slate-400">{e.detail}</span>}
                    </span>
                  </div>
                </li>
              );
            })}
          </ol>
        )}
      </section>

      <section className={`${CARD} p-3`}>
        <div className="flex items-center gap-2.5">
          <span className="grid h-8 w-8 shrink-0 place-items-center rounded-lg bg-[#EAF1FE] text-[#1668E3]" aria-hidden="true"><MessageSquareText className="h-4 w-4" /></span>
          <div><h3 className="text-[15px] font-extrabold leading-tight text-[#0F2A4A] dark:text-white">Review</h3><p className="text-[13px] text-[#334155] dark:text-slate-400">Browser activity is a signal, not proof. Look at the timeline before deciding.</p></div>
        </div>
        <textarea value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} rows={2} aria-label="Review note" placeholder="Add a review note (required to flag)..." className="mt-2.5 block h-[64px] w-full resize-y rounded-lg border border-[#CBD5E1] bg-white px-3 py-2 text-[15px] text-[#0F2A4A] placeholder:text-[#475569] focus:border-[#1668E3] focus:outline-none dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" />
      </section>
    </div>
    <div className="flex shrink-0 flex-wrap justify-end gap-2.5 border-t border-[#E2E8F0] bg-white px-3 py-2.5 shadow-[0_-8px_24px_rgba(15,23,42,0.05)] dark:border-slate-700 dark:bg-slate-900 sm:px-4">
          <button type="button" disabled={Boolean(busy)} onClick={() => review("clear")} className={SOFT_BUTTON}><RotateCcw className="h-4 w-4" aria-hidden="true" /> {busy === "clear" ? "Saving…" : "Clear"}</button>
          <button type="button" disabled={Boolean(busy) || note.trim().length < 3} onClick={() => review("flag")} className={PRIMARY_BUTTON}><Flag className="h-4 w-4" aria-hidden="true" /> {busy === "flag" ? "Saving…" : "Flag"}</button>
    </div>
    </>
  );
}

function Fact({ icon: Icon, tone, value, label, small = false }) {
  return (
    <div className="flex items-center gap-2.5">
      <span className={`grid h-9 w-9 shrink-0 place-items-center rounded-full ${tone}`} aria-hidden="true"><Icon className="h-4 w-4" /></span>
      <div><p className={`font-extrabold leading-tight text-[#0F2A4A] dark:text-white ${small ? "text-[15px]" : "text-base"}`}>{value}</p><p className="text-[13px] text-[#334155] dark:text-slate-400">{label}</p></div>
    </div>
  );
}

function StatTile({ icon: Icon, tone, iconTone, value, label }) {
  return (
    <div className={`flex items-center gap-2.5 rounded-lg px-3 py-2 ${tone}`}>
      <Icon className={`h-5 w-5 shrink-0 ${iconTone}`} aria-hidden="true" />
      <div><p className="text-base font-extrabold leading-tight text-[#0F2A4A] dark:text-white">{value}</p><p className="text-[13px] text-[#334155] dark:text-slate-300">{label}</p></div>
    </div>
  );
}

const VIEWS = [
  { id: "all", label: "Attempts", icon: FileText, match: () => true },
  { id: "suspicious", label: "Suspicious Activity", icon: ShieldCheck, match: (a) => a.suspiciousEvents > 0 },
  { id: "review", label: "Review Queue", icon: ListChecks, match: (a) => a.reviewStatus === "NeedsReview" },
];
const EMPTY_VIEW = { all: "No attempts yet", suspicious: "No suspicious activity recorded", review: "Nothing is waiting for review" };

/**
 * Phase 7J: live exam monitoring for mentors and institute admins: who is taking the exam, time left, answers saved,
 * suspicious browser activity, the timeline of one attempt, review (flag / clear) and the exam's security settings.
 */
export default function ExamMonitorPanel({ assessment, onClose }) {
  const assessmentId = assessment?.assessmentId ?? assessment?.id;
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const [tick, setTick] = useState(0);
  const [open, setOpen] = useState(null);
  const [showSettings, setShowSettings] = useState(false);
  const [view, setView] = useState("all");

  useEffect(() => {
    if (!assessmentId) return undefined;
    let alive = true;
    assessmentService.getExamMonitor(assessmentId).then(
      (d) => { if (alive) { setData(d); setError(""); } },
      (e) => alive && setError(getApiErrorMessage(e, "Monitoring could not be loaded.")));
    const timer = window.setTimeout(() => setTick((n) => n + 1), REFRESH_MS);
    return () => { alive = false; window.clearTimeout(timer); };
  }, [assessmentId, tick]);

  const refresh = () => setTick((n) => n + 1);
  const attempts = data?.attempts ?? [];
  const activeView = VIEWS.find((item) => item.id === view) ?? VIEWS[0];
  const shown = attempts.filter(activeView.match);
  return (
    <Modal open={Boolean(assessment)} onClose={onClose} size="xl" compact ariaLabelledBy="exam-monitor-title"
      bodyClassName="flex flex-col overflow-hidden! p-0!"
      hero={<ModalHero icon={Monitor} eyebrow="Assessment" title={`Exam Monitor · ${assessment?.name ?? assessment?.title ?? ""}`} titleId="exam-monitor-title" accentTone="blue" onClose={onClose} className="kmh--compact kmh--soft"
        subtitle="Live attempts and recorded activity. Refreshes every 15 seconds. Activity is for review; nothing is decided automatically unless you set a limit." />}>
      {open ? <Timeline attemptId={open} onBack={() => setOpen(null)} onReviewed={refresh} /> : (
        <div className={SCROLL}>
          <div className="flex flex-wrap items-stretch gap-2.5">
            {data && <>
              <StatTile icon={LoaderCircle} tone="bg-[#EEF4FD] dark:bg-blue-500/10" iconTone="text-[#1668E3]" value={data.inProgress} label="In Progress" />
              <StatTile icon={CheckCircle2} tone="bg-[#E9F8EF] dark:bg-emerald-500/10" iconTone="text-[#12925A]" value={data.submitted} label="Submitted" />
              <StatTile icon={AlertTriangle} tone="bg-[#FFF3E4] dark:bg-amber-500/10" iconTone="text-[#E0730B]" value={data.needsReview} label="To Review" />
              <div className="flex items-center gap-2.5 rounded-lg bg-[#F1EEFC] px-3 py-2 dark:bg-violet-500/10">
                <FileText className="h-5 w-5 shrink-0 text-[#6D4AD6]" aria-hidden="true" />
                <div>
                  <p className="text-[15px] text-[#0F2A4A] dark:text-white"><strong>{data.totalQuestions}</strong> questions <span aria-hidden="true">·</span> {data.durationMinutes} min</p>
                  <p className="text-[13px] text-[#334155] dark:text-slate-300">Flag after {data.suspiciousThreshold} events{data.autoSubmitAfterViolations ? ` · auto-submit after ${data.autoSubmitAfterViolations}` : ""}{data.maxAttempts ? ` · max ${data.maxAttempts} attempts` : ""}</p>
                </div>
              </div>
            </>}
            <span className="ml-auto flex flex-wrap items-center gap-2.5">
              <span aria-hidden="true" className="mr-1.5 hidden h-[32px] w-px bg-[#E2E8F0] dark:bg-slate-700 lg:block" />
              <button type="button" onClick={() => setShowSettings((v) => !v)} className={SOFT_BUTTON} aria-expanded={showSettings}><SettingsIcon className="h-4 w-4" aria-hidden="true" /> Security Settings</button>
              <button type="button" onClick={refresh} className={PRIMARY_BUTTON}><RefreshCw className="h-4 w-4" aria-hidden="true" /> Refresh</button>
            </span>
          </div>
          {showSettings && <Settings assessmentId={assessmentId} onSaved={refresh} />}
          {error ? <p className="rounded-xl bg-rose-50 px-4 py-3 text-sm text-rose-700">{error}</p>
            : !data ? <div className="grid place-items-center p-10"><Loader2 className="h-6 w-6 animate-spin text-slate-400" /></div>
              : <>
                <div className="flex gap-1 overflow-x-auto overflow-y-hidden border-b border-[#E2E8F0] dark:border-slate-700" role="group" aria-label="Attempt views">
                  {VIEWS.map(({ id, label, icon: Icon, match }) => (
                    <button key={id} type="button" aria-pressed={view === id} onClick={() => setView(id)}
                      className={`-mb-px inline-flex shrink-0 items-center gap-2 border-b-2 px-3.5 py-2 text-[15px] transition ${view === id ? "border-[#1668E3] font-bold text-[#1554C0] dark:text-blue-300" : "border-transparent font-medium text-[#334155] hover:text-[#0F2A4A] dark:text-slate-300"}`}>
                      <Icon className="h-4 w-4" aria-hidden="true" />{label} ({attempts.filter(match).length})
                    </button>
                  ))}
                </div>
                {shown.length === 0 ? <div className="grid place-items-center gap-2 py-8 text-center"><ShieldCheck className="h-8 w-8 text-slate-400" aria-hidden="true" /><p className="font-bold text-[#0F2A4A] dark:text-white">{EMPTY_VIEW[activeView.id]}</p></div>
                  : (
                    <div className={`overflow-x-auto ${CARD}`}>
                      <table className="w-full min-w-[860px] text-left text-sm">
                        <thead className="bg-[#EEF3FA] text-[14px] text-[#0F2A4A] dark:bg-slate-800/60 dark:text-slate-200">
                          <tr><th scope="col" className="px-4 py-2.5 font-bold">Student</th><th scope="col" className="px-3 py-2.5 font-bold">Status</th><th scope="col" className="px-3 py-2.5 font-bold">Answered</th><th scope="col" className="px-3 py-2.5 font-bold">Suspicious Activity</th><th scope="col" className="px-3 py-2.5 font-bold">Review</th><th scope="col" className="px-3 py-2.5 font-bold">Action</th></tr>
                        </thead>
                        <tbody className="divide-y divide-[#EEF2F7] dark:divide-slate-800">
                          {shown.map((a) => {
                            const passed = String(a.result).toLowerCase() === "pass";
                            return (
                              <tr key={a.attemptId} className="align-middle">
                                <td className="px-4 py-2.5">
                                  <div className="flex items-center gap-3"><Avatar name={a.studentName} />
                                    <div><p className="text-[15px] font-bold text-[#0F2A4A] dark:text-white">{a.studentName}</p><p className="text-[13px] text-[#334155] dark:text-slate-400">Attempt {a.attemptNo} · Started {time(a.startedAt)}</p></div>
                                  </div>
                                </td>
                                <td className="px-3 py-2.5">
                                  {a.status === "InProgress"
                                    ? <span className="inline-flex items-center gap-1.5 rounded-lg bg-[#E3EEFF] px-2.5 py-1 text-[13px] font-bold text-[#1554C0] dark:bg-blue-500/15 dark:text-blue-300"><Clock className="h-3.5 w-3.5" aria-hidden="true" /> {mmss(a.remainingSeconds)} left</span>
                                    : <>
                                      <span className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-lg px-2.5 py-1 text-[13px] font-bold ${passed ? "bg-[#DDF6E8] text-[#0B7A47] dark:bg-emerald-500/15 dark:text-emerald-300" : "bg-[#FDE2E2] text-[#C81E1E] dark:bg-rose-500/15 dark:text-rose-300"}`}>{passed && <Check className="h-3.5 w-3.5" aria-hidden="true" />}{a.result} – {a.score} marks</span>
                                      <span className="mt-0.5 block text-[13px] text-[#334155] dark:text-slate-400">by {submittedBy(a)}, {time(a.submittedAt)}</span>
                                    </>}
                                </td>
                                <td className="whitespace-nowrap px-3 py-2.5 text-[15px] font-bold text-[#0F2A4A] dark:text-white">{a.answered} / {data.totalQuestions}</td>
                                <td className="px-3 py-2.5">
                                  {a.suspiciousEvents === 0 ? <span className="text-[15px] text-slate-500">None</span> : (
                                    <span className="text-xs">
                                      <span className="text-[13px] font-bold text-[#8A5A00] dark:text-amber-300">{a.suspiciousEvents} events</span>
                                      <span className="block text-[#475569] dark:text-slate-400">{Object.entries(a.eventCounts).map(([k, n]) => `${EVENT_LABELS[k] ?? k} ×${n}`).join(" · ")}</span>
                                    </span>
                                  )}
                                </td>
                                <td className="px-3 py-2.5"><ReviewPill status={a.reviewStatus} /></td>
                                <td className="px-3 py-2.5"><button type="button" onClick={() => setOpen(a.attemptId)} className={SOFT_BUTTON} aria-label={`Timeline for ${a.studentName}, attempt ${a.attemptNo}`}><History className="h-4 w-4" aria-hidden="true" /> Timeline</button></td>
                              </tr>
                            );
                          })}
                        </tbody>
                      </table>
                    </div>
                  )}
              </>}
        </div>
      )}
    </Modal>
  );
}
