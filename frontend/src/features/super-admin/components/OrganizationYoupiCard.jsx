import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { CheckCircle2, Copy, Loader2, ShieldAlert, Smartphone } from "lucide-react";
import { Card, ErrorPanel, Field } from "@shared/components/billing/BillingUi";
import { usePlatformPermissions } from "@shared/hooks/useAccess";
import { lifecycleError, superAdminOrganizationsApi } from "@shared/services/organizationLifecycleApi";

const EMPTY = { merchantId: "", merchantKey: "", webhookSecret: "" };
const input = "w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-900";

/**
 * Super Admin: the institute's OWN YOUPI merchant for student course fees ("Pay online with UPI").
 * The server links it only when YOUPI reports the institute's own UPI ID. The key and webhook
 * secret are write-only: they are sent once and never shown again.
 */
export default function OrganizationYoupiCard({ organizationId }) {
  const me = usePlatformPermissions("super-admin");
  const canEdit = me.can("organizations.edit");
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [form, setForm] = useState(EMPTY);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  const [editing, setEditing] = useState(false);

  const load = useCallback(() => superAdminOrganizationsApi.youpiMerchant(organizationId).then(
    (data) => setState({ loading: false, error: "", data }),
    (e) => setState({ loading: false, error: lifecycleError(e, "Online UPI settings could not be loaded.").message, data: null })), [organizationId]);

  useEffect(() => { load(); }, [load]);

  const save = async (event) => {
    event.preventDefault();
    setBusy(true);
    setErrors({});
    try {
      const data = await superAdminOrganizationsApi.linkYoupiMerchant(organizationId, form);
      setState({ loading: false, error: "", data });
      setForm(EMPTY);
      setEditing(false);
      toast.success("YOUPI merchant linked. Set the webhook URL in YOUPI.");
    } catch (e) {
      const { message, fieldErrors } = lifecycleError(e, "The merchant could not be linked.");
      setErrors(fieldErrors || {});
      toast.error(message);
    } finally {
      setBusy(false);
    }
  };

  const toggle = async () => {
    setBusy(true);
    try {
      const data = await superAdminOrganizationsApi.setYoupiMerchantEnabled(organizationId, !state.data.isEnabled);
      setState({ loading: false, error: "", data });
      toast.success(data.isEnabled ? "Online UPI turned on." : "Online UPI turned off.");
    } catch (e) {
      toast.error(lifecycleError(e).message);
    } finally {
      setBusy(false);
    }
  };

  const copy = (text) => navigator.clipboard?.writeText(text).then(() => toast.success("Copied"), () => {});

  if (state.loading) return <Card title="Online UPI (YOUPI)"><p className="flex items-center gap-2 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" /> Loading…</p></Card>;
  if (state.error) return <Card title="Online UPI (YOUPI)"><ErrorPanel message={state.error} onRetry={load} /></Card>;

  const d = state.data;
  const showForm = canEdit && (editing || !d.linked);
  return (
    <Card title="Online UPI (YOUPI)" description="Students of this institute pay its course fees online into the institute's own UPI account. The institute still verifies every payment.">
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Institute's UPI ID">{d.instituteUpiId || <span className="text-amber-600">Not set in the institute's Payment Settings</span>}</Field>
        <Field label="Status">
          {!d.linked ? "Not linked" : d.isEnabled
            ? <span className="inline-flex items-center gap-1 font-semibold text-emerald-600"><CheckCircle2 className="h-4 w-4" /> On</span>
            : <span className="font-semibold text-slate-500">Off</span>}
        </Field>
        {d.linked && (
          <>
            <Field label="YOUPI merchant">{<span className="font-mono text-xs">{d.merchantId}</span>}</Field>
            <Field label="YOUPI collects into">{d.verifiedUpiId}</Field>
            <div className="sm:col-span-2">
              <Field label="Webhook URL (set on this merchant in YOUPI)">
                <span className="flex items-center gap-2">
                  <span className="min-w-0 break-all font-mono text-xs">{d.webhookUrl}</span>
                  <button type="button" onClick={() => copy(d.webhookUrl)} aria-label="Copy webhook URL" className="shrink-0 rounded-lg border p-1.5 dark:border-slate-700"><Copy className="h-3.5 w-3.5" /></button>
                </span>
              </Field>
            </div>
          </>
        )}
      </div>

      {d.linked && !d.upiMatches && (
        <p className="mt-3 flex items-start gap-2 rounded-xl bg-rose-50 p-3 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-300">
          <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0" /> The institute's UPI ID no longer matches the UPI ID YOUPI collects into. Online checkout is refused until they match again (re-link the merchant).
        </p>
      )}

      {canEdit && d.linked && !editing && (
        <div className="mt-4 flex flex-wrap gap-2">
          <button type="button" onClick={() => setEditing(true)} className="rounded-xl border px-3 py-2 text-sm font-bold dark:border-slate-700">Replace merchant or keys</button>
          <button type="button" onClick={toggle} disabled={busy} className={`rounded-xl border px-3 py-2 text-sm font-bold disabled:opacity-60 dark:border-slate-700 ${d.isEnabled ? "text-rose-600" : "text-emerald-600"}`}>
            {d.isEnabled ? "Turn online UPI off" : "Turn online UPI on"}
          </button>
        </div>
      )}

      {showForm && (
        <form onSubmit={save} className="mt-4 grid gap-3 rounded-2xl border border-slate-200 p-4 dark:border-slate-700" autoComplete="off">
          <p className="flex items-start gap-2 text-sm text-slate-600 dark:text-slate-300">
            <Smartphone className="mt-0.5 h-4 w-4 shrink-0" />
            Create a merchant for this institute in YOUPI with the institute's own UPI ID, then paste its id, API key and webhook secret here. They are encrypted and never shown again.
          </p>
          {[
            ["merchantId", "YOUPI merchant id", "text"],
            ["merchantKey", "Merchant API key", "password"],
            ["webhookSecret", "Webhook secret", "password"],
          ].map(([name, label, type]) => (
            <label key={name} className="grid gap-1 text-sm font-semibold">
              {label}
              <input type={type} name={name} value={form[name]} onChange={(e) => setForm((f) => ({ ...f, [name]: e.target.value }))}
                className={input} autoComplete="off" spellCheck={false} required />
              {errors[name] && <span className="text-xs font-medium text-rose-600">{errors[name]}</span>}
            </label>
          ))}
          <div className="flex flex-wrap gap-2">
            <button type="submit" disabled={busy} className="inline-flex items-center gap-2 rounded-xl bg-blue-600 px-4 py-2 text-sm font-bold text-white hover:bg-blue-700 disabled:opacity-60">
              {busy && <Loader2 className="h-4 w-4 animate-spin" />}{d.linked ? "Save new merchant details" : "Link merchant"}
            </button>
            {d.linked && <button type="button" onClick={() => { setEditing(false); setForm(EMPTY); setErrors({}); }} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Cancel</button>}
          </div>
        </form>
      )}
    </Card>
  );
}
