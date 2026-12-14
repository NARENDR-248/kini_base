import { useCallback, useEffect, useMemo, useState } from "react";
import toast from "react-hot-toast";
import { CalendarClock, History, Search, Trash2 } from "lucide-react";
import { Card, ErrorPanel, LoadingPanel, EmptyPanel } from "@shared/components/billing/BillingUi";
import { attendanceSetupApi, apiError } from "@shared/services/attendanceSetupApi";
import { Dialog, FormField, Pill, Table, dangerButton, inputClass, primaryButton, secondaryButton } from "./SetupUi";
import { prettyDate, today } from "./setupFormat";

/** Assigns a shift or a weekly-off pattern to the chosen staff from a date (D2: date ranges). */
function AssignDialog({ kind, staff, options, onClose, onSaved }) {
  const isShift = kind === "shift";
  const [optionId, setOptionId] = useState(options[0]?.id ?? "");
  const [from, setFrom] = useState(today());
  const [to, setTo] = useState("");
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);

  const save = async (e) => {
    e.preventDefault();
    setBusy(true);
    setErrors({});
    const dto = { employeeIds: staff.map((s) => s.employeeId), effectiveFrom: from, effectiveTo: to || null, [isShift ? "shiftId" : "weeklyOffPolicyId"]: Number(optionId) };
    try {
      const r = isShift ? await attendanceSetupApi.assignShift(dto) : await attendanceSetupApi.assignWeeklyOff(dto);
      toast.success(`${isShift ? "Shift" : "Weekly off"} assigned to ${r.created} staff.`);
      if (r.closedPrevious?.length) toast(`Earlier assignment ended for ${r.closedPrevious.join(", ")}${to ? " and resumes after this one" : ""}.`, { duration: 6000 });
      onSaved();
    } catch (err) {
      const { message, fields } = apiError(err, "The assignment could not be saved.");
      setErrors(fields);
      toast.error(message, { duration: 7000 });
    } finally { setBusy(false); }
  };

  return (
    <Dialog title={isShift ? "Assign shift" : "Assign weekly off"} description={`${staff.length} staff: ${staff.map((s) => s.name).join(", ")}`} onClose={onClose}
      footer={<>
        <button type="button" className={secondaryButton} onClick={onClose}>Cancel</button>
        <button type="submit" form="assign-form" className={primaryButton} disabled={busy || !optionId}>{busy ? "Saving…" : "Assign"}</button>
      </>}>
      <form id="assign-form" onSubmit={save} className="grid gap-4 sm:grid-cols-2">
        <div className="sm:col-span-2">
          <FormField label={isShift ? "Shift" : "Weekly-off pattern"} htmlFor="assign-option">
            <select id="assign-option" className={inputClass} value={optionId} onChange={(e) => setOptionId(e.target.value)} required>
              {options.map((o) => <option key={o.id} value={o.id}>{o.label}</option>)}
            </select>
          </FormField>
        </div>
        <FormField label="From" error={errors.effectiveFrom} htmlFor="assign-from">
          <input id="assign-from" type="date" className={inputClass} value={from} onChange={(e) => setFrom(e.target.value)} required />
        </FormField>
        <FormField label="Until (optional)" error={errors.effectiveTo} hint="Leave empty to keep it until changed." htmlFor="assign-to">
          <input id="assign-to" type="date" className={inputClass} value={to} min={from} onChange={(e) => setTo(e.target.value)} />
        </FormField>
        <p className="text-xs text-slate-500 sm:col-span-2">
          An open-ended earlier assignment ends the day before this one starts. With an end date, the earlier one resumes the next day. Months already locked cannot change.
        </p>
      </form>
    </Dialog>
  );
}

