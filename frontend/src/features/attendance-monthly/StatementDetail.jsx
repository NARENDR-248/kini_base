import { AlertTriangle, BookOpen, Briefcase, Lock } from "lucide-react";
import { Pill, Table } from "@features/attendance-setup/components/SetupUi";
import { prettyDate } from "@features/attendance-setup/components/setupFormat";
import { punchTime } from "@shared/utils/punchTime";
import DailyStatusBadge from "@features/attendance-daily/DailyStatusBadge";
import { workedText } from "@features/attendance-daily/dayStatus";
import { DAY_ORIGIN, days, hoursText } from "./monthFormat";

/** A labelled number, used for the statement and institute summary cards (same look on every page). */
export function Figure({ label, value, hint, tone = "slate" }) {
  const tones = {
    slate: "text-slate-900 dark:text-white",
    green: "text-emerald-700 dark:text-emerald-300",
    amber: "text-amber-700 dark:text-amber-300",
    red: "text-rose-700 dark:text-rose-300",
    blue: "text-[#0f55f7] dark:text-blue-300",
  };
  return (
    <div className="rounded-xl border border-slate-200 bg-white px-3 py-2.5 dark:border-slate-700 dark:bg-slate-900">
      <p className="text-xs font-semibold text-slate-500">{label}</p>
      <p className={`mt-0.5 text-xl font-bold tabular-nums ${tones[tone]}`}>{value}</p>
      {hint && <p className="text-[11px] text-slate-400">{hint}</p>}
    </div>
  );
}

/** The headline figures of a statement or of the institute totals. */
export function FigureGrid({ f, payableLabel = "Payable days" }) {
  return (
    <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-6">
      <Figure label="Scheduled days" value={f.scheduledDays} />
      <Figure label="Present" value={f.presentDays} tone="green" />
      <Figure label="Late" value={f.lateDays} tone="amber" hint={f.lateDays && f.lateMinutes ? `${f.lateMinutes} min in all` : undefined} />
      <Figure label="Absent" value={f.absentDays} tone="red" hint={f.halfDays ? `${f.halfDays} half day${f.halfDays === 1 ? "" : "s"}` : undefined} />
      <Figure label="Paid leave" value={f.paidLeaveDays} tone="blue" hint={f.unpaidLeaveDays ? `${f.unpaidLeaveDays} unpaid · provisional` : "provisional"} />
      <Figure label={payableLabel} value={days(f.payableDays)} hint={`base ${days(f.basePayableDays)}`} />
    </div>
  );
}

/** Office attendance and teaching side by side (D7): never added together. */
export function OfficeAndTeaching({ statement }) {
  const f = statement.figures;
  const t = statement.teaching;
  return (
    <div className="grid gap-3 md:grid-cols-2">
      <section className="rounded-xl border border-slate-200 p-3 dark:border-slate-700">
        <h3 className="mb-2 flex items-center gap-2 text-sm font-bold text-slate-900 dark:text-white"><Briefcase className="h-4 w-4" /> Office attendance</h3>
        <dl className="grid grid-cols-2 gap-x-3 gap-y-1 text-sm">
          <dt className="text-slate-500">Scheduled days</dt><dd className="text-right tabular-nums">{f.scheduledDays}</dd>
          <dt className="text-slate-500">Attended days</dt><dd className="text-right tabular-nums">{f.presentDays + f.lateDays + f.halfDays}</dd>
          <dt className="text-slate-500">Worked</dt><dd className="text-right tabular-nums">{hoursText(f.workedMinutes)}</dd>
          <dt className="text-slate-500">Incomplete days</dt><dd className="text-right tabular-nums">{f.incompleteDays}</dd>
          <dt className="text-slate-500">Left early</dt><dd className="text-right tabular-nums">{f.earlyLeaveDays} day{f.earlyLeaveDays === 1 ? "" : "s"}</dd>
        </dl>
      </section>
      <section className="rounded-xl border border-slate-200 p-3 dark:border-slate-700">
        <h3 className="mb-2 flex items-center gap-2 text-sm font-bold text-slate-900 dark:text-white"><BookOpen className="h-4 w-4" /> Teaching workload</h3>
        {t ? (
          <dl className="grid grid-cols-2 gap-x-3 gap-y-1 text-sm">
            <dt className="text-slate-500">Scheduled classes</dt><dd className="text-right tabular-nums">{t.scheduledClasses}</dd>
            <dt className="text-slate-500">Held · verified</dt><dd className="text-right tabular-nums">{t.heldClasses} · {t.verifiedClasses}</dd>
            <dt className="text-slate-500">Missed · cancelled</dt><dd className="text-right tabular-nums">{t.missedClasses} · {t.cancelledClasses}</dd>
            <dt className="text-slate-500">Awaiting review</dt><dd className="text-right tabular-nums">{t.pendingReviews}</dd>
            <dt className="text-slate-500">Credited teaching</dt><dd className="text-right font-semibold tabular-nums">{hoursText(t.creditedMinutes)}</dd>
            <dt className="text-slate-500">Class completion</dt><dd className="text-right tabular-nums">{t.completionPercent == null ? "—" : `${t.completionPercent}%`}</dd>
          </dl>
        ) : <p className="text-sm text-slate-500">Not a mentor: no teaching this month.</p>}
        <p className="mt-2 text-[11px] text-slate-400">Only verified classes count. Teaching hours are never added to office hours or payable days.</p>
      </section>
    </div>
  );
}

