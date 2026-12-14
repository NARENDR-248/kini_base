import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { Pencil, Plus, Star, Trash2 } from "lucide-react";
import { Card, ErrorPanel, LoadingPanel, EmptyPanel } from "@shared/components/billing/BillingUi";
import { attendanceSetupApi, apiError } from "@shared/services/attendanceSetupApi";
import { ConfirmDialog, Dialog, FormField, Pill, dangerButton, inputClass, primaryButton, secondaryButton } from "./SetupUi";

const DAYS = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
const WEEKS = [1, 2, 3, 4, 5];
const ORDINAL = { 1: "1st", 2: "2nd", 3: "3rd", 4: "4th", 5: "5th" };

/** Editor state per day: off = not off | every week | chosen weeks. */
const toEditor = (rules = []) => Object.fromEntries(DAYS.map((d) => {
  const rule = rules.find((r) => r.day === d);
  return [d, rule ? { off: true, weeks: rule.weeks?.length ? rule.weeks : [] } : { off: false, weeks: [] }];
}));
const toRules = (editor) => DAYS.filter((d) => editor[d].off).map((d) => ({ day: d, weeks: editor[d].weeks.length ? editor[d].weeks : null }));

function PatternForm({ initial, onClose, onSaved }) {
  const [name, setName] = useState(initial?.name ?? "");
  const [editor, setEditor] = useState(toEditor(initial?.rules ?? [{ day: "Sunday" }]));
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  const setDay = (day, patch) => setEditor((e) => ({ ...e, [day]: { ...e[day], ...patch } }));
  const toggleWeek = (day, w) => setDay(day, { weeks: editor[day].weeks.includes(w) ? editor[day].weeks.filter((x) => x !== w) : [...editor[day].weeks, w].sort() });

  const save = async (e) => {
    e.preventDefault();
    setBusy(true);
    setErrors({});
    const dto = { name: name.trim(), rules: toRules(editor) };
    try {
      if (initial) await attendanceSetupApi.updateWeeklyOff(initial.weeklyOffPolicyId, dto);
      else await attendanceSetupApi.createWeeklyOff(dto);
      toast.success(initial ? "Pattern saved." : "Pattern created.");
      onSaved();
    } catch (err) {
      const { message, fields } = apiError(err, "The pattern could not be saved.");
      setErrors(fields);
      toast.error(message);
    } finally { setBusy(false); }
  };

  return (
    <Dialog title={initial ? `Edit ${initial.name}` : "New weekly-off pattern"} description="Tick the days off. Leave every week on, or pick which weeks of the month (for example 2nd and 4th Saturday)." onClose={onClose}
      footer={<>
        <button type="button" className={secondaryButton} onClick={onClose}>Cancel</button>
        <button type="submit" form="pattern-form" className={primaryButton} disabled={busy}>{busy ? "Saving…" : "Save pattern"}</button>
      </>}>
      <form id="pattern-form" onSubmit={save} className="space-y-4">
        <FormField label="Name" error={errors.name} htmlFor="pattern-name">
          <input id="pattern-name" className={inputClass} value={name} maxLength={100} onChange={(e) => setName(e.target.value)} placeholder="Sunday + 2nd and 4th Saturday" required />
        </FormField>
        <fieldset className="space-y-2">
          <legend className="text-xs font-bold text-slate-600 dark:text-slate-300">Days off</legend>
          {DAYS.map((d) => (
            <div key={d} className="flex flex-wrap items-center gap-2 rounded-xl border border-slate-200 px-3 py-2 dark:border-slate-800">
              <label className="flex w-32 items-center gap-2 text-sm font-semibold">
                <input type="checkbox" checked={editor[d].off} onChange={(e) => setDay(d, { off: e.target.checked, weeks: [] })} /> {d}
              </label>
              {editor[d].off && (
                <div className="flex flex-wrap items-center gap-1" role="group" aria-label={`Weeks for ${d}`}>
                  <button type="button" onClick={() => setDay(d, { weeks: [] })}
                    className={`rounded-lg px-2 py-1 text-xs font-bold ${editor[d].weeks.length === 0 ? "bg-[#0B1F4D] text-white" : "bg-slate-100 text-slate-600 dark:bg-slate-800"}`}>Every week</button>
                  {WEEKS.map((w) => (
                    <button key={w} type="button" aria-pressed={editor[d].weeks.includes(w)} onClick={() => toggleWeek(d, w)}
                      className={`rounded-lg px-2 py-1 text-xs font-bold ${editor[d].weeks.includes(w) ? "bg-[#0B1F4D] text-white" : "bg-slate-100 text-slate-600 dark:bg-slate-800"}`}>{ORDINAL[w]}</button>
                  ))}
                </div>
              )}
            </div>
          ))}
          {errors.rules && <p className="text-xs font-medium text-rose-600">{errors.rules}</p>}
        </fieldset>
      </form>
    </Dialog>
  );
}