function HistoryDialog({ employee, perms, onClose, onChanged }) {
  const [rows, setRows] = useState(null);
  const [error, setError] = useState("");
  const load = useCallback(() => {
    Promise.all([attendanceSetupApi.shiftAssignments(employee.employeeId), attendanceSetupApi.weeklyOffAssignments(employee.employeeId)]).then(
      ([shifts, offs]) => setRows([
        ...shifts.map((a) => ({ key: `s${a.shiftAssignmentId}`, kind: "Shift", name: a.shiftName, from: a.effectiveFrom, to: a.effectiveTo, by: a.assignedBy, remove: () => attendanceSetupApi.deleteShiftAssignment(a.shiftAssignmentId) })),
        ...offs.map((o) => ({ key: `w${o.employeeWeeklyOffId}`, kind: "Weekly off", name: o.policyName, from: o.effectiveFrom, to: o.effectiveTo, remove: () => attendanceSetupApi.deleteWeeklyOffAssignment(o.employeeWeeklyOffId) })),
      ].sort((a, b) => b.from.localeCompare(a.from))),
      (e) => setError(apiError(e, "The history could not be loaded.").message));
  }, [employee.employeeId]);
  useEffect(load, [load]);

  const remove = async (row) => {
    try {
      await row.remove();
      toast.success("Assignment removed.");
      load();
      onChanged();
    } catch (e) { toast.error(apiError(e, "The assignment could not be removed.").message); }
  };

  return (
    <Dialog wide title={`${employee.name}: assignment history`} description="Without an assignment on a date, the default shift and weekly off apply." onClose={onClose}>
      {error ? <ErrorPanel message={error} onRetry={load} /> : !rows ? <LoadingPanel /> : rows.length === 0
        ? <EmptyPanel title="No assignments" text="This person follows the defaults." />
        : (
          <Table head={["Type", "Assigned", "From", "Until", "By", ""]}>
            {rows.map((r) => (
              <tr key={r.key}>
                <td className="px-4 py-2.5"><Pill tone={r.kind === "Shift" ? "blue" : "amber"}>{r.kind}</Pill></td>
                <td className="px-4 py-2.5 font-semibold">{r.name}</td>
                <td className="px-4 py-2.5 whitespace-nowrap">{prettyDate(r.from)}</td>
                <td className="px-4 py-2.5 whitespace-nowrap">{r.to ? prettyDate(r.to) : "Until changed"}</td>
                <td className="px-4 py-2.5 text-slate-500">{r.by || "—"}</td>
                <td className="px-4 py-2.5 text-right">{perms.edit && <button type="button" className={dangerButton} onClick={() => remove(r)}><Trash2 className="h-4 w-4" /><span className="sr-only">Remove</span></button>}</td>
              </tr>
            ))}
          </Table>
        )}
    </Dialog>
  );
}

