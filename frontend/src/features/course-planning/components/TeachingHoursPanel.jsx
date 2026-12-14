import { useState } from "react";
import toast from "react-hot-toast";
import { ClipboardCheck, Clock3, Loader2, Plus, Timer } from "lucide-react";
import Modal from "@shared/components/Modal";
import { coursePlanningApi } from "../services/coursePlanningApi";
import { teachingApi } from "../services/teachingApi";
import { ACTIVITIES, FLAG_TEXT, REVIEW_STATUS, VERIFICATION, dayLabel, localTime, timeInput, useLoad } from "../utils/teaching";
import { formatHours, formatTime, isoDate } from "../utils/planning";
import { Card, CardHeader, EmptyState, SelectField } from "./PlanningUi";

const input = "mt-1 h-9 w-full rounded-lg border border-[#E2E8F0] px-3 text-[13px] text-[#0F172A] outline-none focus:border-[#08788B] focus:ring-2 focus:ring-[#08788B]/15";
const area = "mt-1 w-full rounded-lg border border-[#E2E8F0] px-3 py-2 text-[13px] text-[#0F172A] outline-none focus:border-[#08788B] focus:ring-2 focus:ring-[#08788B]/15";
const label = "block text-[12px] font-semibold text-[#64748B]";
const primary = "inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#08788B] px-4 text-[13px] font-semibold text-white hover:bg-[#066575] disabled:opacity-50";
const ghost = "h-9 rounded-lg border border-slate-300 px-4 text-[13px] font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-50";

const ALL = { all: true };
const loadCorrections = () => teachingApi.myCorrections();

const monthRange = (month) => {
  const [y, m] = month.split("-").map(Number);
  return { from: isoDate(new Date(y, m - 1, 1)), to: isoDate(new Date(y, m, 0)) };
};

function Badge({ value }) {
  return <span className={`shrink-0 rounded-full px-2 py-0.5 text-[11px] font-semibold ${value?.cls ?? "bg-slate-100 text-slate-600"}`}>{value?.text ?? "—"}</span>;
}

function Section({ Icon, title, subtitle, action, res, empty, children }) {
  return (
    <Card>
      <CardHeader Icon={Icon} title={title} subtitle={subtitle} action={action} />
      {res.error ? <p role="alert" className="mx-4 mb-4 rounded-lg bg-rose-50 px-3 py-2 text-[13px] text-rose-700">{res.error.message}</p>
        : !res.data ? <div className="mx-4 mb-4 h-20 animate-pulse rounded-lg bg-slate-100" />
          : empty ? <div className="px-4 pb-4"><EmptyState {...empty} /></div>
            : <ul className={`divide-y divide-[#E2E8F0] border-t border-[#E2E8F0] ${res.loading ? "opacity-60" : ""}`}>{children}</ul>}
    </Card>
  );
}

