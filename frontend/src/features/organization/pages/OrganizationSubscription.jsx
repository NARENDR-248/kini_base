import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { AlertTriangle, ArrowDownCircle, ArrowUpCircle, CheckCircle2, Clock3, Download, Loader2, RefreshCw, ShieldCheck, Sparkles } from "lucide-react";
import PageHeader from "@shared/components/PageHeader";
import Modal from "@shared/components/Modal";
import { Card, ErrorPanel, Field, LoadingPanel, PaymentInstructions, PaymentProofForm, StatusPill } from "@shared/components/billing/BillingUi";
import YoupiPayOnline from "@shared/components/billing/YoupiPayOnline";
import { billingError, organizationSubscriptionApi } from "@shared/services/subscriptionBillingApi";
import { formatDate, formatDateTime, limitText, money, ORDER_STATUS, PAYMENT_STATUS, SUBSCRIPTION_STATUS } from "@shared/utils/billingFormat";

const USAGE = [["students", "Students", "maxStudents"], ["mentors", "Mentors", "maxMentors"], ["employees", "Employees", "maxEmployees"],
  ["branches", "Branches", "maxBranches"], ["courses", "Courses", "maxCourses"], ["batches", "Batches", "maxBatches"]];

/** The organization admin's own Kini EduHub subscription (organization taken from the login, never the URL). */
export default function OrganizationSubscription() {
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [payments, setPayments] = useState([]);
  const [invoices, setInvoices] = useState([]);
  const [busy, setBusy] = useState("");
  const [serverErrors, setServerErrors] = useState({});
  const [planChange, setPlanChange] = useState(null);

  const load = useCallback(() => Promise.all([organizationSubscriptionApi.get(), organizationSubscriptionApi.payments({ pageSize: 20 }), organizationSubscriptionApi.invoices({ pageSize: 20 })])
    .then(([data, p, i]) => { setState({ loading: false, error: "", data }); setPayments(p?.data ?? []); setInvoices(i?.data ?? []); },
      (e) => setState((s) => ({ ...s, loading: false, error: billingError(e, "Your subscription could not be loaded.").message }))), []);

  useEffect(() => {
    // Load once on open.
    load();
  }, [load]);

  const run = async (key, fn, success) => {
    setBusy(key);
    try { await fn(); if (success) toast.success(success); await load(); } catch (e) { toast.error(billingError(e).message); } finally { setBusy(""); }
  };

  const loadQr = useCallback(() => organizationSubscriptionApi.qrUrl(), []);
  const youpiAvailable = useCallback(() => organizationSubscriptionApi.youpiAvailability(), []);
  const openOrderId = state.data?.openOrder?.orderId;
  const startYoupi = useCallback(() => organizationSubscriptionApi.youpiCheckout(openOrderId), [openOrderId]);

  if (state.loading && !state.data) return <LoadingPanel text="Loading your subscription…" />;
  if (state.error && !state.data) return <div className="p-4"><Card><ErrorPanel message={state.error} onRetry={load} /></Card></div>;

  const d = state.data;
  const sub = d.subscription;
  const plan = d.plan;
  const order = d.openOrder;
  const tz = d.timeZone;
  const status = sub?.status;
  const canRenew = sub?.planId && ["Active", "GracePeriod", "Expired", "Cancelled"].includes(status);
  const payable = order && ["AwaitingPayment", "Rejected"].includes(order.status);

  const submitPayment = async (values) => {
    setBusy("pay");
    setServerErrors({});
    try {
      await organizationSubscriptionApi.submitPayment(order.orderId, values);
      toast.success("Payment submitted. Kini EduHub will verify it and email you.");
      await load();
    } catch (e) {
      const { message, fieldErrors } = billingError(e, "The payment could not be submitted.");
      setServerErrors(fieldErrors);
      toast.error(message);
    } finally {
      setBusy("");
    }
  };

  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <PageHeader title="My Subscription" subtitle={`Your Kini EduHub plan for ${d.organizationName}.`}
        actions={<button type="button" onClick={load} disabled={state.loading} className="inline-flex items-center gap-2 rounded-xl border bg-white px-3 py-2.5 text-sm font-bold disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900"><RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} /> Refresh</button>} />

      {d.access === "Restricted" && (
        <div role="alert" className="flex items-start gap-3 rounded-2xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-800 dark:border-rose-500/30 dark:bg-rose-500/10 dark:text-rose-200">
          <AlertTriangle className="mt-0.5 h-5 w-5 shrink-0" />
          <div><p className="font-bold">Your subscription isn't active, so changes are paused.</p><p>Staff can still sign in and view everything; students keep learning. Nothing is deleted. Renew below to continue.</p></div>
        </div>
      )}
      {d.access === "Grace" && (
        <div className="flex items-start gap-3 rounded-2xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-100">
          <Clock3 className="mt-0.5 h-5 w-5 shrink-0" />
          <p><strong>Your subscription has expired.</strong> You have full access until {formatDate(sub?.graceEndsAt, tz)} (grace period). Renew before then to avoid read-only access.</p>
        </div>
      )}

      <div className="grid gap-3 xl:grid-cols-3">
        <Card title="Current plan" className="xl:col-span-2" action={sub && <StatusPill value={status} map={SUBSCRIPTION_STATUS} />}>
          {!sub || !sub.planId ? (
            <div className="flex items-start gap-3 text-sm text-slate-600 dark:text-slate-300">
              <ShieldCheck className="mt-0.5 h-5 w-5 shrink-0 text-emerald-500" />
              <p>{d.subscriptionPolicy === "Legacy"
                ? "Your institute is on Kini EduHub's original access. Everything keeps working as before; no plan is required yet. You can choose a plan below whenever you like."
                : "No plan yet. Choose a plan below to get started."}</p>
            </div>
          ) : (
            <div className="grid gap-2 sm:grid-cols-3">
              <Field label="Plan">{sub.planName}</Field>
              <Field label="Billing">{sub.billingCycle === "Trial" ? "Free trial" : sub.billingCycle}</Field>
              <Field label="Amount paid">{sub.billingCycle === "Trial" ? "Free" : money(sub.amount, sub.currency)}</Field>
              <Field label="Started">{formatDate(sub.startDate, tz)}</Field>
              <Field label="Expires">{formatDate(sub.expiryDate, tz)}</Field>
              <Field label="Days left"><span className={sub.expiringSoon ? "font-bold text-amber-600" : ""}>{["Active", "Trial"].includes(status) ? sub.remainingDays : "—"}</span></Field>
              {sub.scheduledPlanName && <div className="sm:col-span-3"><Field label="Scheduled change">{sub.scheduledPlanName} from your next renewal ({formatDate(sub.scheduledChangeAt, tz)})</Field></div>}
            </div>
          )}
          {canRenew && !order && (
            <div className="mt-4 flex flex-wrap gap-2">
              {["Monthly", "Annual"].map((c) => (
                <button key={c} type="button" disabled={Boolean(busy)} onClick={() => run(`renew${c}`, () => organizationSubscriptionApi.renew(c), "Checkout created. Pay below to renew.")}
                  className="inline-flex items-center gap-2 rounded-xl bg-[#0B1F4D] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-60">
                  {busy === `renew${c}` ? <Loader2 className="h-4 w-4 animate-spin" /> : <RefreshCw className="h-4 w-4" />} Renew {c.toLowerCase()}
                </button>
              ))}
              {["Active", "GracePeriod"].includes(status) && <p className="w-full text-xs text-slate-500">Renewing early keeps every remaining day: the new period starts when the current one ends.</p>}
            </div>
          )}
        </Card>

        <Card title="Usage">
          <ul className="space-y-2 text-sm">
            {USAGE.map(([k, label, lk]) => {
              const used = d.usage?.[k] ?? 0;
              const limit = plan?.[lk];
              const pct = limit ? Math.min(100, Math.round((used / limit) * 100)) : null;
              return (
                <li key={k}>
                  <div className="flex justify-between"><span className="text-slate-600 dark:text-slate-300">{label}</span><span className={`tabular-nums font-semibold ${limit != null && used > limit ? "text-rose-600" : ""}`}>{used} / {plan ? limitText(limit) : "—"}</span></div>
                  {pct != null && <div className="mt-1 h-1.5 rounded-full bg-slate-100 dark:bg-slate-800"><div className={`h-1.5 rounded-full ${used > limit ? "bg-rose-500" : "bg-blue-600"}`} style={{ width: `${pct}%` }} /></div>}
                </li>
              );
            })}
          </ul>
        </Card>
      </div>

      {order && (
        <Card title={payable ? "Complete your payment" : "Your checkout"} description={`${order.orderNumber} · ${order.kind} · ${order.planName} (${order.billingCycle})`}
          action={<StatusPill value={order.status} map={ORDER_STATUS} />}>
          <div className="mb-4 grid gap-2 sm:grid-cols-4">
            <Field label="Price">{money(order.baseAmount, order.currency)}</Field>
            <Field label="Discount">{order.discountAmount > 0 ? `− ${money(order.discountAmount, order.currency)}` : "—"}</Field>
            <Field label={order.taxAmount > 0 ? `${order.taxLabel || "Tax"} (${order.taxPercent}%)` : "Tax"}>{order.taxAmount > 0 ? money(order.taxAmount, order.currency) : "Not applied"}</Field>
            <Field label="Total payable"><span className="text-base font-extrabold">{money(order.totalAmount, order.currency)}</span></Field>
          </div>
          {order.kind === "Upgrade" && <p className="mb-3 text-sm text-slate-600 dark:text-slate-300">After verification the new plan starts immediately; unused days of your current plan are added to it.</p>}
          {order.status === "Rejected" && order.lastRejectionReason && <p className="mb-3 rounded-lg bg-rose-50 p-3 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-300">Your last payment wasn't verified: {order.lastRejectionReason}. Please check and submit again.</p>}
          {payable && <YoupiPayOnline checkAvailable={youpiAvailable} start={startYoupi} onRefresh={load} />}
          {payable ? (
            <div className="grid gap-6 lg:grid-cols-2">
              <PaymentInstructions details={d.paymentDetails} amount={order.totalAmount} currency={order.currency} loadQr={d.paymentDetails?.hasQrCode ? loadQr : null} />
              <div>
                <PaymentProofForm amount={order.totalAmount} currency={order.currency} onSubmit={submitPayment} busy={busy === "pay"} serverErrors={serverErrors} />
                <p className="mt-2 text-xs text-slate-500">Pay before {formatDate(order.expiresAt, tz)}. <button type="button" disabled={Boolean(busy)} onClick={() => run("cancelOrder", () => organizationSubscriptionApi.cancelOrder(order.orderId), "Checkout cancelled")} className="font-semibold text-slate-600 underline hover:text-rose-600 dark:text-slate-300">Cancel this checkout</button></p>
              </div>
            </div>
          ) : (
            <p className="flex items-center gap-2 text-sm text-slate-600 dark:text-slate-300">
              {order.status === "PendingVerification" ? <><Clock3 className="h-4 w-4 text-amber-500" /> Payment submitted. Kini EduHub is verifying it; you'll get an email when your plan is updated.</>
                : <><CheckCircle2 className="h-4 w-4 text-emerald-500" /> Payment verified. Your plan starts as soon as your institute is approved.</>}
            </p>
          )}
        </Card>
      )}

      {!order && d.availablePlans.length > 0 && (
        <Card title={plan ? "Change plan" : "Choose a plan"} description="Prices are confirmed by the server at checkout.">
          <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
            {d.availablePlans.map((p) => {
              const current = plan?.planId === p.planId;
              const cheaper = plan && p.monthlyPrice < plan.monthlyPrice;
              return (
                <div key={p.planId} className={`flex flex-col rounded-2xl border p-4 ${current ? "border-[#F59E0B] ring-2 ring-[#F59E0B]/30" : "border-slate-200 dark:border-slate-700"}`}>
                  <div className="flex items-start justify-between gap-2"><p className="text-lg font-bold">{p.name}</p>{current && <span className="rounded-full bg-amber-100 px-2 py-0.5 text-[11px] font-bold text-amber-800">Current</span>}</div>
                  <p className="mt-1 text-2xl font-extrabold">{money(p.monthlyPrice, p.currency)}<span className="text-sm font-semibold text-slate-500"> / month</span></p>
                  <p className="text-xs text-slate-500">or {money(p.annualPrice > 0 ? p.annualPrice : p.monthlyPrice * 12, p.currency)} / year</p>
                  <ul className="mt-3 flex-1 space-y-1 text-sm text-slate-600 dark:text-slate-300">
                    <li>{limitText(p.maxStudents)} students · {limitText(p.maxMentors)} mentors</li>
                    <li>{limitText(p.maxEmployees)} employees · {limitText(p.maxBranches)} branches</li>
                    {p.features.slice(0, 4).map((f) => <li key={f}>✓ {f}</li>)}
                  </ul>
                  {!current && (
                    <button type="button" disabled={Boolean(busy)} onClick={() => setPlanChange({ plan: p, downgrade: cheaper })}
                      className="mt-3 inline-flex items-center justify-center gap-2 rounded-xl border px-3 py-2 text-sm font-bold disabled:opacity-60 dark:border-slate-700">
                      {cheaper ? <><ArrowDownCircle className="h-4 w-4" /> Change at renewal</> : plan ? <><ArrowUpCircle className="h-4 w-4" /> Upgrade</> : <><Sparkles className="h-4 w-4" /> Choose</>}
                    </button>
                  )}
                </div>
              );
            })}
          </div>
        </Card>
      )}

      <div className="grid gap-3 xl:grid-cols-2">
        <Card title="Payment history">
          {!payments.length ? <p className="text-sm text-slate-500">No payments yet.</p> : (
            <ul className="divide-y divide-slate-100 text-sm dark:divide-slate-800">
              {payments.map((p) => (
                <li key={p.paymentId} className="flex flex-wrap items-center justify-between gap-2 py-2">
                  <div><p className="font-semibold">{money(p.amount, p.currency)} · {p.planName} ({p.billingCycle})</p><p className="text-xs text-slate-500">UTR {p.utr} · {formatDateTime(p.submittedAt, tz)}{p.rejectionReason ? ` · ${p.rejectionReason}` : ""}</p></div>
                  <StatusPill value={p.status} map={PAYMENT_STATUS} />
                </li>
              ))}
            </ul>
          )}
        </Card>
        <Card title="Invoices">
          {!invoices.length ? <p className="text-sm text-slate-500">Invoices appear here after a verified payment.</p> : (
            <ul className="divide-y divide-slate-100 text-sm dark:divide-slate-800">
              {invoices.map((i) => (
                <li key={i.invoiceId} className="flex flex-wrap items-center justify-between gap-2 py-2">
                  <div><p className="font-mono font-semibold">{i.invoiceNumber}</p><p className="text-xs text-slate-500">{formatDate(i.issuedAt, tz)} · {i.planName} · {money(i.totalAmount, i.currency)}</p></div>
                  <button type="button" disabled={busy === `inv${i.invoiceId}`} onClick={() => run(`inv${i.invoiceId}`, () => organizationSubscriptionApi.downloadInvoice(i.invoiceId, i.invoiceNumber))}
                    className="inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1.5 text-xs font-semibold disabled:opacity-50 dark:border-slate-700">
                    {busy === `inv${i.invoiceId}` ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Download className="h-3.5 w-3.5" />} PDF
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Card>
      </div>

      {planChange && <PlanChangeDialog change={planChange} onClose={() => setPlanChange(null)} onDone={() => { setPlanChange(null); load(); }} />}
    </div>
  );
}

function PlanChangeDialog({ change, onClose, onDone }) {
  const { plan, downgrade } = change;
  const [cycle, setCycle] = useState("Monthly");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [result, setResult] = useState(null);

  const confirm = async () => {
    setBusy(true);
    setError("");
    try {
      if (downgrade) {
        const r = await organizationSubscriptionApi.downgrade(plan.planId);
        if (r.warnings?.length) { setResult(r); return; }
        toast.success(`${r.planName} starts at your next renewal.`);
      } else {
        await organizationSubscriptionApi.checkout(plan.planId, cycle);
        toast.success("Checkout created. Complete the payment on this page.");
      }
      onDone();
    } catch (e) {
      setError(billingError(e).message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal open onClose={() => !busy && onClose()} title={downgrade ? `Change to ${plan.name} at renewal` : `Get ${plan.name}`}
      description={downgrade ? "Your current plan stays until its end date; the smaller plan starts with your next renewal. Nothing is deleted." : "You'll pay Kini EduHub by UPI on the next step. The plan starts once the payment is verified."}
      footer={result ? <div className="flex justify-end"><button type="button" onClick={onDone} className="rounded-xl bg-blue-600 px-4 py-2 text-sm font-bold text-white">OK</button></div> : (
        <div className="flex justify-end gap-2">
          <button type="button" onClick={onClose} disabled={busy} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Cancel</button>
          <button type="button" onClick={confirm} disabled={busy} className="inline-flex items-center gap-2 rounded-xl bg-blue-600 px-4 py-2 text-sm font-bold text-white disabled:opacity-60">{busy && <Loader2 className="h-4 w-4 animate-spin" />}{downgrade ? "Schedule change" : "Continue to payment"}</button>
        </div>
      )}>
      {result ? (
        <div className="space-y-2 text-sm"><p className="font-semibold">{result.planName} starts on {formatDate(result.effectiveAt)}. Please note:</p><ul className="list-disc space-y-1 pl-5 text-amber-700 dark:text-amber-300">{result.warnings.map((w) => <li key={w}>{w}</li>)}</ul></div>
      ) : (
        <>
          {!downgrade && (
            <div className="grid gap-2 sm:grid-cols-2">
              {[["Monthly", plan.monthlyPrice, "per month"], ["Annual", plan.annualPrice > 0 ? plan.annualPrice : plan.monthlyPrice * 12, "per year"]].map(([c, price, unit]) => (
                <label key={c} className={`cursor-pointer rounded-xl border p-3 ${cycle === c ? "border-blue-500 bg-blue-50 dark:bg-blue-500/10" : "dark:border-slate-700"}`}>
                  <input type="radio" className="sr-only" checked={cycle === c} onChange={() => setCycle(c)} />
                  <p className="text-sm font-bold">{c}</p><p className="text-lg font-extrabold">{money(price, plan.currency)}</p><p className="text-xs text-slate-500">{unit}{plan.discountPercent > 0 ? ` · ${plan.discountPercent}% off at checkout` : ""}</p>
                </label>
              ))}
            </div>
          )}
          {error && <p role="alert" className="mt-3 text-sm font-medium text-rose-600">{error}</p>}
        </>
      )}
    </Modal>
  );
}
