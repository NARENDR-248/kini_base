import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { ChevronLeft, ChevronRight, FileUp, Pencil, Plus, Trash2 } from "lucide-react";
import { Card, ErrorPanel, LoadingPanel, EmptyPanel } from "@shared/components/billing/BillingUi";
import { attendanceSetupApi, apiError } from "@shared/services/attendanceSetupApi";
import { ConfirmDialog, Dialog, FormField, Pill, Table, dangerButton, inputClass, primaryButton, secondaryButton } from "./SetupUi";
import { prettyDate } from "./setupFormat";

const TYPES = [
  { value: "Public", label: "Public", hint: "A day off; not a working day." },
  { value: "Optional", label: "Optional", hint: "Shown on the calendar; still a working day (taking it needs leave)." },
  { value: "Restricted", label: "Restricted", hint: "Shown on the calendar; still a working day (taking it needs leave)." },
];
const TYPE_TONE = { Public: "green", Optional: "blue", Restricted: "amber" };

function HolidayForm({ initial, year, departments, onClose, onSaved }) {
  const [form, setForm] = useState(initial
    ? { date: initial.date, name: initial.name, type: initial.type, departmentId: initial.departmentId ?? "" }
    : { date: `${year}-01-01`, name: "", type: "Public", departmentId: "" });
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  const set = (patch) => setForm((f) => ({ ...f, ...patch }));

  const save = async (e) => {
    e.preventDefault();
    setBusy(true);
    setErrors({});
    const dto = { ...form, name: form.name.trim(), departmentId: form.departmentId === "" ? null : Number(form.departmentId) };
    try {
      if (initial) await attendanceSetupApi.updateHoliday(initial.holidayId, dto);
      else await attendanceSetupApi.createHoliday(dto);
      toast.success(initial ? "Holiday saved." : "Holiday added.");
      onSaved(Number(form.date.slice(0, 4)));
    } catch (err) {
      const { message, fields } = apiError(err, "The holiday could not be saved.");
      setErrors(fields);
      toast.error(message);
    } finally { setBusy(false); }
  };

  return (
    <Dialog title={initial ? "Edit holiday" : "Add holiday"} onClose={onClose}
      footer={<>
        <button type="button" className={secondaryButton} onClick={onClose}>Cancel</button>
        <button type="submit" form="holiday-form" className={primaryButton} disabled={busy}>{busy ? "Saving…" : "Save holiday"}</button>
      </>}>
      <form id="holiday-form" onSubmit={save} className="grid gap-4 sm:grid-cols-2">
        <FormField label="Date" error={errors.date} htmlFor="holiday-date">
          <input id="holiday-date" type="date" className={inputClass} value={form.date} onChange={(e) => set({ date: e.target.value })} required />
        </FormField>
        <FormField label="Type" error={errors.type} hint={TYPES.find((t) => t.value === form.type)?.hint} htmlFor="holiday-type">
          <select id="holiday-type" className={inputClass} value={form.type} onChange={(e) => set({ type: e.target.value })}>
            {TYPES.map((t) => <option key={t.value} value={t.value}>{t.label}</option>)}
          </select>
        </FormField>
        <div className="sm:col-span-2">
          <FormField label="Name" error={errors.name} htmlFor="holiday-name">
            <input id="holiday-name" className={inputClass} value={form.name} maxLength={150} onChange={(e) => set({ name: e.target.value })} placeholder="Republic Day" required />
          </FormField>
        </div>
        <div className="sm:col-span-2">
          <FormField label="Applies to" error={errors.departmentId} htmlFor="holiday-dept">
            <select id="holiday-dept" className={inputClass} value={form.departmentId} onChange={(e) => set({ departmentId: e.target.value })}>
              <option value="">Whole institute</option>
              {departments.map((d) => <option key={d.departmentId} value={d.departmentId}>{d.name} only</option>)}
            </select>
          </FormField>
        </div>
      </form>
    </Dialog>
  );
}

