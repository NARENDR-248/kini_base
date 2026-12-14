import { useCallback, useEffect, useState } from "react";
import { prettyDate } from "@features/attendance-setup/components/setupFormat";
import { correctionsApi } from "@shared/services/attendanceCorrectionsApi";
import { SOURCE_LABEL, localDateTime, snapshotOf, valuesText } from "./correctionFormat";

/**
 * HRMS Phase 2: every recorded change to one person's days in a date range: what it was, what it became,
 * who changed it, when and why. Read-only; HR, the institute admin, or the person themselves.
 */
export default function ChangeHistory({ employeeId, from, to, title = "Change history" }) {
  const [state, setState] = useState({ loading: true, error: "", items: [] });
  const load = useCallback(() =>
    Promise.resolve().then(() => correctionsApi.changes({ employeeId, from, to })).then(
      (items) => setState({ loading: false, error: "", items: Array.isArray(items) ? items : [] }),
      () => setState({ loading: false, error: "The change history could not be loaded.", items: [] })), [employeeId, from, to]);
  const retry = () => { setState({ loading: true, error: "", items: [] }); load(); };
  useEffect(() => { load(); }, [load]);

  return (
    <section aria-label={title} className="space-y-2">
      <h3 className="text-sm font-bold text-slate-800 dark:text-slate-100">{title}</h3>
      {state.loading ? <p role="status" className="text-xs text-slate-500">Loading changes…</p>
        : state.error ? <p role="alert" className="text-xs text-rose-600">{state.error} <button type="button" className="font-semibold underline" onClick={retry}>Try again</button></p>
        : state.items.length === 0 ? <p className="text-xs text-slate-500">No changes recorded for these days.</p>
        : (
          <ol className="space-y-2">
            {state.items.map((c) => (
              <li key={c.id} className="rounded-xl border border-slate-200 p-3 text-xs dark:border-slate-700">
                <p className="font-semibold text-slate-800 dark:text-slate-100">{prettyDate(c.date)} · {SOURCE_LABEL[c.source] ?? c.source}</p>
                <p className="mt-0.5 text-slate-600 dark:text-slate-300">
                  {valuesText(snapshotOf(c.before))} <span aria-hidden="true">→</span><span className="sr-only">became</span> <strong>{valuesText(snapshotOf(c.after))}</strong>
                </p>
                {c.reason && <p className="mt-0.5 text-slate-500">“{c.reason}”</p>}
                <p className="mt-0.5 text-[11px] text-slate-400">{c.actorName || c.actor} · {localDateTime(c.atUtc)}</p>
              </li>
            ))}
          </ol>
        )}
    </section>
  );
}
