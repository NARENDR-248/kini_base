import { useEffect, useState } from "react";
import { ChevronLeft, ChevronRight } from "lucide-react";
import { Card, ErrorPanel, LoadingPanel, EmptyPanel } from "@shared/components/billing/BillingUi";
import { attendanceSetupApi, apiError } from "@shared/services/attendanceSetupApi";
import { inputClass } from "./SetupUi";
import { minutesText } from "./setupFormat";

const WEEKDAYS = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

function dayStyle(d) {
  if (!d.employed) return "bg-slate-50 text-slate-400 dark:bg-slate-900";
  if (d.holiday) return "bg-emerald-50 text-emerald-900 ring-1 ring-emerald-200 dark:bg-emerald-500/10 dark:text-emerald-200 dark:ring-emerald-500/30";
  if (d.isWeeklyOff) return "bg-amber-50 text-amber-900 ring-1 ring-amber-200 dark:bg-amber-500/10 dark:text-amber-200 dark:ring-amber-500/30";
  return "bg-white ring-1 ring-slate-200 dark:bg-slate-950 dark:ring-slate-800";
}

/** One staff member's month as the attendance rules will see it. Read-only. */
export default function CalendarTab({ refreshKey }) {
  const now = new Date();
  const [staff, setStaff] = useState(null);
  const [employeeId, setEmployeeId] = useState("");
  const [month, setMonth] = useState({ y: now.getFullYear(), m: now.getMonth() + 1 });
  const [state, setState] = useState({ key: null, data: null, error: "" });

  useEffect(() => {
    attendanceSetupApi.employees().then((rows) => {
      setStaff(rows);
      setEmployeeId((id) => id || (rows[0]?.employeeId ?? ""));
    }, (e) => setState({ key: "staff", data: null, error: apiError(e, "Staff could not be loaded.").message }));
  }, [refreshKey]);

  const key = `${employeeId}|${month.y}|${month.m}|${refreshKey}`;
  useEffect(() => {
    if (!employeeId) return undefined;
    let alive = true;
    attendanceSetupApi.calendar(employeeId, month.y, month.m).then(
      (data) => alive && setState({ key, data, error: "" }),
      (e) => alive && setState({ key, data: null, error: apiError(e, "The calendar could not be loaded.").message }));
    return () => { alive = false; };
  }, [key, employeeId, month.y, month.m]);

  const shift = (delta) => setMonth(({ y, m }) => {
    const d = new Date(y, m - 1 + delta, 1);
    return { y: d.getFullYear(), m: d.getMonth() + 1 };
  });
  const data = state.key === key ? state.data : null;
  const lead = data ? (new Date(month.y, month.m - 1, 1).getDay() + 6) % 7 : 0;
  const monthLabel = new Date(month.y, month.m - 1, 1).toLocaleDateString("en-IN", { month: "long", year: "numeric" });

  return (
    <Card title="Calendar preview" description="Check how holidays, weekly offs and shifts combine for one person before attendance rules use them."
      action={<div className="flex flex-wrap items-center gap-2">
        <select aria-label="Staff member" className={`${inputClass} w-56`} value={employeeId} onChange={(e) => setEmployeeId(e.target.value)} disabled={!staff?.length}>
          {(staff ?? []).map((s) => <option key={s.employeeId} value={s.employeeId}>{s.name} · {s.role}</option>)}
        </select>
        <div className="flex items-center rounded-xl border border-slate-300 dark:border-slate-700">
          <button type="button" className="p-2" aria-label="Previous month" onClick={() => shift(-1)}><ChevronLeft className="h-4 w-4" /></button>
          <span className="min-w-[8.5rem] text-center text-sm font-bold" aria-live="polite">{monthLabel}</span>
          <button type="button" className="p-2" aria-label="Next month" onClick={() => shift(1)}><ChevronRight className="h-4 w-4" /></button>
        </div>
      </div>}>
      {staff && staff.length === 0 ? <EmptyPanel title="No active staff" />
        : state.error && state.key === key ? <ErrorPanel message={state.error} />
          : !data ? <LoadingPanel text="Loading calendar…" />
            : (
              <>
                <div className="mb-3 flex flex-wrap gap-x-5 gap-y-1 text-sm">
                  <span><b>{data.scheduledDays}</b> working days</span>
                  <span><b>{data.holidays}</b> holidays</span>
                  <span><b>{data.weeklyOffs}</b> weekly offs</span>
                  {data.attendanceMode === "TeachingOnly" && <span className="text-amber-700">Teaching-only mentor: attendance comes from verified classes.</span>}
                </div>
                <div className="grid grid-cols-7 gap-1.5 text-center text-[11px] font-bold uppercase tracking-wide text-slate-500" aria-hidden="true">
                  {WEEKDAYS.map((w) => <div key={w}>{w}</div>)}
                </div>
                <ol className="mt-1.5 grid grid-cols-7 gap-1.5">
                  {Array.from({ length: lead }, (_, i) => <li key={`pad${i}`} aria-hidden="true" />)}
                  {data.days.map((d) => (
                    <li key={d.date} className={`min-h-[4.75rem] rounded-xl p-1.5 text-left text-xs sm:p-2 ${dayStyle(d)}`}>
                      <div className="text-sm font-bold">{Number(d.date.slice(8))}</div>
                      <div className="mt-0.5 leading-tight">
                        {!d.employed ? "Not employed"
                          : d.holiday ? <span className="font-semibold">{d.holiday}</span>
                            : d.isWeeklyOff ? "Weekly off"
                              : d.shiftName ? <><span className="hidden sm:inline">{d.shiftTime}</span><span className="sm:hidden">{d.shiftName}</span><span className="block text-slate-500">{minutesText(d.scheduledMinutes)}</span></>
                                : <span className="text-amber-700">No shift</span>}
                      </div>
                      <span className="sr-only">{d.weekday}</span>
                    </li>
                  ))}
                </ol>
                <div className="mt-3 flex flex-wrap gap-4 text-xs text-slate-500">
                  <span className="flex items-center gap-1.5"><span className="h-3 w-3 rounded bg-emerald-100 ring-1 ring-emerald-300" /> Public holiday</span>
                  <span className="flex items-center gap-1.5"><span className="h-3 w-3 rounded bg-amber-100 ring-1 ring-amber-300" /> Weekly off</span>
                  <span className="flex items-center gap-1.5"><span className="h-3 w-3 rounded bg-white ring-1 ring-slate-300" /> Working day</span>
                </div>
              </>
            )}
    </Card>
  );
}
