import { useCallback, useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import toast from "react-hot-toast";
import {
  AlarmClock, ArrowDownCircle, ArrowUpCircle, Ban, BookOpen, Boxes, Briefcase, Building2, CalendarCheck, CalendarClock, CalendarPlus, CalendarX, CreditCard,
  GitBranch, GraduationCap, Hourglass, IndianRupee, Loader2, ReceiptText, RefreshCw, RotateCcw, ShieldCheck, Sparkles, Timer, UserCheck, XCircle, History, Gauge,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import SuperAdminBackButton from "../components/SuperAdminBackButton";
import { ErrorPanel, LoadingPanel, StatusPill } from "@shared/components/billing/BillingUi";
import { DialogButton, HeaderButton, ListPage, ListPageHeader, Panel } from "../components/ListPageKit";
import { ROUTES } from "@shared/constants/routeConstants";
import { billingError, platformPaymentsApi, subscriptionsAdminApi } from "@shared/services/subscriptionBillingApi";
import { formatDate, formatDateTime, HISTORY_LABEL, limitText, money, ORDER_STATUS, PAYMENT_STATUS, SUBSCRIPTION_STATUS } from "@shared/utils/billingFormat";

const USAGE = [["students", "Students", "maxStudents", GraduationCap], ["mentors", "Mentors", "maxMentors", UserCheck], ["employees", "Employees", "maxEmployees", Briefcase],
  ["branches", "Branches", "maxBranches", GitBranch], ["courses", "Courses", "maxCourses", BookOpen], ["batches", "Batches", "maxBatches", Boxes]];

const TILE_TONES = {
  blue: "bg-blue-50 text-blue-600 dark:bg-blue-500/15 dark:text-blue-300",
  rose: "bg-rose-50 text-rose-600 dark:bg-rose-500/15 dark:text-rose-300",
  amber: "bg-amber-50 text-amber-600 dark:bg-amber-500/15 dark:text-amber-300",
  green: "bg-emerald-50 text-emerald-600 dark:bg-emerald-500/15 dark:text-emerald-300",
  violet: "bg-violet-50 text-violet-600 dark:bg-violet-500/15 dark:text-violet-300",
  slate: "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300",
};

/** One figure of the current period: coloured icon, small label, value. */
function Tile({ label, Icon, tone = "blue", children }) {
  return (
    <div className="flex items-start gap-3 rounded-2xl border border-slate-200 p-4 dark:border-slate-700">
      <span className={`grid h-10 w-10 shrink-0 place-items-center rounded-xl ${TILE_TONES[tone]}`}><Icon className="h-5 w-5" aria-hidden="true" /></span>
      <div className="min-w-0">
        <p className="text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">{label}</p>
        <div className="mt-1 text-base font-extrabold text-[#0B1F4D] dark:text-white">{children}</div>
      </div>
    </div>
  );
}

const ACTION_TONE = {
  danger: "border-rose-200 bg-white text-rose-600 hover:border-rose-300 hover:bg-rose-50 dark:border-rose-500/40 dark:bg-slate-900",
  normal: "border-slate-300 bg-white text-[#0B1F4D] hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-white",
};

const ACTIONS = {
  renew: { label: "Renew", icon: RefreshCw, needs: "cycle" },
  upgrade: { label: "Upgrade", icon: ArrowUpCircle, needs: "plan+cycle" },
  downgrade: { label: "Change plan at renewal", icon: ArrowDownCircle, needs: "plan" },
  extendTrial: { label: "Extend trial", icon: CalendarPlus, needs: "days" },
  suspend: { label: "Suspend", icon: Ban, needs: "reason", danger: true },
  cancel: { label: "Cancel subscription", icon: XCircle, needs: "reason", danger: true },
  reactivate: { label: "Reactivate", icon: RotateCcw },
};

export default function SubscriptionDetails() {
  const { subscriptionId } = useParams();
  const [state, setState] = useState({ loading: true, error: "", sub: null, details: null, history: [], payments: [] });
  const [action, setAction] = useState(null);

  const load = useCallback(() => Promise.all([subscriptionsAdminApi.get(subscriptionId), subscriptionsAdminApi.history(subscriptionId)])
    .then(async ([res, history]) => {
      const payments = await platformPaymentsApi.list({ organizationId: res.subscription.organizationId, pageSize: 10 }).catch(() => ({ data: [] }));
      setState({ loading: false, error: "", sub: res.subscription, details: res.details, history: history ?? [], payments: payments?.data ?? [] });
    }, (e) => setState((s) => ({ ...s, loading: false, error: e?.response?.status === 404 ? "This subscription doesn't exist." : billingError(e, "The subscription could not be loaded.").message }))),
  [subscriptionId]);

  useEffect(() => {
    // Load when the subscription id changes.
    load();
  }, [load]);

  if (state.loading && !state.sub) return <ListPage><LoadingPanel text="Loading subscription…" /></ListPage>;
  if (state.error && !state.sub) {
    return <ListPage><SuperAdminBackButton fallback={ROUTES.SUPER_ADMIN.SUBSCRIPTIONS} label="Subscriptions" /><Panel><ErrorPanel message={state.error} onRetry={load} /></Panel></ListPage>;
  }

  const { sub, details } = state;
  const tz = details?.timeZone;
  const plan = details?.plan;
  const status = sub.status;
  const available = Object.entries(ACTIONS).filter(([k]) => ({
    renew: ["Active", "GracePeriod", "Expired"].includes(status) && sub.planId,
    upgrade: ["Active", "GracePeriod", "Trial", "Expired", "Cancelled"].includes(status),
    downgrade: ["Active", "GracePeriod"].includes(status),
    extendTrial: sub.billingCycle === "Trial" && ["Trial", "Expired"].includes(status),
    suspend: ["Active", "Trial", "GracePeriod"].includes(status),
    cancel: !["Cancelled"].includes(status),
    reactivate: ["Suspended", "Cancelled"].includes(status),
  }[k]));

  const live = ["Active", "Trial"].includes(status);
  const access = details?.access === "Restricted" ? "Read-only for staff" : details?.access === "Grace" ? "Full (grace period)" : "Full";
  return (
    <ListPage>
      <ListPageHeader title={sub.organizationName} current={`#${sub.subscriptionId}`}
        crumbs={[{ label: "Subscriptions", to: ROUTES.SUPER_ADMIN.SUBSCRIPTIONS }]}
        subtitle={<span className="flex flex-wrap items-center gap-2">
          <StatusPill value={status} map={SUBSCRIPTION_STATUS} />
          {sub.expiringSoon && <span className="inline-flex items-center gap-1 rounded-full bg-amber-50 px-2.5 py-0.5 text-xs font-bold text-amber-700 dark:bg-amber-500/15 dark:text-amber-300"><AlarmClock className="h-3.5 w-3.5" aria-hidden="true" />Expiring soon</span>}
          <span className="rounded-md bg-slate-100 px-1.5 py-0.5 font-mono text-xs text-slate-600 dark:bg-slate-800 dark:text-slate-300">{sub.organizationCode}</span>
          <span className="text-sm text-slate-600 dark:text-slate-300">{sub.planName} ({sub.billingCycle})</span>
          <Link to={ROUTES.SUPER_ADMIN.ORGANIZATION_DETAILS.replace(":organizationId", String(sub.organizationId))} className="inline-flex items-center gap-1 text-sm font-bold text-blue-600 hover:underline dark:text-blue-400"><Building2 className="h-3.5 w-3.5" aria-hidden="true" />Open organization</Link>
        </span>}
        actions={<>
          <HeaderButton onClick={load}><RefreshCw className="h-4 w-4" aria-hidden="true" /> Refresh</HeaderButton>
          {available.map(([k, a]) => {
            const Icon = a.icon;
            return (
              <button key={k} type="button" onClick={() => setAction(k)}
                className={`inline-flex items-center gap-2 rounded-2xl border px-4 py-2.5 text-sm font-bold shadow-sm transition ${ACTION_TONE[a.danger ? "danger" : "normal"]}`}>
                <Icon className="h-4 w-4" aria-hidden="true" />{a.label}
              </button>
            );
          })}
        </>} />

      {details?.subscriptionPolicy === "Legacy" && <p className="flex items-start gap-2 rounded-2xl border border-blue-200 bg-blue-50/70 px-4 py-3 text-sm text-slate-700 dark:border-blue-500/30 dark:bg-blue-500/10 dark:text-slate-300"><ShieldCheck className="mt-0.5 h-4 w-4 shrink-0 text-blue-600" aria-hidden="true" />Legacy policy: full access regardless of subscription until a plan becomes active.</p>}

      <div className="grid gap-5 xl:grid-cols-3">
        <Panel title="Current period" description="Dates and payment for the period this subscription covers now." Icon={CalendarClock} tone="blue" className="xl:col-span-2">
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            <Tile label="Start" Icon={CalendarCheck} tone="blue">{formatDate(sub.startDate, tz)}</Tile>
            <Tile label="Expiry" Icon={CalendarX} tone="rose">{formatDate(sub.expiryDate, tz)}</Tile>
            <Tile label="Days left" Icon={Timer} tone={sub.expiringSoon ? "amber" : "green"}>
              {live ? <span className={sub.expiringSoon ? "text-amber-600 dark:text-amber-400" : ""}>{sub.remainingDays} days</span> : "—"}
            </Tile>
            <Tile label="Amount paid for period" Icon={IndianRupee} tone="green">{money(sub.amount, sub.currency)}</Tile>
            <Tile label="Payment" Icon={CreditCard} tone="violet">{sub.paymentStatus}</Tile>
            <Tile label="Grace period ends" Icon={Hourglass} tone="amber">{sub.graceEndsAt ? formatDate(sub.graceEndsAt, tz) : "—"}</Tile>
            <Tile label="Access" Icon={ShieldCheck} tone={details?.access === "Restricted" ? "rose" : "green"}>{access}</Tile>
            {sub.scheduledPlanName && <Tile label="Scheduled change" Icon={ArrowDownCircle} tone="amber">{sub.scheduledPlanName} on {formatDate(sub.scheduledChangeAt, tz)}</Tile>}
            {sub.cancelReason && <Tile label="Reason" Icon={XCircle} tone="rose"><span className="text-sm font-semibold">{sub.cancelReason}</span></Tile>}
          </div>
        </Panel>
        <Panel title="Usage vs plan limits" description={plan?.name ? `Current usage against the ${plan.name} plan.` : "Current usage against the plan."} Icon={Gauge} tone="violet">
          <ul className="space-y-4 text-sm">
            {USAGE.map(([k, label, limitKey, Icon]) => {
              const used = details?.usage?.[k] ?? 0;
              const limit = plan?.[limitKey];
              const over = limit != null && used > limit;
              const pct = limit ? Math.min(100, Math.round((used / limit) * 100)) : 0;
              return (
                <li key={k}>
                  <div className="flex items-center justify-between gap-3">
                    <span className="flex items-center gap-2 font-semibold text-slate-700 dark:text-slate-200"><Icon className="h-4 w-4 text-slate-400" aria-hidden="true" />{label}</span>
                    <span className={`font-bold tabular-nums ${over ? "text-rose-600" : "text-[#0B1F4D] dark:text-white"}`}>{used} <span className="font-semibold text-slate-400">/ {limitText(limit)}</span></span>
                  </div>
                  {limit != null && <div className="mt-1.5 h-2 rounded-full bg-slate-100 dark:bg-slate-800"><div className={`h-2 rounded-full ${over || pct >= 100 ? "bg-rose-500" : pct >= 80 ? "bg-amber-500" : "bg-blue-600"}`} style={{ width: `${pct}%`, minWidth: used ? 6 : 0 }} /></div>}
                </li>
              );
            })}
          </ul>
          <p className="mt-4 rounded-xl bg-slate-50 px-3 py-2 text-xs text-slate-600 dark:bg-slate-800/40 dark:text-slate-300">Limits are shown for information; per-module enforcement comes in a later phase. Nothing is ever deleted.</p>
        </Panel>
      </div>

      {details?.openOrder && (
        <Panel title="Open checkout" description="Waiting for the organization's payment or your verification." Icon={ReceiptText} tone="orange">
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <Tile label="Order" Icon={ReceiptText} tone="slate"><span className="font-mono text-sm">{details.openOrder.orderNumber}</span></Tile>
            <Tile label="What" Icon={CalendarClock} tone="blue"><span className="text-sm">{details.openOrder.kind} · {details.openOrder.planName} · {details.openOrder.billingCycle}</span></Tile>
            <Tile label="Total" Icon={IndianRupee} tone="green">{money(details.openOrder.totalAmount, details.openOrder.currency)}</Tile>
            <Tile label="Status" Icon={CreditCard} tone="amber"><StatusPill value={details.openOrder.status} map={ORDER_STATUS} /></Tile>
          </div>
        </Panel>
      )}

      <div className="grid gap-5 xl:grid-cols-2">
        <Panel title="Payments" description="Subscription payments this organization submitted." Icon={CreditCard} tone="green"
          action={<Link to={ROUTES.SUPER_ADMIN.PAYMENTS} className="inline-flex items-center gap-1 rounded-full border border-slate-200 px-3 py-1.5 text-sm font-bold text-[#0B1F4D] hover:border-orange-300 hover:text-orange-600 dark:border-slate-700 dark:text-white">All payments</Link>}>
          {!state.payments.length ? (
            <div className="grid place-items-center gap-2 rounded-2xl border-2 border-dashed border-slate-200 py-8 text-center dark:border-slate-700">
              <CreditCard className="h-6 w-6 text-slate-300" aria-hidden="true" />
              <p className="text-sm font-semibold text-slate-600 dark:text-slate-300">No payments submitted yet.</p>
            </div>
          ) : (
            <ul className="divide-y divide-slate-100 text-sm dark:divide-slate-800">
              {state.payments.map((p) => (
                <li key={p.paymentId} className="flex flex-wrap items-center justify-between gap-2 py-3">
                  <div className="flex min-w-0 items-center gap-3">
                    <span className="grid h-9 w-9 shrink-0 place-items-center rounded-full bg-emerald-50 text-emerald-600 dark:bg-emerald-500/15 dark:text-emerald-300"><IndianRupee className="h-4 w-4" aria-hidden="true" /></span>
                    <div className="min-w-0">
                      <Link to={ROUTES.SUPER_ADMIN.PAYMENT_DETAILS.replace(":paymentId", String(p.paymentId))} className="font-bold text-[#0B1F4D] hover:text-orange-600 dark:text-white">{money(p.amount, p.currency)} · {p.planName}</Link>
                      <p className="text-xs text-slate-500">UTR <span className="font-mono">{p.utr}</span> · {formatDateTime(p.submittedAt, tz)}</p>
                    </div>
                  </div>
                  <StatusPill value={p.status} map={PAYMENT_STATUS} />
                </li>
              ))}
            </ul>
          )}
        </Panel>
        <Panel title="Subscription history" description="Every change to this subscription, newest first." Icon={History} tone="violet">
          {!state.history.length ? <p className="py-6 text-center text-sm text-slate-500">No history yet.</p> : (
            <ol className="max-h-[420px] space-y-0 overflow-y-auto pr-1">
              {state.history.map((h, i) => (
                <li key={h.id} className="relative flex gap-3 pb-5 last:pb-0">
                  {i < state.history.length - 1 && <span aria-hidden="true" className="absolute left-[15px] top-8 bottom-0 w-px bg-slate-200 dark:bg-slate-700" />}
                  <span className="relative grid h-8 w-8 shrink-0 place-items-center rounded-full bg-orange-50 text-orange-600 ring-4 ring-white dark:bg-orange-500/15 dark:text-orange-300 dark:ring-slate-900"><History className="h-4 w-4" aria-hidden="true" /></span>
                  <div className="min-w-0 pt-1">
                    <p className="text-sm font-bold text-[#0B1F4D] dark:text-white">{HISTORY_LABEL[h.action] ?? h.action}{h.toPlan && h.toPlan !== h.fromPlan ? ` · ${h.fromPlan ? `${h.fromPlan} → ` : ""}${h.toPlan}` : ""}</p>
                    {(h.periodStart || h.periodEnd) && <p className="mt-0.5 text-xs text-slate-600 dark:text-slate-300">Period {formatDate(h.periodStart, tz)} – {formatDate(h.periodEnd, tz)}</p>}
                    {h.notes && <p className="mt-0.5 text-xs text-slate-600 dark:text-slate-300">{h.notes}</p>}
                    <p className="mt-1 flex flex-wrap items-center gap-1.5 text-xs text-slate-500">
                      <span>{formatDateTime(h.createdAt, tz)}</span>
                      <span className="rounded-full bg-slate-100 px-2 py-0.5 font-semibold text-slate-600 dark:bg-slate-800 dark:text-slate-300">{h.actorType}</span>
                      {h.orderNumber && <span className="font-mono">{h.orderNumber}</span>}
                    </p>
                  </div>
                </li>
              ))}
            </ol>
          )}
        </Panel>
      </div>

      {action && <ActionDialog kind={action} sub={sub} plans={(details?.availablePlans ?? [])} currentPlan={plan} onClose={() => setAction(null)} onDone={() => { setAction(null); load(); }} />}
    </ListPage>
  );
}

function ActionDialog({ kind, sub, plans, currentPlan, onClose, onDone }) {
  const meta = ACTIONS[kind];
  const [cycle, setCycle] = useState(sub.billingCycle === "Annual" ? "Annual" : "Monthly");
  const [planId, setPlanId] = useState("");
  const [reason, setReason] = useState("");
  const [days, setDays] = useState(7);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [warnings, setWarnings] = useState(null);

  const choices = plans.filter((p) => p.planId !== currentPlan?.planId &&
    (kind === "upgrade" ? !currentPlan || p.monthlyPrice > currentPlan.monthlyPrice : kind === "downgrade" ? currentPlan && p.monthlyPrice < currentPlan.monthlyPrice : true));

  const run = async () => {
    setBusy(true);
    setError("");
    try {
      const id = sub.subscriptionId;
      if (kind === "renew") { const o = await subscriptionsAdminApi.renew(id, cycle); toast.success(`Renewal checkout ${o.orderNumber} created for ${money(o.totalAmount, o.currency)}.`); }
      if (kind === "upgrade") { const o = await subscriptionsAdminApi.upgrade(id, Number(planId), cycle); toast.success(`Upgrade checkout ${o.orderNumber} created for ${money(o.totalAmount, o.currency)}.`); }
      if (kind === "downgrade") {
        const r = await subscriptionsAdminApi.downgrade(id, Number(planId));
        if (r.warnings?.length) { setWarnings(r); setBusy(false); return; }
        toast.success(`${r.planName} starts at the next renewal.`);
      }
      if (kind === "extendTrial") { await subscriptionsAdminApi.extendTrial(id, Number(days)); toast.success(`Trial extended by ${days} days`); }
      if (kind === "suspend") { await subscriptionsAdminApi.suspend(id, reason.trim()); toast.success("Subscription suspended"); }
      if (kind === "cancel") { await subscriptionsAdminApi.cancel(id, reason.trim()); toast.success("Subscription cancelled"); }
      if (kind === "reactivate") { await subscriptionsAdminApi.reactivate(id); toast.success("Subscription reactivated"); }
      onDone();
    } catch (e) {
      setError(billingError(e).message);
    } finally {
      setBusy(false);
    }
  };

  const disabled = busy || ((meta.needs || "").includes("plan") && !planId) || (meta.needs === "reason" && reason.trim().length < 5);
  const description = {
    renew: "Creates a renewal checkout at today's price. It takes effect when the organization's payment is verified; renewing early keeps every remaining day.",
    upgrade: "Creates an upgrade checkout. After verification the new plan starts immediately and unused days of the current plan are added (no refunds).",
    downgrade: "The smaller plan starts at the next renewal. Nothing is deleted if current usage is above its limits.",
    extendTrial: "Adds days to the free trial.",
    suspend: "Staff become read-only until reactivated. Data is kept.",
    cancel: "Ends the subscription now. Staff become read-only; data is kept; the organization can buy again.",
    reactivate: "Restores the subscription for what's left of its paid period (it isn't extended).",
  }[kind];

  return (
    <Modal open onClose={() => !busy && onClose()} title={`${meta.label} · ${sub.organizationName}`} description={description}
      footer={warnings ? (
        <div className="flex justify-end"><DialogButton variant="primary" onClick={onDone}>OK</DialogButton></div>
      ) : (
        <div className="flex justify-end gap-2">
          <DialogButton onClick={onClose} disabled={busy}>Cancel</DialogButton>
          <DialogButton variant={meta.danger ? "danger" : "primary"} onClick={run} disabled={disabled}>{busy && <Loader2 className="h-4 w-4 animate-spin" />}{meta.label}</DialogButton>
        </div>
      )}>
      {warnings ? (
        <div className="space-y-2 text-sm">
          <p className="font-semibold">{warnings.planName} starts on {formatDate(warnings.effectiveAt)}.</p>
          <ul className="list-disc space-y-1 pl-5 text-amber-700 dark:text-amber-300">{warnings.warnings.map((w) => <li key={w}>{w}</li>)}</ul>
        </div>
      ) : (
        <div className="space-y-3">
          {(meta.needs || "").includes("plan") && (
            <label className="block text-sm"><span className="mb-1.5 block text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">New plan</span>
              <select value={planId} onChange={(e) => setPlanId(e.target.value)} className="h-11 w-full rounded-xl border border-slate-300 bg-white px-3 text-sm outline-none focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950">
                <option value="">{choices.length ? "Choose plan" : "No suitable plans"}</option>
                {choices.map((p) => <option key={p.planId} value={p.planId}>{p.name} · {money(p.monthlyPrice)}/month</option>)}
              </select>
            </label>
          )}
          {(meta.needs || "").includes("cycle") && (
            <div className="flex gap-2">{["Monthly", "Annual"].map((c) => (
              <label key={c} className={`flex cursor-pointer items-center gap-2 rounded-xl border px-3 py-2 text-sm ${cycle === c ? "border-orange-500 bg-orange-50 font-bold text-[#0B1F4D] dark:bg-orange-500/10 dark:text-white" : "border-slate-300 dark:border-slate-700"}`}>
                <input type="radio" className="accent-orange-500" checked={cycle === c} onChange={() => setCycle(c)} />{c}
              </label>
            ))}</div>
          )}
          {meta.needs === "days" && (
            <label className="block text-sm"><span className="mb-1.5 block text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">Days to add (1–90)</span>
              <input type="number" min={1} max={90} value={days} onChange={(e) => setDays(e.target.value)} className="h-11 w-32 rounded-xl border border-slate-300 bg-white px-3 text-sm outline-none focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950" />
            </label>
          )}
          {meta.needs === "reason" && (
            <label className="block text-sm"><span className="mb-1.5 block text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">Reason <span className="text-rose-500">*</span></span>
              <textarea rows={3} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm outline-none focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950" />
              <span className="mt-1 block text-xs text-slate-500">Emailed to the organization's owner.</span>
            </label>
          )}
          {kind === "extendTrial" && <p className="flex items-center gap-2 text-xs text-slate-500"><Sparkles className="h-4 w-4" />Current trial ends {formatDate(sub.expiryDate)}.</p>}
          {error && <p role="alert" className="text-sm font-medium text-rose-600">{error}</p>}
        </div>
      )}
    </Modal>
  );
}
