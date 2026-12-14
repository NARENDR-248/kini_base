import { useCallback, useEffect, useState } from "react";
import { prettyDate, today as todayIso } from "@features/attendance-setup/components/setupFormat";
import { dailyAttendanceApi } from "@shared/services/attendanceSetupApi";
import DailyStatusBadge from "./DailyStatusBadge";
import { ORIGIN, shiftDate, workedText } from "./dayStatus";

/**
 * HRMS Phase 1, Step 5: the signed-in staff member's daily statuses for the last 30 days (HR and mentors).
 * Shows days saved by daily processing, including absent days that have no punch, plus today's live status.
 * `refreshKey` reloads it after a check-in or check-out.
 */
export default function MyDailyStatuses({ refreshKey = 0, className = "" }) {
  const [state, setState] = useState({ loading: true, error: "", days: [] });

  const load = useCallback(() => {
    const to = todayIso();
    // Promise.resolve().then: a missing or failing client becomes the error state, never a crash of the page around it.
    return Promise.resolve().then(() => dailyAttendanceApi.myDays({ from: shiftDate(to, -29), to })).then(
      (days) => setState({ loading: false, error: "", days: Array.isArray(days) ? [...days].reverse() : [] }),
      () => setState({ loading: false, error: "Daily statuses could not be loaded.", days: [] }));
  }, []);

  useEffect(() => { load(); }, [load, refreshKey]);

  return (
    <section aria-labelledby="my-daily-status-title" className={`rounded-2xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-700 dark:bg-slate-900 ${className}`}>
      <div className="mb-3">
        <h2 id="my-daily-status-title" className="font-extrabold text-slate-900 dark:text-white">Daily status</h2>
        <p className="text-xs text-slate-500">Last 30 days, as worked out from your shift, punches, leave, holidays and week offs.</p>
      </div>
      {state.loading ? <p role="status" className="py-4 text-sm text-slate-500">Loading daily statuses…</p>
        : state.error ? <p role="alert" className="py-4 text-sm text-rose-600">{state.error} <button type="button" className="font-semibold underline" onClick={load}>Try again</button></p>
        : state.days.length === 0 ? <p className="py-4 text-sm text-slate-500">No processed days yet. Statuses appear here once your institute turns on daily processing.</p>
        : (
          <ul className="divide-y divide-slate-100 dark:divide-slate-800">
            {state.days.map((d) => (
              <li key={d.date} className="flex flex-wrap items-center justify-between gap-2 py-2 text-sm">
                <span className="font-semibold text-slate-800 dark:text-slate-100">{prettyDate(d.date)}</span>
                <span className="flex flex-wrap items-center gap-2">
                  {d.workedMinutes > 0 && <span className="text-xs tabular-nums text-slate-500">{workedText(d.workedMinutes)}</span>}
                  {d.isEarlyLeave && <span className="text-xs text-amber-700 dark:text-amber-300">left {d.earlyMinutes}m early</span>}
                  {d.workedOnOffDay && <span className="text-xs text-blue-700 dark:text-blue-300">worked on a day off</span>}
                  <DailyStatusBadge status={d.status} lateMinutes={d.lateMinutes} />
                  <span className="text-xs text-slate-400" title={ORIGIN[d.origin]?.hint}>{ORIGIN[d.origin]?.label ?? d.origin}</span>
                </span>
              </li>
            ))}
          </ul>
        )}
    </section>
  );
}
