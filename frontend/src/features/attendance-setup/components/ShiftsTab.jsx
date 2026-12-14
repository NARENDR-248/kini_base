import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { Clock4, Pencil, Plus, Star, Trash2 } from "lucide-react";
import { Card, ErrorPanel, LoadingPanel, EmptyPanel } from "@shared/components/billing/BillingUi";
import { attendanceSetupApi, apiError } from "@shared/services/attendanceSetupApi";
import { ConfirmDialog, Dialog, FormField, Pill, Table, dangerButton, inputClass, primaryButton, secondaryButton } from "./SetupUi";
import { minutesText } from "./setupFormat";

const BLANK = { name: "", startTime: "09:30", endTime: "18:30", breakMinutes: 60, graceMinutes: 10, earlyLeaveMinutes: 10, halfDayMinMinutes: 240, fullDayMinMinutes: 420 };

function ShiftForm({ initial, onClose, onSaved }) {
  const [form, setForm] = useState(initial ? { ...BLANK, ...initial } : BLANK);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  const set = (patch) => setForm((f) => ({ ...f, ...patch }));
  const num = (key) => (e) => set({ [key]: e.target.value === "" ? "" : Number(e.target.value) });

  const [sh, sm] = form.startTime.split(":").map(Number);
  const [eh, em] = form.endTime.split(":").map(Number);
  const length = eh * 60 + em - (sh * 60 + sm);
  const working = length - (Number(form.breakMinutes) || 0);

  const save = async (e) => {
    e.preventDefault();
    setBusy(true);
    setErrors({});
    try {
      const dto = { ...form, name: form.name.trim() };
      const saved = initial ? await attendanceSetupApi.updateShift(initial.shiftId, dto) : await attendanceSetupApi.createShift(dto);
      toast.success(initial ? "Shift saved." : saved.isDefault ? "Shift created. It is the default shift." : "Shift created.");
      onSaved();
    } catch (err) {
      const { message, fields } = apiError(err, "The shift could not be saved.");
      setErrors(fields);
      toast.error(message);
    } finally {
      setBusy(false);
    }
  };

  const field = (key, label, hint) => (
    <FormField label={label} hint={hint} error={errors[key]} htmlFor={`shift-${key}`}>
      <input id={`shift-${key}`} type="number" min="0" className={inputClass} value={form[key]} onChange={num(key)} required />
    </FormField>
  );

  return (
    <Dialog title={initial ? `Edit ${initial.name}` : "New shift"} description="Day shifts only for now: the shift must start and end on the same day." onClose={onClose}
      footer={<>
        <button type="button" className={secondaryButton} onClick={onClose}>Cancel</button>
        <button type="submit" form="shift-form" className={primaryButton} disabled={busy}>{busy ? "Saving…" : "Save shift"}</button>
      </>}>
      <form id="shift-form" onSubmit={save} className="grid gap-4 sm:grid-cols-2">
        <div className="sm:col-span-2">
          <FormField label="Name" error={errors.name} htmlFor="shift-name">
            <input id="shift-name" className={inputClass} value={form.name} maxLength={100} onChange={(e) => set({ name: e.target.value })} placeholder="General shift" required />
          </FormField>
        </div>
        <FormField label="Starts" error={errors.startTime} htmlFor="shift-start">
          <input id="shift-start" type="time" className={inputClass} value={form.startTime} onChange={(e) => set({ startTime: e.target.value })} required />
        </FormField>
        <FormField label="Ends" error={errors.endTime} htmlFor="shift-end">
          <input id="shift-end" type="time" className={inputClass} value={form.endTime} onChange={(e) => set({ endTime: e.target.value })} required />
        </FormField>
        {field("breakMinutes", "Break (minutes)", length > 0 ? `Working time: ${minutesText(Math.max(0, working))}` : null)}
        {field("graceMinutes", "Late after (minutes of grace)", `Check-in after ${form.startTime} + grace counts as late.`)}
        {field("earlyLeaveMinutes", "Early leave allowance (minutes)", "Leaving earlier than this before the end counts as early.")}
        <div className="hidden sm:block" />
        {field("halfDayMinMinutes", "Half day from (worked minutes)", "Less than this is absent.")}
        {field("fullDayMinMinutes", "Full day from (worked minutes)", "Between the two is a half day.")}
      </form>
    </Dialog>
  );
}

