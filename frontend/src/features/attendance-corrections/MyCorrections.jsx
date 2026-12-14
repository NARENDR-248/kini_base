import { useCallback, useEffect, useState } from "react";
import { FilePlus2 } from "lucide-react";
import { toast } from "sonner";
import { ConfirmDialog, Pill, primaryButton } from "@features/attendance-setup/components/SetupUi";
import { prettyDate } from "@features/attendance-setup/components/setupFormat";
import { apiError } from "@shared/services/attendanceSetupApi";
import { correctionsApi } from "@shared/services/attendanceCorrectionsApi";
import RequestCorrectionDialog from "./RequestCorrectionDialog";
import { STATUS_TONE, localDateTime, typeLabel, valuesText } from "./correctionFormat";

/**
 * HRMS Phase 2: the signed-in staff member's correction requests, with "Request correction" and "Withdraw".
 * Used on the Employee, HR and Mentor attendance pages. `onChanged` lets the page reload its own records.
 */
export default function MyCorrections({ className = "", onChanged, refreshKey = 0 }) {
  const [state, setState] = useState({ loading: true, error: "", items: [] });
  const [dialog, setDialog] = useState(false);
  const [withdrawing, setWithdrawing] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(() =>
    Promise.resolve().then(() => correctionsApi.mine()).then(
      (items) => setState({ loading: false, error: "", items: Array.isArray(items) ? items : [] }),
      () => setState({ loading: false, error: "Your correction requests could not be loaded.", items: [] })), []);

  useEffect(() => { load(); }, [load, refreshKey]);

  const withdraw = async () => {
    setBusy(true);
    try {
      await correctionsApi.withdraw(withdrawing.id);
      toast.success("Request withdrawn.");
      setWithdrawing(null);
      load();
    } catch (err) {
      toast.error(apiError(err, "The request could not be withdrawn.").message);
    } finally { setBusy(false); }
  };

  return (
    <section aria-labelledby="my-corrections-title" className={`rounded-2xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-700 dark:bg-slate-900 ${className}`}>
      <div className="mb-3 flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 id="my-corrections-title" className="font-extrabold text-slate-900 dark:text-white">Correction requests</h2>
          <p className="text-xs text-slate-500">Ask HR to fix a missed or wrong punch, or a day's status, from the last 30 days.</p>
        </div>
        <button type="button" className={primaryButton} onClick={() => setDialog(true)}>
          <FilePlus2 className="h-4 w-4" aria-hidden="true" /> Request correction
        </button>
      </div>
      {state.loading ? <p role="status" className="py-4 text-sm text-slate-500">Loading your requests…</p>
        : state.error ? <p role="alert" className="py-4 text-sm text-rose-600">{state.error} <button type="button" className="font-semibold underline" onClick={load}>Try again</button></p>
        : state.items.length === 0 ? <p className="py-4 text-sm text-slate-500">No correction requests yet.</p>
        : (
          <ul className="divide-y divide-slate-100 dark:divide-slate-800">
            {state.items.map((r) => (
              <li key={r.id} className="flex flex-wrap items-start justify-between gap-3 py-3 text-sm">
                <div className="min-w-0 space-y-0.5">
                  <p className="font-semibold text-slate-800 dark:text-slate-100">{prettyDate(r.date)} · {typeLabel(r.type)}</p>
                  <p className="text-xs text-slate-500">
                    Was: {valuesText(r.original)} <span aria-hidden="true">→</span> <span className="sr-only">requested:</span>
                    <span className="font-semibold text-slate-700 dark:text-slate-200">{valuesText(r.requested)}</span>
                  </p>
                  <p className="text-xs text-slate-500">Reason: “{r.reason}”</p>
                  {r.decisionReason && <p className="text-xs text-slate-600 dark:text-slate-300">Reviewer: “{r.decisionReason}”</p>}
                  <p className="text-[11px] text-slate-400">
                    Sent {localDateTime(r.requestedAtUtc)}{r.reviewedAtUtc ? ` · decided ${localDateTime(r.reviewedAtUtc)}` : ""}
                    {r.attachmentCount ? ` · ${r.attachmentCount} file${r.attachmentCount === 1 ? "" : "s"}` : ""}
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  <Pill tone={STATUS_TONE[r.status] ?? "slate"}>{r.status}</Pill>
                  {r.canWithdraw && (
                    <button type="button" className="text-xs font-semibold text-slate-600 underline hover:text-rose-600 dark:text-slate-300"
                      onClick={() => setWithdrawing(r)}>Withdraw</button>
                  )}
                </div>
              </li>
            ))}
          </ul>
        )}
      {dialog && <RequestCorrectionDialog onClose={() => setDialog(false)} onDone={() => { setDialog(false); load(); onChanged?.(); }} />}
      {withdrawing && (
        <ConfirmDialog title="Withdraw this request?" text={`${prettyDate(withdrawing.date)} · ${typeLabel(withdrawing.type)}. It leaves the review queue; you can send a new one later.`}
          confirmLabel="Withdraw" busy={busy} onConfirm={withdraw} onClose={() => setWithdrawing(null)} />
      )}
    </section>
  );
}