export default function StaffTab({ perms, onChanged }) {
  const [data, setData] = useState({ loading: true, error: "", staff: [], shifts: [], offs: [] });
  const [selected, setSelected] = useState(new Set());
  const [search, setSearch] = useState("");
  const [dialog, setDialog] = useState(null);
  const [history, setHistory] = useState(null);

  const load = useCallback(() => {
    Promise.all([attendanceSetupApi.employees(), attendanceSetupApi.shifts(), attendanceSetupApi.weeklyOffs()]).then(
      ([staff, shifts, offs]) => setData({ loading: false, error: "", staff, shifts, offs }),
      (e) => setData((d) => ({ ...d, loading: false, error: apiError(e, "Staff could not be loaded.").message })));
  }, []);
  useEffect(load, [load]);

  const visible = useMemo(() => {
    const q = search.trim().toLowerCase();
    return q ? data.staff.filter((s) => `${s.name} ${s.role} ${s.departmentName ?? ""}`.toLowerCase().includes(q)) : data.staff;
  }, [data.staff, search]);
  const chosen = data.staff.filter((s) => selected.has(s.employeeId));
  const allVisible = visible.length > 0 && visible.every((s) => selected.has(s.employeeId));
  const toggle = (id) => setSelected((prev) => { const next = new Set(prev); next.has(id) ? next.delete(id) : next.add(id); return next; });
  const toggleAll = () => setSelected((prev) => { const next = new Set(prev); visible.forEach((s) => (allVisible ? next.delete(s.employeeId) : next.add(s.employeeId))); return next; });
  const saved = () => { setDialog(null); setSelected(new Set()); load(); onChanged?.(); };

  return (
    <Card title="Staff assignments" description="Today's shift and weekly off for each staff member. Select staff to assign in bulk."
      action={perms.edit && <div className="flex flex-wrap gap-2">
        <button type="button" className={primaryButton} disabled={!chosen.length || !data.shifts.length} onClick={() => setDialog("shift")}><CalendarClock className="h-4 w-4" /> Assign shift{chosen.length ? ` (${chosen.length})` : ""}</button>
        <button type="button" className={secondaryButton} disabled={!chosen.length || !data.offs.length} onClick={() => setDialog("off")}>Assign weekly off</button>
      </div>}>
      <label className="mb-3 flex max-w-sm items-center gap-2 rounded-xl border border-slate-300 px-3 dark:border-slate-700">
        <Search className="h-4 w-4 text-slate-400" aria-hidden="true" />
        <input value={search} onChange={(e) => setSearch(e.target.value)} aria-label="Search staff" placeholder="Search name, role or department" className="min-w-0 flex-1 bg-transparent py-2 text-sm outline-none" />
      </label>
      {data.loading ? <LoadingPanel text="Loading staff…" /> : data.error ? <ErrorPanel message={data.error} onRetry={load} /> : (
        <Table head={[<span key="s" className="sr-only">Select</span>, "Staff", "Department", "Shift today", "Weekly off today", "Mode", <span key="h" className="sr-only">History</span>]}
          empty={visible.length === 0 && <EmptyPanel title="No staff found" />}>
          {visible.length > 0 && perms.edit && (
            <tr className="bg-slate-50/60 dark:bg-slate-800/30">
              <td className="px-4 py-2"><input type="checkbox" aria-label="Select all shown staff" checked={allVisible} onChange={toggleAll} /></td>
              <td colSpan={6} className="px-4 py-2 text-xs text-slate-500">{chosen.length} selected</td>
            </tr>
          )}
          {visible.map((s) => (
            <tr key={s.employeeId} className={selected.has(s.employeeId) ? "bg-blue-50/50 dark:bg-blue-500/5" : ""}>
              <td className="px-4 py-2.5">{perms.edit && <input type="checkbox" aria-label={`Select ${s.name}`} checked={selected.has(s.employeeId)} onChange={() => toggle(s.employeeId)} />}</td>
              <td className="px-4 py-2.5"><div className="font-semibold text-slate-900 dark:text-white">{s.name}</div><div className="text-xs text-slate-500">{s.role}</div></td>
              <td className="px-4 py-2.5 text-slate-600 dark:text-slate-300">{s.departmentName || "—"}</td>
              <td className="px-4 py-2.5">{s.shiftName ? <>{s.shiftName} {s.isDefaultShift && <Pill>default</Pill>}</> : <span className="text-amber-700">No shift set</span>}</td>
              <td className="px-4 py-2.5">{s.weeklyOffName ? <>{s.weeklyOffName} {s.isDefaultWeeklyOff && <Pill>default</Pill>}</> : <span className="text-slate-500">None</span>}</td>
              <td className="px-4 py-2.5">{s.attendanceMode === "TeachingOnly" ? <Pill tone="amber">Teaching only</Pill> : <Pill>Office</Pill>}</td>
              <td className="px-4 py-2.5 text-right"><button type="button" className={secondaryButton} onClick={() => setHistory(s)}><History className="h-4 w-4" /><span className="sr-only">History for {s.name}</span></button></td>
            </tr>
          ))}
        </Table>
      )}
      {dialog === "shift" && <AssignDialog kind="shift" staff={chosen} options={data.shifts.map((s) => ({ id: s.shiftId, label: `${s.name} (${s.startTime}–${s.endTime})` }))} onClose={() => setDialog(null)} onSaved={saved} />}
      {dialog === "off" && <AssignDialog kind="off" staff={chosen} options={data.offs.map((o) => ({ id: o.weeklyOffPolicyId, label: `${o.name}: ${o.description}` }))} onClose={() => setDialog(null)} onSaved={saved} />}
      {history && <HistoryDialog employee={history} perms={perms} onClose={() => setHistory(null)} onChanged={() => { load(); onChanged?.(); }} />}
    </Card>
  );
}
