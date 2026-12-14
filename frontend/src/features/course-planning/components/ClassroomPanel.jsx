import { useEffect, useMemo, useState } from "react";
import toast from "react-hot-toast";
import {
  AlertTriangle, BadgeCheck, CheckCircle2, Clock3, ExternalLink, Flag, Loader2, MapPin, PlayCircle, Radio, StopCircle, Users, Video,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import { coursePlanningApi } from "../services/coursePlanningApi";
import { formatHours, formatTime } from "../utils/planning";
import { FLAG_TEXT, VERIFICATION, localTime } from "../utils/teaching";
import { CorrectionForm } from "./TeachingHoursPanel";

const label = "block text-[12px] font-semibold text-[#64748B]";
const area = "mt-1 w-full rounded-lg border border-[#E2E8F0] px-3 py-2 text-[13px] text-[#0F172A] outline-none focus:border-[#08788B] focus:ring-2 focus:ring-[#08788B]/15";
const primary = "inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#08788B] px-4 text-[13px] font-semibold text-white hover:bg-[#066575] disabled:opacity-50";
const ghost = "h-9 rounded-lg border border-slate-300 px-4 text-[13px] font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-50";

const clockText = (ms) => {
  const total = Math.max(0, Math.floor(ms / 1000));
  const h = Math.floor(total / 3600);
  const m = Math.floor((total % 3600) / 60);
  const s = total % 60;
  return `${h ? `${h}:` : ""}${String(m).padStart(h ? 2 : 1, "0")}:${String(s).padStart(2, "0")}`;
};

/** Time since check-in, measured against the server clock (offset = server − device at load). */
function LiveTimer({ startedAtUtc, offset, className = "" }) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const id = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(id);
  }, []);
  return <span className={`tabular-nums ${className}`}>{clockText(now + offset - Date.parse(startedAtUtc))}</span>;
}

/** Loads one class's check-in view; `nonce` reloads it. Loading = the result belongs to another key. */
function useClassroom(liveClassId, nonce) {
  const key = liveClassId ? `${liveClassId}|${nonce}` : null;
  const [state, setState] = useState({ key: null, data: null, error: null, offset: 0 });
  useEffect(() => {
    if (!key) return undefined;
    let active = true;
    coursePlanningApi.classroom(liveClassId).then(
      (data) => active && setState({ key, data, error: null, offset: Date.parse(data.serverNowUtc) - Date.now() }),
      (error) => active && setState({ key, data: null, error, offset: 0 }));
    return () => { active = false; };
  }, [key, liveClassId]);
  return { ...state, loading: Boolean(key) && state.key !== key };
}

// ── Running class banner ─────────────────────────────────────────────────────────────────────