/** The whole statement: state, issue, figures, explanation, office/teaching, changes after lock and every day. */
export default function StatementDetail({ statement, showDrift = true }) {
  const s = statement;
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-2 text-sm">
        {s.isLocked
          ? <Pill tone="green"><Lock className="mr-1 h-3 w-3" />Locked · version {s.version}</Pill>
          : <Pill tone="amber">Provisional</Pill>}
        {s.attendanceMode === "TeachingOnly" && <Pill tone="blue">Teaching-only</Pill>}
        {s.isLocked && s.lockedAtUtc && <span className="text-xs text-slate-500">Locked {new Date(s.lockedAtUtc).toLocaleString("en-IN")} by {s.lockedBy}</span>}
      </div>
      {s.issueMessage && (
        <p role="alert" className="flex items-start gap-2 rounded-xl border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-900 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200">
          <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" /> {s.issueMessage}
        </p>
      )}
      <FigureGrid f={s.figures} payableLabel={s.isLocked ? "Payable days" : "Provisional payable"} />
      <section aria-label="How payable days are worked out" className="rounded-xl bg-slate-50 px-3 py-2.5 text-sm text-slate-700 dark:bg-slate-800/60 dark:text-slate-200">
        <ul className="list-disc space-y-0.5 pl-5">{s.explanation.map((line, i) => <li key={i}>{line}</li>)}</ul>
      </section>
      <OfficeAndTeaching statement={s} />
      {showDrift && s.changedAfterLock?.length > 0 && (
        <section className="rounded-xl border border-amber-200 p-3 dark:border-amber-500/30">
          <h3 className="mb-1 text-sm font-bold text-amber-900 dark:text-amber-200">Changed after the lock</h3>
          <p className="mb-2 text-xs text-slate-500">The saved statement is unchanged. Unlock the month to bring these changes in.</p>
          <ul className="space-y-1 text-sm">
            {s.changedAfterLock.map((d, i) => (
              <li key={i}><span className="font-semibold">{d.date ? prettyDate(d.date) : "—"}</span> · {d.what}: {d.locked} → {d.now}</li>
            ))}
          </ul>
        </section>
      )}
      <Table head={["Date", "Status", "Counts", "In / out", "Worked", "Teaching", "Why"]}>
        {s.days.map((d) => (
          <tr key={d.date} className="align-top">
            <td className="whitespace-nowrap px-4 py-2"><span className="font-semibold">{prettyDate(d.date)}</span><span className="block text-xs text-slate-400">{d.weekday}{d.shiftName ? ` · ${d.shiftName}` : ""}</span></td>
            <td className="px-4 py-2">
              <DailyStatusBadge status={d.status} lateMinutes={d.lateMinutes} />
              <span className="mt-1 block text-[11px] text-slate-400" title={DAY_ORIGIN[d.origin]?.hint}>{DAY_ORIGIN[d.origin]?.label ?? d.origin}</span>
            </td>
            <td className="px-4 py-2 tabular-nums">{days(d.payableFraction)}</td>
            <td className="whitespace-nowrap px-4 py-2 text-xs tabular-nums">{d.checkIn ? punchTime(d.checkIn) : "—"} / {d.checkOut ? punchTime(d.checkOut) : "—"}</td>
            <td className="px-4 py-2 tabular-nums">{workedText(d.workedMinutes)}</td>
            <td className="px-4 py-2 text-xs">{d.teaching ? `${d.teaching.classes} class${d.teaching.classes === 1 ? "" : "es"} · ${hoursText(d.teaching.creditedMinutes)}` : "—"}</td>
            <td className="max-w-[320px] px-4 py-2 text-xs text-slate-600 dark:text-slate-300">{d.explanation}</td>
          </tr>
        ))}
      </Table>
    </div>
  );
}
