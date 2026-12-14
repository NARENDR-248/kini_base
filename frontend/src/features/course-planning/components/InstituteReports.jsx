import { useState } from "react";
import toast from "react-hot-toast";
import { CalendarClock, Download, FileText, Loader2, Search, UserCheck, Users } from "lucide-react";
import Modal from "@shared/components/Modal";
import { exportCSV, exportPDF } from "@features/hr/components/hrExport";
import { coursePlanningApi } from "../services/coursePlanningApi";
import { teachingApi } from "../services/teachingApi";
import { OUTCOME, VERIFICATION, dayLabel, useLoad } from "../utils/teaching";
import { formatHours, formatTime, isoDate } from "../utils/planning";
import { Card, CardHeader, EmptyState } from "./PlanningUi";

const field = "h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-[13px] text-[#0F172A] outline-none focus:border-[#08788B] focus:ring-2 focus:ring-[#08788B]/15";
const small = "inline-flex h-8 items-center gap-1 rounded-lg border border-slate-300 bg-white px-2.5 text-[12px] font-semibold text-slate-700 hover:bg-slate-50 disabled:opacity-50";
const hoursNumber = (minutes) => (minutes / 60).toFixed(2);

function ExportButtons({ disabled, onCsv, onPdf }) {
  return (
    <div className="flex shrink-0 gap-2">
      <button type="button" className={small} disabled={disabled} onClick={onCsv}><Download className="h-3.5 w-3.5" aria-hidden="true" />CSV</button>
      <button type="button" className={small} disabled={disabled} onClick={onPdf}><FileText className="h-3.5 w-3.5" aria-hidden="true" />PDF</button>
    </div>
  );
}

// ── Classes ──────────────────────────────────────────────────────────────────────────────────

const PAGE = 50;

