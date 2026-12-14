import { useCallback, useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import toast from "react-hot-toast";
import PublicBillingShell from "../components/PublicBillingShell";
import { Card, ErrorPanel, Field, LoadingPanel, PaymentInstructions, PaymentProofForm } from "@shared/components/billing/BillingUi";
import YoupiPayOnline from "@shared/components/billing/YoupiPayOnline";
import { ROUTES } from "@shared/constants/routeConstants";
import { billingError, checkoutKeyStore, publicSubscriptionApi } from "@shared/services/subscriptionBillingApi";
import { formatDate, money } from "@shared/utils/billingFormat";

/** Guest checkout: order summary from the server, Kini EduHub UPI details, and proof of payment. */
export default function SubscriptionCheckout() {
  const navigate = useNavigate();
  const [key] = useState(() => checkoutKeyStore.read());
  const [state, setState] = useState({ loading: Boolean(key), error: key ? "" : "missing", data: null });
  const [busy, setBusy] = useState(false);
  const [serverErrors, setServerErrors] = useState({});

  const load = useCallback(() => {
    if (!key) return Promise.resolve();
    return publicSubscriptionApi.status(key).then((data) => {
      if (!["AwaitingPayment", "Rejected"].includes(data?.order?.status)) navigate(ROUTES.SUBSCRIPTION.STATUS, { replace: true });
      else setState({ loading: false, error: "", data });
    }, (e) => setState({ loading: false, error: billingError(e, "This checkout could not be loaded.").message, data: null }));
  }, [key, navigate]);

  useEffect(() => {
    // Load the checkout once.
    load();
  }, [load]);

  const loadQr = useCallback(() => publicSubscriptionApi.qrUrl(key), [key]);
  const youpiAvailable = useCallback(() => publicSubscriptionApi.youpiAvailability(key), [key]);
  const startYoupi = useCallback(() => publicSubscriptionApi.youpiCheckout(key), [key]);

  const submit = async (values) => {
    setBusy(true);
    setServerErrors({});
    try {
      await publicSubscriptionApi.submitPayment(key, values);
      toast.success("Payment submitted. We'll verify it and email you.");
      navigate(ROUTES.SUBSCRIPTION.STATUS);
    } catch (e) {
      const { message, fieldErrors } = billingError(e, "The payment could not be submitted.");
      setServerErrors(fieldErrors);
      toast.error(message);
    } finally {
      setBusy(false);
    }
  };

  if (state.error === "missing") {
    return (
      <PublicBillingShell title="Checkout not found" description="Your checkout is saved in the browser you registered with. Open this page there, or register your institute again.">
        <div className="text-center"><Link to={ROUTES.SUBSCRIPTION.PLANS} className="font-semibold text-blue-600 hover:underline">See plans</Link></div>
      </PublicBillingShell>
    );
  }

  const d = state.data;
  const o = d?.order;
  return (
    <PublicBillingShell eyebrow="Step 2 of 3 · Payment" title="Complete your payment" description="Pay Kini EduHub by UPI, then submit the UTR and a screenshot. We verify every payment by hand.">
      {state.loading ? <LoadingPanel text="Loading your checkout…" /> : state.error ? <Card><ErrorPanel message={state.error} onRetry={load} /></Card> : (
        <div className="space-y-4">
          <Card title="Order summary" description={`${d.organizationName} · ${o.orderNumber}`}>
            <div className="grid gap-2 sm:grid-cols-3">
              <Field label="Plan">{o.planName}</Field>
              <Field label="Billing">{o.billingCycle} ({o.periodMonths} month{o.periodMonths === 1 ? "" : "s"})</Field>
              <Field label="Base price">{money(o.baseAmount, o.currency)}</Field>
              <Field label="Discount">{o.discountAmount > 0 ? `− ${money(o.discountAmount, o.currency)}` : "—"}</Field>
              <Field label={o.taxAmount > 0 ? `${o.taxLabel || "Tax"} (${o.taxPercent}%)` : "Tax"}>{o.taxAmount > 0 ? money(o.taxAmount, o.currency) : "Not applied"}</Field>
              <Field label="Total payable"><span className="text-lg font-extrabold">{money(o.totalAmount, o.currency)}</span></Field>
            </div>
            <p className="mt-3 text-xs text-slate-500">Pay before {formatDate(o.expiresAt)}. The subscription starts after the payment is verified and your institute is approved.</p>
          </Card>
          {o.status === "Rejected" && o.lastRejectionReason && <p className="rounded-xl bg-rose-50 p-4 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-300">Your last payment couldn't be verified: {o.lastRejectionReason}. Please submit again.</p>}
          <YoupiPayOnline checkAvailable={youpiAvailable} start={startYoupi} onRefresh={load} />
          <div className="grid gap-4 lg:grid-cols-2">
            <Card title="Pay Kini EduHub"><PaymentInstructions details={d.paymentDetails} amount={o.totalAmount} currency={o.currency} loadQr={d.paymentDetails?.hasQrCode ? loadQr : null} /></Card>
            <Card title="Submit payment proof"><PaymentProofForm amount={o.totalAmount} currency={o.currency} onSubmit={submit} busy={busy} serverErrors={serverErrors} /></Card>
          </div>
        </div>
      )}
    </PublicBillingShell>
  );
}