export default function ShiftsTab({ perms, onChanged }) {
  const [state, setState] = useState({ loading: true, error: "", rows: [] });
  const [showInactive, setShowInactive] = useState(false);
  const [editing, setEditing] = useState(null);
  const [deleting, setDeleting] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(() => {
    attendanceSetupApi.shifts(showInactive).then(
      (rows) => setState({ loading: false, error: "", rows }),
      (e) => setState({ loading: false, error: apiError(e, "Shifts could not be loaded.").message, rows: [] }));
  }, [showInactive]);
  useEffect(load, [load]);

  const refresh = () => { load(); onChanged?.(); };

  const makeDefault = async (s) => {
    try {
      await attendanceSetupApi.setDefaultShift(s.shiftId);
      toast.success(`${s.name} is now the default shift.`);
      refresh();
    } catch (e) { toast.error(apiError(e, "The default could not be changed.").message); }
  };

  const remove = async () => {
    setBusy(true);
    try {
      toast.success(await attendanceSetupApi.deleteShift(deleting.shiftId) || "Shift removed.");
      setDeleting(null);
      refresh();
    } catch (e) { toast.error(apiError(e, "The shift could not be removed.").message); }
    finally { setBusy(false); }
  };

  return (
    <Card title="Shifts" description="Staff without an assigned shift follow the default shift."
      action={<div className="flex flex-wrap items-center gap-2">
        <label className="flex items-center gap-2 text-sm text-slate-600 dark:text-slate-300">
          <input type="checkbox" checked={showInactive} onChange={(e) => setShowInactive(e.target.checked)} /> Show retired shifts
        </label>
        {perms.add && <button type="button" className={primaryButton} onClick={() => setEditing("new")}><Plus className="h-4 w-4" /> New shift</button>}
      </div>}>
      {state.loading ? <LoadingPanel text="Loading shifts…" />
        : state.error ? <ErrorPanel message={state.error} onRetry={load} />
          : state.rows.length === 0 ? (
            <EmptyPanel title="No shifts yet" text="Create the institute's usual working hours first. It becomes the default shift for every staff member."
              action={perms.add && <button type="button" className={primaryButton} onClick={() => setEditing("new")}><Plus className="h-4 w-4" /> Create first shift</button>} />
          ) : (
            <Table head={["Shift", "Hours", "Late / early", "Half / full day", "Staff now", ""]}>
              {state.rows.map((s) => (
                <tr key={s.shiftId} className={s.isActive ? "" : "opacity-60"}>
                  <td className="px-4 py-3">
                    <div className="flex items-center gap-2 font-bold text-slate-900 dark:text-white"><Clock4 className="h-4 w-4 text-slate-400" aria-hidden="true" />{s.name}</div>
                    <div className="mt-1 flex gap-1.5">{s.isDefault && <Pill tone="blue">Default</Pill>}{!s.isActive && <Pill>Retired</Pill>}</div>
                  </td>
                  <td className="px-4 py-3 whitespace-nowrap">{s.startTime}–{s.endTime}<div className="text-xs text-slate-500">{minutesText(s.scheduledMinutes)} after {s.breakMinutes} min break</div></td>
                  <td className="px-4 py-3 whitespace-nowrap">{s.graceMinutes} min grace<div className="text-xs text-slate-500">{s.earlyLeaveMinutes} min early allowance</div></td>
                  <td className="px-4 py-3 whitespace-nowrap">{minutesText(s.halfDayMinMinutes)} / {minutesText(s.fullDayMinMinutes)}</td>
                  <td className="px-4 py-3">{s.isDefault ? <span className="text-slate-500">Default</span> : s.currentAssignees}</td>
                  <td className="px-4 py-3">
                    {s.isActive && <div className="flex justify-end gap-1.5">
                      {perms.edit && !s.isDefault && <button type="button" className={secondaryButton} onClick={() => makeDefault(s)} title="Make default"><Star className="h-4 w-4" /><span className="sr-only">Make {s.name} the default</span></button>}
                      {perms.edit && <button type="button" className={secondaryButton} onClick={() => setEditing(s)}><Pencil className="h-4 w-4" /><span className="sr-only">Edit {s.name}</span></button>}
                      {perms.delete && !s.isDefault && <button type="button" className={dangerButton} onClick={() => setDeleting(s)}><Trash2 className="h-4 w-4" /><span className="sr-only">Remove {s.name}</span></button>}
                    </div>}
                  </td>
                </tr>
              ))}
            </Table>
          )}
      {editing && <ShiftForm initial={editing === "new" ? null : editing} onClose={() => setEditing(null)} onSaved={() => { setEditing(null); refresh(); }} />}
      {deleting && <ConfirmDialog title={`Remove ${deleting.name}?`} confirmLabel="Remove shift" busy={busy} onConfirm={remove} onClose={() => setDeleting(null)}
        text="A shift that past attendance used is retired rather than deleted, so those days keep it. A shift assigned now or from a future date cannot be removed." />}
    </Card>
  );
}
