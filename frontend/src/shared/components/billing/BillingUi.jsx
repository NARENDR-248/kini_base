import { useEffect, useState } from "react";
import { AlertTriangle, Check, ChevronLeft, ChevronRight, Copy, ImageOff, Inbox, Loader2, QrCode, Upload } from "lucide-react";
import { isValidUtr, money, normalizeUtr, proofFileError } from "@shared/utils/billingFormat";

/** Shared building blocks for the subscription billing screens (components only). */

const TONES = {
  good: "bg-emerald-50 text-emerald-700 ring-emerald-200 dark:bg-emerald-500/10 dark:text-emerald-300 dark:ring-emerald-500/30",
  info: "bg-blue-50 text-blue-700 ring-blue-200 dark:bg-blue-500/10 dark:text-blue-300 dark:ring-blue-500/30",
  warning: "bg-amber-50 text-amber-800 ring-amber-200 dark:bg-amber-500/10 dark:text-amber-300 dark:ring-amber-500/30",
  critical: "bg-rose-50 text-rose-700 ring-rose-200 dark:bg-rose-500/10 dark:text-rose-300 dark:ring-rose-500/30",
  neutral: "bg-slate-100 text-slate-600 ring-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:ring-slate-700",
};

export function StatusPill({ value, map, className = "" }) {
  const meta = map?.[value] ?? { label: value || "—", tone: "neutral" };
  return <span className={`inline-flex items-center whitespace-nowrap rounded-full px-2.5 py-1 text-[11px] font-bold ring-1 ${TONES[meta.tone]} ${className}`}>{meta.label}</span>;
}

export function Card({ title, description, action, children, className = "" }) {
  return (
    <section className={`rounded-2xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900 ${className}`}>
      {(title || action) && (
        <div className="mb-4 flex flex-wrap items-start justify-between gap-3">
          <div>
            {title && <h2 className="text-base font-bold text-slate-900 dark:text-white">{title}</h2>}
            {description && <p className="mt-0.5 text-sm text-slate-500">{description}</p>}
          </div>
          {action}
        </div>
      )}
      {children}
    </section>
  );
}

export function Field({ label, children }) {
  return (
    <div className="rounded-xl bg-slate-50 px-4 py-3 dark:bg-slate-800/50">
      <p className="text-[11px] font-bold uppercase tracking-wide text-slate-500">{label}</p>
      <div className="mt-1 break-words text-sm font-medium text-slate-900 dark:text-slate-100">{children ?? "—"}</div>
    </div>
  );
}

export function LoadingPanel({ text = "Loading…" }) {
  return <div className="flex items-center justify-center gap-2 px-5 py-12 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" /> {text}</div>;
}

export function ErrorPanel({ message, onRetry }) {
  return (
    <div role="alert" className="flex flex-col items-center gap-3 px-5 py-12 text-center">
      <AlertTriangle className="h-6 w-6 text-rose-500" />
      <p className="max-w-md text-sm text-slate-600 dark:text-slate-300">{message}</p>
      {onRetry && <button type="button" onClick={onRetry} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Try again</button>}
    </div>
  );
}

export function EmptyPanel({ title, text, action }) {
  return (
    <div className="flex flex-col items-center gap-2 px-5 py-12 text-center">
      <Inbox className="h-6 w-6 text-slate-400" />
      <p className="text-sm font-semibold text-slate-700 dark:text-slate-200">{title}</p>
      {text && <p className="max-w-md text-sm text-slate-500">{text}</p>}
      {action}
    </div>
  );
}

export function Pager({ page, pageSize, total, onPage, loading }) {
  if (!total) return null;
  const pages = Math.max(1, Math.ceil(total / pageSize));
  return (
    <footer className="flex flex-wrap items-center justify-between gap-2 border-t border-slate-100 px-5 py-3 text-sm dark:border-slate-800">
      <span className="text-slate-500">Showing {(page - 1) * pageSize + 1}–{Math.min(page * pageSize, total)} of {total}</span>
      {pages > 1 && (
        <div className="flex items-center gap-2">
          <button type="button" onClick={() => onPage(page - 1)} disabled={page <= 1 || loading} className="inline-flex items-center gap-1 rounded-lg border px-3 py-1.5 font-semibold disabled:opacity-40 dark:border-slate-700"><ChevronLeft className="h-4 w-4" /> Previous</button>
          <span className="text-slate-500">{page} / {pages}</span>
          <button type="button" onClick={() => onPage(page + 1)} disabled={page >= pages || loading} className="inline-flex items-center gap-1 rounded-lg border px-3 py-1.5 font-semibold disabled:opacity-40 dark:border-slate-700">Next <ChevronRight className="h-4 w-4" /></button>
        </div>
      )}
    </footer>
  );
}

