import { useEffect, useMemo, useState } from "react";
import toast from "react-hot-toast";
import { AlertTriangle, CheckCircle2, History, Loader2, MapPin, Repeat, Video } from "lucide-react";
import Modal from "@shared/components/Modal";
import useScheduleModuleOptions from "@features/module-progress/hooks/useScheduleModuleOptions";
import { MEETING_PLATFORM_OPTIONS } from "@features/live-classes/utils/liveClassOptions";
import { coursePlanningApi } from "../services/coursePlanningApi";
import { formatTime, plusMinutes, toMinutes } from "../utils/planning";

const input = "h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-[13px] text-[#0F172A] outline-none focus:border-[#08788B] focus:ring-2 focus:ring-[#08788B]/15 disabled:bg-slate-50 disabled:text-slate-400";
const label = "block text-[12px] font-semibold text-[#64748B]";
const primary = "inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#08788B] px-4 text-[13px] font-semibold text-white hover:bg-[#066575] disabled:opacity-50";
const ghost = "h-9 rounded-lg border border-slate-300 px-4 text-[13px] font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-50";


/**
 * Asks the server whether a schedule works while the user edits: 400 ms after the last change, for a complete
 * request. Returns { loading, data, error } for the current request only.
 */
function useServerCheck(request, run) {
  const key = request ? JSON.stringify(request) : null;
  const [state, setState] = useState({ key: null, data: null, error: null });
  useEffect(() => {
    if (!key) return undefined;
    let active = true;
    const timer = setTimeout(() => {
      run(JSON.parse(key)).then(
        (data) => active && setState({ key, data, error: null }),
        (error) => active && setState({ key, data: null, error }),
      );
    }, 400);
    return () => { active = false; clearTimeout(timer); };
  }, [key, run]);
  if (!key) return { loading: false, data: null, error: null };
  return state.key === key ? { loading: false, ...state } : { loading: true, data: null, error: null };
}

/** Problems for each class time: red blocks it, amber is a warning. */
export function IssueList({ occurrences, loading, error, compact }) {
  if (loading) return <p className="flex items-center gap-2 text-[12px] text-slate-500"><Loader2 className="h-3.5 w-3.5 animate-spin" aria-hidden="true" />Checking availability…</p>;
  if (error) return <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[12px] text-rose-700">{error.message}</p>;
  if (!occurrences) return null;
  const withIssues = occurrences.filter((o) => o.issues.length);
  if (!withIssues.length) {
    return (
      <p className="flex items-center gap-2 rounded-lg bg-emerald-50 px-3 py-2 text-[12px] font-medium text-emerald-800">
        <CheckCircle2 className="h-4 w-4 shrink-0" aria-hidden="true" />
        {occurrences.length > 1 ? `All ${occurrences.length} classes fit: free time, no clashes, no holidays.` : "This time works: free time, no clashes, no holidays."}
      </p>
    );
  }
  return (
    <ul className={`space-y-1.5 overflow-y-auto ${compact ? "max-h-32" : "max-h-48"}`}>
      {withIssues.map((o) => (
        <li key={`${o.date}-${o.start}`} className="rounded-lg border border-[#E2E8F0] px-3 py-2">
          {occurrences.length > 1 && <p className="mb-0.5 text-[11px] font-semibold text-slate-500">{o.date} · {formatTime(o.start)}</p>}
          {o.issues.map((i) => (
            <p key={i.code} className={`flex items-start gap-1.5 text-[12px] ${i.severity === "Block" ? "text-rose-700" : "text-amber-800"}`}>
              <AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden="true" />{i.message}
            </p>
          ))}
        </li>
      ))}
    </ul>
  );
}

// ── Schedule a class ─────────────────────────────────────────────────────────────────────────

/**
 * Schedules a class (or a weekly series) for one of the course's batches. Module and topic choices come from the
 * server and follow the batch's approved syllabus; the server checks availability, leave, holidays and clashes.
 */