/** Every class in the range with what happened to it. */
export function InstituteClasses({ overview, onOpen, onReschedule, onCancel, canChange }) {
  const [outcome, setOutcome] = useState("");
  const [shown, setShown] = useState(PAGE);
  const classes = overview.classes.filter((c) => !outcome || c.outcome === outcome);
  const counts = overview.classes.reduce((acc, c) => { acc[c.outcome] = (acc[c.outcome] ?? 0) + 1; return acc; }, {});

  const table = () => ({
    filename: `classes-${overview.from}-to-${overview.to}`,
    headers: ["Date", "Start", "End", "Class", "Mentor", "Course", "Batch", "Module", "Status", "Scheduled hours", "Taught hours", "Verified hours"],
    rows: classes.map((c) => [c.date, c.start, c.end, c.classTitle, c.mentorName, c.courseName, c.batchName, c.moduleName ?? "", OUTCOME[c.outcome]?.text ?? c.outcome,
      hoursNumber(c.scheduledMinutes), c.actualMinutes == null ? "" : hoursNumber(c.actualMinutes), hoursNumber(c.verifiedMinutes)]),
  });

  return (
    <Card>
      <CardHeader Icon={CalendarClock} title="Classes" subtitle={`${classes.length} of ${overview.classes.length} in this period`}
        action={<ExportButtons disabled={!classes.length} onCsv={() => exportCSV(table())}
          onPdf={() => exportPDF({
            filename: table().filename, title: "Classes", subtitle: `${overview.from} to ${overview.to} · ${classes.length} classes`,
            headers: ["Date", "Time", "Class", "Mentor", "Batch", "Status"],
            rows: classes.map((c) => [c.date, `${c.start}-${c.end}`, c.classTitle, c.mentorName, c.batchName, OUTCOME[c.outcome]?.text ?? c.outcome]),
          })} />} />
      <div className="flex flex-wrap gap-1.5 px-4 pb-3" role="group" aria-label="Filter by status">
        {[["", "All"], ...Object.entries(OUTCOME).filter(([k]) => counts[k]).map(([k, v]) => [k, v.text])].map(([value, text]) => (
          <button key={value || "all"} type="button" aria-pressed={outcome === value} onClick={() => { setOutcome(value); setShown(PAGE); }}
            className={`rounded-full px-3 py-1 text-[12px] font-semibold ${outcome === value ? "bg-[#08788B] text-white" : "bg-slate-100 text-slate-700 hover:bg-slate-200"}`}>
            {text}{value ? ` ${counts[value]}` : ""}
          </button>
        ))}
      </div>
      {classes.length === 0 ? <div className="px-4 pb-4"><EmptyState title="No classes here" text="Try another date range or filter." /></div> : (
        <ul className="divide-y divide-[#E2E8F0] border-t border-[#E2E8F0]">
          {classes.slice(0, shown).map((c) => (
            <li key={c.liveClassId} className="flex flex-wrap items-center gap-x-4 gap-y-2 px-4 py-2.5">
              <div className="w-28 shrink-0 text-[12px] tabular-nums"><p className="font-semibold text-[#0F172A]">{dayLabel(c.date)}</p><p className="text-[#64748B]">{formatTime(c.start)}–{formatTime(c.end)}</p></div>
              <div className="min-w-0 flex-1 basis-48">
                {onOpen ? <button type="button" onClick={() => onOpen(c)} className="block max-w-full truncate text-left text-[13px] font-semibold text-[#0F172A] hover:text-[#08788B] hover:underline">{c.classTitle}</button>
                  : <p className="truncate text-[13px] font-semibold text-[#0F172A]">{c.classTitle}</p>}
                <p className="truncate text-[12px] text-[#64748B]">{c.mentorName} · {c.courseName} · {c.batchName}{c.deliveryMode !== "Online" && c.classroom ? ` · ${c.classroom}` : ""}</p>
              </div>
              <div className="flex shrink-0 flex-wrap items-center gap-1.5">
                {c.verification && <span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${VERIFICATION[c.verification]?.cls}`}>{c.verification === "Verified" ? `${formatHours(c.verifiedMinutes)} verified` : VERIFICATION[c.verification]?.text}</span>}
                <span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${OUTCOME[c.outcome]?.cls}`}>{OUTCOME[c.outcome]?.text ?? c.outcome}</span>
                {canChange && c.canChange && <>
                  <button type="button" className={small} onClick={() => onReschedule(c)} aria-label={`Reschedule ${c.classTitle}`}>Reschedule</button>
                  <button type="button" className="h-8 rounded-lg px-2 text-[12px] font-semibold text-rose-700 hover:bg-rose-50" onClick={() => onCancel(c)} aria-label={`Cancel ${c.classTitle}`}>Cancel</button>
                </>}
              </div>
            </li>
          ))}
        </ul>
      )}
      {classes.length > shown && <div className="border-t border-[#E2E8F0] p-3 text-center"><button type="button" className={small} onClick={() => setShown((n) => n + PAGE)}>Show more ({classes.length - shown} left)</button></div>}
    </Card>
  );
}

// ── Workload ─────────────────────────────────────────────────────────────────────────────────

