import { useCallback, useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { CheckCircle2, Circle, Clock3, RefreshCw, XCircle } from "lucide-react";
import PublicBillingShell from "../components/PublicBillingShell";
import { Card, ErrorPanel, Field, LoadingPanel, StatusPill } from "@shared/components/billing/BillingUi";
import { ROUTES } from "@shared/constants/routeConstants";
import { billingError, checkoutKeyStore, publicSubscriptionApi } from "@shared/services/subscriptionBillingApi";
import { formatDateTime, money, ORDER_STATUS, PAYMENT_STATUS } from "@shared/utils/billingFormat";

/** Applicant's registration + subscription progress (private checkout key from this browser). */
export default function SubscriptionStatus() {
  const [key] = useState(() => checkoutKeyStore.read());
  const [state, setState] = useState({ loading: Boolean(key), error: key ? "" : "missing", data: null });

  const load = useCallback(async () => {
    if (!key) return;
    await publicSubscriptionApi.status(key).then((data) => setState({ loading: false, error: "", data }),
      (e) => setState({ loading: false, error: e?.response?.status === 404 ? "expired" : billingError(e, "Your status could not be loaded.").message, data: null }));
  }, [key]);

  useEffect(() => {
    // Load once on open.
    load();
  }, [load]);

  if (state.error === "missing" || state.error === "expired") {
    return (
      <PublicBillingShell title="Registration status" description={state.error === "expired"
        ? "This status link has expired. Approved institutes receive an email with a link to set the owner's password."
        : "Your registration status is saved in the browser you registered with. Open this page there, or check your email for updates from Kini EduHub."}>
        <div className="text-center text-sm"><Link to={ROUTES.AUTH.LOGIN} className="font-semibold text-blue-600 hover:underline">Sign in</Link> · <Link to={ROUTES.SUBSCRIPTION.PLANS} className="font-semibold text-blue-600 hover:underline">See plans</Link></div>
      </PublicBillingShell>
    );
  }

  const d = state.data;
  const o = d?.order;
  const trial = o?.kind === "Trial";
  const paid = ["Paid", "Completed"].includes(o?.status);
  const approved = d?.organizationStatus === "Active";
  const steps = [
    { label: "Institute registered", done: true },
    ...(trial ? [] : [{ label: o?.status === "PendingVerification" ? "Payment submitted, being verified" : o?.status === "Rejected" ? "Payment needs attention" : paid ? "Payment verified" : "Payment pending", done: paid, failed: o?.status === "Rejected", waiting: o?.status === "PendingVerification" }]),
    { label: approved ? "Institute approved" : d?.organizationStatus === "Rejected" ? "Registration not approved" : "Waiting for approval", done: approved, failed: d?.organizationStatus === "Rejected", waiting: !approved && (trial || paid) },
    { label: o?.status === "Completed" ? (trial ? "Free trial active" : "Subscription active") : "Subscription starts", done: o?.status === "Completed" },
  ];

  return (
    <PublicBillingShell eyebrow="Step 3 of 3" title="Registration status" description={d ? `${d.organizationName}` : undefined}>
      {state.loading && !d ? <LoadingPanel text="Loading your status…" /> : state.error ? <Card><ErrorPanel message={state.error} onRetry={load} /></Card> : (
        <div className="space-y-4">
          <Card action={<button type="button" onClick={load} className="inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1.5 text-xs font-semibold dark:border-slate-700"><RefreshCw className="h-3.5 w-3.5" /> Refresh</button>} title="Progress">
            <ol className="space-y-3">
              {steps.map((s) => (
                <li key={s.label} className="flex items-center gap-3 text-sm">
                  {s.failed ? <XCircle className="h-5 w-5 text-rose-500" /> : s.done ? <CheckCircle2 className="h-5 w-5 text-emerald-500" /> : s.waiting ? <Clock3 className="h-5 w-5 text-amber-500" /> : <Circle className="h-5 w-5 text-slate-300" />}
                  <span className={s.done ? "font-semibold text-slate-900 dark:text-white" : "text-slate-600 dark:text-slate-300"}>{s.label}</span>
                </li>
              ))}
            </ol>
            {approved && o?.status === "Completed" && <p className="mt-4 rounded-xl bg-emerald-50 p-3 text-sm text-emerald-800 dark:bg-emerald-500/10 dark:text-emerald-200">You're all set. Check your email for the link to set the owner's password, then sign in.</p>}
          </Card>
          <Card title="Your order" action={<StatusPill value={o.status} map={ORDER_STATUS} />}>
            <div className="grid gap-2 sm:grid-cols-3">
              <Field label="Order">{o.orderNumber}</Field>
              <Field label="Plan">{o.planName} ({trial ? `${o.trialDays}-day free trial` : o.billingCycle})</Field>
              <Field label="Total">{trial ? "Free" : money(o.totalAmount, o.currency)}</Field>
            </div>
            {["AwaitingPayment", "Rejected"].includes(o.status) && (
              <Link to={ROUTES.SUBSCRIPTION.CHECKOUT} className="mt-4 inline-flex h-11 items-center justify-center rounded-xl bg-[#F59E0B] px-5 text-sm font-bold text-[#0B1F4D] hover:bg-amber-400">{o.status === "Rejected" ? "Submit payment again" : "Complete payment"}</Link>
            )}
          </Card>
          {d.payments?.length > 0 && (
            <Card title="Payments">
              <ul className="divide-y divide-slate-100 text-sm dark:divide-slate-800">
                {d.payments.map((p) => (
                  <li key={p.paymentId} className="flex flex-wrap items-center justify-between gap-2 py-2">
                    <div><p className="font-semibold">{money(p.amount, o.currency)} · UTR {p.utr}</p><p className="text-xs text-slate-500">{formatDateTime(p.submittedAt)}{p.rejectionReason ? ` · ${p.rejectionReason}` : ""}</p></div>
                    <StatusPill value={p.status} map={PAYMENT_STATUS} />
                  </li>
                ))}
              </ul>
            </Card>
          )}
        </div>
      )}
    </PublicBillingShell>
  );
}
