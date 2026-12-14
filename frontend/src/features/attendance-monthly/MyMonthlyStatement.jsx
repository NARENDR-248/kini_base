import { useCallback, useEffect, useState } from "react";
import { Lock } from "lucide-react";
import { apiError, monthlyAttendanceApi } from "@shared/services/attendanceSetupApi";
import { Pill } from "@features/attendance-setup/components/SetupUi";
import MonthPicker from "./MonthPicker";
import StatementDetail from "./StatementDetail";
import { currentMonth, monthLabel } from "./monthFormat";

/**
 * HRMS Phase 1, Step 6: the signed-in staff member's own monthly statement (HR and mentors). Mentors see office
 * attendance and teaching side by side. When the month is locked, the saved statement is shown.
 */
export default function MyMonthlyStatement({ className = "" }) {
  const [ym, setYm] = useState(currentMonth);
  const [state, setState] = useState({ key: null, error: "", data: null });
  const key = `${ym.year}-${ym.month}`;
  const load = useCallback(() => Promise.resolve().then(() => monthlyAttendanceApi.myMonth(ym)).then(
    (data) => setState({ key, error: "", data }),
    (e) => setState({ key, error: apiError(e, "Your monthly statement could not be loaded.").message, data: null })), [ym, key]);
  useEffect(() => { load(); }, [load]);
  const loading = state.key !== key;
  return (
    <section aria-labelledby="my-month-title" className={`rounded-2xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-700 dark:bg-slate-900 ${className}`}>
      <div className="mb-3 flex flex-wrap items-start justify-between gap-2">
        <div>
          <h2 id="my-month-title" className="font-extrabold text-slate-900 dark:text-white">Monthly statement</h2>
          <p className="text-xs text-slate-500">{monthLabel(ym)}: your days and provisional payable days, with the reason for each day.</p>
        </div>
        <div className="flex items-center gap-2">
          {state.data?.isLocked && <Pill tone="green"><Lock className="mr-1 h-3 w-3" />Locked</Pill>}
          <MonthPicker id="my-month-picker" value={ym} max={currentMonth()} onChange={setYm} />
        </div>
      </div>
      {loading ? <p role="status" className="py-4 text-sm text-slate-500">Loading your monthly statement…</p>
        : state.error ? <p role="alert" className="py-4 text-sm text-rose-600">{state.error} <button type="button" className="font-semibold underline" onClick={load}>Try again</button></p>
        : state.data && <StatementDetail statement={state.data} showDrift={false} />}
    </section>
  );
}
