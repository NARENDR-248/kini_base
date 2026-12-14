import { useCallback, useState } from "react";
import toast from "react-hot-toast";
import { Loader2 } from "lucide-react";
import Modal from "@shared/components/Modal";
import { ProtectedImage } from "@shared/components/billing/BillingUi";
import { billingError, platformPaymentsApi } from "@shared/services/subscriptionBillingApi";
import { formatDate, money } from "@shared/utils/billingFormat";

/** Screenshot viewer for a platform payment (loaded through the authorized proof endpoint). */
export function ProofDialog({ payment, onClose }) {
  const load = useCallback(() => platformPaymentsApi.proofUrl(payment.paymentId), [payment.paymentId]);
  return (
    <Modal open onClose={onClose} size="lg" title={`Payment screenshot · ${payment.organizationName}`} description={`UTR ${payment.utr} · ${money(payment.amount, payment.currency)}`}>
      <ProtectedImage load={load} alt={`Payment screenshot for UTR ${payment.utr}`} className="max-h-[70vh] w-full" />
    </Modal>
  );
}

/**
 * Verify requires an explicit confirmation that the bank statement shows this exact UTR and
 * amount. The server re-checks ownership, amount and duplicate UTRs, and applies it once.
 */
export function VerifyDialog({ payment, onClose, onDone }) {
  const [confirmed, setConfirmed] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const load = useCallback(() => platformPaymentsApi.proofUrl(payment.paymentId), [payment.paymentId]);
  const mismatch = Number(payment.amount) !== Number(payment.expectedAmount);

  const verify = async () => {
    setBusy(true);
    setError("");
    try {
      await platformPaymentsApi.verify(payment.paymentId);
      toast.success(payment.organizationStatus === "Active"
        ? `Payment verified. ${payment.planName} is active for ${payment.organizationName} and the invoice was issued.`
        : "Payment verified. The subscription starts when you approve the organization.");
      onDone();
    } catch (e) {
      setError(billingError(e, "The payment could not be verified.").message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal open onClose={() => !busy && onClose()} size="lg" title="Verify payment" description={`${payment.organizationName} · ${payment.kind} · ${payment.planName} (${payment.billingCycle})`}
      footer={
        <div className="flex justify-end gap-2">
          <button type="button" onClick={onClose} disabled={busy} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Cancel</button>
          <button type="button" onClick={verify} disabled={!confirmed || busy || mismatch} className="inline-flex items-center gap-2 rounded-xl bg-emerald-600 px-4 py-2 text-sm font-bold text-white disabled:opacity-50">{busy && <Loader2 className="h-4 w-4 animate-spin" />}Verify payment</button>
        </div>
      }>
      <div className="grid gap-4 sm:grid-cols-[1fr_220px]">
        <dl className="grid grid-cols-2 gap-x-4 gap-y-2 text-sm">
          <dt className="text-slate-500">Amount paid</dt><dd className="font-bold">{money(payment.amount, payment.currency)}</dd>
          <dt className="text-slate-500">Payable total</dt><dd className="font-bold">{money(payment.expectedAmount, payment.currency)}</dd>
          <dt className="text-slate-500">UTR</dt><dd className="font-mono font-bold">{payment.utr}</dd>
          <dt className="text-slate-500">Paid on</dt><dd>{formatDate(payment.paidOn)}</dd>
          <dt className="text-slate-500">Order</dt><dd className="font-mono text-xs">{payment.orderNumber}</dd>
          <dt className="text-slate-500">Organization</dt><dd>{payment.organizationStatus === "Active" ? "Approved" : `${payment.organizationStatus} (subscription starts on approval)`}</dd>
        </dl>
        {payment.hasProof
          ? <ProtectedImage load={load} alt={`Payment screenshot for UTR ${payment.utr}`} className="h-56 w-full border dark:border-slate-700" />
          : <p className="rounded-lg border border-blue-200 bg-blue-50 p-3 text-sm text-blue-900 dark:border-blue-500/30 dark:bg-blue-500/10 dark:text-blue-100">Detected by YOUPI on the Kini EduHub UPI account. There is no screenshot: check the bank statement for this UTR and amount before verifying.</p>}
      </div>
      {mismatch && <p className="mt-3 rounded-lg bg-rose-50 p-3 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-300">The amount doesn't match the payable total. Reject this payment instead.</p>}
      <label className="mt-4 flex items-start gap-3 rounded-xl border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-100">
        <input type="checkbox" checked={confirmed} onChange={(e) => setConfirmed(e.target.checked)} className="mt-0.5" />
        <span>I checked the bank account: a credit with UTR <strong className="font-mono">{payment.utr}</strong> for exactly <strong>{money(payment.expectedAmount, payment.currency)}</strong> was received.</span>
      </label>
      {error && <p role="alert" className="mt-3 text-sm font-medium text-rose-600">{error}</p>}
    </Modal>
  );
}

export function RejectDialog({ payment, onClose, onDone }) {
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const reject = async () => {
    if (reason.trim().length < 5) { setError("Give a reason of at least 5 characters."); return; }
    setBusy(true);
    setError("");
    try {
      await platformPaymentsApi.reject(payment.paymentId, reason.trim());
      toast.success("Payment rejected. The organization was emailed and can resubmit.");
      onDone();
    } catch (e) {
      setError(billingError(e, "The payment could not be rejected.").message);
    } finally {
      setBusy(false);
    }
  };
  return (
    <Modal open onClose={() => !busy && onClose()} title="Reject payment" description={`${payment.organizationName} · UTR ${payment.utr} · ${money(payment.amount, payment.currency)}. The submission is kept on record and the organization can submit again.`}
      footer={
        <div className="flex justify-end gap-2">
          <button type="button" onClick={onClose} disabled={busy} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Cancel</button>
          <button type="button" onClick={reject} disabled={busy} className="inline-flex items-center gap-2 rounded-xl bg-rose-600 px-4 py-2 text-sm font-bold text-white disabled:opacity-50">{busy && <Loader2 className="h-4 w-4 animate-spin" />}Reject payment</button>
        </div>
      }>
      <label className="block text-sm"><span className="mb-1 block text-xs font-bold">Reason <span className="text-rose-500">*</span></span>
        <textarea rows={3} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} autoFocus placeholder="e.g. No credit with this UTR in our bank account."
          className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950" />
        <span className="mt-1 block text-xs text-slate-500">The organization's owner sees this reason.</span>
      </label>
      {error && <p role="alert" className="mt-2 text-sm font-medium text-rose-600">{error}</p>}
    </Modal>
  );
}
