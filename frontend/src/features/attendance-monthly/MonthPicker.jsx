import { ChevronLeft, ChevronRight } from "lucide-react";
import { monthValue, parseMonthValue, shiftMonth } from "./monthFormat";

/** Previous / month input / next. `max` (a { year, month }) stops the next button and the input. */
export default function MonthPicker({ value, onChange, max, id = "month-picker" }) {
  const atMax = max && (value.year > max.year || (value.year === max.year && value.month >= max.month));
  return (
    <div className="flex items-center rounded-xl border border-slate-300 dark:border-slate-700">
      <button type="button" aria-label="Previous month" className="rounded-l-xl p-2 hover:bg-slate-50 dark:hover:bg-slate-800" onClick={() => onChange(shiftMonth(value, -1))}>
        <ChevronLeft className="h-4 w-4" />
      </button>
      <label className="sr-only" htmlFor={id}>Month</label>
      <input id={id} type="month" value={monthValue(value)} max={max ? monthValue(max) : undefined}
        onChange={(e) => { const next = parseMonthValue(e.target.value); if (next) onChange(next); }}
        className="border-x border-slate-300 bg-transparent px-2 py-1.5 text-sm font-semibold text-slate-800 outline-none dark:border-slate-700 dark:text-slate-100" />
      <button type="button" aria-label="Next month" disabled={atMax} className="rounded-r-xl p-2 hover:bg-slate-50 disabled:opacity-40 dark:hover:bg-slate-800" onClick={() => onChange(shiftMonth(value, 1))}>
        <ChevronRight className="h-4 w-4" />
      </button>
    </div>
  );
}
