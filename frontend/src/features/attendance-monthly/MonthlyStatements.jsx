import { useCallback, useEffect, useMemo, useState } from "react";
import { CheckCircle2, Circle, Download, History, Lock, RefreshCw, Search, Unlock, Wand2 } from "lucide-react";
import { toast } from "sonner";
import { Card, EmptyPanel, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { Dialog, FormField, Pill, Table, dangerButton, inputClass, primaryButton, secondaryButton } from "@features/attendance-setup/components/SetupUi";
import { apiError, monthlyAttendanceApi } from "@shared/services/attendanceSetupApi";
import MonthPicker from "./MonthPicker";
import StatementDetail, { FigureGrid } from "./StatementDetail";
import { ISSUE_LABEL, MONTH_STATE, ROLE_FILTERS, STATUS_FILTERS, currentMonth, days, monthLabel } from "./monthFormat";

const keyOf = (ym, f) => JSON.stringify({ ...ym, ...f });

/**
 * HRMS Phase 1, Step 6: monthly attendance statements for HR and the institute admin.
 * Finalize (admin, and HR with Attendance edit), lock and unlock (institute admin only), CSV and the month history.
 * Attendance only: no salary figures.
 */
export default function MonthlyStatements({ canEdit = false, isAdmin = false }) {
  const [ym, setYm] = useState(currentMonth);
  const [filter, setFilter] = useState({ search: "", role: "", shift: "", status: "" });
  const [search, setSearch] = useState("");
  const [state, setState] = useState({ key: null, error: "", data: null });
  const [open, setOpen] = useState(null);
  const [dialog, setDialog] = useState(null);
  const [historyOpen, setHistoryOpen] = useState(false);

  // The search box waits for a pause in typing before asking the server.
  useEffect(() => { const t = setTimeout(() => setFilter((f) => (f.search === search ? f : { ...f, search })), 300); return () => clearTimeout(t); }, [search]);

  const key = keyOf(ym, filter);
  const load = useCallback(() => monthlyAttendanceApi.month({ ...ym, ...filter }).then(
    (data) => setState({ key, error: "", data }),
    (e) => setState({ key, error: apiError(e, "Monthly statements could not be loaded.").message, data: null })), [ym, filter, key]);
  useEffect(() => { load(); }, [load]);
  const loading = state.key !== key;
  const d = state.data;

  const exportCsv = async () => {
    try {
      const blob = await monthlyAttendanceApi.exportCsv({ ...ym, ...filter });
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `attendance-statements-${ym.year}-${String(ym.month).padStart(2, "0")}.csv`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (e) {
      toast.error(apiError(e, "The CSV could not be downloaded.").message);
    }
  };

  const state_ = d ? MONTH_STATE[d.state] : null;
  const failing = d?.checks?.filter((c) => !c.ok) ?? [];

  return (
    <div className="space-y-4">
      <Card
        title="Monthly statements"
        description="Each staff member's month: days, minutes, teaching and provisional payable days, with a day-by-day explanation. No salary figures."
        action={
          <div className="flex flex-wrap items-center gap-2">
            <MonthPicker id="monthly-statements-month" value={ym} onChange={(v) => { setYm(v); setOpen(null); }} />
            <button type="button" className={secondaryButton} onClick={load} aria-label="Refresh"><RefreshCw className="h-4 w-4" /></button>
            <button type="button" className={secondaryButton} onClick={() => setHistoryOpen(true)}><History className="h-4 w-4" /> History</button>
            <button type="button" className={secondaryButton} onClick={exportCsv} disabled={!d || d.rows.length === 0}><Download className="h-4 w-4" /> Export CSV</button>
          </div>
        }
      >
        {loading && !d ? <LoadingPanel text="Loading monthly statements…" />
          : state.error ? <ErrorPanel message={state.error} onRetry={load} />
          : d && (
            <div className={`space-y-4 ${loading ? "opacity-60" : ""}`} aria-busy={loading}>
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-slate-200 px-3 py-2.5 dark:border-slate-700">
                <div className="flex flex-wrap items-center gap-2 text-sm">
                  <span className="font-bold text-slate-900 dark:text-white">{monthLabel(ym)}</span>
                  <Pill tone={state_.tone}>{d.state === "Locked" && <Lock className="mr-1 h-3 w-3" />}{state_.label}</Pill>
                  {d.state === "Locked" && <span className="text-xs text-slate-500">Version {d.version} · locked {new Date(d.lockedAtUtc).toLocaleString("en-IN")} by {d.lockedBy}</span>}
                  {!d.processingFrom && d.state !== "Locked" && <span className="text-xs text-slate-500">Daily processing is off: unsaved days are shown as previews.</span>}
                </div>
                <div className="flex flex-wrap gap-2">
                  {canEdit && d.canFinalize && <button type="button" className={secondaryButton} onClick={() => setDialog("finalize")}><Wand2 className="h-4 w-4" /> Finalize month</button>}
                  {isAdmin && d.state !== "Locked" && <button type="button" className={primaryButton} onClick={() => setDialog("lock")}><Lock className="h-4 w-4" /> Lock month</button>}
                  {isAdmin && d.canUnlock && <button type="button" className={dangerButton} onClick={() => setDialog("unlock")}><Unlock className="h-4 w-4" /> Unlock</button>}
                </div>
              </div>

              {d.state !== "Locked" && (
                <section aria-label="Before the month can be locked" className="rounded-xl border border-slate-200 p-3 dark:border-slate-700">
                  <h3 className="mb-2 text-sm font-bold text-slate-900 dark:text-white">
                    Before locking {failing.length === 0 ? <span className="font-normal text-emerald-700">· ready</span> : <span className="font-normal text-slate-500">· {failing.length} to resolve</span>}
                  </h3>
                  <ul className="grid gap-1 text-sm md:grid-cols-2">
                    {d.checks.filter((c) => c.code !== "NOT_LOCKED").map((c) => (
                      <li key={c.code} className="flex items-start gap-2">
                        {c.ok ? <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-emerald-600" /> : <Circle className="mt-0.5 h-4 w-4 shrink-0 text-amber-600" />}
                        <span className={c.ok ? "text-slate-600 dark:text-slate-300" : "text-slate-900 dark:text-white"}>{c.message}</span>
                      </li>
                    ))}
                  </ul>
                </section>
              )}

              <FigureGrid f={d.totals} payableLabel={d.state === "Locked" ? "Payable days" : "Provisional payable"} />

              <div className="flex flex-col gap-2 md:flex-row md:items-center">
                <div className="relative md:w-64">
                  <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
                  <input type="search" aria-label="Search staff" placeholder="Search name or role" value={search} onChange={(e) => setSearch(e.target.value)} className={`${inputClass} pl-9`} />
                </div>
                <select aria-label="Role" className={`${inputClass} md:w-40`} value={filter.role} onChange={(e) => setFilter({ ...filter, role: e.target.value })}>
                  {ROLE_FILTERS.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
                </select>
                <select aria-label="Shift" className={`${inputClass} md:w-44`} value={filter.shift} onChange={(e) => setFilter({ ...filter, shift: e.target.value })}>
                  <option value="">Any shift</option>
                  {d.shiftNames.map((s) => <option key={s} value={s}>{s}</option>)}
                </select>
                <select aria-label="Status" className={`${inputClass} md:w-56`} value={filter.status} onChange={(e) => setFilter({ ...filter, status: e.target.value })}>
                  {STATUS_FILTERS.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
                </select>
                <span className="text-xs text-slate-500 md:ml-auto">{d.rows.length} of {d.total} staff</span>
              </div>

              <Table head={["Staff", "Present", "Late", "Absent", "Leave", "Worked", "Teaching", "Payable", ""]}
                empty={d.rows.length === 0 ? <EmptyPanel title="No staff match" text="Try another search or filter." /> : null}>
                {d.rows.map((r) => (
                  <tr key={r.employeeId} className="align-top">
                    <td className="px-4 py-2.5">
                      <p className="font-semibold text-slate-900 dark:text-white">{r.name}</p>
                      <p className="text-xs text-slate-500">{[r.role, r.attendanceMode === "TeachingOnly" ? "Teaching-only" : null, r.shifts.join(", ")].filter(Boolean).join(" · ")}</p>
                      <div className="mt-1 flex flex-wrap gap-1">
                        {r.issue && <Pill tone="amber">{ISSUE_LABEL[r.issue] ?? r.issue}</Pill>}
                        {r.changedAfterLock && <Pill tone="red">Changed after lock</Pill>}
                        {r.figures.incompleteDays > 0 && <Pill tone="red">{r.figures.incompleteDays} incomplete</Pill>}
                        {r.figures.previewDays > 0 && <Pill tone="slate">{r.figures.previewDays} preview</Pill>}
                      </div>
                    </td>
                    <td className="px-4 py-2.5 tabular-nums">{r.figures.presentDays}</td>
                    <td className="px-4 py-2.5 tabular-nums">{r.figures.lateDays}</td>
                    <td className="px-4 py-2.5 tabular-nums">{r.figures.absentDays}{r.figures.halfDays ? <span className="text-xs text-slate-400"> +{r.figures.halfDays}½</span> : null}</td>
                    <td className="px-4 py-2.5 tabular-nums">{r.figures.paidLeaveDays}{r.figures.unpaidLeaveDays ? <span className="text-xs text-slate-400"> +{r.figures.unpaidLeaveDays} unpaid</span> : null}</td>
                    <td className="px-4 py-2.5 tabular-nums">{Math.round(r.figures.workedMinutes / 60)} h</td>
                    <td className="px-4 py-2.5 tabular-nums">{r.isMentor ? `${Math.round(r.figures.creditedTeachingMinutes / 60)} h` : "—"}</td>
                    <td className="px-4 py-2.5 font-semibold tabular-nums">{days(r.figures.payableDays)}</td>
                    <td className="px-4 py-2.5 text-right">
                      {r.issue === "InactiveWithoutExitDate" ? <span className="text-xs text-slate-500">Fix in the employee profile</span>
                        : <button type="button" className={secondaryButton} onClick={() => setOpen(r)}>View</button>}
                    </td>
                  </tr>
                ))}
              </Table>
            </div>
          )}
      </Card>

      {open && <StatementDialog row={open} ym={ym} onClose={() => setOpen(null)} />}
      {dialog === "finalize" && <FinalizeDialog ym={ym} isAdmin={isAdmin} processingFrom={d?.processingFrom} onClose={() => setDialog(null)} onDone={() => { setDialog(null); load(); }} />}
      {dialog === "lock" && <LockDialog ym={ym} checks={d?.checks ?? []} canLock={d?.canLock} onClose={() => setDialog(null)} onDone={() => { setDialog(null); load(); }} />}
      {dialog === "unlock" && <UnlockDialog ym={ym} onClose={() => setDialog(null)} onDone={() => { setDialog(null); load(); }} />}
      {historyOpen && <HistoryDialog ym={ym} onClose={() => setHistoryOpen(false)} />}
    </div>
  );
}

function StatementDialog({ row, ym, onClose }) {
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const load = useCallback(() => monthlyAttendanceApi.statement(row.employeeId, ym).then(
    (data) => setState({ loading: false, error: "", data }),
    (e) => setState({ loading: false, error: apiError(e, "The statement could not be loaded.").message, data: null })), [row.employeeId, ym]);
  useEffect(() => { load(); }, [load]);
  return (
    <Dialog wide title={`${row.name} · ${monthLabel(ym)}`} description={row.role} onClose={onClose}
      footer={<button type="button" className={secondaryButton} onClick={onClose}>Close</button>}>
      {state.loading ? <LoadingPanel text="Loading the statement…" />
        : state.error ? <ErrorPanel message={state.error} onRetry={load} />
        : <StatementDetail statement={state.data} />}
    </Dialog>
  );
}

function FinalizeDialog({ ym, isAdmin, processingFrom, onClose, onDone }) {
  const [recompute, setRecompute] = useState(false);
  const [busy, setBusy] = useState(false);
  const submit = async () => {
    setBusy(true);
    try {
      const r = await monthlyAttendanceApi.finalize(ym, { recompute });
      const skipped = (r.skippedOverride ?? 0) + (r.skippedNoJoiningDate ?? 0) + (r.skippedTeachingOnly ?? 0);
      toast.success(`${monthLabel(ym)}: saved ${r.written} day${r.written === 1 ? "" : "s"}${r.unchanged ? `, ${r.unchanged} unchanged` : ""}${skipped ? `, ${skipped} left as they are` : ""}.`);
      onDone();
    } catch (e) {
      toast.error(apiError(e, "The month could not be finalized.").message);
    } finally { setBusy(false); }
  };
  return (
    <Dialog title={`Finalize ${monthLabel(ym)}`} onClose={onClose}
      description="Saves the status of every day that isn't saved yet, for every tracked staff member, with the daily rules."
      footer={<>
        <button type="button" className={secondaryButton} onClick={onClose}>Cancel</button>
        <button type="button" className={primaryButton} disabled={busy} onClick={submit}>{busy ? "Finalizing…" : "Finalize month"}</button>
      </>}>
      <ul className="list-disc space-y-1 pl-5 text-sm text-slate-700 dark:text-slate-200">
        <li>HR overrides are never changed.</li>
        <li>Staff without a joining date are never marked absent; they stay unresolved.</li>
        <li>Days with a class still awaiting review stay unsaved.</li>
        {!processingFrom && <li className="font-semibold text-amber-800 dark:text-amber-300">Daily processing is off, so this saves the first statuses for this month, including absences for staff with no check-in.</li>}
      </ul>
      {isAdmin && (
        <label className="mt-4 flex items-start gap-2 text-sm">
          <input type="checkbox" className="mt-0.5 h-4 w-4 rounded border-slate-300" checked={recompute} onChange={(e) => setRecompute(e.target.checked)} />
          <span>Also recompute days already saved by the rules (for example after an unlock). HR overrides are kept.</span>
        </label>
      )}
    </Dialog>
  );
}

function LockDialog({ ym, checks, canLock, onClose, onDone }) {
  const [busy, setBusy] = useState(false);
  const submit = async () => {
    setBusy(true);
    try {
      await monthlyAttendanceApi.lock(ym);
      toast.success(`${monthLabel(ym)} is locked. Every statement was saved.`);
      onDone();
    } catch (e) {
      toast.error(apiError(e, "The month could not be locked.").message);
      setBusy(false);
    }
  };
  const unmet = checks.filter((c) => !c.ok);
  return (
    <Dialog title={`Lock ${monthLabel(ym)}`} onClose={onClose}
      description="Locking saves every staff member's statement as the official record and freezes the month's attendance. Only you (the institute admin) can unlock it, with a reason."
      footer={<>
        <button type="button" className={secondaryButton} onClick={onClose}>Cancel</button>
        <button type="button" className={primaryButton} disabled={busy || !canLock} onClick={submit}>{busy ? "Locking…" : "Lock month"}</button>
      </>}>
      {unmet.length === 0
        ? <p className="text-sm text-emerald-700 dark:text-emerald-300">Every check is met.</p>
        : (
          <>
            <p className="mb-2 text-sm font-semibold text-slate-900 dark:text-white">Resolve these first:</p>
            <ul className="space-y-1 text-sm">{unmet.map((c) => <li key={c.code} className="flex gap-2"><Circle className="mt-0.5 h-4 w-4 shrink-0 text-amber-600" />{c.message}</li>)}</ul>
          </>
        )}
    </Dialog>
  );
}

function UnlockDialog({ ym, onClose, onDone }) {
  const [reason, setReason] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const submit = async (e) => {
    e.preventDefault();
    if (reason.trim().length < 3) { setError("Enter a reason (at least 3 characters)."); return; }
    setBusy(true);
    try {
      await monthlyAttendanceApi.unlock(ym, reason.trim());
      toast.success(`${monthLabel(ym)} is unlocked. The saved statements are kept as earlier versions.`);
      onDone();
    } catch (err) {
      const { message, fields } = apiError(err, "The month could not be unlocked.");
      setError(fields.reason ?? message);
      setBusy(false);
    }
  };
  return (
    <Dialog title={`Unlock ${monthLabel(ym)}`} onClose={onClose}
      description="The month's attendance can change again. The saved statements are kept and marked superseded; locking again saves a new version."
      footer={<>
        <button type="button" className={secondaryButton} onClick={onClose}>Cancel</button>
        <button type="submit" form="unlock-month-form" className={dangerButton} disabled={busy}>{busy ? "Unlocking…" : "Unlock month"}</button>
      </>}>
      <form id="unlock-month-form" onSubmit={submit}>
        <FormField label="Reason" htmlFor="unlock-reason" hint="Recorded in the month history with your name and the time." error={error}>
          <textarea id="unlock-reason" rows={3} maxLength={500} className={inputClass} value={reason} aria-invalid={error ? "true" : undefined}
            onChange={(e) => { setReason(e.target.value); setError(""); }} placeholder="For example: Leave for 10 March was approved late." />
        </FormField>
      </form>
    </Dialog>
  );
}

const EVENT_LABEL = { Finalize: "Finalized", Lock: "Locked", Unlock: "Unlocked", Export: "Exported CSV" };

function HistoryDialog({ ym, onClose }) {
  const [state, setState] = useState({ loading: true, error: "", items: [] });
  const load = useCallback(() => monthlyAttendanceApi.history(ym).then(
    (items) => setState({ loading: false, error: "", items: Array.isArray(items) ? items : [] }),
    (e) => setState({ loading: false, error: apiError(e, "The history could not be loaded.").message, items: [] })), [ym]);
  useEffect(() => { load(); }, [load]);
  const items = useMemo(() => state.items, [state.items]);
  return (
    <Dialog wide title={`History · ${monthLabel(ym)}`} description="Every finalization, lock, unlock and export. Entries can't be changed or removed." onClose={onClose}
      footer={<button type="button" className={secondaryButton} onClick={onClose}>Close</button>}>
      {state.loading ? <LoadingPanel text="Loading history…" />
        : state.error ? <ErrorPanel message={state.error} onRetry={load} />
        : items.length === 0 ? <EmptyPanel title="Nothing yet" text="Nothing has been finalized, locked or exported for this month." />
        : (
          <ol className="divide-y divide-slate-100 dark:divide-slate-800">
            {items.map((e) => (
              <li key={e.id} className="py-2 text-sm">
                <p><span className="font-semibold text-slate-900 dark:text-white">{EVENT_LABEL[e.event] ?? e.event}</span>
                  {e.snapshotVersion ? <span className="text-slate-500"> · version {e.snapshotVersion}</span> : null}
                  <span className="text-slate-500"> · {new Date(e.atUtc).toLocaleString("en-IN")} · {e.actor} ({e.role})</span></p>
                {e.reason && <p className="text-slate-700 dark:text-slate-200">Reason: “{e.reason}”</p>}
              </li>
            ))}
          </ol>
        )}
    </Dialog>
  );
}
