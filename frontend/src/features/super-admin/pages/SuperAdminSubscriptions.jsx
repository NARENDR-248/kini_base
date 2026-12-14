import { useCallback, useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import toast from "react-hot-toast";
import {
  AlarmClock, BadgeIndianRupee, Ban, Building2, CalendarCheck, CalendarClock, CalendarX, CheckCircle2, CreditCard, Eye, Hash, Hourglass, Layers,
  ListChecks, Loader2, Plus, RefreshCw, Repeat, RotateCcw, Search, Sparkles, Timer, Wallet, XCircle,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import KPI from "@/components/common/KPI";
import { EmptyPanel, ErrorPanel, LoadingPanel, StatusPill } from "@shared/components/billing/BillingUi";
import { ColumnHeader, FieldLabel, HeaderButton, ListPage, ListPageHeader, ListPager, ListTable, ListTabs } from "../components/ListPageKit";
import { ROUTES } from "@shared/constants/routeConstants";
import { billingError, plansApi, subscriptionsAdminApi } from "@shared/services/subscriptionBillingApi";
import { superAdminOrganizationsApi } from "@shared/services/organizationLifecycleApi";
import { formatDate, money, SUBSCRIPTION_STATUS } from "@shared/utils/billingFormat";

const PAGE_SIZE = 20;
const control = "h-11 rounded-xl border border-slate-300 bg-white px-3 text-[15px] text-slate-800 outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100";
const EMPTY = { status: "", planId: "", expiringSoon: false, search: "" };
// The "expiring" tab is the expiring-soon filter; the others are statuses.
const EXPIRING = "expiring";

/** Subscriptions of every organization. Organization status and subscription status are separate. */
export default function SuperAdminSubscriptions() {
  const navigate = useNavigate();
  const [query, setQuery] = useState("");
  const [filters, setFilters] = useState(EMPTY);
  const [page, setPage] = useState(1);
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [plans, setPlans] = useState([]);
  const [assigning, setAssigning] = useState(false);

  useEffect(() => {
    const t = window.setTimeout(() => { setFilters((f) => ({ ...f, search: query.trim() })); setPage(1); }, 350);
    return () => window.clearTimeout(t);
  }, [query]);

  const load = useCallback(async () => {
    await subscriptionsAdminApi.list({ ...filters, expiringSoon: filters.expiringSoon || undefined, page, pageSize: PAGE_SIZE })
      .then((data) => setState({ loading: false, error: "", data }),
        (e) => setState((s) => ({ ...s, loading: false, error: billingError(e, "Subscriptions could not be loaded.").message })));
  }, [filters, page]);

  useEffect(() => {
    // Load on filter or page change.
    load();
  }, [load]);

  useEffect(() => {
    plansApi.list(true).then((d) => setPlans(d?.data ?? []), () => setPlans([]));
  }, []);

  const set = (k, v) => { setFilters((f) => ({ ...f, [k]: v })); setPage(1); };
  const s = state.data?.summary ?? {};
  const rows = state.data?.data ?? [];
  const filtered = Boolean(filters.status || filters.planId || filters.expiringSoon || filters.search);
  const tab = filters.expiringSoon ? EXPIRING : filters.status;
  const showTab = (v) => { setFilters((f) => ({ ...f, status: v === EXPIRING ? "" : v, expiringSoon: v === EXPIRING })); setPage(1); };
  const tabs = [
    { value: "", label: "All", count: s.Total },
    { value: "Active", label: "Active", count: s.Active },
    { value: "Trial", label: "Trial", count: s.Trial },
    { value: EXPIRING, label: "Expiring soon", count: s.ExpiringSoon, highlight: true },
    { value: "GracePeriod", label: "Grace period", count: s.GracePeriod, highlight: true },
    { value: "Expired", label: "Expired", count: s.Expired },
  ];

  return (
    <ListPage>
      <ListPageHeader title="Subscriptions" subtitle="Kini EduHub plans of each organization: renewals, trials, expiry and payments."
        actions={<>
          <HeaderButton onClick={load} disabled={state.loading}><RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh</HeaderButton>
          <HeaderButton primary onClick={() => setAssigning(true)}><Plus className="h-4 w-4" aria-hidden="true" /> Assign subscription</HeaderButton>
        </>} />

      <div className="grid grid-cols-2 gap-3 md:grid-cols-4 xl:grid-cols-7">
        <KPI label="Total" value={s.Total ?? 0} icon={CreditCard} accent="blue" onClick={() => set("status", "")} />
        <KPI label="Active" value={s.Active ?? 0} icon={CheckCircle2} accent="green" onClick={() => set("status", "Active")} />
        <KPI label="Trial" value={s.Trial ?? 0} icon={Sparkles} accent="purple" onClick={() => set("status", "Trial")} />
        <KPI label="Expiring soon" value={s.ExpiringSoon ?? 0} icon={AlarmClock} accent="orange" onClick={() => showTab(EXPIRING)} />
        <KPI label="Grace period" value={s.GracePeriod ?? 0} icon={Hourglass} accent="orange" onClick={() => set("status", "GracePeriod")} />
        <KPI label="Expired" value={s.Expired ?? 0} icon={XCircle} accent="red" onClick={() => set("status", "Expired")} />
        <KPI label="Pending payments" value={s.PendingPayments ?? 0} icon={CalendarClock} accent="teal" onClick={() => navigate(ROUTES.SUPER_ADMIN.PAYMENTS)} />
      </div>

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <ListTabs label="Subscription status" tabs={tabs} value={tab} onChange={showTab} className="border-b border-slate-100 px-4 pt-3 dark:border-slate-800" />
        <div className="grid grid-cols-2 gap-x-3 gap-y-4 border-b border-slate-100 p-4 lg:grid-cols-[minmax(0,2fr)_minmax(0,1fr)_minmax(0,1fr)_auto] lg:items-end dark:border-slate-800">
          <label className="col-span-2 block lg:col-span-1">
            <FieldLabel>Search</FieldLabel>
            <span className="relative block">
              <Search className="pointer-events-none absolute left-3.5 top-[calc(50%+3px)] h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
              <input value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Organization, code or plan" aria-label="Search subscriptions" className={`${control} mt-1.5 w-full pl-10`} />
            </span>
          </label>
          <label className="block"><FieldLabel>Status</FieldLabel>
            <select value={filters.status} onChange={(e) => set("status", e.target.value)} className={`${control} mt-1.5 w-full`}>
              <option value="">All statuses</option>
              {Object.entries(SUBSCRIPTION_STATUS).map(([v, m]) => <option key={v} value={v}>{m.label}</option>)}
            </select>
          </label>
          <label className="block"><FieldLabel>Plan</FieldLabel>
            <select value={filters.planId} onChange={(e) => set("planId", e.target.value)} className={`${control} mt-1.5 w-full`}>
              <option value="">All plans</option>
              {plans.map((p) => <option key={p.planId} value={p.planId}>{p.name}</option>)}
            </select>
          </label>
          <button type="button" disabled={!filtered} onClick={() => { setQuery(""); setFilters(EMPTY); setPage(1); }}
            className="col-span-2 inline-flex h-11 items-center justify-center gap-2 rounded-xl border border-slate-300 bg-white px-4 text-sm font-bold text-[#0B1F4D] hover:border-slate-400 disabled:opacity-40 lg:col-span-1 dark:border-slate-700 dark:bg-slate-900 dark:text-white">
            <RotateCcw className="h-4 w-4" aria-hidden="true" /> Clear
          </button>
        </div>

        {state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading && !state.data ? <LoadingPanel text="Loading subscriptions…" /> : !rows.length ? (
          <EmptyPanel title={filtered ? "No subscriptions match these filters" : "No subscriptions yet"}
            text="Organizations get a subscription when they buy a plan, start a trial, or you assign one." />
        ) : (
          <div className={state.loading ? "opacity-60" : ""} aria-busy={state.loading}>
            <ListTable minWidth={1380} head={<>
              <ColumnHeader label="ID" Icon={Hash} tone="text-slate-600 dark:text-slate-300" />
              <ColumnHeader label="Organization" Icon={Building2} tone="text-[#0B1F4D] dark:text-white" />
              <ColumnHeader label="Plan" Icon={Layers} tone="text-violet-700 dark:text-violet-300" />
              <ColumnHeader label="Cycle" Icon={Repeat} tone="text-blue-700 dark:text-blue-300" />
              <ColumnHeader label="Amount" Icon={BadgeIndianRupee} tone="text-emerald-700 dark:text-emerald-300" align="right" />
              <ColumnHeader label="Start" Icon={CalendarCheck} tone="text-sky-700 dark:text-sky-300" />
              <ColumnHeader label="Expiry" Icon={CalendarX} tone="text-rose-700 dark:text-rose-300" />
              <ColumnHeader label="Days left" Icon={Timer} tone="text-amber-700 dark:text-amber-300" align="right" />
              <ColumnHeader label="Payment" Icon={Wallet} tone="text-teal-700 dark:text-teal-300" />
              <ColumnHeader label="Status" Icon={ListChecks} tone="text-slate-700 dark:text-slate-200" />
              <ColumnHeader label="Actions" align="right" />
            </>}>
              {rows.map((r) => {
                const url = ROUTES.SUPER_ADMIN.SUBSCRIPTION_DETAILS.replace(":subscriptionId", String(r.subscriptionId));
                const live = ["Active", "Trial"].includes(r.status);
                return (
                  <tr key={r.subscriptionId} className="align-top hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                    <td className="px-5 py-4 font-mono text-sm text-slate-500">#{r.subscriptionId}</td>
                    <td className="px-5 py-4">
                      <button type="button" onClick={() => navigate(url)} className="text-left font-bold text-[#0B1F4D] hover:text-orange-600 dark:text-white">{r.organizationName}</button>
                      <p className="mt-0.5 font-mono text-xs text-slate-500">{r.organizationCode}
                        {r.organizationStatus !== "Active" && <span className="ml-1.5 rounded-full bg-amber-50 px-1.5 py-0.5 font-sans text-[11px] font-bold text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">Org {r.organizationStatus.replace(/([a-z])([A-Z])/g, "$1 $2").toLowerCase()}</span>}
                      </p>
                    </td>
                    <td className="px-5 py-4">
                      <p className="font-semibold text-slate-800 dark:text-slate-100">{r.planName || "—"}</p>
                      {r.scheduledPlanName && <p className="mt-0.5 text-xs font-semibold text-amber-600 dark:text-amber-400">→ {r.scheduledPlanName} at renewal</p>}
                    </td>
                    <td className="px-5 py-4 text-slate-700 dark:text-slate-300">{r.billingCycle}</td>
                    <td className="px-5 py-4 text-right font-bold tabular-nums text-[#0B1F4D] dark:text-white">{money(r.amount, r.currency)}</td>
                    <td className="whitespace-nowrap px-5 py-4 text-slate-700 dark:text-slate-300">{formatDate(r.startDate)}</td>
                    <td className="whitespace-nowrap px-5 py-4 text-slate-700 dark:text-slate-300">{formatDate(r.expiryDate)}</td>
                    <td className="px-5 py-4 text-right">
                      {live ? <span className={`inline-block min-w-10 rounded-full px-2.5 py-1 text-center text-sm font-bold tabular-nums ${r.expiringSoon ? "bg-amber-50 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300" : "bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-200"}`}>{r.remainingDays}</span> : <span className="text-slate-400">—</span>}
                    </td>
                    <td className="px-5 py-4 text-slate-700 dark:text-slate-300">{r.paymentStatus}</td>
                    <td className="px-5 py-4">
                      <StatusPill value={r.status} map={SUBSCRIPTION_STATUS} />
                      {r.expiringSoon && <p className="mt-1.5 flex items-center gap-1 text-xs font-bold text-amber-600 dark:text-amber-400"><AlarmClock className="h-3.5 w-3.5" aria-hidden="true" /> Expiring soon</p>}
                    </td>
                    <td className="px-5 py-4">
                      <div className="flex justify-end">
                        <button type="button" title="View" aria-label={`View ${r.organizationName} subscription`} onClick={() => navigate(url)}
                          className="grid h-9 w-9 place-items-center rounded-full border border-slate-200 bg-white text-slate-600 transition hover:border-slate-400 hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-300 dark:hover:bg-slate-800"><Eye className="h-4 w-4" /></button>
                      </div>
                    </td>
                  </tr>
                );
              })}
            </ListTable>
          </div>
        )}
        <ListPager page={page} pageSize={PAGE_SIZE} total={state.data?.totalRecords ?? 0} onPage={setPage} loading={state.loading} noun="subscriptions" />
      </section>

      {assigning && <AssignDialog plans={plans.filter((p) => p.status === "Active")} onClose={() => setAssigning(false)} onDone={() => { setAssigning(false); load(); }} />}
    </ListPage>
  );
}

function AssignDialog({ plans, onClose, onDone }) {
  const [orgs, setOrgs] = useState({ loading: true, rows: [] });
  const [form, setForm] = useState({ organizationId: "", planId: "", billingCycle: "Monthly" });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    Promise.all([
      superAdminOrganizationsApi.list({ status: "Active", pageSize: 100, sortBy: "name", sortDir: "asc" }),
      superAdminOrganizationsApi.list({ status: "PendingApproval", pageSize: 100, sortBy: "name", sortDir: "asc" }),
    ]).then(([a, p]) => setOrgs({ loading: false, rows: [...(a?.data ?? []), ...(p?.data ?? [])] }), () => setOrgs({ loading: false, rows: [] }));
  }, []);

  const plan = plans.find((p) => String(p.planId) === String(form.planId));
  const submit = async () => {
    if (!form.organizationId || !form.planId) { setError("Choose an organization and a plan."); return; }
    setBusy(true);
    setError("");
    try {
      const order = await subscriptionsAdminApi.assign(Number(form.organizationId), Number(form.planId), form.billingCycle);
      toast.success(form.billingCycle === "Trial"
        ? (order.status === "Completed" ? "Trial started" : "Trial will start when the organization is approved")
        : `Checkout ${order.orderNumber} created. The organization pays it from My Subscription.`);
      onDone();
    } catch (e) {
      setError(billingError(e, "The subscription could not be assigned.").message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal open onClose={() => !busy && onClose()} title="Assign subscription"
      description="A paid plan creates a checkout the organization pays from My Subscription; it activates after you verify the payment. A trial starts right away for an active organization."
      footer={
        <div className="flex justify-end gap-2">
          <button type="button" onClick={onClose} disabled={busy} className="rounded-2xl border border-slate-300 bg-white px-4 py-2.5 text-sm font-bold text-[#0B1F4D] hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-white">Cancel</button>
          <button type="button" onClick={submit} disabled={busy} className="inline-flex items-center gap-2 rounded-2xl bg-orange-500 px-4 py-2.5 text-sm font-bold text-white hover:bg-orange-600 disabled:opacity-60">{busy ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <CreditCard className="h-4 w-4" aria-hidden="true" />}Assign</button>
        </div>
      }>
      <div className="space-y-3">
        <label className="block text-sm"><span className="mb-1.5 block text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">Organization</span>
          <select value={form.organizationId} onChange={(e) => setForm({ ...form, organizationId: e.target.value })} className={`${control} w-full`} disabled={orgs.loading}>
            <option value="">{orgs.loading ? "Loading…" : "Choose organization"}</option>
            {orgs.rows.map((o) => <option key={o.organizationId} value={o.organizationId}>{o.organizationName} ({o.organizationCode}){o.status !== "Active" ? " · pending approval" : ""}</option>)}
          </select>
        </label>
        <label className="block text-sm"><span className="mb-1.5 block text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">Plan</span>
          <select value={form.planId} onChange={(e) => setForm({ ...form, planId: e.target.value })} className={`${control} w-full`}>
            <option value="">Choose plan</option>
            {plans.map((p) => <option key={p.planId} value={p.planId}>{p.name} · {money(p.monthlyPrice)}/month</option>)}
          </select>
        </label>
        <fieldset>
          <legend className="mb-1.5 text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">Billing</legend>
          <div className="flex flex-wrap gap-2">
            {["Monthly", "Annual", ...(plan?.trialDays > 0 ? ["Trial"] : [])].map((c) => (
              <label key={c} className={`flex cursor-pointer items-center gap-2 rounded-xl border px-3.5 py-2.5 text-sm ${form.billingCycle === c ? "border-orange-500 bg-orange-50 font-bold text-[#0B1F4D] dark:bg-orange-500/10 dark:text-white" : "border-slate-300 dark:border-slate-700"}`}>
                <input type="radio" name="cycle" checked={form.billingCycle === c} onChange={() => setForm({ ...form, billingCycle: c })} />
                {c === "Trial" ? `Free trial (${plan?.trialDays} days)` : c}
              </label>
            ))}
          </div>
        </fieldset>
        {form.organizationId && orgs.rows.find((o) => String(o.organizationId) === form.organizationId)?.subscriptionPolicy === "Legacy" && (
          <p className="flex items-start gap-2 rounded-lg bg-amber-50 p-3 text-xs text-amber-800 dark:bg-amber-500/10 dark:text-amber-200">
            <Ban className="mt-0.5 h-4 w-4 shrink-0" /> This organization is on the legacy (pre-subscription) policy. Once a plan becomes active it follows subscription rules, including read-only access after expiry.
          </p>
        )}
        {error && <p role="alert" className="text-sm font-medium text-rose-600">{error}</p>}
      </div>
    </Modal>
  );
}