/** Shown above the page while the mentor has a class checked in. */
export function ActiveClassBanner({ refreshKey, onOpen }) {
  const [state, setState] = useState({ key: null, data: null, offset: 0 });
  useEffect(() => {
    let active = true;
    coursePlanningApi.activeSession().then(
      (data) => active && setState({ key: refreshKey, data, offset: data ? Date.parse(data.serverNowUtc) - Date.now() : 0 }),
      () => active && setState({ key: refreshKey, data: null, offset: 0 }));
    return () => { active = false; };
  }, [refreshKey]);

  const cls = state.data;
  if (!cls?.session) return null;
  return (
    <div role="status" className="mb-3 flex flex-wrap items-center gap-3 rounded-xl border border-[#08788B]/30 bg-[#E6F4F6] px-4 py-2.5">
      <span className="relative flex h-2.5 w-2.5" aria-hidden="true">
        <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-[#08788B] opacity-60" />
        <span className="relative inline-flex h-2.5 w-2.5 rounded-full bg-[#08788B]" />
      </span>
      <div className="min-w-0 flex-1">
        <p className="truncate text-[13px] font-bold text-[#065F6E]">Class in progress · {cls.classTitle}</p>
        <p className="truncate text-[12px] text-[#0F172A]/70">{cls.courseName} · {cls.batchName} · scheduled {formatTime(cls.start)}–{formatTime(cls.end)}</p>
      </div>
      <LiveTimer startedAtUtc={cls.session.startedAtUtc} offset={state.offset} className="text-[18px] font-bold text-[#065F6E]" />
      <button type="button" onClick={() => onOpen(cls.liveClassId)} className={primary}>
        <StopCircle className="h-4 w-4" aria-hidden="true" />Open &amp; end class
      </button>
    </div>
  );
}

// ── Class dialog: before / during / after ────────────────────────────────────────────────────

/** canCorrect: the signed-in mentor may ask for a time correction (institute staff decide on them instead). */
export function ClassroomDialog({ liveClassId, onClose, onChanged, canCorrect = false }) {
  const [nonce, setNonce] = useState(0);
  const room = useClassroom(liveClassId, nonce);
  const [ending, setEnding] = useState(false);
  const [correcting, setCorrecting] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(null);
  const cls = room.loading ? null : room.data;

  const close = () => { setEnding(false); setCorrecting(false); setError(null); onClose(); };
  const reload = () => { setNonce((n) => n + 1); onChanged?.(); };

  const start = async () => {
    setBusy(true);
    setError(null);
    try {
      await coursePlanningApi.startClass(liveClassId);
      toast.success("Class started. Your check-in time is recorded.");
      reload();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  };

  const session = cls?.session;
  const running = session && session.status !== "Ended";
  // Classes that ended without a check-in (held before Start Class existed, or ended elsewhere) are view-only.
  const startable = cls && !session && cls.classStatus !== "Completed" && cls.classStatus !== "Cancelled";
  const correctable = canCorrect && cls && (session ? session.status === "Ended" : cls.classStatus === "Completed");
  const title = !cls ? "Class" : correcting ? "Ask for a time correction" : ending ? "End class" : running ? "Class in progress" : startable ? "Start class" : "Class record";

  return (
    <Modal open={Boolean(liveClassId)} onClose={close} compact size={ending ? "lg" : "md"} title={title}
      description={cls ? `${cls.classTitle} · ${cls.courseName} · ${cls.batchName}` : undefined}
      footer={ending || correcting ? undefined : (
        <div className="flex flex-wrap items-center justify-end gap-2">
          <button type="button" onClick={close} className={ghost}>Close</button>
          {correctable && <button type="button" onClick={() => setCorrecting(true)} className={ghost}>Correct times</button>}
          {startable && (
            <button type="button" onClick={start} disabled={busy || !cls.canStart} className={primary}>
              {busy ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <PlayCircle className="h-4 w-4" aria-hidden="true" />}Start class
            </button>
          )}
          {cls?.canEnd && (
            <button type="button" onClick={() => setEnding(true)} className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-rose-600 px-4 text-[13px] font-semibold text-white hover:bg-rose-700">
              <StopCircle className="h-4 w-4" aria-hidden="true" />End class
            </button>
          )}
        </div>
      )}>
      {room.loading && <p className="flex items-center gap-2 text-[13px] text-slate-500"><Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />Loading class…</p>}
      {room.error && <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[13px] text-rose-700">{room.error.message}</p>}
      {cls && correcting && <CorrectionForm cls={cls} onClose={() => setCorrecting(false)} onSent={() => { setCorrecting(false); reload(); }} />}
      {cls && !correcting && (ending
        ? <EndClassForm cls={cls} offset={room.offset} onBack={() => setEnding(false)} onEnded={() => { setEnding(false); reload(); }} />
        : (
          <div className="space-y-3">
            <ClassFacts cls={cls} />
            {!session && !cls.canStart && cls.cannotStartReason && (
              <p className="flex items-start gap-2 rounded-lg bg-slate-50 px-3 py-2 text-[12px] text-slate-600">
                <Clock3 className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden="true" />{startable ? cls.cannotStartReason : `${cls.cannotStartReason} No check-in was recorded, so it doesn't count toward verified teaching hours.`}
              </p>
            )}
            {!session && cls.canStart && (
              <p className="text-[12px] text-slate-500">Starting records your check-in on the server clock and opens the class for students. End it here when you finish teaching.</p>
            )}
            {running && <RunningView cls={cls} offset={room.offset} />}
            {session?.status === "Ended" && <SessionSummary session={session} />}
            {error && <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[12px] text-rose-700">{error.message}</p>}
          </div>
        ))}
    </Modal>
  );
}

function ClassFacts({ cls }) {
  return (
    <dl className="grid grid-cols-[auto_minmax(0,1fr)] gap-x-3 gap-y-1 rounded-xl border border-[#E2E8F0] p-3 text-[12px]">
      <dt className="text-[#64748B]">Scheduled</dt><dd className="text-[#0F172A]">{cls.date} · {formatTime(cls.start)}–{formatTime(cls.end)}</dd>
      <dt className="text-[#64748B]">Module</dt><dd className="truncate text-[#0F172A]">{cls.moduleName || "—"}{cls.classType === "Revision" ? " · Revision" : ""}</dd>
      {cls.topicName && <><dt className="text-[#64748B]">Topic</dt><dd className="truncate text-[#0F172A]">{cls.topicName}</dd></>}
      <dt className="text-[#64748B]">Mode</dt>
      <dd className="flex flex-wrap items-center gap-x-3 text-[#0F172A]">
        {cls.deliveryMode !== "Offline" && <span className="inline-flex items-center gap-1"><Video className="h-3 w-3" aria-hidden="true" />{cls.meetingPlatform || "Online"}</span>}
        {cls.deliveryMode !== "Online" && <span className="inline-flex items-center gap-1"><MapPin className="h-3 w-3" aria-hidden="true" />{cls.classroom || "In person"}</span>}
        {cls.meetingLink && (
          <a href={cls.meetingLink} target="_blank" rel="noreferrer" className="inline-flex items-center gap-1 font-semibold text-[#08788B] hover:underline">
            Open meeting<ExternalLink className="h-3 w-3" aria-hidden="true" />
          </a>
        )}
      </dd>
    </dl>
  );
}

function AttendanceStrip({ attendance }) {
  if (!attendance) return null;
  const items = [
    ["Present", attendance.present, "text-emerald-700"],
    ["Late", attendance.late, "text-amber-700"],
    ["Absent", attendance.absent, "text-rose-700"],
    ["Not marked", attendance.pending, "text-slate-600"],
  ];
  return (
    <div className="rounded-xl border border-[#E2E8F0] p-3">
      <p className="mb-2 flex items-center gap-1.5 text-[12px] font-semibold text-[#64748B]"><Users className="h-3.5 w-3.5" aria-hidden="true" />Student attendance · {attendance.total} students</p>
      <div className="grid grid-cols-4 gap-2 text-center">
        {items.map(([name, value, cls]) => (
          <div key={name} className="rounded-lg bg-slate-50 py-1.5">
            <p className={`text-[16px] font-bold ${cls}`}>{value ?? 0}</p>
            <p className="text-[11px] text-[#64748B]">{name}</p>
          </div>
        ))}
      </div>
    </div>
  );
}

function RunningView({ cls, offset }) {
  const session = cls.session;
  const topics = cls.report?.topics ?? [];
  return (
    <>
      <div className="flex items-center gap-4 rounded-xl bg-[#E6F4F6] px-4 py-3">
        <Radio className="h-5 w-5 text-[#08788B]" aria-hidden="true" />
        <div className="min-w-0 flex-1">
          <p className="text-[12px] font-semibold text-[#065F6E]">Teaching time</p>
          <p className="text-[12px] text-[#0F172A]/70">Checked in at {localTime(session.startedAtUtc)}</p>
        </div>
        {session.status === "Active"
          ? <LiveTimer startedAtUtc={session.startedAtUtc} offset={offset} className="text-[26px] font-bold text-[#065F6E]" />
          : <span className="text-[12px] font-semibold text-amber-800">Check-out missed</span>}
      </div>
      {session.status === "MissedCheckout" && (
        <p className="flex items-start gap-2 rounded-lg bg-amber-50 px-3 py-2 text-[12px] text-amber-800">
          <AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden="true" />
          This class wasn&apos;t ended on time, so it is flagged for review. End it to file the completion report.
        </p>
      )}
      <AttendanceStrip attendance={cls.report?.attendance} />
      {topics.length > 0 && (
        <div className="rounded-xl border border-[#E2E8F0] p-3">
          <p className="mb-1.5 text-[12px] font-semibold text-[#64748B]">Module topics</p>
          <ul className="space-y-1 text-[12px]">
            {topics.map((t) => (
              <li key={t.topicId} className="flex items-center gap-2">
                {t.isCovered ? <CheckCircle2 className="h-3.5 w-3.5 text-emerald-600" aria-label="Covered" /> : <span className="h-3.5 w-3.5 rounded-full border border-slate-300" aria-label="Not covered yet" />}
                <span className={t.isCovered ? "text-slate-500" : "text-[#0F172A]"}>{t.topicNumber}. {t.topicName}</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </>
  );
}

function SessionSummary({ session }) {
  const v = VERIFICATION[session.verification] ?? VERIFICATION.Pending;
  return (
    <div className="space-y-2 rounded-xl border border-[#E2E8F0] p-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-[12px] font-semibold text-[#64748B]">Check-in record</p>
        <span className={`inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-[11px] font-semibold ${v.cls}`}>
          <BadgeCheck className="h-3 w-3" aria-hidden="true" />{v.text}
        </span>
      </div>
      <dl className="grid grid-cols-2 gap-2 text-[12px] sm:grid-cols-4">
        {[["Started", localTime(session.startedAtUtc)], ["Ended", localTime(session.endedAtUtc)],
          ["Taught", session.actualMinutes == null ? "—" : formatHours(session.actualMinutes)],
          ["Counts as", session.verification === "Verified" ? formatHours(session.creditedMinutes) : "After review"]].map(([k, val]) => (
          <div key={k} className="rounded-lg bg-slate-50 px-2 py-1.5"><dt className="text-[11px] text-[#64748B]">{k}</dt><dd className="font-semibold text-[#0F172A]">{val}</dd></div>
        ))}
      </dl>
      {session.flags.length > 0 && (
        <ul className="flex flex-wrap gap-1.5">
          {session.flags.map((f) => (
            <li key={f} className="inline-flex items-center gap-1 rounded-full bg-amber-50 px-2 py-0.5 text-[11px] font-semibold text-amber-800">
              <Flag className="h-3 w-3" aria-hidden="true" />{FLAG_TEXT[f] ?? f}
            </li>
          ))}
        </ul>
      )}
      {(session.notes || session.homework) && (
        <div className="space-y-1 text-[12px] text-slate-700">
          {session.notes && <p><span className="font-semibold">Notes:</span> {session.notes}</p>}
          {session.homework && <p><span className="font-semibold">Homework:</span> {session.homework}</p>}
        </div>
      )}
    </div>
  );
}

// ── End Class: completion form ───────────────────────────────────────────────────────────────

function EndClassForm({ cls, offset, onBack, onEnded }) {
  const topics = useMemo(() => cls.report?.topics ?? [], [cls]);
  const [selected, setSelected] = useState(() => {
    const own = topics.find((t) => t.topicName === cls.topicName && !t.isCovered);
    return new Set(own ? [own.topicId] : []);
  });
  const [status, setStatus] = useState("PartiallyCompleted");
  const [remarks, setRemarks] = useState("");
  const [notes, setNotes] = useState("");
  const [homework, setHomework] = useState("");
  const [followUp, setFollowUp] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState(null);

  const pending = topics.filter((t) => !t.isCovered && !selected.has(t.topicId));
  const toggle = (id) => setSelected((s) => { const n = new Set(s); if (n.has(id)) n.delete(id); else n.add(id); return n; });
  const needsTopics = topics.length > 0 && selected.size === 0;

  const submit = async () => {
    setSaving(true);
    setError(null);
    try {
      const result = await coursePlanningApi.endClass(cls.liveClassId, {
        status, topicIds: [...selected], remarks: remarks.trim() || null, notes: notes.trim() || null,
        homework: homework.trim() || null, followUpRequired: followUp,
      });
      const verified = result?.session?.verification === "Verified";
      toast.success(verified ? "Class ended. Teaching time verified." : "Class ended. The session is waiting for review.");
      onEnded();
    } catch (err) {
      setError(err);
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="space-y-3">
      <div className="grid grid-cols-3 gap-2 text-[12px]">
        <div className="rounded-lg bg-slate-50 px-3 py-2"><p className="text-[11px] text-[#64748B]">Started</p><p className="font-semibold">{localTime(cls.session.startedAtUtc)}</p></div>
        <div className="rounded-lg bg-slate-50 px-3 py-2"><p className="text-[11px] text-[#64748B]">Ends</p><p className="font-semibold">On submit (server time)</p></div>
        <div className="rounded-lg bg-[#E6F4F6] px-3 py-2"><p className="text-[11px] text-[#065F6E]">Duration so far</p>
          {cls.session.status === "Active"
            ? <LiveTimer startedAtUtc={cls.session.startedAtUtc} offset={offset} className="font-bold text-[#065F6E]" />
            : <p className="font-semibold text-amber-800">Check-out missed</p>}
        </div>
      </div>

      {cls.report && !cls.report.canSubmit && cls.report.cannotSubmitReason && (
        <p className="rounded-lg bg-amber-50 px-3 py-2 text-[12px] text-amber-800">{cls.report.cannotSubmitReason}</p>
      )}

      <fieldset>
        <legend className={label}>Completion<span className="text-rose-500">*</span></legend>
        <div className="mt-1 grid grid-cols-2 gap-1 rounded-lg bg-slate-100 p-1">
          {[["FullyCompleted", "All planned topics done"], ["PartiallyCompleted", "Partly completed"]].map(([value, text]) => (
            <label key={value} className={`cursor-pointer rounded-md px-3 py-1.5 text-center text-[12px] font-semibold ${status === value ? "bg-white text-[#08788B] shadow-sm" : "text-slate-600"}`}>
              <input type="radio" name="completion" value={value} checked={status === value} onChange={() => setStatus(value)} className="sr-only" />{text}
            </label>
          ))}
        </div>
      </fieldset>

      {topics.length > 0 && (
        <fieldset className="rounded-xl border border-[#E2E8F0] p-3">
          <legend className="px-1 text-[12px] font-semibold text-[#64748B]">Topics covered in this class<span className="text-rose-500">*</span></legend>
          <ul className="grid gap-1 sm:grid-cols-2">
            {topics.map((t) => (
              <li key={t.topicId}>
                <label className={`flex items-center gap-2 rounded-md px-1.5 py-1 text-[12px] ${t.isCovered ? "text-slate-400" : "text-[#0F172A] hover:bg-slate-50"}`}>
                  <input type="checkbox" checked={selected.has(t.topicId)} onChange={() => toggle(t.topicId)} className="h-3.5 w-3.5 accent-[#08788B]" />
                  <span className="truncate">{t.topicNumber}. {t.topicName}{t.isCovered ? " (already covered)" : ""}{t.isMandatory ? "" : " · optional"}</span>
                </label>
              </li>
            ))}
          </ul>
          <p className="mt-2 text-[11px] text-[#64748B]">
            {pending.length === 0 ? "No topics left in this module after this class." : `Still pending after this class: ${pending.map((t) => t.topicName).join(", ")}.`}
          </p>
        </fieldset>
      )}

      <AttendanceStrip attendance={cls.report?.attendance} />

      <div className="grid gap-3 sm:grid-cols-2">
        <label className={label}>Class notes
          <textarea value={notes} onChange={(e) => setNotes(e.target.value)} maxLength={2000} rows={2} className={area} />
        </label>
        <label className={label}>Homework or assignment
          <textarea value={homework} onChange={(e) => setHomework(e.target.value)} maxLength={1000} rows={2} className={area} />
        </label>
      </div>
      <label className={label}>Remarks for the completion report
        <textarea value={remarks} onChange={(e) => setRemarks(e.target.value)} maxLength={2000} rows={2} className={area}
          placeholder={status === "PartiallyCompleted" ? "What is left, and why" : ""} />
      </label>
      <label className="flex items-center gap-2 text-[13px] text-[#0F172A]">
        <input type="checkbox" checked={followUp} onChange={(e) => setFollowUp(e.target.checked)} className="h-4 w-4 accent-[#08788B]" />
        A follow-up class is needed
      </label>

      {error && <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[12px] text-rose-700">{error.message}</p>}

      <div className="flex flex-wrap items-center justify-end gap-2 border-t border-[#E2E8F0] pt-3">
        <button type="button" onClick={onBack} disabled={saving} className={ghost}>Back</button>
        <button type="button" onClick={submit} disabled={saving || needsTopics}
          className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-rose-600 px-4 text-[13px] font-semibold text-white hover:bg-rose-700 disabled:opacity-50">
          {saving ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <StopCircle className="h-4 w-4" aria-hidden="true" />}End class &amp; submit
        </button>
      </div>
    </div>
  );
}