/** Image fetched through an authorized API (object URL), revoked on unmount. */
export function ProtectedImage({ load, alt, className = "", fallbackText = "Image unavailable" }) {
  const [state, setState] = useState({ url: "", error: false });
  useEffect(() => {
    let alive = true;
    let current = "";
    load().then((url) => {
      current = url;
      if (alive) setState({ url, error: false });
      else URL.revokeObjectURL(url);
    }, () => alive && setState({ url: "", error: true }));
    return () => { alive = false; if (current) URL.revokeObjectURL(current); };
  }, [load]);
  if (state.error) return <div className={`grid place-items-center gap-1 rounded-xl bg-slate-50 text-xs text-slate-500 dark:bg-slate-800 ${className}`}><ImageOff className="h-5 w-5" />{fallbackText}</div>;
  if (!state.url) return <div className={`grid place-items-center rounded-xl bg-slate-50 dark:bg-slate-800 ${className}`}><Loader2 className="h-5 w-5 animate-spin text-slate-400" /></div>;
  return <img src={state.url} alt={alt} className={`rounded-xl object-contain ${className}`} />;
}

export function CopyText({ value, label = "Copy" }) {
  const [copied, setCopied] = useState(false);
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(value);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1500);
    } catch { /* clipboard blocked */ }
  };
  return (
    <button type="button" onClick={copy} className="inline-flex items-center gap-1 rounded-lg border px-2 py-1 text-xs font-semibold text-blue-700 hover:bg-blue-50 dark:border-slate-700 dark:text-blue-300 dark:hover:bg-blue-500/10" aria-label={`${label} ${value}`}>
      {copied ? <><Check className="h-3.5 w-3.5" /> Copied</> : <><Copy className="h-3.5 w-3.5" /> {label}</>}
    </button>
  );
}

/** "Pay Kini EduHub" box: UPI ID, QR, optional bank details and instructions. */
export function PaymentInstructions({ details, amount, currency, loadQr }) {
  if (!details) {
    return <p className="rounded-xl bg-amber-50 p-4 text-sm text-amber-800 dark:bg-amber-500/10 dark:text-amber-200">Kini EduHub payment details aren't available yet. Please contact Kini EduHub support.</p>;
  }
  return (
    <div className="grid gap-4 sm:grid-cols-[180px_1fr]">
      <div className="flex flex-col items-center gap-2">
        {details.hasQrCode && loadQr
          ? <ProtectedImage load={loadQr} alt={`UPI QR code for ${details.businessName}`} className="h-44 w-44 border bg-white p-2 dark:border-slate-700" fallbackText="QR unavailable" />
          : <div className="grid h-44 w-44 place-items-center rounded-xl border border-dashed text-xs text-slate-400 dark:border-slate-700"><QrCode className="h-8 w-8" />No QR code</div>}
        <p className="text-center text-xs text-slate-500">Scan with any UPI app</p>
      </div>
      <div className="space-y-3 text-sm">
        <div>
          <p className="text-xs font-bold uppercase tracking-wide text-slate-500">Pay to</p>
          <p className="font-bold text-slate-900 dark:text-white">{details.businessName}</p>
        </div>
        {details.upiId && (
          <div>
            <p className="text-xs font-bold uppercase tracking-wide text-slate-500">UPI ID</p>
            <div className="flex flex-wrap items-center gap-2"><span className="font-mono font-semibold">{details.upiId}</span><CopyText value={details.upiId} label="Copy UPI ID" /></div>
          </div>
        )}
        {amount != null && (
          <div>
            <p className="text-xs font-bold uppercase tracking-wide text-slate-500">Amount to pay</p>
            <p className="text-xl font-extrabold text-slate-900 dark:text-white">{money(amount, currency)}</p>
          </div>
        )}
        {details.bankName && (
          <p className="rounded-lg bg-slate-50 p-3 text-xs leading-5 text-slate-600 dark:bg-slate-800/60 dark:text-slate-300">
            Bank transfer: {details.accountHolderName} · {details.bankName} · A/c ending {details.accountNumberLast4} · IFSC {details.ifsc}
          </p>
        )}
        {details.instructions && <p className="whitespace-pre-line text-xs leading-5 text-slate-500">{details.instructions}</p>}
      </div>
    </div>
  );
}

const inputClass = (invalid) => `h-11 w-full rounded-xl border bg-white px-3.5 text-sm text-slate-900 focus:outline-none focus:ring-2 dark:bg-slate-950 dark:text-white ${invalid ? "border-rose-400 focus:ring-rose-200" : "border-slate-300 focus:border-blue-500 focus:ring-blue-200 dark:border-slate-700"}`;