/** The mentor's own month: class sessions, correction requests and additional academic work. */
export default function TeachingHoursPanel({ refreshKey, onOpenClass }) {
  const [month, setMonth] = useState(() => isoDate(new Date()).slice(0, 7));
  const [adding, setAdding] = useState(false);
  const [withdrawing, setWithdrawing] = useState(null); // { kind, id, title }
  const range = month ? monthRange(month) : null;

  const hours = useLoad(range && { ...range, refreshKey }, coursePlanningApi.teachingHours);
  const work = useLoad(range, teachingApi.myWork);
  const corrections = useLoad({ ...ALL, refreshKey }, loadCorrections);

  const approvedWork = (work.data ?? []).filter((w) => w.status === "Approved").reduce((sum, w) => sum + w.minutes, 0);
  const waiting = (hours.data?.pendingMinutes ?? 0) + (hours.data?.flaggedMinutes ?? 0);
  const totals = [
    ["Verified teaching", hours.data && formatHours(hours.data.verifiedMinutes)],
    ["Waiting for review", hours.data && formatHours(waiting)],
    ["Approved other work", work.data && formatHours(approvedWork)],
    ["Total approved", hours.data && work.data && formatHours(hours.data.verifiedMinutes + approvedWork)],
  ];

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <label className={label}>Month<input type="month" value={month} onChange={(e) => setMonth(e.target.value)} className={`${input} w-44`} /></label>
        <p className="max-w-md text-[12px] text-[#64748B]">Teaching hours come from Start Class and End Class. They are separate from your employee attendance.</p>
      </div>
      <dl className="grid grid-cols-2 gap-px overflow-hidden rounded-xl border border-[#E2E8F0] bg-[#E2E8F0] lg:grid-cols-4">
        {totals.map(([name, value]) => <div key={name} className="bg-white px-4 py-3"><dt className="text-[12px] text-[#64748B]">{name}</dt><dd className="text-[18px] font-bold tabular-nums">{value ?? "—"}</dd></div>)}
      </dl>

      <div className="grid items-start gap-4 xl:grid-cols-2">
        <Section Icon={Timer} title="Classes taught" subtitle="Open a class to ask for a time correction" res={hours}
          empty={hours.data?.rows.length === 0 && { title: "No classes taught this month", text: "Classes appear here once you start them." }}>
          {hours.data?.rows.map((s) => (
            <li key={s.classSessionId} className="flex items-center gap-3 px-4 py-2.5">
              <div className="min-w-0 flex-1">
                <button type="button" onClick={() => onOpenClass(s.liveClassId)} className="block max-w-full truncate text-left text-[13px] font-semibold text-[#0F172A] hover:text-[#08788B] hover:underline">{s.classTitle}</button>
                <p className="text-[12px] text-[#64748B]">{dayLabel(s.date)} · {localTime(s.startedAtUtc)}–{localTime(s.endedAtUtc)}{s.actualMinutes != null ? ` · ${formatHours(s.actualMinutes)}` : ""}</p>
                {s.flags.length > 0 && <p className="text-[12px] text-amber-800">{s.flags.map((f) => FLAG_TEXT[f] ?? f).join(" · ")}</p>}
                {s.reviewNote && <p className="break-words text-[12px] text-slate-700">Institute: {s.reviewNote}</p>}
              </div>
              <Badge value={VERIFICATION[s.verification]} />
            </li>
          ))}
        </Section>

        <div className="space-y-4">
          <Section Icon={ClipboardCheck} title="Additional work" subtitle="Counts after the institute approves it" res={work}
            action={<button type="button" onClick={() => setAdding(true)} className="inline-flex h-8 shrink-0 items-center gap-1 rounded-lg bg-[#08788B] px-3 text-[12px] font-semibold text-white hover:bg-[#066575]"><Plus className="h-3.5 w-3.5" aria-hidden="true" />Add work</button>}
            empty={work.data?.length === 0 && { title: "Nothing logged this month", text: "Add evaluation, doubt sessions or content preparation here." }}>
            {work.data?.map((w) => (
              <li key={w.workLogId} className="flex items-start gap-3 px-4 py-2.5">
                <div className="min-w-0 flex-1">
                  <p className="text-[13px] font-semibold text-[#0F172A]">{ACTIVITIES[w.activity] ?? w.activity} · {formatHours(w.minutes)}</p>
                  <p className="break-words text-[12px] text-[#64748B]">{dayLabel(w.date)} · {w.description}</p>
                  {w.reviewNote && <p className="break-words text-[12px] text-slate-700">Institute: {w.reviewNote}</p>}
                  {w.status === "Pending" && <button type="button" onClick={() => setWithdrawing({ kind: "work", id: w.workLogId, title: ACTIVITIES[w.activity] ?? w.activity })} className="mt-0.5 text-[12px] font-semibold text-rose-700 hover:underline">Withdraw</button>}
                </div>
                <Badge value={REVIEW_STATUS[w.status]} />
              </li>
            ))}
          </Section>

          <Section Icon={Clock3} title="Time corrections" subtitle="All your requests, newest first" res={corrections}
            empty={corrections.data?.length === 0 && { title: "No correction requests" }}>
            {corrections.data?.map((c) => (
              <li key={c.correctionId} className="flex items-start gap-3 px-4 py-2.5">
                <div className="min-w-0 flex-1">
                  <p className="truncate text-[13px] font-semibold text-[#0F172A]">{c.classTitle}</p>
                  <p className="text-[12px] text-[#64748B]">{dayLabel(c.date)} · asked for {localTime(c.requestedStartUtc)}–{localTime(c.requestedEndUtc)} ({formatHours(c.requestedMinutes)})</p>
                  {c.reviewNote && <p className="break-words text-[12px] text-slate-700">Institute: {c.reviewNote}</p>}
                  {c.status === "Pending" && <button type="button" onClick={() => setWithdrawing({ kind: "correction", id: c.correctionId, title: c.classTitle })} className="mt-0.5 text-[12px] font-semibold text-rose-700 hover:underline">Withdraw</button>}
                </div>
                <Badge value={REVIEW_STATUS[c.status]} />
              </li>
            ))}
          </Section>
        </div>
      </div>

      <Modal open={adding} onClose={() => setAdding(false)} compact size="sm" title="Add additional work" description="The institute reviews it before it counts.">
        {adding && <WorkForm onClose={() => setAdding(false)} onSaved={work.reload} />}
      </Modal>
      <Modal open={Boolean(withdrawing)} onClose={() => setWithdrawing(null)} compact size="sm" title="Withdraw this request?" description={withdrawing?.title}>
        {withdrawing && <WithdrawForm item={withdrawing} onClose={() => setWithdrawing(null)} onDone={() => { work.reload(); corrections.reload(); }} />}
      </Modal>
    </div>
  );
}

