import { useState } from "react";
import { toast } from "sonner";
import { Dialog, FormField, inputClass, primaryButton, secondaryButton } from "@features/attendance-setup/components/SetupUi";
import { today as todayIso } from "@features/attendance-setup/components/setupFormat";
import { shiftDate, statusLabel } from "@features/attendance-daily/dayStatus";
import { apiError } from "@shared/services/attendanceSetupApi";
import { correctionsApi } from "@shared/services/attendanceCorrectionsApi";
import { ALLOWED_FILE_TYPES, CORRECTION_TYPES, MAX_FILE_BYTES, MAX_FILES, REQUESTABLE_DAY_STATUSES } from "./correctionFormat";

const empty = (date) => ({ date: date || shiftDate(todayIso(), -1), type: "MissedCheckOut", checkIn: "", checkOut: "", dayStatus: "Present", reason: "" });

/**
 * HRMS Phase 2: a staff member asks for a correction of one of their own days (last 30 days).
 * Evidence files are optional (PDF, JPEG or PNG; up to 3, 5 MB each) and are uploaded after the request is saved.
 */
export default function RequestCorrectionDialog({ date, onClose, onDone }) {
  const [form, setForm] = useState(() => empty(date));
  const [files, setFiles] = useState([]);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  const set = (key, value) => { setForm((f) => ({ ...f, [key]: value })); setErrors({}); };
  const showIn = ["MissedCheckIn", "PunchTime"].includes(form.type);
  const showOut = ["MissedCheckIn", "MissedCheckOut", "PunchTime"].includes(form.type);
  const today = todayIso();

  const pickFiles = (list) => {
    const picked = Array.from(list || []);
    const bad = picked.find((f) => !ALLOWED_FILE_TYPES.includes(f.type) || f.size > MAX_FILE_BYTES);
    if (bad) { setErrors({ files: `${bad.name}: use a PDF, JPEG or PNG file of up to 5 MB.` }); return; }
    if (picked.length > MAX_FILES) { setErrors({ files: `Attach up to ${MAX_FILES} files.` }); return; }
    setFiles(picked);
    setErrors({});
  };

  const validate = () => {
    const e = {};
    if (!form.date) e.date = "Choose the day.";
    else if (form.date > today) e.date = "You can't correct a future day.";
    else if (form.date < shiftDate(today, -30)) e.date = "Only the last 30 days can be corrected.";
    if (form.type === "MissedCheckIn" && !form.checkIn) e.checkIn = "Enter the time you arrived.";
    if (form.type === "MissedCheckOut" && !form.checkOut) e.checkOut = "Enter the time you left.";
    if (form.type === "PunchTime" && !form.checkIn && !form.checkOut) e.checkIn = "Enter the correct check-in or check-out time.";
    if (form.checkIn && form.checkOut && showIn && showOut && form.checkOut <= form.checkIn) e.checkOut = "Check-out must be after check-in.";
    if (form.reason.trim().length < 3) e.reason = "Enter a reason (at least 3 characters).";
    return e;
  };

  const submit = async (event) => {
    event.preventDefault();
    if (busy) return;
    const e = validate();
    if (Object.keys(e).length) { setErrors(e); return; }
    setBusy(true);
    let saved;
    try {
      saved = await correctionsApi.submit({
        date: form.date,
        type: form.type,
        checkIn: showIn && form.checkIn ? form.checkIn : undefined,
        checkOut: showOut && form.checkOut ? form.checkOut : undefined,
        dayStatus: form.type === "DayStatus" ? form.dayStatus : undefined,
        reason: form.reason.trim(),
      });
    } catch (err) {
      const { message, fields } = apiError(err, "The request could not be sent.");
      setErrors(fields);
      toast.error(message);
      setBusy(false);
      return;
    }
    let failed = 0;
    for (const file of files) {
      try { await correctionsApi.upload(saved.id, file); } catch { failed += 1; }
    }
    setBusy(false);
    if (failed) toast.warning(`Request sent, but ${failed} file${failed === 1 ? "" : "s"} could not be attached. You can attach them from the request while it is pending.`);
    else toast.success("Correction request sent for review.");
    onDone?.(saved);
  };

  const fieldError = (key) => errors[key] ?? errors[key.charAt(0).toUpperCase() + key.slice(1)];

  return (
    <Dialog title="Request attendance correction" description="HR reviews your request. Your original punches are kept, whatever the decision." onClose={busy ? () => {} : onClose}
      footer={<>
        <button type="button" className={secondaryButton} onClick={onClose} disabled={busy}>Cancel</button>
        <button type="submit" form="correction-request-form" className={primaryButton} disabled={busy}>{busy ? "Sending…" : "Send request"}</button>
      </>}>
      <form id="correction-request-form" onSubmit={submit} noValidate className="space-y-4">
        <div className="grid gap-4 sm:grid-cols-2">
          <FormField label="Day" htmlFor="corr-date" error={fieldError("date")}>
            <input id="corr-date" type="date" className={inputClass} value={form.date} max={today} min={shiftDate(today, -30)}
              aria-invalid={fieldError("date") ? "true" : undefined} onChange={(e) => set("date", e.target.value)} />
          </FormField>
          <FormField label="What is wrong" htmlFor="corr-type" error={fieldError("type")} hint={CORRECTION_TYPES.find((t) => t.value === form.type)?.hint}>
            <select id="corr-type" className={inputClass} value={form.type} onChange={(e) => set("type", e.target.value)}>
              {CORRECTION_TYPES.map((t) => <option key={t.value} value={t.value}>{t.label}</option>)}
            </select>
          </FormField>
        </div>
        {(showIn || showOut) && (
          <div className="grid gap-4 sm:grid-cols-2">
            {showIn && (
              <FormField label={form.type === "PunchTime" ? "Correct check-in" : "Check-in time"} htmlFor="corr-in" error={fieldError("checkIn")}>
                <input id="corr-in" type="time" className={inputClass} value={form.checkIn}
                  aria-invalid={fieldError("checkIn") ? "true" : undefined} onChange={(e) => set("checkIn", e.target.value)} />
              </FormField>
            )}
            {showOut && (
              <FormField label={form.type === "MissedCheckIn" ? "Check-out time (optional)" : form.type === "PunchTime" ? "Correct check-out" : "Check-out time"}
                htmlFor="corr-out" error={fieldError("checkOut")}>
                <input id="corr-out" type="time" className={inputClass} value={form.checkOut}
                  aria-invalid={fieldError("checkOut") ? "true" : undefined} onChange={(e) => set("checkOut", e.target.value)} />
              </FormField>
            )}
          </div>
        )}
        {form.type === "DayStatus" && (
          <FormField label="Correct status" htmlFor="corr-status" error={fieldError("dayStatus")}>
            <select id="corr-status" className={inputClass} value={form.dayStatus} onChange={(e) => set("dayStatus", e.target.value)}>
              {REQUESTABLE_DAY_STATUSES.map((s) => <option key={s} value={s}>{statusLabel(s)}</option>)}
            </select>
          </FormField>
        )}
        <FormField label="Reason" htmlFor="corr-reason" hint="Seen only by you and the people who review it." error={fieldError("reason")}>
          <textarea id="corr-reason" rows={3} maxLength={500} className={inputClass} value={form.reason}
            aria-invalid={fieldError("reason") ? "true" : undefined} onChange={(e) => set("reason", e.target.value)}
            placeholder="For example: The app did not open at the gate; I reached at 9:20 AM (the security register has my entry)." />
        </FormField>
        <FormField label="Evidence (optional)" htmlFor="corr-files" hint="PDF, JPEG or PNG, up to 3 files of 5 MB each." error={errors.files}>
          <input id="corr-files" type="file" multiple accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png"
            className="block w-full text-sm text-slate-600 file:mr-3 file:rounded-lg file:border-0 file:bg-slate-100 file:px-3 file:py-1.5 file:text-sm file:font-semibold file:text-slate-700 hover:file:bg-slate-200 dark:text-slate-300 dark:file:bg-slate-800 dark:file:text-slate-200"
            onChange={(e) => pickFiles(e.target.files)} />
        </FormField>
      </form>
    </Dialog>
  );
}
