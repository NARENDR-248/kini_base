import { useCallback, useEffect, useMemo, useState } from "react";
import { CalendarDays, ChevronLeft, ChevronRight, RefreshCw, Search, Wrench } from "lucide-react";
import { toast } from "sonner";
import { Card, EmptyPanel, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { Dialog, FormField, Pill, Table, inputClass, primaryButton, secondaryButton } from "@features/attendance-setup/components/SetupUi";
import { prettyDate, today as todayIso } from "@features/attendance-setup/components/setupFormat";
import { punchTime } from "@shared/utils/punchTime";
import { apiError, dailyAttendanceApi } from "@shared/services/attendanceSetupApi";
import DailyStatusBadge from "./DailyStatusBadge";
import { BOARD_STATUSES, ORIGIN, OVERRIDE_STATUSES, shiftDate, statusLabel, statusTone, workedText } from "./dayStatus";

const TONE_RING = {
  green: "border-emerald-200 bg-emerald-50/60 text-emerald-800 dark:border-emerald-500/30 dark:bg-emerald-500/10 dark:text-emerald-200",
  amber: "border-amber-200 bg-amber-50/60 text-amber-900 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200",
  red: "border-rose-200 bg-rose-50/60 text-rose-800 dark:border-rose-500/30 dark:bg-rose-500/10 dark:text-rose-200",
  blue: "border-blue-200 bg-blue-50/60 text-blue-800 dark:border-blue-500/30 dark:bg-blue-500/10 dark:text-blue-200",
  slate: "border-slate-200 bg-slate-50 text-slate-700 dark:border-slate-700 dark:bg-slate-800/60 dark:text-slate-200",
};

/**
 * HRMS Phase 1, Step 5: the daily attendance board and the incomplete-days queue, for HR and the institute admin.
 * Today is shown live; earlier days as saved by daily processing (or worked out now, labelled "Not processed").
 */
export default function DailyAttendanceBoard({ canResolve = false, canRecompute = false }) {
  const [date, setDate] = useState(todayIso);
  const [status, setStatus] = useState("");
  const [search, setSearch] = useState("");
  // `key` is the date the data belongs to; while it differs from `date` the board is loading.
  const [state, setState] = useState({ key: null, error: "", data: null });
  const [queue, setQueue] = useState({ loaded: false, error: "", items: [] });
  const [resolving, setResolving] = useState(null);
  const [recomputeOpen, setRecomputeOpen] = useState(false);

  const load = useCallback(() => dailyAttendanceApi.board({ date }).then(
    (data) => setState({ key: date, error: "", data }),
    (e) => setState({ key: date, error: apiError(e, "The daily board could not be loaded.").message, data: null })), [date]);

  const loadQueue = useCallback(() => dailyAttendanceApi.incomplete({ from: shiftDate(todayIso(), -30), to: todayIso() }).then(
    (items) => setQueue({ loaded: true, error: "", items: Array.isArray(items) ? items : [] }),
    (e) => setQueue({ loaded: true, error: apiError(e, "Incomplete days could not be loaded.").message, items: [] })), []);
  const loading = state.key !== date;

  useEffect(() => { load(); }, [load]);
  useEffect(() => { loadQueue(); }, [loadQueue]);

  const rows = useMemo(() => {
    const all = state.data?.rows ?? [];
    const q = search.trim().toLowerCase();
    return all.filter((r) => (!status || r.status === status) &&
      (!q || r.name.toLowerCase().includes(q) || (r.role ?? "").toLowerCase().includes(q) || (r.departmentName ?? "").toLowerCase().includes(q)));
  }, [state.data, status, search]);

  const counts = state.data?.counts ?? {};
  const isToday = date === todayIso();
  const processingFrom = state.data?.processingFrom;

  const afterChange = () => { load(); loadQueue(); };

  return (
    <div className="space-y-4">
      <Card
        title="Daily attendance"
        description={processingFrom
          ? `Daily processing is on from ${prettyDate(processingFrom)}. Each day is saved after the shift ends plus the check-out grace.`
          : "Daily processing is off. Days are worked out from punches when you open them but not saved. The institute admin can turn it on in Attendance Setup → Policy."}
        action={
          <div className="flex flex-wrap items-center gap-2">
            <div className="flex items-center rounded-xl border border-slate-300 dark:border-slate-700">
              <button type="button" aria-label="Previous day" className="rounded-l-xl p-2 hover:bg-slate-50 dark:hover:bg-slate-800" onClick={() => setDate((d) => shiftDate(d, -1))}><ChevronLeft className="h-4 w-4" /></button>
              <label className="sr-only" htmlFor="daily-board-date">Date</label>
              <input id="daily-board-date" type="date" value={date} max={todayIso()} onChange={(e) => e.target.value && setDate(e.target.value)}
                className="border-x border-slate-300 bg-transparent px-2 py-1.5 text-sm font-semibold text-slate-800 outline-none dark:border-slate-700 dark:text-slate-100" />
              <button type="button" aria-label="Next day" disabled={isToday} className="rounded-r-xl p-2 hover:bg-slate-50 disabled:opacity-40 dark:hover:bg-slate-800" onClick={() => setDate((d) => shiftDate(d, 1))}><ChevronRight className="h-4 w-4" /></button>
            </div>
            {!isToday && <button type="button" className={secondaryButton} onClick={() => setDate(todayIso())}><CalendarDays className="h-4 w-4" /> Today</button>}
            <button type="button" className={secondaryButton} onClick={afterChange} aria-label="Refresh"><RefreshCw className="h-4 w-4" /></button>
            {canRecompute && <button type="button" className={secondaryButton} disabled={isToday || !state.data} onClick={() => setRecomputeOpen(true)}
              title={isToday ? "Today is saved after the day closes" : undefined}><Wrench className="h-4 w-4" /> Process this day</button>}
          </div>
        }
      >
        {loading ? <LoadingPanel text="Loading the daily board…" />
          : state.error ? <ErrorPanel message={state.error} onRetry={load} />
          : (
            <div className="space-y-4">
              <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-5" role="group" aria-label="Filter by status">
                {BOARD_STATUSES.filter((s) => counts[s] || ["Present", "Late", "Absent", "Incomplete", "Leave"].includes(s)).map((s) => {
                  const active = status === s;
                  return (
                    <button key={s} type="button" aria-pressed={active} onClick={() => setStatus(active ? "" : s)}
                      className={`rounded-xl border px-3 py-2 text-left transition ${TONE_RING[statusTone(s)]} ${active ? "ring-2 ring-[#0f55f7]" : "hover:shadow-sm"}`}>
                      <span className="block text-xl font-bold tabular-nums">{counts[s] ?? 0}</span>
                      <span className="block text-xs font-semibold">{statusLabel(s)}</span>
                    </button>
                  );
                })}
              </div>

              <div className="flex flex-wrap items-center justify-between gap-2">
                <p className="text-sm text-slate-500">
                  {prettyDate(date)}{isToday ? " · live" : ""} · {state.data.total} staff
                  {status && <> · showing <strong>{statusLabel(status)}</strong> <button type="button" className="font-semibold text-[#0f55f7] hover:underline" onClick={() => setStatus("")}>clear</button></>}
                  {state.data.monthLocked && <> · <Pill tone="amber">Month locked</Pill></>}
                </p>
                <div className="relative w-full sm:w-64">
                  <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
                  <input type="search" aria-label="Search staff" placeholder="Search name, role, department" value={search} onChange={(e) => setSearch(e.target.value)} className={`${inputClass} pl-9`} />
                </div>
              </div>

              <Table head={["Staff", "Shift", "Check in", "Check out", "Worked", "Status", "Source"]}
                empty={rows.length === 0 ? <EmptyPanel title="No staff match" text={status || search ? "Try another status or search." : "No tracked staff for this day."} /> : null}>
                {rows.map((r) => (
                  <tr key={r.employeeId} className="align-top">
                    <td className="px-4 py-2.5">
                      <p className="font-semibold text-slate-900 dark:text-white">{r.name}</p>
                      <p className="text-xs text-slate-500">{[r.role, r.departmentName].filter(Boolean).join(" · ")}</p>
                    </td>
                    <td className="px-4 py-2.5 text-xs text-slate-600 dark:text-slate-300">
                      {r.holidayName ? <span className="font-semibold">{r.holidayName}</span> : r.shiftName ? <>{r.shiftName}<br /><span className="text-slate-400">{r.shiftTime}</span></> : "—"}
                    </td>
                    <td className="px-4 py-2.5 tabular-nums">{r.checkIn ? punchTime(r.checkIn) : "—"}</td>
                    <td className="px-4 py-2.5 tabular-nums">{r.checkOut ? punchTime(r.checkOut) : "—"}</td>
                    <td className="px-4 py-2.5 tabular-nums">{workedText(r.workedMinutes)}</td>
                    <td className="px-4 py-2.5">
                      <div className="flex flex-col items-start gap-1">
                        <DailyStatusBadge status={r.status} lateMinutes={r.lateMinutes} />
                        {r.isEarlyLeave && <span className="text-xs text-amber-700 dark:text-amber-300">Left {r.earlyMinutes}m early</span>}
                        {r.workedOnOffDay && <span className="text-xs text-blue-700 dark:text-blue-300">Worked on a day off</span>}
                        {r.note && <span className="max-w-[220px] text-xs text-slate-500">{r.note}</span>}
                      </div>
                    </td>
                    <td className="px-4 py-2.5 text-xs">
                      <span title={ORIGIN[r.origin]?.hint} className="font-semibold text-slate-600 dark:text-slate-300">{ORIGIN[r.origin]?.label ?? r.origin}</span>
                      {r.origin === "Override" && r.overrideReason && <p className="max-w-[200px] text-slate-500">“{r.overrideReason}”</p>}
                    </td>
                  </tr>
                ))}
              </Table>
            </div>
          )}
      </Card>

      <Card title="Incomplete days" description="Checked in but never checked out, in the last 30 days. Resolving one records your name, the time and the reason; the original punches are kept.">
        {!queue.loaded ? <LoadingPanel text="Loading incomplete days…" />
          : queue.error ? <ErrorPanel message={queue.error} onRetry={loadQueue} />
          : queue.items.length === 0 ? <EmptyPanel title="Nothing to resolve" text="Days appear here after daily processing saves them as incomplete." />
          : (
            <Table head={["Staff", "Date", "Shift", "Checked in", ""]}>
              {queue.items.map((q) => (
                <tr key={q.summaryId}>
                  <td className="px-4 py-2.5"><p className="font-semibold text-slate-900 dark:text-white">{q.name}</p><p className="text-xs text-slate-500">{q.role}</p></td>
                  <td className="px-4 py-2.5">{prettyDate(q.date)}</td>
                  <td className="px-4 py-2.5 text-xs">{q.shiftName ?? "—"}</td>
                  <td className="px-4 py-2.5 tabular-nums">{q.checkIn ? punchTime(q.checkIn) : "—"}{q.isLate && <span className="ml-1 text-xs text-amber-700">late {q.lateMinutes}m</span>}</td>
                  <td className="px-4 py-2.5 text-right">
                    {canResolve && q.canResolve
                      ? <button type="button" className={secondaryButton} onClick={() => setResolving(q)}>Resolve</button>
                      : <span className="text-xs text-slate-500">{q.cannotResolveReason ?? (canResolve ? "" : "View only")}</span>}
                  </td>
                </tr>
              ))}
            </Table>
          )}
      </Card>

      {resolving && <ResolveDialog item={resolving} onClose={() => setResolving(null)} onDone={() => { setResolving(null); afterChange(); }} />}
      {recomputeOpen && state.data && <RecomputeDialog date={date} rows={state.data.rows} onClose={() => setRecomputeOpen(false)} onDone={() => { setRecomputeOpen(false); afterChange(); }} />}
    </div>
  );
}

function ResolveDialog({ item, onClose, onDone }) {
  const [form, setForm] = useState({ status: "Present", reason: "" });
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  const submit = async (e) => {
    e.preventDefault();
    if (form.reason.trim().length < 3) { setErrors({ reason: "Enter a reason (at least 3 characters)." }); return; }
    setBusy(true);
    try {
      await dailyAttendanceApi.override(item.summaryId, { status: form.status, reason: form.reason.trim() });
      toast.success(`${item.name}, ${prettyDate(item.date)}: marked ${statusLabel(form.status)}.`);
      onDone();
    } catch (err) {
      const { message, fields } = apiError(err, "The day could not be updated.");
      setErrors(fields);
      toast.error(message);
    } finally { setBusy(false); }
  };
  return (
    <Dialog title="Resolve incomplete day" description={`${item.name} · ${prettyDate(item.date)}${item.checkIn ? ` · checked in ${punchTime(item.checkIn)}` : ""}`} onClose={onClose}
      footer={<>
        <button type="button" className={secondaryButton} onClick={onClose}>Cancel</button>
        <button type="submit" form="resolve-day-form" className={primaryButton} disabled={busy}>{busy ? "Saving…" : "Save"}</button>
      </>}>
      <form id="resolve-day-form" onSubmit={submit} className="space-y-4">
        <FormField label="Status for this day" htmlFor="resolve-status" error={errors.status}>
          <select id="resolve-status" className={inputClass} value={form.status} onChange={(e) => setForm({ ...form, status: e.target.value })}>
            {OVERRIDE_STATUSES.map((s) => <option key={s} value={s}>{statusLabel(s)}</option>)}
          </select>
        </FormField>
        <FormField label="Reason" htmlFor="resolve-reason" hint="Saved with your name and the time." error={errors.reason}>
          <textarea id="resolve-reason" rows={3} maxLength={500} className={inputClass} value={form.reason}
            aria-invalid={errors.reason ? "true" : undefined}
            onChange={(e) => { setForm({ ...form, reason: e.target.value }); setErrors({}); }}
            placeholder="For example: Forgot to check out; left at 6:40 PM (confirmed by the coordinator)." />
        </FormField>
      </form>
    </Dialog>
  );
}

/** Institute admin: save one past day for chosen staff. Nobody is selected at first, so nothing is saved by accident. */
function RecomputeDialog({ date, rows, onClose, onDone }) {
  const [selected, setSelected] = useState([]);
  const [busy, setBusy] = useState(false);
  const toggle = (id) => setSelected((s) => (s.includes(id) ? s.filter((x) => x !== id) : [...s, id]));
  const submit = async () => {
    setBusy(true);
    try {
      const r = await dailyAttendanceApi.recompute({ from: date, to: date, employeeIds: selected });
      const skipped = (r.skippedOverride ?? 0) + (r.skippedLockedMonth ?? 0) + (r.skippedNoJoiningDate ?? 0) + (r.skippedTeachingOnly ?? 0) + (r.skippedNotClosed ?? 0);
      toast.success(`Saved ${r.written} day${r.written === 1 ? "" : "s"}${r.unchanged ? `, ${r.unchanged} unchanged` : ""}${skipped ? `, ${skipped} skipped` : ""}.`);
      onDone();
    } catch (err) {
      toast.error(apiError(err, "The day could not be processed.").message);
    } finally { setBusy(false); }
  };
  return (
    <Dialog title={`Process ${prettyDate(date)}`} wide onClose={onClose}
      description="Saves this day's status for the staff you choose. HR overrides, locked months and staff without a joining date who have no punch are left as they are."
      footer={<>
        <button type="button" className={secondaryButton} onClick={onClose}>Cancel</button>
        <button type="button" className={primaryButton} disabled={busy || selected.length === 0} onClick={submit}>{busy ? "Saving…" : `Save for ${selected.length} staff`}</button>
      </>}>
      <div className="mb-2 flex items-center justify-between text-sm">
        <span className="text-slate-500">{selected.length} of {rows.length} selected</span>
        <button type="button" className="font-semibold text-[#0f55f7] hover:underline" onClick={() => setSelected(selected.length === rows.length ? [] : rows.map((r) => r.employeeId))}>
          {selected.length === rows.length ? "Clear" : "Select all"}
        </button>
      </div>
      <ul className="max-h-80 divide-y divide-slate-100 overflow-y-auto rounded-xl border border-slate-200 dark:divide-slate-800 dark:border-slate-800">
        {rows.map((r) => (
          <li key={r.employeeId}>
            <label className="flex cursor-pointer items-center gap-3 px-3 py-2 hover:bg-slate-50 dark:hover:bg-slate-800/50">
              <input type="checkbox" checked={selected.includes(r.employeeId)} onChange={() => toggle(r.employeeId)} className="h-4 w-4 rounded border-slate-300" />
              <span className="flex-1 text-sm"><span className="font-semibold">{r.name}</span> <span className="text-slate-500">{r.role}</span></span>
              <DailyStatusBadge status={r.status} lateMinutes={r.lateMinutes} />
            </label>
          </li>
        ))}
      </ul>
    </Dialog>
  );
}