/** Runs one save with a busy flag; the form stays open with the message when it fails. */
function useSave(run, onDone) {
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState(null);
  const save = async (event) => {
    event?.preventDefault();
    setSaving(true);
    setError(null);
    try {
      await run();
      onDone();
    } catch (err) {
      setError(err);
      setSaving(false);
    }
  };
  return { saving, error, save };
}

function Footer({ saving, error, disabled, onClose, submit, danger }) {
  return (
    <>
      {error && <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[12px] text-rose-700">{error.message}</p>}
      <div className="flex justify-end gap-2">
        <button type="button" onClick={onClose} className={ghost}>Back</button>
        <button type="submit" disabled={saving || disabled} className={danger ? primary.replace("bg-[#08788B]", "bg-rose-600").replace("hover:bg-[#066575]", "hover:bg-rose-700") : primary}>
          {saving && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />}{submit}
        </button>
      </div>
    </>
  );
}

function WithdrawForm({ item, onClose, onDone }) {
  const form = useSave(
    () => (item.kind === "work" ? teachingApi.withdrawWork(item.id) : teachingApi.withdrawCorrection(item.id)),
    () => { toast.success("Request withdrawn."); onDone(); onClose(); },
  );
  return (
    <form onSubmit={form.save} className="space-y-3">
      <p className="text-[13px] text-slate-700">The institute will no longer review it. You can send a new one later.</p>
      <Footer {...form} onClose={onClose} submit="Withdraw" danger />
    </form>
  );
}

function WorkForm({ onClose, onSaved }) {
  const today = isoDate(new Date());
  const [values, setValues] = useState({ activity: "AssessmentEvaluation", date: today, hours: "1", minutes: "0", description: "" });
  const set = (patch) => setValues((v) => ({ ...v, ...patch }));
  const total = Number(values.hours || 0) * 60 + Number(values.minutes || 0);
  const form = useSave(
    () => teachingApi.addWork({ activity: values.activity, date: values.date, minutes: total, description: values.description.trim() }),
    () => { toast.success("Work sent for approval."); onSaved(); onClose(); },
  );
  return (
    <form onSubmit={form.save} className="space-y-3">
      <SelectField label="Kind of work" value={values.activity} onChange={(activity) => set({ activity })}>
        {Object.entries(ACTIVITIES).map(([value, text]) => <option key={value} value={value}>{text}</option>)}
      </SelectField>
      <div className="grid grid-cols-[minmax(0,1fr)_5rem_5rem] gap-3">
        <label className={label}>Date<input type="date" max={today} value={values.date} onChange={(e) => set({ date: e.target.value })} className={input} required /></label>
        <label className={label}>Hours<input type="number" min={0} max={12} step={1} value={values.hours} onChange={(e) => set({ hours: e.target.value })} className={input} /></label>
        <label className={label}>Minutes<input type="number" min={0} max={59} step={1} value={values.minutes} onChange={(e) => set({ minutes: e.target.value })} className={input} /></label>
      </div>
      <label className={label}>What did you do?
        <textarea rows={3} maxLength={500} value={values.description} onChange={(e) => set({ description: e.target.value })} className={area} />
      </label>
      <Footer {...form} onClose={onClose} submit="Send for approval" disabled={!values.date || !Number.isInteger(total) || total < 5 || total > 720 || values.description.trim().length < 3} />
    </form>
  );
}

/** Asks the institute to record other start and end times for a class that was held. */
export function CorrectionForm({ cls, onClose, onSent }) {
  const [start, setStart] = useState(() => timeInput(cls.session?.startedAtUtc) || cls.start);
  const [end, setEnd] = useState(() => timeInput(cls.session?.endedAtUtc) || cls.end);
  const [reason, setReason] = useState("");
  const form = useSave(
    () => teachingApi.requestCorrection(cls.liveClassId, { start, end, reason: reason.trim() }),
    () => { toast.success("Correction sent for review."); onSent(); },
  );
  return (
    <form onSubmit={form.save} className="space-y-3">
      <p className="text-[12px] text-[#64748B]">{dayLabel(cls.date)} · scheduled {formatTime(cls.start)}–{formatTime(cls.end)}. The recorded times stay until the institute approves.</p>
      <div className="grid grid-cols-2 gap-3">
        <label className={label}>Actual start<input type="time" value={start} onChange={(e) => setStart(e.target.value)} className={input} required /></label>
        <label className={label}>Actual end<input type="time" value={end} onChange={(e) => setEnd(e.target.value)} className={input} required /></label>
      </div>
      {start && end && end <= start && <p className="text-[12px] text-rose-700">The end time must be after the start time.</p>}
      <label className={label}>Why is a correction needed?
        <textarea rows={3} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} className={area} />
      </label>
      <Footer {...form} onClose={onClose} submit="Send for review" disabled={!start || !end || end <= start || reason.trim().length < 3} />
    </form>
  );
}