/** Teaching and approved academic work per mentor. */
export function InstituteWorkload({ overview }) {
  const rows = overview.mentors;
  const work = overview.includesAdditionalWork;
  const extra = (m) => m.assessmentMinutes + m.doubtMinutes + m.preparationMinutes + m.otherMinutes;
  const filename = `mentor-workload-${overview.from}-to-${overview.to}`;
  const csv = () => exportCSV({
    filename,
    headers: ["Mentor", "Completed classes", "Upcoming", "Missed", "Cancelled", "Scheduled hours", "Taught hours", "Verified teaching hours", "Awaiting verification hours",
      ...(work ? ["Assessment evaluation hours", "Doubt clarification hours", "Content preparation hours", "Other approved hours", "Total approved academic hours"] : [])],
    rows: rows.map((m) => [m.mentorName, m.completedClasses, m.upcomingClasses, m.missedClasses, m.cancelledClasses, hoursNumber(m.scheduledMinutes), hoursNumber(m.actualMinutes),
      hoursNumber(m.verifiedMinutes), hoursNumber(m.unverifiedMinutes),
      ...(work ? [hoursNumber(m.assessmentMinutes), hoursNumber(m.doubtMinutes), hoursNumber(m.preparationMinutes), hoursNumber(m.otherMinutes), hoursNumber(m.totalApprovedMinutes)] : [])]),
  });
  const pdf = () => exportPDF({
    filename, title: "Mentor workload", subtitle: `${overview.from} to ${overview.to} · hours`,
    headers: ["Mentor", "Completed", "Missed", "Taught", "Verified", ...(work ? ["Other approved", "Total approved"] : [])],
    rows: rows.map((m) => [m.mentorName, m.completedClasses, m.missedClasses, hoursNumber(m.actualMinutes), hoursNumber(m.verifiedMinutes),
      ...(work ? [hoursNumber(extra(m)), hoursNumber(m.totalApprovedMinutes)] : [])]),
  });

  const columns = [
    ["Completed", (m) => m.completedClasses], ["Missed", (m) => m.missedClasses], ["Cancelled", (m) => m.cancelledClasses],
    ["Scheduled", (m) => formatHours(m.scheduledMinutes)], ["Taught", (m) => formatHours(m.actualMinutes)], ["Verified", (m) => formatHours(m.verifiedMinutes)],
    ["Awaiting", (m) => formatHours(m.unverifiedMinutes)],
    ...(work ? [["Other work", (m) => formatHours(extra(m))], ["Total approved", (m) => formatHours(m.totalApprovedMinutes)]] : []),
  ];
  return (
    <Card>
      <CardHeader Icon={Users} title="Mentor workload" subtitle={work ? "Total approved = verified teaching + approved additional work" : "Additional work isn't linked to a course or batch, so it is left out here"}
        action={<ExportButtons disabled={!rows.length} onCsv={csv} onPdf={pdf} />} />
      {rows.length === 0 ? <div className="px-4 pb-4"><EmptyState title="No mentors to show" text="No mentor has classes for these filters." /></div> : (
        <>
          <table className="hidden w-full border-t border-[#E2E8F0] text-[13px] lg:table">
            <thead><tr className="bg-slate-50 text-left text-[12px] text-[#64748B]">
              <th scope="col" className="px-4 py-2 font-semibold">Mentor</th>
              {columns.map(([name]) => <th key={name} scope="col" className="px-3 py-2 text-right font-semibold">{name}</th>)}
            </tr></thead>
            <tbody className="divide-y divide-[#E2E8F0]">
              {rows.map((m) => (
                <tr key={m.mentorId}>
                  <th scope="row" className="px-4 py-2.5 text-left font-semibold text-[#0F172A]">{m.mentorName}</th>
                  {columns.map(([name, value], i) => <td key={name} className={`px-3 py-2.5 text-right tabular-nums ${i === columns.length - 1 && work ? "font-bold text-[#08788B]" : "text-slate-700"}`}>{value(m)}</td>)}
                </tr>
              ))}
            </tbody>
          </table>
          <ul className="divide-y divide-[#E2E8F0] border-t border-[#E2E8F0] lg:hidden">
            {rows.map((m) => (
              <li key={m.mentorId} className="px-4 py-3">
                <p className="text-[14px] font-semibold text-[#0F172A]">{m.mentorName}</p>
                <dl className="mt-1.5 grid grid-cols-3 gap-x-3 gap-y-1.5 text-[12px]">
                  {columns.map(([name, value]) => <div key={name}><dt className="text-[#64748B]">{name}</dt><dd className="font-semibold tabular-nums text-[#0F172A]">{value(m)}</dd></div>)}
                </dl>
              </li>
            ))}
          </ul>
        </>
      )}
    </Card>
  );
}

// ── Mentor availability ──────────────────────────────────────────────────────────────────────

const ranges = (list) => list.map((r) => `${formatTime(r.start)}–${formatTime(r.end)}`).join(", ");