/** Parses "date,name,type,department" lines. The header row is optional; department is matched by name. */
const parseCsv = (text, departments) => text.split(/\r?\n/).map((line) => line.trim()).filter(Boolean)
  .map((line) => line.split(",").map((c) => c.trim().replace(/^"|"$/g, "")))
  .filter((cells, i) => !(i === 0 && /date/i.test(cells[0])))
  .map(([date = "", name = "", type = "Public", department = ""]) => {
    const dept = department ? departments.find((d) => d.name.toLowerCase() === department.toLowerCase()) : null;
    return { date, name, type: type || "Public", departmentId: dept?.departmentId ?? (department ? -1 : null), departmentLabel: department || "Whole institute" };
  });

function ImportDialog({ departments, onClose, onSaved }) {
  const [text, setText] = useState("");
  const [rowErrors, setRowErrors] = useState([]);
  const [busy, setBusy] = useState(false);
  const rows = parseCsv(text, departments);

  const readFile = (file) => file && file.text().then(setText);
  const save = async () => {
    setBusy(true);
    setRowErrors([]);
    try {
      const r = await attendanceSetupApi.importHolidays(rows.map(({ date, name, type, departmentId }) => ({ date, name, type, departmentId })));
      toast.success(`${r.imported} holidays imported.`);
      onSaved(Number(rows[0].date.slice(0, 4)));
    } catch (err) {
      const e = apiError(err, "The holidays could not be imported.");
      setRowErrors(e.rows);
      toast.error(e.message, { duration: 7000 });
    } finally { setBusy(false); }
  };
  const errorFor = (i) => rowErrors.find((r) => r.row === i + 1)?.errors;

  return (
    <Dialog wide title="Import holidays" description="One holiday per line: date (yyyy-mm-dd), name, type, department. Type and department are optional. Nothing is saved unless every row is valid."
      onClose={onClose}
      footer={<>
        <button type="button" className={secondaryButton} onClick={onClose}>Cancel</button>
        <button type="button" className={primaryButton} disabled={busy || rows.length === 0} onClick={save}>{busy ? "Importing…" : `Import ${rows.length || ""} holidays`}</button>
      </>}>
      <div className="space-y-3">
        <label className={`${secondaryButton} cursor-pointer`}>
          <FileUp className="h-4 w-4" /> Choose a CSV file
          <input type="file" accept=".csv,text/csv,text/plain" className="sr-only" onChange={(e) => readFile(e.target.files?.[0])} />
        </label>
        <textarea aria-label="Holidays as CSV" rows={6} className={`${inputClass} font-mono text-xs`} value={text} onChange={(e) => { setText(e.target.value); setRowErrors([]); }}
          placeholder={"date,name,type,department\n2027-01-26,Republic Day,Public\n2027-08-15,Independence Day,Public"} />
        {rows.length > 0 && (
          <Table head={["#", "Date", "Name", "Type", "Applies to", "Check"]}>
            {rows.map((r, i) => {
              const errs = errorFor(i);
              return (
                <tr key={i} className={errs ? "bg-rose-50/60 dark:bg-rose-500/5" : ""}>
                  <td className="px-4 py-2 text-slate-500">{i + 1}</td>
                  <td className="px-4 py-2 whitespace-nowrap">{r.date}</td>
                  <td className="px-4 py-2">{r.name}</td>
                  <td className="px-4 py-2">{r.type}</td>
                  <td className="px-4 py-2">{r.departmentLabel}</td>
                  <td className="px-4 py-2 text-xs">{errs ? <span className="font-medium text-rose-700">{Object.values(errs).join(" ")}</span> : rowErrors.length ? <span className="text-emerald-700">OK</span> : ""}</td>
                </tr>
              );
            })}
          </Table>
        )}
      </div>
    </Dialog>
  );
}

