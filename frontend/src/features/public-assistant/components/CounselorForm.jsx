import { useEffect, useId, useRef, useState } from "react";
import { CheckCircle2, Loader2, X } from "lucide-react";
import { validateLead } from "../leadValidation";

const field = "mt-1 w-full rounded-xl border border-slate-300 bg-white px-3 py-2.5 text-base text-slate-900 placeholder:text-slate-400 focus:border-[var(--pa-primary)] focus:outline-2 focus:outline-offset-0 focus:outline-[var(--pa-primary)] sm:text-sm";
const EMPTY = { name: "", email: "", phone: "", courseId: "", preferredTime: "", consent: false, website: "" };

function Problem({ id, name, errors }) {
  return errors[name] ? <p id={`${id}-${name}-error`} className="mt-1 text-xs font-medium text-rose-700">{errors[name]}</p> : null;
}

/**
 * Counselor callback form: name, email or phone, course, preferred time and consent.
 * `onSubmit(payload)` resolves when the request is saved, or rejects with { message, fields }.
 */
export default function CounselorForm({ instituteName, courses = [], onSubmit, onClose }) {
  const id = useId();
  const [values, setValues] = useState(EMPTY);
  const [errors, setErrors] = useState({});
  const [state, setState] = useState("idle");   // idle | sending | sent
  const [failure, setFailure] = useState("");
  const first = useRef(null);

  useEffect(() => { first.current?.focus(); }, []);

  const set = (name) => (event) => {
    const value = event.target.type === "checkbox" ? event.target.checked : event.target.value;
    setValues((v) => ({ ...v, [name]: value }));
  };

  const submit = async (event) => {
    event.preventDefault();
    if (state === "sending") return;
    const found = validateLead(values);
    setErrors(found);
    setFailure("");
    if (Object.keys(found).length) return;
    setState("sending");
    try {
      await onSubmit({
        name: values.name.trim(), email: values.email.trim() || null, phone: values.phone.trim() || null,
        courseId: values.courseId ? Number(values.courseId) : null, preferredTime: values.preferredTime.trim() || null,
        consent: values.consent, website: values.website,
      });
      setState("sent");
    } catch (error) {
      setState("idle");
      setErrors(error?.fields || {});
      setFailure(error?.message || "Your request couldn't be sent. Please try again.");
    }
  };

  const describe = (name) => (errors[name] ? `${id}-${name}-error` : undefined);

  if (state === "sent") {
    return (
      <div className="flex h-full flex-col items-center justify-center gap-3 p-6 text-center" role="status">
        <CheckCircle2 className="h-10 w-10 text-emerald-600" aria-hidden="true" />
        <h3 className="text-base font-bold text-slate-900">Request sent</h3>
        <p className="text-sm text-slate-600">A counselor from {instituteName} will contact you soon.</p>
        <button type="button" onClick={onClose} className="mt-2 rounded-xl bg-[var(--pa-primary)] px-4 py-2.5 text-sm font-bold text-[var(--pa-on-primary)]">Back to chat</button>
      </div>
    );
  }

  return (
    <form onSubmit={submit} noValidate className="flex h-full min-h-0 flex-col" aria-labelledby={`${id}-title`}>
      <div className="flex items-start justify-between gap-3 border-b border-slate-200 px-4 py-3">
        <div>
          <h3 id={`${id}-title`} className="text-base font-bold text-slate-900">Talk to a counselor</h3>
          <p className="text-xs text-slate-600">Leave your details and {instituteName} will call you back.</p>
        </div>
        <button type="button" onClick={onClose} aria-label="Close the form" className="grid h-9 w-9 shrink-0 place-items-center rounded-full text-slate-500 hover:bg-slate-100 focus-visible:outline-2 focus-visible:outline-[var(--pa-primary)]"><X className="h-4 w-4" /></button>
      </div>

      <div className="min-h-0 flex-1 space-y-3 overflow-y-auto px-4 py-3">
        <label className="block text-sm font-semibold text-slate-800">Name
          <input ref={first} type="text" autoComplete="name" maxLength={100} value={values.name} onChange={set("name")} aria-invalid={Boolean(errors.name)} aria-describedby={describe("name")} className={field} />
          <Problem id={id} name="name" errors={errors} />
        </label>
        <fieldset aria-describedby={describe("contact")}>
          <legend className="text-sm font-semibold text-slate-800">How should we reach you? <span className="font-normal text-slate-500">Email or phone</span></legend>
          <div className="mt-1 grid gap-3 sm:grid-cols-2">
            <label className="block text-xs font-medium text-slate-600">Email
              <input type="email" autoComplete="email" maxLength={150} value={values.email} onChange={set("email")} aria-invalid={Boolean(errors.email)} aria-describedby={describe("email")} className={field} />
              <Problem id={id} name="email" errors={errors} />
            </label>
            <label className="block text-xs font-medium text-slate-600">Phone
              <input type="tel" autoComplete="tel" maxLength={20} value={values.phone} onChange={set("phone")} aria-invalid={Boolean(errors.phone)} aria-describedby={describe("phone")} className={field} />
              <Problem id={id} name="phone" errors={errors} />
            </label>
          </div>
          <Problem id={id} name="contact" errors={errors} />
        </fieldset>
        {courses.length > 0 ? (
          <label className="block text-sm font-semibold text-slate-800">Course <span className="font-normal text-slate-500">Optional</span>
            <select value={values.courseId} onChange={set("courseId")} aria-invalid={Boolean(errors.courseId)} aria-describedby={describe("courseId")} className={field}>
              <option value="">Not sure yet</option>
              {courses.map((c) => <option key={c.id} value={c.id}>{c.title}</option>)}
            </select>
            <Problem id={id} name="courseId" errors={errors} />
          </label>
        ) : null}
        <label className="block text-sm font-semibold text-slate-800">Preferred time to call <span className="font-normal text-slate-500">Optional</span>
          <input type="text" maxLength={100} placeholder="Weekdays after 6 pm" value={values.preferredTime} onChange={set("preferredTime")} aria-invalid={Boolean(errors.preferredTime)} aria-describedby={describe("preferredTime")} className={field} />
          <Problem id={id} name="preferredTime" errors={errors} />
        </label>
        {/* Spam trap: people never see or reach this field. */}
        <input type="text" name="website" tabIndex={-1} autoComplete="off" value={values.website} onChange={set("website")} className="hidden" aria-hidden="true" />
        <label className="flex items-start gap-2.5 text-sm text-slate-700">
          <input type="checkbox" checked={values.consent} onChange={set("consent")} aria-invalid={Boolean(errors.consent)} aria-describedby={describe("consent")} className="mt-0.5 h-4 w-4 shrink-0 accent-[var(--pa-primary)]" />
          <span>I agree that {instituteName} may contact me about my enquiry.<Problem id={id} name="consent" errors={errors} /></span>
        </label>
        {failure ? <p role="alert" className="rounded-xl bg-rose-50 px-3 py-2 text-sm text-rose-800">{failure}</p> : null}
      </div>

      <div className="border-t border-slate-200 p-3">
        <button type="submit" disabled={state === "sending"} className="inline-flex min-h-11 w-full items-center justify-center gap-2 rounded-xl bg-[var(--pa-primary)] px-4 py-2.5 text-sm font-bold text-[var(--pa-on-primary)] disabled:opacity-60">
          {state === "sending" ? <><Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />Sending…</> : "Request a call back"}
        </button>
      </div>
    </form>
  );
}
