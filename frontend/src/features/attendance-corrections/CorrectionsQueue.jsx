import { useCallback, useEffect, useMemo, useState } from "react";
import { Download, RefreshCw, Search } from "lucide-react";
import { toast } from "sonner";
import { Card, EmptyPanel, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { Dialog, FormField, Pill, Table, dangerButton, inputClass, primaryButton, secondaryButton } from "@features/attendance-setup/components/SetupUi";
import { prettyDate } from "@features/attendance-setup/components/setupFormat";
import { shiftDate } from "@features/attendance-daily/dayStatus";
import { apiError } from "@shared/services/attendanceSetupApi";
import { correctionsApi } from "@shared/services/attendanceCorrectionsApi";
import ChangeHistory from "./ChangeHistory";
import { CORRECTION_TYPES, localDateTime, typeLabel, valuesText } from "./correctionFormat";

/**
 * HRMS Phase 2: pending correction requests for HR and the institute admin. HR sees the requests of Employees and
 * Mentors (not their own, not other HR); the institute admin sees all, including HR's own. `canDecide` comes from the
 * Attendance Edit permission; the server checks it again on every decision.
 */
export default function CorrectionsQueue({ canDecide = false }) {
  const [state, setState] = useState({ loading: true, error: "", items: [] });
  const [search, setSearch] = useState("");
  const [type, setType] = useState("");
  const [open, setOpen] = useState(null);

  const load = useCallback(() =>
    Promise.resolve().then(() => correctionsApi.queue()).then(
      (items) => setState({ loading: false, error: "", items: Array.isArray(items) ? items : [] }),
      (err) => setState({ loading: false, error: apiError(err, "The correction requests could not be loaded.").message, items: [] })), []);
  useEffect(() => { load(); }, [load]);
  const reload = () => { setState((s) => ({ ...s, loading: true, error: "" })); load(); };

  const rows = useMemo(() => {
    const q = search.trim().toLowerCase();
    return state.items.filter((r) => (!type || r.type === type) && (!q || r.employeeName?.toLowerCase().includes(q)));
  }, [state.items, search, type]);

  return (
    <Card title="Attendance corrections" description="Requests from staff to fix a missed or wrong punch, or a day's status. Approving changes the record and decides the day again; the original punches and every decision are kept."
      action={<button type="button" className={secondaryButton} onClick={reload} disabled={state.loading}><RefreshCw className="h-4 w-4" aria-hidden="true" /> Refresh</button>}>
      <div className="mb-3 flex flex-wrap gap-2">
        <label className="relative min-w-[200px] flex-1 sm:max-w-xs">
          <span className="sr-only">Search by name</span>
          <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" aria-hidden="true" />
          <input type="search" className={`${inputClass} pl-9`} placeholder="Search by name" value={search} onChange={(e) => setSearch(e.target.value)} />
        </label>
        <label>
          <span className="sr-only">Request type</span>
          <select className={inputClass} value={type} onChange={(e) => setType(e.target.value)}>
            <option value="">All types</option>
            {CORRECTION_TYPES.map((t) => <option key={t.value} value={t.value}>{t.label}</option>)}
          </select>
        </label>
      </div>
      {state.loading ? <LoadingPanel text="Loading correction requests…" />
        : state.error ? <ErrorPanel message={state.error} onRetry={reload} />
        : (
          // The shared dashboard style hides sideways scrolling on table wrappers outside the mentor portal, so a
          // non-empty queue scrolls in its own wrapper: on a phone every column (and Review) stays reachable, and
          // the empty message keeps the screen's width.
          <div className={rows.length ? "overflow-x-auto" : undefined} data-testid="corrections-scroll"><div className={rows.length ? "w-max min-w-full" : undefined}>
          <Table head={["Staff member", "Day", "Request", "Recorded", "Requested", "Sent", ""]}
            empty={rows.length === 0 && <EmptyPanel title="Nothing to review" text={state.items.length ? "No request matches these filters." : "There are no pending correction requests."} />}>
            {rows.map((r) => (
              <tr key={r.id} className="align-top">
                <td className="px-4 py-3 font-semibold text-slate-800 dark:text-slate-100">{r.employeeName}
                  {r.reviewerLevel === "OrganizationAdmin" && <span className="ml-2"><Pill tone="blue">HR request</Pill></span>}</td>
                <td className="whitespace-nowrap px-4 py-3">{prettyDate(r.date)}</td>
                <td className="px-4 py-3">{typeLabel(r.type)}{r.attachmentCount ? <span className="block text-xs text-slate-500">{r.attachmentCount} file{r.attachmentCount === 1 ? "" : "s"}</span> : null}</td>
                <td className="px-4 py-3 text-slate-600 dark:text-slate-300">{valuesText(r.original)}</td>
                <td className="px-4 py-3 font-semibold text-slate-800 dark:text-slate-100">{valuesText(r.requested)}</td>
                <td className="whitespace-nowrap px-4 py-3 text-xs text-slate-500">{localDateTime(r.requestedAtUtc)}</td>
                <td className="px-4 py-3 text-right">
                  <button type="button" className={secondaryButton} onClick={() => setOpen(r)} aria-label={`Review ${r.employeeName}'s request for ${prettyDate(r.date)}`}>Review</button>
                </td>
              </tr>
            ))}
          </Table>
          </div></div>
        )}
      {open && <ReviewDialog request={open} canDecide={canDecide && open.canDecide} onClose={() => setOpen(null)} onDone={() => { setOpen(null); reload(); }} />}
    </Card>
  );
}

const DECISION_ERRORS = {
  DAY_OVERRIDDEN: "HR has already set this day's status by hand. Tick “Replace the HR decision” to approve anyway.",
  RECORD_CHANGED: "The record changed after this request was sent. Reject it and ask for a new request if it is still needed.",
};

function ReviewDialog({ request: r, canDecide, onClose, onDone }) {
  const [note, setNote] = useState("");
  const [replace, setReplace] = useState(false);
  const [needsReplace, setNeedsReplace] = useState(false);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState("");
  const [files, setFiles] = useState({ loading: r.attachmentCount > 0, items: [] });

  useEffect(() => {
    if (!r.attachmentCount) return;
    let active = true;
    Promise.resolve().then(() => correctionsApi.attachments(r.id)).then(
      (items) => active && setFiles({ loading: false, items: Array.isArray(items) ? items : [] }),
      () => active && setFiles({ loading: false, items: [], error: true }));
    return () => { active = false; };
  }, [r.id, r.attachmentCount]);

  const open = async (file) => {
    try {
      const blob = await correctionsApi.download(r.id, file.id);
      const url = URL.createObjectURL(blob);
      const link = document.createElement("a");
      link.href = url;
      link.download = file.fileName || "evidence";
      link.click();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch {
      toast.error("The file could not be opened.");
    }
  };

  const decide = async (kind) => {
    setError("");
    if (kind === "reject" && note.trim().length < 3) { setError("Enter the reason for rejecting (at least 3 characters). The staff member sees it."); return; }
    setBusy(kind);
    try {
      if (kind === "approve") await correctionsApi.approve(r.id, { note: note.trim(), replaceOverride: replace });
      else await correctionsApi.reject(r.id, note.trim());
      toast.success(kind === "approve" ? `Approved: ${r.employeeName}, ${prettyDate(r.date)}.` : `Rejected: ${r.employeeName}, ${prettyDate(r.date)}.`);
      onDone();
    } catch (err) {
      const code = err?.response?.data?.code;
      if (code === "DAY_OVERRIDDEN") setNeedsReplace(true);
      setError(DECISION_ERRORS[code] ?? apiError(err, "The decision could not be saved.").message);
    } finally { setBusy(""); }
  };

  return (
    <Dialog wide title={`${r.employeeName} · ${prettyDate(r.date)}`} description={typeLabel(r.type)} onClose={busy ? () => {} : onClose}
      footer={canDecide ? <>
        <button type="button" className={secondaryButton} onClick={onClose} disabled={!!busy}>Close</button>
        <button type="button" className={dangerButton} onClick={() => decide("reject")} disabled={!!busy}>{busy === "reject" ? "Rejecting…" : "Reject"}</button>
        <button type="button" className={primaryButton} onClick={() => decide("approve")} disabled={!!busy}>{busy === "approve" ? "Approving…" : "Approve"}</button>
      </> : <button type="button" className={secondaryButton} onClick={onClose}>Close</button>}>
      <div className="space-y-4 text-sm">
        <dl className="grid gap-3 sm:grid-cols-2">
          <div className="rounded-xl border border-slate-200 p-3 dark:border-slate-700">
            <dt className="text-xs font-bold uppercase tracking-wide text-slate-500">Recorded</dt>
            <dd className="mt-1 text-slate-700 dark:text-slate-200">{valuesText(r.original)}</dd>
          </div>
          <div className="rounded-xl border border-blue-200 bg-blue-50/50 p-3 dark:border-blue-500/30 dark:bg-blue-500/10">
            <dt className="text-xs font-bold uppercase tracking-wide text-blue-700 dark:text-blue-300">Requested</dt>
            <dd className="mt-1 font-semibold text-slate-900 dark:text-white">{valuesText(r.requested)}</dd>
          </div>
        </dl>
        <div>
          <p className="text-xs font-bold uppercase tracking-wide text-slate-500">Reason given</p>
          <p className="mt-1 text-slate-700 dark:text-slate-200">“{r.reason}”</p>
          <p className="mt-1 text-xs text-slate-400">Sent {localDateTime(r.requestedAtUtc)}</p>
        </div>
        {r.attachmentCount > 0 && (
          <div>
            <p className="text-xs font-bold uppercase tracking-wide text-slate-500">Evidence</p>
            {files.loading ? <p role="status" className="mt-1 text-xs text-slate-500">Loading files…</p>
              : files.error ? <p role="alert" className="mt-1 text-xs text-rose-600">The files could not be listed.</p>
              : (
                <ul className="mt-1 flex flex-wrap gap-2">
                  {files.items.map((f) => (
                    <li key={f.id}>
                      <button type="button" className={secondaryButton} onClick={() => open(f)}>
                        <Download className="h-4 w-4" aria-hidden="true" /> {f.fileName}
                      </button>
                    </li>
                  ))}
                </ul>
              )}
          </div>
        )}
        <ChangeHistory employeeId={r.employeeId} from={shiftDate(r.date, -3)} to={r.date} title="Earlier changes to this person's days" />
        {canDecide ? (
          <>
            <FormField label="Note to the staff member" htmlFor="decision-note" hint="Optional when approving; required when rejecting. Saved with your name and the time.">
              <textarea id="decision-note" rows={2} maxLength={500} className={inputClass} value={note} onChange={(e) => { setNote(e.target.value); setError(""); }} />
            </FormField>
            {needsReplace && (
              <label className="flex items-start gap-2 text-sm text-slate-700 dark:text-slate-200">
                <input type="checkbox" className="mt-1" checked={replace} onChange={(e) => setReplace(e.target.checked)} />
                <span>Replace the HR decision for this day and let the attendance rules decide it from the corrected punches.</span>
              </label>
            )}
          </>
        ) : (
          <p className="rounded-xl bg-slate-50 p-3 text-xs text-slate-600 dark:bg-slate-800 dark:text-slate-300">
            {r.reviewerLevel === "OrganizationAdmin" ? "This is an HR staff member's own request, so the institute admin decides it." : "You can view this request, but deciding needs the Attendance edit permission."}
          </p>
        )}
        {error && <p role="alert" className="rounded-xl bg-rose-50 p-3 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-300">{error}</p>}
      </div>
    </Dialog>
  );
}