export default function HolidaysTab({ perms, departments, onChanged }) {
  const [year, setYear] = useState(new Date().getFullYear());
  const [state, setState] = useState({ loading: true, error: "", rows: [] });
  const [editing, setEditing] = useState(null);
  const [importing, setImporting] = useState(false);
  const [deleting, setDeleting] = useState(null);
  const [busy, setBusy] = useState(false);

  const load = useCallback(() => {
    attendanceSetupApi.holidays(year).then(
      (rows) => setState({ loading: false, error: "", rows }),
      (e) => setState({ loading: false, error: apiError(e, "Holidays could not be loaded.").message, rows: [] }));
  }, [year]);
  useEffect(load, [load]);

  const saved = (savedYear) => {
    setEditing(null);
    setImporting(false);
    if (savedYear && savedYear !== year) setYear(savedYear); else load();
    onChanged?.();
  };
  const remove = async () => {
    setBusy(true);
    try {
      await attendanceSetupApi.deleteHoliday(deleting.holidayId);
      toast.success("Holiday removed.");
      setDeleting(null);
      load();
      onChanged?.();
    } catch (e) { toast.error(apiError(e, "The holiday could not be removed.").message); }
    finally { setBusy(false); }
  };
  const publicCount = state.rows.filter((h) => h.type === "Public").length;

  return (
    <Card title="Holidays" description="Public holidays are days off and, by policy, paid. Optional and restricted holidays are listed but remain working days."
      action={<div className="flex flex-wrap items-center gap-2">
        <div className="flex items-center rounded-xl border border-slate-300 dark:border-slate-700">
          <button type="button" className="p-2" aria-label="Previous year" onClick={() => setYear((y) => y - 1)}><ChevronLeft className="h-4 w-4" /></button>
          <span className="min-w-[3.5rem] text-center text-sm font-bold" aria-live="polite">{year}</span>
          <button type="button" className="p-2" aria-label="Next year" onClick={() => setYear((y) => y + 1)}><ChevronRight className="h-4 w-4" /></button>
        </div>
        {perms.edit && <button type="button" className={secondaryButton} onClick={() => setImporting(true)}><FileUp className="h-4 w-4" /> Import</button>}
        {perms.edit && <button type="button" className={primaryButton} onClick={() => setEditing("new")}><Plus className="h-4 w-4" /> Add holiday</button>}
      </div>}>
      {state.loading ? <LoadingPanel text="Loading holidays…" /> : state.error ? <ErrorPanel message={state.error} onRetry={load} />
        : state.rows.length === 0 ? <EmptyPanel title={`No holidays for ${year}`} text="Add them one at a time or import the year's list." />
          : (
            <>
              <p className="mb-3 text-sm text-slate-500">{state.rows.length} holidays in {year}, {publicCount} public.</p>
              <Table head={["Date", "Holiday", "Type", "Applies to", "Added by", ""]}>
                {state.rows.map((h) => (
                  <tr key={h.holidayId}>
                    <td className="px-4 py-2.5 whitespace-nowrap"><div className="font-semibold">{prettyDate(h.date)}</div><div className="text-xs text-slate-500">{h.weekday}</div></td>
                    <td className="px-4 py-2.5 font-semibold text-slate-900 dark:text-white">{h.name}</td>
                    <td className="px-4 py-2.5"><Pill tone={TYPE_TONE[h.type]}>{h.type}</Pill></td>
                    <td className="px-4 py-2.5">{h.departmentName ? `${h.departmentName} only` : "Whole institute"}</td>
                    <td className="px-4 py-2.5 text-slate-500">{h.createdBy || "—"}</td>
                    <td className="px-4 py-2.5">{perms.edit && <div className="flex justify-end gap-1.5">
                      <button type="button" className={secondaryButton} onClick={() => setEditing(h)}><Pencil className="h-4 w-4" /><span className="sr-only">Edit {h.name}</span></button>
                      <button type="button" className={dangerButton} onClick={() => setDeleting(h)}><Trash2 className="h-4 w-4" /><span className="sr-only">Remove {h.name}</span></button>
                    </div>}</td>
                  </tr>
                ))}
              </Table>
            </>
          )}
      {editing && <HolidayForm initial={editing === "new" ? null : editing} year={year} departments={departments} onClose={() => setEditing(null)} onSaved={saved} />}
      {importing && <ImportDialog departments={departments} onClose={() => setImporting(false)} onSaved={saved} />}
      {deleting && <ConfirmDialog title={`Remove ${deleting.name}?`} confirmLabel="Remove holiday" busy={busy} onConfirm={remove} onClose={() => setDeleting(null)}
        text={`${prettyDate(deleting.date)} becomes a working day again. If that month is already locked, it cannot be changed.`} />}
    </Card>
  );
}
