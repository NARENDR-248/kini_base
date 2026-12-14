import { useEffect, useRef, useState } from "react";
import { ExternalLink, Loader2, Smartphone } from "lucide-react";
import { billingError } from "@shared/services/subscriptionBillingApi";

const POLL_MS = 6000;
const POLL_FOR_MS = 10 * 60 * 1000;

/**
 * "Pay online with UPI" through the Application Owner's YOUPI gateway. Shown only while the
 * server says the gateway can take a payment. The amount and payee are decided by the server;
 * a detected payment still waits for Kini EduHub Finance to verify it, so after opening the
 * checkout this only refreshes the page until the payment shows up.
 */
export default function YoupiPayOnline({ checkAvailable, start, onRefresh }) {
  const [available, setAvailable] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [waitingSince, setWaitingSince] = useState(0);
  const refresh = useRef(onRefresh);
  useEffect(() => { refresh.current = onRefresh; }, [onRefresh]);

  useEffect(() => {
    let alive = true;
    checkAvailable().then((r) => { if (alive) setAvailable(Boolean(r?.available)); }, () => {});
    return () => { alive = false; };
  }, [checkAvailable]);

  useEffect(() => {
    if (!waitingSince) return undefined;
    const timer = window.setInterval(() => {
      if (Date.now() - waitingSince > POLL_FOR_MS) { setWaitingSince(0); return; }
      refresh.current?.();
    }, POLL_MS);
    return () => window.clearInterval(timer);
  }, [waitingSince]);

  if (!available && !waitingSince) return null;

  const open = async () => {
    // Open the tab now (inside the click) so the browser doesn't block it, then point it at the checkout.
    const tab = window.open("", "_blank");
    if (tab) tab.opener = null;
    setBusy(true);
    setError("");
    try {
      const { checkoutUrl } = await start();
      if (tab) tab.location.href = checkoutUrl; else window.location.assign(checkoutUrl);
      setWaitingSince(Date.now());
    } catch (e) {
      tab?.close();
      const { message } = billingError(e, "The online UPI payment could not be opened. Please pay using the QR code.");
      setError(message);
      if (e?.response?.status === 503) setAvailable(false);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="mb-4 rounded-2xl border border-blue-200 bg-blue-50 p-4 text-sm text-blue-950 dark:border-blue-500/30 dark:bg-blue-500/10 dark:text-blue-50">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex min-w-0 items-start gap-3">
          <Smartphone className="mt-0.5 h-5 w-5 shrink-0" />
          <div>
            <p className="font-bold">Pay online with UPI</p>
            <p className="text-blue-900/80 dark:text-blue-100/80">Opens a secure checkout with the exact amount. Your payment is detected automatically, then verified by Kini EduHub.</p>
          </div>
        </div>
        <button type="button" onClick={open} disabled={busy}
          className="inline-flex items-center gap-2 rounded-xl bg-blue-600 px-4 py-2.5 font-bold text-white hover:bg-blue-700 disabled:opacity-60">
          {busy ? <Loader2 className="h-4 w-4 animate-spin" /> : <ExternalLink className="h-4 w-4" />} {waitingSince ? "Open checkout again" : "Pay online"}
        </button>
      </div>
      {waitingSince > 0 && <p className="mt-3 flex items-center gap-2 text-xs"><Loader2 className="h-3.5 w-3.5 animate-spin" /> Waiting for your payment… this page updates by itself. If it doesn't appear, submit the UTR and screenshot below.</p>}
      {error && <p role="alert" className="mt-3 text-xs font-semibold text-rose-700 dark:text-rose-300">{error}</p>}
    </div>
  );
}
