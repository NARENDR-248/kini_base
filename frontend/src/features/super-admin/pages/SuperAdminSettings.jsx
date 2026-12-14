import { useCallback, useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import PlatformSettingsSection from "../components/PlatformSettingsSection";
import toast from "react-hot-toast";
import { AlertTriangle, Building, Landmark, Loader2, QrCode, Receipt, Save, ShieldCheck, Upload } from "lucide-react";
import { ErrorPanel, LoadingPanel, ProtectedImage } from "@shared/components/billing/BillingUi";
import { ListPage, ListPageHeader, ListTabs, Panel } from "../components/ListPageKit";
import { ROUTES } from "@shared/constants/routeConstants";
import { billingError, paymentSettingsApi } from "@shared/services/subscriptionBillingApi";
import { formatDateTime } from "@shared/utils/billingFormat";

const EMPTY = {
  ownerName: "", businessName: "", businessAddress: "", gstNumber: "", upiId: "", bankName: "", accountHolderName: "", accountNumber: "",
  removeAccountNumber: false, ifsc: "", showBankDetails: false, instructions: "", currency: "INR", invoicePrefix: "KINI",
  taxEnabled: false, taxLabel: "", taxPercent: 0,
};

const inputCls = (bad) => `h-11 w-full rounded-xl border bg-white px-3 text-sm outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:bg-slate-950 ${bad ? "border-rose-400" : "border-slate-300 dark:border-slate-700"}`;
const LABEL = "mb-1.5 block text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400";

/**
 * Platform settings for Kini EduHub's own subscription payments: who institutes pay, the UPI QR,
 * bank details (the account number is stored encrypted and never shown again), invoice numbering
 * and tax. Tax is off until configured here; no rate is assumed.
 */
function PaymentSettingsTab() {
  const [state, setState] = useState({ loading: true, error: "", saved: null });
  const [form, setForm] = useState(EMPTY);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  const [qrVersion, setQrVersion] = useState(0);
  const [uploading, setUploading] = useState(false);

  const load = useCallback(() => paymentSettingsApi.get().then((saved) => {
    setState({ loading: false, error: "", saved });
    setForm({ ...EMPTY, ...Object.fromEntries(Object.entries(saved).filter(([k, v]) => k in EMPTY && v !== null)), accountNumber: "", removeAccountNumber: false });
  }, (e) => setState({ loading: false, error: billingError(e, "Settings could not be loaded.").message, saved: null })), []);

  useEffect(() => {
    // Load once on open.
    load();
  }, [load]);

  // qrVersion changes after each upload, so the image reloads.
  const loadQr = useCallback(() => paymentSettingsApi.qrUrl(qrVersion), [qrVersion]);

  const set = (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.type === "checkbox" ? e.target.checked : e.target.value }));

  const save = async (event) => {
    event.preventDefault();
    const found = {};
    if (form.ownerName.trim().length < 2) found.ownerName = "Enter the owner's name.";
    if (form.businessName.trim().length < 2) found.businessName = "Enter the business name.";
    if (form.upiId && !/^[a-zA-Z0-9.\-_]{2,256}@[a-zA-Z]{2,64}$/.test(form.upiId.trim())) found.upiId = "Enter a valid UPI ID.";
    if (form.ifsc && !/^[A-Za-z]{4}0[A-Za-z0-9]{6}$/.test(form.ifsc.trim())) found.ifsc = "Enter a valid IFSC code.";
    if (form.accountNumber && !/^\d{6,20}$/.test(form.accountNumber.replace(/\s/g, ""))) found.accountNumber = "6–20 digits.";
    if (form.taxEnabled && (!(Number(form.taxPercent) > 0) || Number(form.taxPercent) > 50)) found.taxPercent = "Enter a rate above 0 and at most 50%.";
    if (form.taxEnabled && !form.taxLabel.trim()) found.taxLabel = "Enter the tax label printed on invoices.";
    setErrors(found);
    if (Object.keys(found).length || busy) return;
    setBusy(true);
    try {
      const saved = await paymentSettingsApi.update({ ...form, taxPercent: Number(form.taxPercent || 0) });
      setState((s) => ({ ...s, saved }));
      setForm((f) => ({ ...f, accountNumber: "", removeAccountNumber: false }));
      toast.success("Payment settings saved");
    } catch (e) {
      const { message, fieldErrors } = billingError(e, "The settings could not be saved.");
      setErrors(fieldErrors);
      toast.error(message);
    } finally {
      setBusy(false);
    }
  };

  const uploadQr = async (file) => {
    if (!file) return;
    if (!["image/png", "image/jpeg", "image/webp"].includes(file.type)) { toast.error("Only PNG, JPG or WebP images are allowed."); return; }
    if (file.size > 2 * 1024 * 1024) { toast.error("The QR image must be 2 MB or smaller."); return; }
    setUploading(true);
    try {
      const saved = await paymentSettingsApi.uploadQr(file);
      setState((s) => ({ ...s, saved }));
      setQrVersion((v) => v + 1);
      toast.success("UPI QR code updated");
    } catch (e) {
      toast.error(billingError(e, "The QR code could not be uploaded.").message);
    } finally {
      setUploading(false);
    }
  };

  const F = (k, label, props = {}) => (
    <label className={`block text-sm ${props.span ? "sm:col-span-2" : ""}`}>
      <span className={LABEL}>{label}</span>
      <input value={form[k] ?? ""} onChange={set(k)} aria-invalid={Boolean(errors[k])} className={inputCls(errors[k])} {...props.input} />
      {props.hint && !errors[k] && <span className="mt-0.5 block text-[11px] text-slate-500">{props.hint}</span>}
      {errors[k] && <span className="mt-0.5 block text-[11px] font-medium text-rose-600">{errors[k]}</span>}
    </label>
  );

  if (state.loading) return <LoadingPanel text="Loading settings…" />;
  if (state.error) return <Panel><ErrorPanel message={state.error} onRetry={load} /></Panel>;
  const saved = state.saved;

  return (
    <form onSubmit={save} className="space-y-5" noValidate>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-sm text-slate-600 dark:text-slate-300">Where institutes pay their Kini EduHub subscription, and how invoices are numbered.</p>
        <button type="submit" disabled={busy} className="inline-flex h-11 items-center gap-2 rounded-2xl bg-orange-500 px-4 text-sm font-bold text-white shadow-sm hover:bg-orange-600 disabled:opacity-60">{busy ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Save payment settings</button>
      </div>

      {!saved?.configured && <p className="flex items-start gap-3 rounded-2xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200"><AlertTriangle className="mt-0.5 h-5 w-5 shrink-0" aria-hidden="true" />Payment settings aren't set up yet. Institutes can't pay for subscriptions (trials still work) until you save a UPI ID or QR code.</p>}

      <div className="grid gap-5 xl:grid-cols-2">
        <Panel title="Business" Icon={Building} tone="blue" description="Printed on every subscription invoice.">
          <div className="grid gap-4 sm:grid-cols-2">
            {F("ownerName", "Application owner name *")}
            {F("businessName", "Business name *")}
            {F("businessAddress", "Business address", { span: true })}
            {F("gstNumber", "GST number", { hint: "Only if registered" })}
            {F("currency", "Currency", { input: { maxLength: 3 } })}
          </div>
        </Panel>

        <Panel title="UPI" Icon={QrCode} tone="violet" description="Shown to institutes at checkout. Never an institute's own UPI.">
          <div className="grid gap-4 sm:grid-cols-[1fr_160px]">
            <div className="space-y-3">
              {F("upiId", "UPI ID", { input: { placeholder: "kini@okhdfcbank" } })}
              <label className="block text-sm">
                <span className={LABEL}>Payment instructions</span>
                <textarea rows={4} value={form.instructions} onChange={set("instructions")} maxLength={2000} placeholder="e.g. Pay the exact amount, then enter the UTR shown in your UPI app."
                  className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 disabled:bg-slate-50 dark:border-slate-700 dark:bg-slate-950" />
              </label>
            </div>
            <div className="flex flex-col items-center gap-2">
              {saved?.hasQrCode ? <ProtectedImage key={qrVersion} load={loadQr} alt="Kini EduHub UPI QR code" className="h-40 w-40 rounded-xl border border-slate-200 bg-white p-1.5 dark:border-slate-700" />
                : <div className="grid h-40 w-40 place-items-center rounded-xl border-2 border-dashed border-slate-300 text-xs font-semibold text-slate-400 dark:border-slate-700">No QR yet</div>}
              <label className={`inline-flex h-9 cursor-pointer items-center gap-1.5 rounded-xl border border-slate-300 bg-white px-3 text-xs font-bold text-[#0B1F4D] hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-white ${!saved?.configured ? "pointer-events-none opacity-50" : ""}`}>
                {uploading ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Upload className="h-3.5 w-3.5" />} {saved?.hasQrCode ? "Replace QR" : "Upload QR"}
                <input type="file" accept="image/png,image/jpeg,image/webp" className="sr-only" disabled={!saved?.configured || uploading} onChange={(e) => { uploadQr(e.target.files?.[0]); e.target.value = ""; }} />
              </label>
              {!saved?.configured && <span className="text-center text-[11px] text-slate-500">Save the settings first</span>}
            </div>
          </div>
        </Panel>

        <Panel title="Bank account" Icon={Landmark} tone="green" description="Stored encrypted. Only the last 4 digits are ever shown.">
          <div className="grid gap-4 sm:grid-cols-2">
            {F("bankName", "Bank name")}
            {F("accountHolderName", "Account holder name")}
            {F("accountNumber", saved?.accountNumberMasked ? `Account number (saved ${saved.accountNumberMasked})` : "Account number", { hint: saved?.accountNumberMasked ? "Leave empty to keep the saved number" : undefined, input: { inputMode: "numeric", autoComplete: "off" } })}
            {F("ifsc", "IFSC code", { input: { maxLength: 11 } })}
            <label className="flex items-center gap-2.5 text-sm font-medium sm:col-span-2"><input type="checkbox" className="h-4 w-4 accent-orange-500" checked={form.showBankDetails} onChange={set("showBankDetails")} /> Show bank transfer details at checkout (name, bank, last 4 digits, IFSC)</label>
            {saved?.accountNumberMasked && <label className="flex items-center gap-2.5 text-sm font-medium text-rose-600 sm:col-span-2"><input type="checkbox" className="h-4 w-4 accent-rose-600" checked={form.removeAccountNumber} onChange={set("removeAccountNumber")} /> Remove the saved account number</label>}
          </div>
        </Panel>

        <Panel title="Invoices & tax" Icon={Receipt} tone="orange" description="Tax is not applied unless you switch it on with your own label and rate.">
          <div className="grid gap-4 sm:grid-cols-2">
            {F("invoicePrefix", "Invoice prefix", { hint: `Next invoice: ${form.invoicePrefix || "KINI"}-${new Date().getFullYear()}-${String(saved?.nextInvoiceSequence ?? 1).padStart(5, "0")}`, input: { maxLength: 10 } })}
            <div />
            <label className="flex items-center gap-2.5 text-sm font-medium sm:col-span-2"><input type="checkbox" className="h-4 w-4 accent-orange-500" checked={form.taxEnabled} onChange={set("taxEnabled")} /> Apply tax to new subscription purchases</label>
            {form.taxEnabled && <>
              {F("taxLabel", "Tax label", { input: { placeholder: "e.g. GST" } })}
              {F("taxPercent", "Tax rate (%)", { input: { type: "number", step: "0.01", min: 0, max: 50 } })}
              <p className="text-xs text-slate-500 sm:col-span-2">Applies to checkouts created after saving. Existing checkouts and invoices keep the tax they were created with. Check the correct rate with your tax advisor.</p>
            </>}
          </div>
        </Panel>
      </div>

      <Panel>
        <div className="flex flex-wrap items-center justify-between gap-3 text-sm">
          <span className="text-slate-500">{saved?.updatedAt ? `Last saved ${formatDateTime(saved.updatedAt)}` : "Not saved yet"}</span>
          <Link to={ROUTES.SUPER_ADMIN.PROFILE} className="inline-flex items-center gap-2 rounded-full border border-slate-200 px-3 py-1.5 font-bold text-[#0B1F4D] hover:border-orange-300 hover:text-orange-600 dark:border-slate-700 dark:text-white"><ShieldCheck className="h-4 w-4" /> Password and two-step verification are in My Profile</Link>
        </div>
      </Panel>
    </form>
  );
}

const TABS = [["general", "General"], ["support", "Support & SLA"], ["notifications", "Notifications"], ["branding", "Branding"], ["maintenance", "Maintenance notice"], ["payment", "Payment"]];

/** Platform settings: general, support/SLA, notifications, branding, maintenance notice and (Phase 4) payment details. */
export default function SuperAdminSettings() {
  const [params, setParams] = useSearchParams();
  const tab = TABS.some(([k]) => k === params.get("tab")) ? params.get("tab") : "general";
  return (
    <ListPage>
      <ListPageHeader title="Platform Settings" subtitle="Platform-wide configuration. Secrets such as SMTP passwords and API keys are never shown or stored here." />
      <section className="rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <ListTabs label="Settings sections" tabs={TABS.map(([value, label]) => ({ value, label }))} value={tab} onChange={(k) => setParams({ tab: k })} className="px-4 pt-3" />
      </section>
      {tab === "payment" ? <PaymentSettingsTab /> : <PlatformSettingsSection key={tab} section={tab} />}
    </ListPage>
  );
}
