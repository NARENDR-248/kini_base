import { useCallback, useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { CheckCircle2, Download, RefreshCw, XCircle } from "lucide-react";
import toast from "react-hot-toast";
import SuperAdminBackButton from "../components/SuperAdminBackButton";
import { Card, ErrorPanel, Field, LoadingPanel, ProtectedImage, StatusPill } from "@shared/components/billing/BillingUi";
import { RejectDialog, VerifyDialog } from "../components/PlatformPaymentDialogs";
import { ROUTES } from "@shared/constants/routeConstants";
import { billingError, platformInvoicesApi, platformPaymentsApi } from "@shared/services/subscriptionBillingApi";
import { formatDate, formatDateTime, money, PAYMENT_STATUS } from "@shared/utils/billingFormat";

/** One platform subscription payment with its screenshot and the organization's payment history. */
export default function PaymentDetails() {
  const { paymentId } = useParams();
  const [state, setState] = useState({ loading: true, error: "", payment: null, history: [] });
  const [dialog, setDialog] = useState(null);

  const load = useCallback(() => platformPaymentsApi.get(paymentId).then(async (payment) => {
    const history = await platformPaymentsApi.list({ organizationId: payment.organizationId, pageSize: 20 }).catch(() => ({ data: [] }));
    setState({ loading: false, error: "", payment, history: history?.data ?? [] });
  }, (e) => setState((s) => ({ ...s, loading: false, error: e?.response?.status === 404 ? "This payment doesn't exist." : billingError(e, "The payment could not be loaded.").message }))), [paymentId]);

  useEffect(() => {
    // Load when the payment id changes.
    load();
  }, [load]);

  const loadProof = useCallback(() => platformPaymentsApi.proofUrl(paymentId), [paymentId]);

  if (state.loading && !state.payment) return <LoadingPanel text="Loading payment…" />;
  if (state.error && !state.payment) return <div className="space-y-3 p-4"><SuperAdminBackButton fallback={ROUTES.SUPER_ADMIN.PAYMENTS} label="Payments" /><Card><ErrorPanel message={state.error} onRetry={load} /></Card></div>;

  const p = state.payment;
  const download = async () => {
    try { await platformInvoicesApi.download(p.invoiceId, p.invoiceNumber); } catch (e) { toast.error(billingError(e, "The invoice could not be downloaded.").message); }
  };

  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <div className="flex items-center justify-between gap-2">
        <SuperAdminBackButton fallback={ROUTES.SUPER_ADMIN.PAYMENTS} label="Payments" />
        <button type="button" onClick={load} className="inline-flex h-10 items-center gap-2 rounded-xl border bg-white px-3 text-sm font-bold dark:border-slate-700 dark:bg-slate-900"><RefreshCw className="h-4 w-4" /> Refresh</button>
      </div>
      <Card>
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <div className="flex items-center gap-2"><h1 className="text-xl font-bold">Payment #{p.paymentId}</h1><StatusPill value={p.status} map={PAYMENT_STATUS} /></div>
            <p className="mt-1 text-sm text-slate-500">{p.organizationName} <span className="font-mono">({p.organizationCode})</span> · {p.kind} · {p.planName} ({p.billingCycle})</p>
          </div>
          <div className="flex flex-wrap gap-2">
            {p.status === "PendingVerification" && <>
              <button type="button" onClick={() => setDialog("verify")} className="inline-flex items-center gap-2 rounded-xl bg-emerald-600 px-3 py-2 text-sm font-bold text-white"><CheckCircle2 className="h-4 w-4" /> Verify</button>
              <button type="button" onClick={() => setDialog("reject")} className="inline-flex items-center gap-2 rounded-xl border px-3 py-2 text-sm font-bold text-rose-600 dark:border-slate-700"><XCircle className="h-4 w-4" /> Reject</button>
            </>}
            {p.invoiceId && <button type="button" onClick={download} className="inline-flex items-center gap-2 rounded-xl border px-3 py-2 text-sm font-bold dark:border-slate-700"><Download className="h-4 w-4" /> Invoice {p.invoiceNumber}</button>}
          </div>
        </div>
      </Card>
      <div className="grid gap-3 lg:grid-cols-[1fr_360px]">
        <Card title="Details">
          <div className="grid gap-2 sm:grid-cols-3">
            <Field label="Amount paid">{money(p.amount, p.currency)}</Field>
            <Field label="Payable total">{money(p.expectedAmount, p.currency)}</Field>
            <Field label="UTR"><span className="font-mono">{p.utr}</span></Field>
            <Field label="Paid on">{formatDate(p.paidOn)}</Field>
            <Field label="Submitted">{formatDateTime(p.submittedAt)}</Field>
            <Field label="Reviewed">{p.verifiedAt ? formatDateTime(p.verifiedAt) : "—"}</Field>
            <Field label="Order"><span className="font-mono text-xs">{p.orderNumber}</span></Field>
            <Field label="Organization status">{p.organizationStatus}</Field>
            <Field label="Screenshot">{p.hasProof ? `${p.proofContentType} · ${Math.round(p.proofSizeBytes / 1024)} KB` : "None (detected by YOUPI)"}</Field>
            {p.rejectionReason && <div className="sm:col-span-3"><Field label="Rejection reason">{p.rejectionReason}</Field></div>}
          </div>
        </Card>
        <Card title="Screenshot">{p.hasProof
          ? <ProtectedImage load={loadProof} alt={`Payment screenshot for UTR ${p.utr}`} className="max-h-96 w-full border dark:border-slate-700" />
          : <p className="rounded-lg border border-blue-200 bg-blue-50 p-3 text-sm text-blue-900 dark:border-blue-500/30 dark:bg-blue-500/10 dark:text-blue-100">Detected by YOUPI on the Kini EduHub UPI account. There is no screenshot: check the bank statement for this UTR and amount before verifying.</p>}</Card>
      </div>
      <Card title={`Payment history · ${p.organizationName}`}>
        <ul className="divide-y divide-slate-100 text-sm dark:divide-slate-800">
          {state.history.map((h) => (
            <li key={h.paymentId} className="flex flex-wrap items-center justify-between gap-2 py-2">
              <div>
                {h.paymentId === p.paymentId ? <span className="font-semibold">{money(h.amount, h.currency)} · {h.planName} (this payment)</span>
                  : <Link to={ROUTES.SUPER_ADMIN.PAYMENT_DETAILS.replace(":paymentId", String(h.paymentId))} className="font-semibold text-blue-600 hover:underline">{money(h.amount, h.currency)} · {h.planName}</Link>}
                <p className="text-xs text-slate-500">UTR {h.utr} · {formatDateTime(h.submittedAt)}{h.rejectionReason ? ` · ${h.rejectionReason}` : ""}</p>
              </div>
              <StatusPill value={h.status} map={PAYMENT_STATUS} />
            </li>
          ))}
        </ul>
      </Card>
      {dialog === "verify" && <VerifyDialog payment={p} onClose={() => setDialog(null)} onDone={() => { setDialog(null); load(); }} />}
      {dialog === "reject" && <RejectDialog payment={p} onClose={() => setDialog(null)} onDone={() => { setDialog(null); load(); }} />}
    </div>
  );
}
