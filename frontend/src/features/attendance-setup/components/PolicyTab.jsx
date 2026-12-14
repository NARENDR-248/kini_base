import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { Lock } from "lucide-react";
import { Card, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { attendanceSetupApi, apiError } from "@shared/services/attendanceSetupApi";
import { FormField, inputClass, primaryButton } from "./SetupUi";
import { prettyDate, today } from "./setupFormat";

function Toggle({ id, label, hint, checked, onChange, disabled, bare = false }) {
  return (
    <div className={`flex items-start justify-between gap-4 ${bare ? "" : "rounded-xl border border-slate-200 px-4 py-3 dark:border-slate-800"}`}>
      <div>
        <label htmlFor={id} className="text-sm font-bold text-slate-900 dark:text-white">{label}</label>
        <p className="mt-0.5 text-xs text-slate-500">{hint}</p>
      </div>
      <button id={id} type="button" role="switch" aria-checked={checked} disabled={disabled} onClick={() => onChange(!checked)}
        className={`relative mt-0.5 h-6 w-11 shrink-0 rounded-full transition disabled:opacity-60 ${checked ? "bg-[#0f55f7]" : "bg-slate-300 dark:bg-slate-700"}`}>
        <span className={`absolute top-0.5 h-5 w-5 rounded-full bg-white shadow transition ${checked ? "left-[22px]" : "left-0.5"}`} />
      </button>
    </div>
  );
}

const ipLines = (text) => String(text || "").split(/[\s,]+/).map((x) => x.trim()).filter(Boolean);

/** D4–D6 rules and D8 check-in security. Only the institute admin can save; everyone else sees the current values. */
export default function PolicyTab() {
  const [state, setState] = useState({ loading: true, error: "", policy: null });
  const [form, setForm] = useState(null);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);

  const load = useCallback(() => {
    attendanceSetupApi.policy().then(
      (policy) => { setState({ loading: false, error: "", policy }); setForm({ ...policy, latesOn: policy.latesPerHalfDay != null, latesPerHalfDay: policy.latesPerHalfDay ?? 3, ipText: (policy.checkInIpAllowList || []).join("\n"), processingOn: Boolean(policy.dailyProcessingFrom), processingFrom: policy.dailyProcessingFrom || today() }); },
      (e) => setState({ loading: false, error: apiError(e, "The policy could not be loaded.").message, policy: null }));
  }, []);
  useEffect(load, [load]);

  if (state.loading) return <Card><LoadingPanel text="Loading policy…" /></Card>;
  if (state.error) return <Card><ErrorPanel message={state.error} onRetry={load} /></Card>;
  const { policy } = state;
  const canEdit = policy.canEdit;
  const set = (patch) => setForm((f) => ({ ...f, ...patch }));

  const save = async (e) => {
    e.preventDefault();
    setBusy(true);
    setErrors({});
    try {
      await attendanceSetupApi.savePolicy({
        missedCheckoutGraceMinutes: Number(form.missedCheckoutGraceMinutes),
        latesPerHalfDay: form.latesOn ? Number(form.latesPerHalfDay) : null,
        incompleteIsPayable: form.incompleteIsPayable,
        holidayPaid: form.holidayPaid,
        weeklyOffPaid: form.weeklyOffPaid,
        sandwichRule: form.sandwichRule,
        requireApprovedDevice: form.requireApprovedDevice,
        singleStaffSession: form.singleStaffSession,
        checkInIpAllowList: ipLines(form.ipText),
        // Step 5: "" turns daily processing off; a date (today or later) turns it on from that day.
        dailyProcessingFrom: form.processingOn ? form.processingFrom : "",
      });
      toast.success("Attendance policy saved.");
      load();
    } catch (err) {
      const { message, fields } = apiError(err, "The policy could not be saved.");
      setErrors(fields);
      toast.error(message);
    } finally { setBusy(false); }
  };

  return (
    <form onSubmit={save} className="space-y-3">
      <Card title="Attendance policy" description={policy.isSaved ? `Last saved by ${policy.updatedBy || "—"}.` : "Not saved yet: these defaults match how attendance works today."}
        action={canEdit ? <button type="submit" className={primaryButton} disabled={busy}>{busy ? "Saving…" : "Save policy"}</button> : <span className="inline-flex items-start gap-1 rounded-2xl bg-slate-100 px-2.5 py-1 text-xs font-bold text-slate-600 ring-1 ring-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:ring-slate-700"><Lock className="mt-0.5 h-3 w-3 shrink-0" aria-hidden="true" />Only the institute admin can change this</span>}>
        <div className="grid gap-3 lg:grid-cols-2">
          <Toggle id="p-holiday" label="Public holidays are paid" hint="A public holiday counts as a payable day." checked={form.holidayPaid} disabled={!canEdit} onChange={(v) => set({ holidayPaid: v })} />
          <Toggle id="p-weekly" label="Weekly offs are paid" hint="A weekly off counts as a payable day." checked={form.weeklyOffPaid} disabled={!canEdit} onChange={(v) => set({ weeklyOffPaid: v })} />
          <Toggle id="p-incomplete" label="Days without a check-out are payable" hint="Off: a day with a check-in but no check-out is not payable until HR corrects it." checked={form.incompleteIsPayable} disabled={!canEdit} onChange={(v) => set({ incompleteIsPayable: v })} />
          <Toggle id="p-sandwich" label="Sandwich rule" hint="A holiday or weekly off between two absences becomes unpaid." checked={form.sandwichRule} disabled={!canEdit} onChange={(v) => set({ sandwichRule: v })} />
          <div className="space-y-3 rounded-xl border border-slate-200 px-4 py-3 dark:border-slate-800">
            <Toggle bare id="p-lates" label="Repeated lateness costs half a day" hint="Every N late days in a month deduct half a payable day." checked={form.latesOn} disabled={!canEdit} onChange={(v) => set({ latesOn: v })} />
            {form.latesOn && (
              <FormField label="Late days per half day (N)" error={errors.latesPerHalfDay} htmlFor="p-lates-n">
                <input id="p-lates-n" type="number" min="1" max="31" className={inputClass} disabled={!canEdit} value={form.latesPerHalfDay} onChange={(e) => set({ latesPerHalfDay: e.target.value })} />
              </FormField>
            )}
          </div>
          <div className="rounded-xl border border-slate-200 px-4 py-3 dark:border-slate-800">
            <FormField label="Missing check-out cut-off (minutes after shift end)" error={errors.missedCheckoutGraceMinutes}
              hint="After this, a day without a check-out is closed as incomplete." htmlFor="p-grace">
              <input id="p-grace" type="number" min="0" max="720" className={inputClass} disabled={!canEdit} value={form.missedCheckoutGraceMinutes} onChange={(e) => set({ missedCheckoutGraceMinutes: e.target.value })} />
            </FormField>
          </div>
        </div>
      </Card>
      <Card title="Daily processing" description={policy.dailyProcessingFrom
          ? `On from ${prettyDate(policy.dailyProcessingFrom)}. Each staff member's day is saved after their shift ends plus the check-out cut-off above.`
          : "Off. The daily board still shows each day, worked out from punches, but nothing is saved and nobody is marked absent."}>
        <div className="grid gap-3 lg:grid-cols-2">
          <Toggle id="p-processing" label="Save daily statuses automatically"
            hint="Marks Present, Late, Half day, Absent, Incomplete, Leave, Week off or Holiday for every tracked staff member, every day. Earlier days are never marked."
            checked={form.processingOn} disabled={!canEdit} onChange={(v) => set({ processingOn: v })} />
          {form.processingOn && (
            <div className="rounded-xl border border-slate-200 px-4 py-3 dark:border-slate-800">
              <FormField label="Start from" error={errors.dailyProcessingFrom} htmlFor="p-processing-from"
                hint="Today or a later date. Staff without a joining date are only marked absent from this date.">
                <input id="p-processing-from" type="date" className={`${inputClass}${errors.dailyProcessingFrom ? " border-red-400 dark:border-red-500" : ""}`}
                  min={policy.dailyProcessingFrom && policy.dailyProcessingFrom < today() ? policy.dailyProcessingFrom : today()}
                  aria-invalid={errors.dailyProcessingFrom ? true : undefined}
                  disabled={!canEdit} value={form.processingFrom} onChange={(e) => set({ processingFrom: e.target.value })} />
              </FormField>
            </div>
          )}
        </div>
      </Card>
      <Card title="Check-in security" description="Each switch is independent and applies to HR and mentors. Changes take effect within a minute.">
        <div className="grid gap-3 lg:grid-cols-2">
          <Toggle id="p-devices" label="Approved devices only" hint="A new device is sent to HR for approval on first use. Check-in and check-out from other devices are refused. Approve devices on the Devices tab."
            checked={form.requireApprovedDevice} disabled={!canEdit} onChange={(v) => set({ requireApprovedDevice: v })} />
          <Toggle id="p-single" label="One active sign-in per staff member" hint="Signing in on another device signs the earlier one out on its next action. Staff signed in before this is turned on must sign in again."
            checked={form.singleStaffSession} disabled={!canEdit} onChange={(v) => set({ singleStaffSession: v })} />
          <div className="rounded-xl border border-slate-200 px-4 py-3 dark:border-slate-800 lg:col-span-2">
            <FormField label="Office networks for check-in" error={errors.checkInIpAllowList} htmlFor="p-ips"
              hint={`One IP address or range per line, such as 203.0.113.7 or 10.0.0.0/24. Leave empty to allow any network. Check-out is not restricted.${policy.currentIp ? ` Your current address is ${policy.currentIp}.` : ""}`}>
              <textarea id="p-ips" rows={3} className={`${inputClass} font-mono${errors.checkInIpAllowList ? " border-red-400 dark:border-red-500" : ""}`} disabled={!canEdit} value={form.ipText}
                aria-invalid={errors.checkInIpAllowList ? true : undefined}
                placeholder="Any network" onChange={(e) => set({ ipText: e.target.value })} />
            </FormField>
          </div>
        </div>
      </Card>
    </form>
  );
}