export default function WeeklyOffsTab({ perms, onChanged }) {
  const [state, setState] = useState({ loading: true, error: "", rows: [] });
  const [editing, setEditing] = useState(null);
  const [deleting, setDeleting] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(() => {
    attendanceSetupApi.weeklyOffs().then(
      (rows) => setState({ loading: false, error: "", rows }),
      (e) => setState({ loading: false, error: apiError(e, "Weekly offs could not be loaded.").message, rows: [] }));
  }, []);
  useEffect(load, [load]);
  const refresh = () => { load(); onChanged?.(); };

  const makeDefault = async (p) => {
    try {
      await attendanceSetupApi.setDefaultWeeklyOff(p.weeklyOffPolicyId);
      toast.success(`${p.name} is now the default weekly off.`);
      refresh();
    } catch (e) { toast.error(apiError(e, "The default could not be changed.").message); }
  };
  const remove = async () => {
    setBusy(true);
    try {
      await attendanceSetupApi.deleteWeeklyOff(deleting.weeklyOffPolicyId);
      toast.success("Pattern deleted.");
      setDeleting(null);
      refresh();
    } catch (e) { toast.error(apiError(e, "The pattern could not be deleted.").message); }
    finally { setBusy(false); }
  };

  return (
    <Card title="Weekly offs" description="The default pattern applies to everyone; assign a different one to individual staff on the Staff tab."
      action={perms.edit && <button type="button" className={primaryButton} onClick={() => setEditing("new")}><Plus className="h-4 w-4" /> New pattern</button>}>
      {state.loading ? <LoadingPanel text="Loading weekly offs…" /> : state.error ? <ErrorPanel message={state.error} onRetry={load} />
        : state.rows.length === 0 ? (
          <EmptyPanel title="No weekly-off pattern yet" text="Until one exists, every day counts as a working day."
            action={perms.edit && <button type="button" className={primaryButton} onClick={() => setEditing("new")}><Plus className="h-4 w-4" /> Create pattern</button>} />
        ) : (
          <ul className="grid gap-3 md:grid-cols-2">
            {state.rows.map((p) => (
              <li key={p.weeklyOffPolicyId} className="flex flex-col gap-3 rounded-2xl border border-slate-200 p-4 dark:border-slate-800">
                <div className="flex items-start justify-between gap-2">
                  <div>
                    <p className="font-bold text-slate-900 dark:text-white">{p.name}</p>
                    <p className="mt-0.5 text-sm text-slate-600 dark:text-slate-300">{p.description}</p>
                  </div>
                  {p.isDefault ? <Pill tone="blue">Default</Pill> : <Pill>{p.currentAssignees} staff</Pill>}
                </div>
                {perms.edit && <div className="flex flex-wrap gap-1.5">
                  {!p.isDefault && <button type="button" className={secondaryButton} onClick={() => makeDefault(p)}><Star className="h-4 w-4" /> Make default</button>}
                  <button type="button" className={secondaryButton} onClick={() => setEditing(p)}><Pencil className="h-4 w-4" /> Edit</button>
                  {!p.isDefault && <button type="button" className={dangerButton} onClick={() => setDeleting(p)}><Trash2 className="h-4 w-4" /><span className="sr-only">Delete {p.name}</span></button>}
                </div>}
              </li>
            ))}
          </ul>
        )}
      {editing && <PatternForm initial={editing === "new" ? null : editing} onClose={() => setEditing(null)} onSaved={() => { setEditing(null); refresh(); }} />}
      {deleting && <ConfirmDialog title={`Delete ${deleting.name}?`} confirmLabel="Delete pattern" busy={busy} onConfirm={remove} onClose={() => setDeleting(null)}
        text="Staff who have this pattern assigned must be moved off it first." />}
    </Card>
  );
}