/**
 * Proof of payment: UTR, payment date and screenshot (with preview). The amount is fixed by the
 * server's order total and shown for confirmation only.
 */
export function PaymentProofForm({ amount, currency, onSubmit, submitLabel = "Submit payment", serverErrors = {}, busy }) {
  const today = new Date().toISOString().slice(0, 10);
  const [utr, setUtr] = useState("");
  const [paidOn, setPaidOn] = useState(today);
  const [file, setFile] = useState(null);
  const [preview, setPreview] = useState("");
  const [errors, setErrors] = useState({});

  useEffect(() => () => { if (preview) URL.revokeObjectURL(preview); }, [preview]);

  const choose = (next) => {
    const problem = proofFileError(next);
    setErrors((e) => ({ ...e, screenshot: problem }));
    setFile(problem ? null : next);
    setPreview(problem || !next ? "" : URL.createObjectURL(next));
  };

  const submit = (event) => {
    event.preventDefault();
    const found = {};
    if (!isValidUtr(utr)) found.utr = "Enter the 12–30 character UTR / UPI transaction ID (letters and digits only).";
    if (!paidOn) found.paidOn = "Enter the date you paid.";
    const fileProblem = proofFileError(file);
    if (fileProblem) found.screenshot = fileProblem;
    setErrors(found);
    if (Object.keys(found).length || busy) return;
    onSubmit({ utr: normalizeUtr(utr), amount, paidOn, screenshot: file });
  };

  const err = (key) => errors[key] || serverErrors[key];
  return (
    <form onSubmit={submit} className="space-y-4" noValidate>
      <div className="grid gap-3 sm:grid-cols-2">
        <label className="block text-sm">
          <span className="mb-1.5 block text-xs font-bold text-slate-700 dark:text-slate-200">UTR / UPI transaction ID <span className="text-rose-500">*</span></span>
          <input value={utr} onChange={(e) => setUtr(e.target.value)} autoComplete="off" inputMode="text" maxLength={40} placeholder="e.g. 412345678901"
            aria-invalid={Boolean(err("utr"))} className={`${inputClass(err("utr"))} font-mono uppercase`} />
          {err("utr") && <span className="mt-1 block text-[11px] font-medium text-rose-600">{err("utr")}</span>}
        </label>
        <label className="block text-sm">
          <span className="mb-1.5 block text-xs font-bold text-slate-700 dark:text-slate-200">Payment date <span className="text-rose-500">*</span></span>
          <input type="date" value={paidOn} max={today} onChange={(e) => setPaidOn(e.target.value)} aria-invalid={Boolean(err("paidOn"))} className={inputClass(err("paidOn"))} />
          {err("paidOn") && <span className="mt-1 block text-[11px] font-medium text-rose-600">{err("paidOn")}</span>}
        </label>
      </div>
      <div>
        <span className="mb-1.5 block text-xs font-bold text-slate-700 dark:text-slate-200">Payment screenshot <span className="text-rose-500">*</span></span>
        <label className={`flex cursor-pointer flex-col items-center justify-center gap-2 rounded-xl border-2 border-dashed p-4 text-center text-sm transition hover:bg-slate-50 dark:hover:bg-slate-800/40 ${err("screenshot") ? "border-rose-300" : "border-slate-300 dark:border-slate-700"}`}>
          {preview
            ? <img src={preview} alt="Payment screenshot preview" className="max-h-56 rounded-lg object-contain" />
            : <><Upload className="h-6 w-6 text-slate-400" /><span className="font-semibold text-slate-700 dark:text-slate-200">Choose screenshot</span><span className="text-xs text-slate-500">JPG, PNG or WebP, up to 5 MB</span></>}
          <input type="file" accept="image/png,image/jpeg,image/webp" className="sr-only" onChange={(e) => choose(e.target.files?.[0] ?? null)} />
        </label>
        {preview && <button type="button" onClick={() => choose(null)} className="mt-1 text-xs font-semibold text-slate-500 hover:text-rose-600">Remove screenshot</button>}
        {err("screenshot") && <span className="mt-1 block text-[11px] font-medium text-rose-600">{err("screenshot")}</span>}
      </div>
      {err("amount") && <p className="text-[11px] font-medium text-rose-600">{err("amount")}</p>}
      <button type="submit" disabled={busy} className="inline-flex h-11 w-full items-center justify-center gap-2 rounded-xl bg-[#F59E0B] px-5 text-sm font-bold text-[#0B1F4D] shadow-sm transition hover:bg-amber-400 disabled:opacity-60">
        {busy && <Loader2 className="h-4 w-4 animate-spin" />}{submitLabel} · {money(amount, currency)}
      </button>
    </form>
  );
}