/** Free time and classes of every mentor on one day, and who is free at a chosen time. */
export function InstituteAvailability() {
  const [date, setDate] = useState(() => isoDate(new Date()));
  const [start, setStart] = useState("");
  const [end, setEnd] = useState("");
  const asked = Boolean(start && end && end > start);
  const day = useLoad(date ? { date, start: asked ? start : "", end: asked ? end : "" } : null, teachingApi.mentorDay);
  const data = day.data;
  const free = asked && data ? data.mentors.filter((m) => m.freeForTime).length : 0;

  return (
    <Card>
      <CardHeader Icon={UserCheck} title="Mentor availability" subtitle="Free time is when classes can be scheduled; it is not attendance" />
      <div className="flex flex-wrap items-end gap-3 px-4 pb-3">
        <label className="text-[12px] font-semibold text-[#64748B]">Day<input type="date" value={date} onChange={(e) => setDate(e.target.value)} className={`${field} mt-1 block`} /></label>
        <label className="text-[12px] font-semibold text-[#64748B]">Free from<input type="time" value={start} onChange={(e) => setStart(e.target.value)} className={`${field} mt-1 block`} /></label>
        <label className="text-[12px] font-semibold text-[#64748B]">Until<input type="time" value={end} onChange={(e) => setEnd(e.target.value)} className={`${field} mt-1 block`} /></label>
        <p className="flex h-9 items-center gap-1.5 text-[12px] text-[#64748B]" role="status">
          {start && end && end <= start ? "The end time must be after the start time." : asked && data && !day.loading ? <><Search className="h-3.5 w-3.5" aria-hidden="true" />{free} of {data.mentors.length} mentors free then</> : ""}
        </p>
      </div>
      {data?.holiday && <p className="mx-4 mb-3 rounded-lg bg-rose-50 px-3 py-2 text-[12px] text-rose-700">Institute holiday: {data.holiday}. Classes can&apos;t be scheduled on this day.</p>}
      {day.error && <p role="alert" className="mx-4 mb-4 rounded-lg bg-rose-50 px-3 py-2 text-[13px] text-rose-700">{day.error.message}</p>}
      {!data && !day.error && <div className="mx-4 mb-4 h-32 animate-pulse rounded-lg bg-slate-100" />}
      {data && data.mentors.length === 0 && <div className="px-4 pb-4"><EmptyState title="No mentors yet" /></div>}
      {data && data.mentors.length > 0 && (
        <ul className={`divide-y divide-[#E2E8F0] border-t border-[#E2E8F0] ${day.loading ? "opacity-60" : ""}`}>
          {[...data.mentors].sort((a, b) => Number(Boolean(b.freeForTime)) - Number(Boolean(a.freeForTime))).map((m) => (
            <li key={m.mentorId} className="flex flex-wrap items-start gap-x-4 gap-y-1 px-4 py-3 text-[12px]">
              <div className="w-44 shrink-0">
                <p className="truncate text-[13px] font-semibold text-[#0F172A]">{m.mentorName}</p>
                {m.freeForTime != null && <span className={`mt-1 inline-block rounded-full px-2 py-0.5 text-[11px] font-semibold ${m.freeForTime ? "bg-emerald-50 text-emerald-700" : "bg-slate-100 text-slate-600"}`}>{m.freeForTime ? "Free then" : "Not free then"}</span>}
              </div>
              <div className="min-w-0 flex-1 basis-56 space-y-0.5">
                <p><span className="text-[#64748B]">Free time: </span>{m.onLeave ? <span className="font-semibold text-rose-700">On leave</span> : !m.hasAvailability ? "Not set by the mentor" : m.available.length ? ranges(m.available) : "None this day"}</p>
                <p><span className="text-[#64748B]">Classes: </span>{m.classes.length ? m.classes.map((c) => `${formatTime(c.start)}–${formatTime(c.end)} ${c.classTitle} (${c.batchName})`).join("; ") : "None"}</p>
              </div>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}

// ── Teaching rules ───────────────────────────────────────────────────────────────────────────

const RULES = [
  ["earlyStartMinutes", "Start Class opens before the scheduled time", 0, 120, "minutes"],
  ["lateStartGraceMinutes", "Starting later than this is flagged", 0, 120, "minutes"],
  ["minDurationMinutes", "Shortest class that isn't flagged", 0, 240, "minutes"],
  ["minDurationPercent", "Shortest share of the scheduled time", 0, 100, "%"],
  ["missedCheckoutGraceMinutes", "Missed check-out after the scheduled end", 15, 720, "minutes"],
  ["overtimeAllowanceMinutes", "Extra time that still counts", 0, 240, "minutes"],
];
const SWITCHES = [
  ["autoVerifyCleanSessions", "Verify classes without flags automatically"],
  ["requireAttendance", "Flag classes where no student attended"],
  ["singleDevice", "Flag classes ended on a different device"],
];

export function TeachingRulesDialog({ open, onClose }) {
  return (
    <Modal open={open} onClose={onClose} compact size="md" title="Teaching rules" description="Applied when mentors start and end classes. Classes already ended keep their result.">
      {open && <RulesForm onClose={onClose} />}
    </Modal>
  );
}

const ONCE = { rules: true };
function RulesForm({ onClose }) {
  const policy = useLoad(ONCE, coursePlanningApi.teachingPolicy);
  const [changes, setChanges] = useState({});
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState(null);
  if (policy.error) return <p role="alert" className="text-[13px] text-rose-700">{policy.error.message}</p>;
  if (!policy.data) return <p className="flex items-center gap-2 text-[13px] text-slate-500"><Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />Loading rules…</p>;
  const values = { ...policy.data, ...changes };
  const valid = RULES.every(([key, , min, max]) => values[key] !== "" && Number.isInteger(Number(values[key])) && Number(values[key]) >= min && Number(values[key]) <= max);

  const save = async (event) => {
    event.preventDefault();
    setSaving(true);
    setError(null);
    try {
      await coursePlanningApi.saveTeachingPolicy({ ...values, ...Object.fromEntries(RULES.map(([key]) => [key, Number(values[key])])) });
      toast.success("Teaching rules saved.");
      onClose();
    } catch (err) {
      setError(err);
      setSaving(false);
    }
  };
  return (
    <form onSubmit={save} className="space-y-3">
      <div className="divide-y divide-[#E2E8F0] rounded-xl border border-[#E2E8F0]">
        {RULES.map(([key, text, min, max, unit]) => (
          <label key={key} className="flex items-center justify-between gap-3 px-3 py-2 text-[13px] text-[#0F172A]">
            <span>{text}<span className="block text-[11px] text-[#64748B]">{min}–{max} {unit}</span></span>
            <input type="number" min={min} max={max} value={values[key]} onChange={(e) => setChanges((c) => ({ ...c, [key]: e.target.value }))} className={`${field} w-20 shrink-0 text-right`} />
          </label>
        ))}
      </div>
      {SWITCHES.map(([key, text]) => (
        <label key={key} className="flex items-center gap-2 text-[13px] text-[#0F172A]">
          <input type="checkbox" checked={Boolean(values[key])} onChange={(e) => setChanges((c) => ({ ...c, [key]: e.target.checked }))} className="h-4 w-4 accent-[#08788B]" />{text}
        </label>
      ))}
      {error && <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[12px] text-rose-700">{error.message}</p>}
      <div className="flex justify-end gap-2">
        <button type="button" onClick={onClose} className="h-9 rounded-lg border border-slate-300 px-4 text-[13px] font-semibold text-slate-700 hover:bg-slate-50">Cancel</button>
        <button type="submit" disabled={saving || !valid || !Object.keys(changes).length} className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#08788B] px-4 text-[13px] font-semibold text-white hover:bg-[#066575] disabled:opacity-50">
          {saving && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />}Save rules
        </button>
      </div>
    </form>
  );
}