export function ScheduleClassDialog({ open, onClose, course, initial, isAdmin, onScheduled }) {
  return (
    <Modal open={open} onClose={onClose} compact size="lg" title="Schedule a class"
      description={course ? `${course.courseName}: the class is checked against the mentor's free time, leave, holidays and other classes.` : undefined}>
      {open && course && <ScheduleForm key={JSON.stringify(initial)} course={course} initial={initial} isAdmin={isAdmin} onClose={onClose} onScheduled={onScheduled} />}
    </Modal>
  );
}

function ScheduleForm({ course, initial, isAdmin, onClose, onScheduled }) {
  const batches = course.batches ?? [];
  const [form, setForm] = useState(() => {
    const start = initial?.start ?? "10:00";
    return {
      batchId: String(initial?.batchId ?? batches.find((b) => b.status === "Active")?.batchId ?? batches[0]?.batchId ?? ""),
      classType: "Regular",
      moduleId: initial?.moduleId ? String(initial.moduleId) : "",
      topicId: "",
      title: "",
      description: "",
      date: initial?.date ?? "",
      start,
      end: initial?.end ?? plusMinutes(start, 60),
      deliveryMode: "Online",
      classroom: "",
      platform: "",
      link: "",
      password: "",
      occurrences: 1,
      override: false,
    };
  });
  const set = (patch) => setForm((f) => ({ ...f, ...patch }));
  const [saving, setSaving] = useState(false);
  const [submitError, setSubmitError] = useState(null);

  const modules = useScheduleModuleOptions(form.batchId ? Number(form.batchId) : null, form.classType);
  const module = modules.options.find((m) => m.value === form.moduleId);
  const moduleMissing = modules.status === "ready" && form.moduleId && !module;

  const online = form.deliveryMode !== "Offline";
  const inPerson = form.deliveryMode !== "Online";
  const timeOk = form.date && form.start && form.end && toMinutes(form.end) - toMinutes(form.start) >= 15;
  const request = useMemo(() => {
    if (!form.batchId || !module || !timeOk) return null;
    if (online && !form.platform) return null;
    if (inPerson && !form.classroom.trim()) return null;
    return {
      batchId: Number(form.batchId),
      moduleId: Number(form.moduleId),
      topicId: form.topicId ? Number(form.topicId) : null,
      classType: form.classType,
      classTitle: form.title.trim() || null,
      description: form.description.trim() || null,
      date: form.date,
      start: form.start,
      end: form.end,
      deliveryMode: form.deliveryMode,
      classroom: inPerson ? form.classroom.trim() : null,
      meetingPlatform: online ? form.platform : null,
      meetingLink: online ? form.link.trim() || null : null,
      meetingPassword: online ? form.password.trim() || null : null,
      occurrences: Number(form.occurrences) || 1,
      overrideAvailability: isAdmin && form.override,
    };
  }, [form, module, timeOk, online, inPerson, isAdmin]);

  const check = useServerCheck(request, coursePlanningApi.checkClass);
  const zoomNeedsLink = online && form.platform === "Zoom" && !form.link.trim();
  const blocked = check.data && !check.data.canSchedule;
  const outsideOnly = blocked && check.data.occurrences.every((o) => o.issues.every((i) => i.severity !== "Block" || i.code === "OUTSIDE_AVAILABILITY"));

  const submit = async (e) => {
    e.preventDefault();
    if (!request || saving) return;
    setSaving(true);
    setSubmitError(null);
    try {
      const result = await coursePlanningApi.scheduleClass(request);
      toast.success(result.liveClassIds.length === 1 ? "Class scheduled" : `${result.liveClassIds.length} classes scheduled`);
      onScheduled?.(result);
      onClose();
    } catch (error) {
      setSubmitError(error);
      // A partly created series still changed the calendar.
      if (error.details?.scheduledClassIds?.length) onScheduled?.(null);
    } finally {
      setSaving(false);
    }
  };

  return (
    <form onSubmit={submit} className="space-y-4">
      <div className="grid gap-3 sm:grid-cols-2">
        <label className={label}>Batch<span className="text-rose-500">*</span>
          <select value={form.batchId} onChange={(e) => set({ batchId: e.target.value, moduleId: "", topicId: "" })} className={`${input} mt-1`}>
            {batches.length === 0 && <option value="">No batches</option>}
            {batches.map((b) => <option key={b.batchId} value={b.batchId}>{b.batchName}{b.status !== "Active" ? ` (${b.status})` : ""}</option>)}
          </select>
        </label>
        <fieldset>
          <legend className={label}>Class type</legend>
          <div className="mt-1 grid grid-cols-2 gap-1 rounded-lg bg-slate-100 p-1">
            {["Regular", "Revision"].map((t) => (
              <button key={t} type="button" aria-pressed={form.classType === t} onClick={() => set({ classType: t, moduleId: "", topicId: "" })}
                className={`h-7 rounded-md text-[12px] font-semibold ${form.classType === t ? "bg-white text-[#08788B] shadow-sm" : "text-slate-600"}`}>{t}</button>
            ))}
          </div>
        </fieldset>
        <label className={label}>Module<span className="text-rose-500">*</span>
          <select value={form.moduleId} onChange={(e) => set({ moduleId: e.target.value, topicId: "" })} disabled={modules.status !== "ready"} className={`${input} mt-1`}>
            <option value="">{modules.status === "loading" ? "Loading modules…" : modules.options.length ? "Choose a module" : "No modules available"}</option>
            {modules.options.map((m) => <option key={m.value} value={m.value}>{m.label}</option>)}
          </select>
          {module?.description && <span className="mt-1 block text-[11px] font-normal text-slate-500">{module.description}</span>}
          {(modules.emptyReason || modules.error) && <span className="mt-1 block text-[11px] font-normal text-amber-700">{modules.emptyReason || modules.error}</span>}
          {moduleMissing && <span className="mt-1 block text-[11px] font-normal text-amber-700">That module can't take a {form.classType.toLowerCase()} class for this batch.</span>}
        </label>
        <label className={label}>Topic
          <select value={form.topicId} onChange={(e) => set({ topicId: e.target.value })} disabled={!module?.topics.length} className={`${input} mt-1`}>
            <option value="">{module?.topics.length ? "Whole module / not set" : "No topics"}</option>
            {(module?.topics ?? []).map((t) => <option key={t.value} value={t.value}>{t.label}{t.isCovered ? " ✓" : ""}</option>)}
          </select>
        </label>
        <label className={`${label} sm:col-span-2`}>Title <span className="font-normal text-slate-400">(defaults to the module and topic)</span>
          <input value={form.title} maxLength={200} onChange={(e) => set({ title: e.target.value })} className={`${input} mt-1`} placeholder={module ? module.label.replace(/^Module \d+ — /, "") : ""} />
        </label>
      </div>

      <div className="grid gap-3 sm:grid-cols-4">
        <label className={label}>Date<span className="text-rose-500">*</span>
          <input type="date" value={form.date} onChange={(e) => set({ date: e.target.value })} className={`${input} mt-1`} />
        </label>
        <label className={label}>Start<span className="text-rose-500">*</span>
          <input type="time" step="900" value={form.start} onChange={(e) => {
            const duration = Math.max(15, toMinutes(form.end) - toMinutes(form.start));
            set({ start: e.target.value, end: plusMinutes(e.target.value, duration) });
          }} className={`${input} mt-1`} />
        </label>
        <label className={label}>End<span className="text-rose-500">*</span>
          <input type="time" step="900" value={form.end} onChange={(e) => set({ end: e.target.value })} className={`${input} mt-1 ${form.start && form.end && !timeOk ? "border-rose-400" : ""}`} />
        </label>
        <label className={label}><span className="inline-flex items-center gap-1"><Repeat className="h-3 w-3" aria-hidden="true" />Repeat weekly</span>
          <select value={form.occurrences} onChange={(e) => set({ occurrences: Number(e.target.value) })} className={`${input} mt-1`}>
            <option value={1}>Just once</option>
            {[2, 3, 4, 5, 6, 8, 10, 12, 16, 20, 26].map((n) => <option key={n} value={n}>{n} weeks</option>)}
          </select>
        </label>
      </div>

      <fieldset className="space-y-3">
        <legend className={label}>Delivery</legend>
        <div className="grid grid-cols-3 gap-1 rounded-lg bg-slate-100 p-1">
          {[["Online", Video], ["Offline", MapPin], ["Hybrid", Repeat]].map(([mode, Icon]) => (
            <button key={mode} type="button" aria-pressed={form.deliveryMode === mode} onClick={() => set({ deliveryMode: mode })}
              className={`inline-flex h-7 items-center justify-center gap-1 rounded-md text-[12px] font-semibold ${form.deliveryMode === mode ? "bg-white text-[#08788B] shadow-sm" : "text-slate-600"}`}>
              <Icon className="h-3.5 w-3.5" aria-hidden="true" />{mode === "Offline" ? "In person" : mode}
            </button>
          ))}
        </div>
        <div className="grid gap-3 sm:grid-cols-3">
          {online && <>
            <label className={label}>Platform<span className="text-rose-500">*</span>
              <select value={form.platform} onChange={(e) => set({ platform: e.target.value })} className={`${input} mt-1`}>
                <option value="">Choose…</option>
                {MEETING_PLATFORM_OPTIONS.map((p) => <option key={p.id} value={p.name}>{p.name}</option>)}
              </select>
            </label>
            <label className={`${label} ${inPerson ? "" : "sm:col-span-2"}`}>Meeting link{form.platform === "Zoom" && <span className="text-rose-500">*</span>}
              <input value={form.link} onChange={(e) => set({ link: e.target.value })} disabled={form.platform === "Jitsi"} className={`${input} mt-1`}
                placeholder={form.platform === "Jitsi" ? "Created automatically" : "https://…"} />
            </label>
          </>}
          {inPerson && (
            <label className={label}>Classroom<span className="text-rose-500">*</span>
              <input value={form.classroom} maxLength={100} onChange={(e) => set({ classroom: e.target.value })} className={`${input} mt-1`} placeholder="e.g. Lab 2" />
            </label>
          )}
        </div>
      </fieldset>

      <div className="space-y-2">
        <IssueList occurrences={check.data?.occurrences} loading={check.loading} error={check.error} />
        {!request && <p className="text-[12px] text-slate-500">Choose a batch, module, date, time and {online ? "platform" : "classroom"} to check availability.</p>}
        {isAdmin && outsideOnly && (
          <label className="flex items-center gap-2 text-[12px] text-slate-700">
            <input type="checkbox" checked={form.override} onChange={(e) => set({ override: e.target.checked })} className="accent-[#08788B]" />
            Schedule outside the mentor's free time anyway (institute admin)
          </label>
        )}
        {check.data?.mentorName && <p className="text-[12px] text-slate-500">Mentor for this module: <span className="font-semibold text-slate-700">{check.data.mentorName}</span></p>}
        {submitError && (
          <div role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[12px] text-rose-700">
            {submitError.message}
            {Array.isArray(submitError.details) && <div className="mt-2"><IssueList occurrences={submitError.details} compact /></div>}
          </div>
        )}
      </div>

      <div className="flex flex-wrap items-center justify-end gap-2 border-t border-[#E2E8F0] pt-3">
        {zoomNeedsLink && <span className="mr-auto text-[12px] text-amber-700">Zoom classes need the meeting link.</span>}
        <button type="button" onClick={onClose} className={ghost}>Cancel</button>
        <button type="submit" disabled={!request || saving || check.loading || blocked || zoomNeedsLink || Boolean(check.error)} className={primary}>
          {saving && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />}
          {Number(form.occurrences) > 1 ? `Schedule ${form.occurrences} classes` : "Schedule class"}
        </button>
      </div>
    </form>
  );
}

// ── Reschedule ───────────────────────────────────────────────────────────────────────────────

/** Moves a class to a new time. Opened from the class details or by dragging the class on the calendar. */
export function RescheduleDialog({ cls, target, isAdmin, onClose, onDone }) {
  return (
    <Modal open={Boolean(cls)} onClose={onClose} compact size="md" title="Reschedule class"
      description={cls ? `${cls.classTitle} · ${cls.batchName}. Now ${cls.date}, ${formatTime(cls.start)}–${formatTime(cls.end)}.` : undefined}>
      {cls && <RescheduleForm key={`${cls.liveClassId}-${JSON.stringify(target)}`} cls={cls} target={target} isAdmin={isAdmin} onClose={onClose} onDone={onDone} />}
    </Modal>
  );
}

function RescheduleForm({ cls, target, isAdmin, onClose, onDone }) {
  const [form, setForm] = useState({ date: target?.date ?? cls.date, start: target?.start ?? cls.start, end: target?.end ?? cls.end, reason: "", override: false });
  const set = (patch) => setForm((f) => ({ ...f, ...patch }));
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState(null);
  const moved = form.date !== cls.date || form.start !== cls.start || form.end !== cls.end;
  const timeOk = form.date && toMinutes(form.end) - toMinutes(form.start) >= 15;

  const request = moved && timeOk ? { date: form.date, start: form.start, end: form.end, version: cls.version, overrideAvailability: isAdmin && form.override, checkOnly: true } : null;
  const run = useMemo(() => (body) => coursePlanningApi.reschedule(cls.liveClassId, body), [cls.liveClassId]);
  const check = useServerCheck(request, run);
  const blocked = check.data && !check.data.canSchedule;
  const outsideOnly = blocked && check.data.occurrences.every((o) => o.issues.every((i) => i.severity !== "Block" || i.code === "OUTSIDE_AVAILABILITY"));

  const submit = async (e) => {
    e.preventDefault();
    if (!request || saving) return;
    setSaving(true);
    setError(null);
    try {
      await coursePlanningApi.reschedule(cls.liveClassId, { ...request, checkOnly: false, reason: form.reason.trim() });
      toast.success("Class rescheduled. Students are notified.");
      onDone?.();
      onClose();
    } catch (err) {
      setError(err);
    } finally {
      setSaving(false);
    }
  };

  return (
    <form onSubmit={submit} className="space-y-3">
      <div className="grid grid-cols-3 gap-2">
        <label className={label}>Date<input type="date" value={form.date} onChange={(e) => set({ date: e.target.value })} className={`${input} mt-1`} /></label>
        <label className={label}>Start<input type="time" step="900" value={form.start} onChange={(e) => {
          const duration = Math.max(15, toMinutes(form.end) - toMinutes(form.start));
          set({ start: e.target.value, end: plusMinutes(e.target.value, duration) });
        }} className={`${input} mt-1`} /></label>
        <label className={label}>End<input type="time" step="900" value={form.end} onChange={(e) => set({ end: e.target.value })} className={`${input} mt-1`} /></label>
      </div>
      <label className={label}>Reason<span className="text-rose-500">*</span>
        <textarea value={form.reason} maxLength={500} rows={2} onChange={(e) => set({ reason: e.target.value })}
          className="mt-1 w-full rounded-lg border border-[#E2E8F0] px-3 py-2 text-[13px] text-[#0F172A] outline-none focus:border-[#08788B]" placeholder="e.g. Mentor travelling; moved to Thursday" />
      </label>
      {moved ? <IssueList occurrences={check.data?.occurrences} loading={check.loading} error={check.error} /> : <p className="text-[12px] text-slate-500">Pick a new date or time.</p>}
      {isAdmin && outsideOnly && (
        <label className="flex items-center gap-2 text-[12px] text-slate-700">
          <input type="checkbox" checked={form.override} onChange={(e) => set({ override: e.target.checked })} className="accent-[#08788B]" />
          Move outside the mentor's free time anyway (institute admin)
        </label>
      )}
      {error && <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[12px] text-rose-700">{error.message}</p>}
      <div className="flex justify-end gap-2 border-t border-[#E2E8F0] pt-3">
        <button type="button" onClick={onClose} className={ghost}>Keep current time</button>
        <button type="submit" disabled={!request || saving || check.loading || blocked || Boolean(check.error) || form.reason.trim().length < 3} className={primary}>
          {saving && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />}Reschedule
        </button>
      </div>
    </form>
  );
}

// ── Cancel ───────────────────────────────────────────────────────────────────────────────────

export function CancelClassDialog({ cls, onClose, onDone }) {
  const [reason, setReason] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState(null);
  const close = () => { setReason(""); setError(null); onClose(); };
  const submit = async () => {
    setSaving(true);
    setError(null);
    try {
      await coursePlanningApi.cancelClass(cls.liveClassId, reason.trim());
      toast.success("Class cancelled. Students are notified.");
      onDone?.();
      close();
    } catch (err) {
      setError(err);
    } finally {
      setSaving(false);
    }
  };
  return (
    <Modal open={Boolean(cls)} onClose={close} compact size="sm" title="Cancel this class?"
      description={cls ? `${cls.classTitle} on ${cls.date} at ${formatTime(cls.start)}. Students are notified; the class stays in the history.` : undefined}
      footer={<div className="flex justify-end gap-2">
        <button type="button" onClick={close} className={ghost}>Keep class</button>
        <button type="button" onClick={submit} disabled={saving || reason.trim().length < 3}
          className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-rose-600 px-4 text-[13px] font-semibold text-white hover:bg-rose-700 disabled:opacity-50">
          {saving && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />}Cancel class
        </button>
      </div>}>
      <label className={label}>Reason<span className="text-rose-500">*</span>
        <textarea value={reason} maxLength={500} rows={2} onChange={(e) => setReason(e.target.value)} autoFocus
          className="mt-1 w-full rounded-lg border border-[#E2E8F0] px-3 py-2 text-[13px] text-[#0F172A] outline-none focus:border-[#08788B]" />
      </label>
      {error && <p role="alert" className="mt-2 rounded-lg bg-rose-50 px-3 py-2 text-[12px] text-rose-700">{error.message}</p>}
    </Modal>
  );
}

// ── History ──────────────────────────────────────────────────────────────────────────────────

export function ScheduleHistory({ liveClassId }) {
  const [state, setState] = useState({ id: null, rows: null, error: null });
  useEffect(() => {
    let active = true;
    coursePlanningApi.classHistory(liveClassId).then(
      (rows) => active && setState({ id: liveClassId, rows, error: null }),
      (error) => active && setState({ id: liveClassId, rows: null, error }));
    return () => { active = false; };
  }, [liveClassId]);

  if (state.id !== liveClassId) return <p className="text-[12px] text-slate-500">Loading history…</p>;
  if (state.error) return <p className="text-[12px] text-rose-600">{state.error.message}</p>;
  if (!state.rows.length) return <p className="text-[12px] text-slate-500">No schedule changes recorded (scheduled before history was kept).</p>;
  return (
    <ol className="space-y-1.5">
      {state.rows.map((h, i) => (
        <li key={i} className="flex gap-2 text-[12px]">
          <History className="mt-0.5 h-3.5 w-3.5 shrink-0 text-slate-400" aria-hidden="true" />
          <span className="min-w-0 text-slate-700">
            <span className="font-semibold">{h.changeType}</span>
            {h.changeType === "Rescheduled" && ` from ${h.fromDate} ${formatTime(h.fromStart)} to ${h.toDate} ${formatTime(h.toStart)}`}
            {h.changeType === "Scheduled" && ` for ${h.toDate} ${formatTime(h.toStart)}`}
            {h.reason && <span className="text-slate-500"> · {h.reason}</span>}
            <span className="block text-[11px] text-slate-400">{new Date(h.changedAtUtc.endsWith("Z") ? h.changedAtUtc : `${h.changedAtUtc}Z`).toLocaleString()}</span>
          </span>
        </li>
      ))}
    </ol>
  );
}
