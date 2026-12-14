import { useCallback, useEffect, useMemo, useState } from "react";
import { Link } from "react-router-dom";
import { Area, AreaChart, Bar, BarChart, CartesianGrid, Cell, LabelList, Pie, PieChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import {
  ArrowRight, ArrowUp, BadgeIndianRupee, BarChart3, CalendarClock, CalendarDays, Clock3, Download, Eye, Hash, Layers, LineChart as LineIcon,
  PieChart as PieIcon, ReceiptText, RefreshCw, Repeat, Search, Sparkles, Table2, Trophy, UserPlus, Wallet, XCircle,
} from "lucide-react";
import KPI from "@/components/common/KPI";
import { EmptyPanel, ErrorPanel, LoadingPanel, StatusPill } from "@shared/components/billing/BillingUi";
import { ColumnHeader, HeaderButton, ListPage, ListPageHeader, ListTable, Panel } from "../components/ListPageKit";
import { ROUTES } from "@shared/constants/routeConstants";
import { billingError, revenueApi } from "@shared/services/subscriptionBillingApi";
import { formatDate, money, ORDER_STATUS, PAYMENT_STATUS, SUBSCRIPTION_STATUS } from "@shared/utils/billingFormat";

// Chart colours, checked on light and dark surfaces: bars = collections, teal = new, violet = renewals.
const PALETTE = {
  light: { bar: "#2F5BD3", teal: "#0E8A8A", violet: "#8B5CF6", muted: "#CBD5E1", grid: "#E2E8F0", text: "#64748B", surface: "#FFFFFF" },
  dark: { bar: "#5B8CF5", teal: "#2DD4BF", violet: "#A78BFA", muted: "#475569", grid: "#1E293B", text: "#94A3B8", surface: "#0F172A" },
};
const PERIODS = [3, 6, 12, 24]; // months; the API accepts 1–36

const useDark = () => {
  const [dark, setDark] = useState(() => document.documentElement.classList.contains("dark"));
  useEffect(() => {
    const observer = new MutationObserver(() => setDark(document.documentElement.classList.contains("dark")));
    observer.observe(document.documentElement, { attributes: true, attributeFilter: ["class"] });
    return () => observer.disconnect();
  }, []);
  return dark;
};

const monthLabel = (key, withYear) => {
  const [y, m] = key.split("-").map(Number);
  return new Date(Date.UTC(y, m - 1, 1)).toLocaleDateString("en-IN", { month: "short", ...(withYear && { year: "2-digit" }), timeZone: "UTC" });
};
const compact = (v) => (v >= 100000 ? `₹${(v / 100000).toFixed(v % 100000 ? 1 : 0)}L` : v >= 1000 ? `₹${(v / 1000).toFixed(v % 1000 ? 1 : 0)}k` : `₹${v}`);
const daysUntil = (date) => Math.ceil((new Date(date).getTime() - Date.now()) / 86400000);
const plural = (n, word) => `${n} ${word}${n === 1 ? "" : "s"}`;

function ChartTooltip({ active, payload, label }) {
  if (!active || !payload?.length) return null;
  return (
    <div className="rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs shadow-lg dark:border-slate-700 dark:bg-slate-900">
      <p className="mb-1 font-bold text-slate-900 dark:text-white">{label ?? payload[0].name}</p>
      {payload.map((p) => (
        <p key={p.dataKey ?? p.name} className="flex items-center gap-2 text-slate-600 dark:text-slate-300">
          <span className="h-2 w-2 rounded-sm" style={{ background: p.color ?? p.payload?.fill }} />{p.name}: <span className="font-semibold text-slate-900 dark:text-white">{p.dataKey === "newSubscriptions" ? p.value : money(p.value)}</span>
        </p>
      ))}
    </div>
  );
}

/** "All payments ->" style link used in panel headers. */
function PanelLink({ to, children }) {
  return <Link to={to} className="inline-flex items-center gap-1 rounded-full border border-slate-200 px-3 py-1.5 text-sm font-bold text-[#0B1F4D] hover:border-orange-300 hover:text-orange-600 dark:border-slate-700 dark:text-white">{children}<ArrowRight className="h-3.5 w-3.5" aria-hidden="true" /></Link>;
}

/** "View all … ->" link at the foot of a side panel. */
function FooterLink({ to, children }) {
  return <Link to={to} className="mt-auto inline-flex items-center gap-1.5 pt-3 text-sm font-bold text-[#0B6E8A] hover:text-orange-600 dark:text-sky-300">{children}<ArrowRight className="h-4 w-4" aria-hidden="true" /></Link>;
}

const Quiet = ({ children }) => <p className="py-6 text-center text-sm text-slate-500">{children}</p>;

/** One figure in the secondary stats strip. */
function Stat({ Icon, tone, label, value, title }) {
  return (
    <div className="flex min-w-0 items-center gap-3 px-4 py-3" title={title}>
      <Icon className={`h-5 w-5 shrink-0 ${tone}`} aria-hidden="true" />
      <div className="min-w-0">
        <p className="truncate text-[13px] font-medium text-slate-600 dark:text-slate-400">{label}</p>
        <p className="truncate text-xl font-extrabold tabular-nums text-[#0B1F4D] dark:text-white">{value}</p>
      </div>
    </div>
  );
}

const field = "h-10 w-full rounded-xl border border-slate-200 bg-white text-sm outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950";

/** Platform revenue: verified Kini EduHub subscription payments only (cash collected). */
export default function SuperAdminRevenue() {
  const [months, setMonths] = useState(12);
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [paymentQuery, setPaymentQuery] = useState("");
  const [paymentStatus, setPaymentStatus] = useState("");
  const dark = useDark();
  const c = dark ? PALETTE.dark : PALETTE.light;

  const load = useCallback(async () => {
    await revenueApi.get(months).then((data) => setState({ loading: false, error: "", data }),
      (e) => setState((s) => ({ ...s, loading: false, error: billingError(e, "Revenue could not be loaded.").message })));
  }, [months]);

  useEffect(() => {
    // Load on open and whenever the period changes.
    load();
  }, [load]);

  const busy = () => setState((s) => ({ ...s, loading: true }));
  const refresh = () => { busy(); load(); };
  const changePeriod = (value) => { busy(); setMonths(value); };

  const d = state.data;
  const withYear = months > 12;
  const monthly = useMemo(() => (d?.monthly ?? []).map((p) => ({ ...p, label: monthLabel(p.month, withYear) })), [d, withYear]);
  const hasCollections = (d?.totalVerified ?? 0) > 0;
  const axis = { stroke: c.text, fontSize: 11, tickLine: false, axisLine: false };
  const periodLabel = `Last ${months} months`;

  const verifiedCount = d?.paymentStatus?.find((s) => s.name === "Verified")?.payments ?? monthly.reduce((sum, m) => sum + m.payments, 0);
  const breakdown = d ? [
    { name: "New subscriptions", value: d.newSubscriptionCollections, fill: c.teal },
    { name: "Renewals", value: d.renewalCollections, fill: c.violet },
    { name: "Upgrades", value: d.upgradeCollections, fill: c.muted },
  ] : [];
  const breakdownTotal = breakdown.reduce((sum, b) => sum + b.value, 0);
  const planMax = Math.max(1, ...(d?.byPlan ?? []).map((p) => p.total));

  const paymentStatuses = [...new Set((d?.recentPayments ?? []).map((p) => p.status))];
  const recentPayments = (d?.recentPayments ?? []).filter((p) =>
    (!paymentStatus || p.status === paymentStatus) && (!paymentQuery || p.organizationName?.toLowerCase().includes(paymentQuery.trim().toLowerCase())));

  const exportCsv = () => {
    const header = ["Month", "Collections", "New & upgrades", "Renewals", "Payments", "New subscriptions"];
    const lines = [header, ...monthly.map((m) => [m.month, m.total, m.new, m.renewal, m.payments, m.newSubscriptions])].map((r) => r.join(","));
    const url = URL.createObjectURL(new Blob([lines.join("\n")], { type: "text/csv;charset=utf-8" }));
    const a = Object.assign(document.createElement("a"), { href: url, download: `platform-revenue-last-${months}-months.csv` });
    a.click();
    URL.revokeObjectURL(url);
  };

  return (
    <ListPage>
      <ListPageHeader title="Platform Revenue" subtitle="Monitor subscription revenue and payment performance across all organizations."
        actions={<>
          <label className="relative inline-flex items-center">
            <span className="sr-only">Period</span>
            <CalendarDays className="pointer-events-none absolute left-3 h-4 w-4 text-slate-500" aria-hidden="true" />
            <select value={months} onChange={(e) => changePeriod(Number(e.target.value))}
              className="h-full appearance-none rounded-2xl border border-slate-300 bg-white py-2.5 pl-9 pr-9 text-sm font-bold text-[#0B1F4D] shadow-sm outline-none focus:border-blue-500 dark:border-slate-700 dark:bg-slate-900 dark:text-white">
              {PERIODS.map((p) => <option key={p} value={p}>Last {p} months</option>)}
            </select>
            <svg className="pointer-events-none absolute right-3 h-4 w-4 text-slate-500" viewBox="0 0 20 20" fill="currentColor" aria-hidden="true"><path d="M5.3 7.3a1 1 0 0 1 1.4 0L10 10.6l3.3-3.3a1 1 0 1 1 1.4 1.4l-4 4a1 1 0 0 1-1.4 0l-4-4a1 1 0 0 1 0-1.4Z" /></svg>
          </label>
          <HeaderButton onClick={refresh} disabled={state.loading}><RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh</HeaderButton>
          <Link to="/super-admin/reports?section=revenue" className="inline-flex items-center gap-2 rounded-2xl border border-slate-300 bg-white px-4 py-2.5 text-sm font-bold text-[#0B1F4D] shadow-sm transition hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-white"><BarChart3 className="h-4 w-4 text-blue-600" aria-hidden="true" /> Revenue Report</Link>
          <HeaderButton primary onClick={exportCsv} disabled={!monthly.length}><Download className="h-4 w-4" aria-hidden="true" /> Export</HeaderButton>
        </>} />

      {state.error && !d ? <Panel><ErrorPanel message={state.error} onRetry={load} /></Panel> : state.loading && !d ? <LoadingPanel text="Loading revenue…" /> : (
        <>
          {/* Headline figures */}
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <KPI label="Total verified collections" value={money(d.totalVerified)} description={`Verified payments: ${verifiedCount}`} icon={Wallet} accent="teal" />
            <KPI label="This month collections" value={money(d.verifiedThisMonth)} description={new Date().toLocaleDateString("en-IN", { month: "long", year: "numeric" })} icon={CalendarDays} accent="blue" />
            <KPI label="Estimated MRR" value={money(d.estimatedMonthlyRecurring)} description="Recurring revenue (estimate, not cash)" icon={Repeat} accent="purple" />
            <KPI label="Pending verification" value={money(d.pendingAmount)} description={`${plural(d.pendingPayments, "pending payment")}`} icon={Clock3} accent="orange" to={ROUTES.SUPER_ADMIN.PAYMENTS} />
          </div>

          {/* Secondary figures in one strip */}
          <section aria-label="More revenue figures" className="grid grid-cols-2 divide-slate-100 rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:divide-slate-800 dark:border-slate-800 dark:bg-slate-900 md:grid-cols-4 xl:grid-cols-7 xl:divide-x">
            <Stat Icon={CalendarDays} tone="text-teal-600" label="This year collections" value={money(d.verifiedThisYear)} />
            <Stat Icon={UserPlus} tone="text-blue-600" label="New subscriptions" value={money(d.newSubscriptionCollections)} />
            <Stat Icon={Repeat} tone="text-teal-600" label="Renewal collections" value={money(d.renewalCollections)} />
            <Stat Icon={ArrowUp} tone="text-blue-600" label="Upgrade collections" value={money(d.upgradeCollections)} />
            <Stat Icon={Layers} tone="text-teal-600" label="Net collections" value={money(d.netCollections ?? d.totalVerified)} title="Verified collections minus refunds (refunds aren't supported)" />
            <Stat Icon={BarChart3} tone="text-teal-600" label="Estimated ARR" value={money(d.estimatedAnnualRecurring ?? d.estimatedMonthlyRecurring * 12)} title="Estimate (MRR × 12), not cash" />
            <Stat Icon={XCircle} tone="text-rose-600" label="Rejected payments" value={money(d.rejectedAmount)} title={`${d.rejectedPayments} rejected · refunds not supported`} />
          </section>

          {!hasCollections ? (
            <Panel><EmptyPanel title="No verified collections yet" text="Charts appear once the first subscription payment is verified." action={<Link to={ROUTES.SUPER_ADMIN.PAYMENTS} className="text-sm font-semibold text-blue-600 hover:underline">Go to payments</Link>} /></Panel>
          ) : (
            <>
              {/* Charts */}
              <div className="grid gap-4 lg:grid-cols-2 xl:grid-cols-3">
                <Panel title="Monthly collections" description={`Verified payments per month, ${periodLabel.toLowerCase()}`} Icon={BarChart3} tone="blue">
                  <div className="h-56">
                    <ResponsiveContainer width="100%" height="100%">
                      <BarChart data={monthly} margin={{ top: 18, right: 4, left: -8, bottom: 0 }}>
                        <CartesianGrid vertical={false} stroke={c.grid} />
                        <XAxis dataKey="label" {...axis} interval={0} />
                        <YAxis {...axis} tickFormatter={compact} width={44} />
                        <Tooltip content={<ChartTooltip />} cursor={{ fill: c.grid, opacity: 0.4 }} />
                        <Bar dataKey="total" name="Collections" fill={c.bar} radius={[4, 4, 0, 0]} maxBarSize={28}>
                          <LabelList dataKey="total" position="top" fontSize={11} fill={c.text} formatter={(v) => (v > 0 ? money(v) : "")} />
                        </Bar>
                      </BarChart>
                    </ResponsiveContainer>
                  </div>
                </Panel>

                <Panel title="Revenue breakdown" description="By subscription type (verified collections)" Icon={PieIcon} tone="green">
                  <div className="flex flex-col items-center gap-5 sm:flex-row">
                    <div className="relative h-[9.5rem] w-[9.5rem] shrink-0">
                      <ResponsiveContainer width="100%" height="100%">
                        <PieChart>
                          <Pie data={breakdown} dataKey="value" nameKey="name" innerRadius="70%" outerRadius="100%" startAngle={90} endAngle={-270} stroke={c.surface} strokeWidth={2}>
                            {breakdown.map((b) => <Cell key={b.name} fill={b.fill} />)}
                          </Pie>
                          <Tooltip content={<ChartTooltip />} />
                        </PieChart>
                      </ResponsiveContainer>
                      <div className="pointer-events-none absolute inset-0 grid place-content-center text-center">
                        <p className="text-lg font-extrabold leading-tight tabular-nums text-[#0B1F4D] dark:text-white">{money(breakdownTotal)}</p>
                        <p className="whitespace-nowrap text-[11px] text-slate-600 dark:text-slate-400">Total collected</p>
                      </div>
                    </div>
                    <ul className="w-full min-w-0 space-y-3 text-[13px]">
                      {breakdown.map((b) => (
                        <li key={b.name} className="grid grid-cols-[auto_1fr_auto_auto] items-center gap-x-3">
                          <span className="h-3 w-3 rounded-sm" style={{ background: b.fill }} aria-hidden="true" />
                          <span className="truncate text-slate-700 dark:text-slate-300">{b.name}</span>
                          <span className="font-bold tabular-nums text-[#0B1F4D] dark:text-white">{breakdownTotal ? Math.round((b.value / breakdownTotal) * 100) : 0}%</span>
                          <span className="text-right tabular-nums text-slate-600 dark:text-slate-400">{money(b.value)}</span>
                        </li>
                      ))}
                    </ul>
                  </div>
                </Panel>

                <Panel title="Subscription growth" description="Organizations starting their first plan or trial each month" Icon={LineIcon} tone="violet" className="lg:col-span-2 xl:col-span-1">
                  <div className="h-56">
                    <ResponsiveContainer width="100%" height="100%">
                      <AreaChart data={monthly} margin={{ top: 8, right: 8, left: -16, bottom: 0 }}>
                        <defs>
                          <linearGradient id="revenue-growth-fill" x1="0" y1="0" x2="0" y2="1">
                            <stop offset="0%" stopColor={c.teal} stopOpacity={0.22} />
                            <stop offset="100%" stopColor={c.teal} stopOpacity={0.02} />
                          </linearGradient>
                        </defs>
                        <CartesianGrid vertical={false} stroke={c.grid} />
                        <XAxis dataKey="label" {...axis} interval={0} />
                        <YAxis {...axis} allowDecimals={false} width={32} />
                        <Tooltip content={<ChartTooltip />} />
                        <Area type="monotone" dataKey="newSubscriptions" name="New subscriptions" stroke={c.teal} strokeWidth={2} fill="url(#revenue-growth-fill)"
                          dot={{ r: 3.5, fill: c.surface, stroke: c.teal, strokeWidth: 2 }} activeDot={{ r: 5 }} />
                      </AreaChart>
                    </ResponsiveContainer>
                  </div>
                </Panel>
              </div>

              {/* Plans and top organizations */}
              <div className="grid gap-4 lg:grid-cols-2">
                <Panel title="Collections by plan" description="Verified collections per subscription plan" Icon={Layers} tone="green">
                  {!d.byPlan?.length ? <Quiet>No plan collections yet.</Quiet> : (
                    <ul className="space-y-4 py-2">
                      {d.byPlan.map((p) => (
                        <li key={p.name} className="grid grid-cols-[minmax(4rem,8rem)_1fr_auto] items-center gap-4 text-sm">
                          <span className="truncate font-medium text-slate-700 dark:text-slate-300">{p.name}</span>
                          <span className="h-4 overflow-hidden rounded bg-slate-100 dark:bg-slate-800" title={plural(p.payments, "payment")}>
                            <span className="block h-full rounded" style={{ width: `${(p.total / planMax) * 100}%`, background: c.teal }} />
                          </span>
                          <span className="font-bold tabular-nums text-[#0B1F4D] dark:text-white">{money(p.total)}</span>
                        </li>
                      ))}
                    </ul>
                  )}
                </Panel>

                <Panel title="Top paying organizations" description="Ranked by verified collections" Icon={Trophy} tone="orange" className="!px-0 !pb-0 [&>div:first-child]:px-5">
                  {!d.topOrganizations.length ? <Quiet>No verified payments yet.</Quiet> : (
                    <ListTable minWidth={420} head={<>
                      <ColumnHeader label="#" align="center" />
                      <ColumnHeader label="Organization" />
                      <ColumnHeader label="Payments" align="right" />
                      <ColumnHeader label="Collected" align="right" />
                    </>}>
                      {d.topOrganizations.map((o, i) => (
                        <tr key={o.id} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                          <td className="w-16 px-5 py-3 text-center">
                            <span className={`inline-grid h-7 w-7 place-items-center rounded-full text-xs font-extrabold ${i === 0 ? "bg-[#0E6E73] text-white" : "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300"}`}>{i + 1}</span>
                          </td>
                          <td className="px-5 py-3">
                            <Link to={ROUTES.SUPER_ADMIN.ORGANIZATION_DETAILS.replace(":organizationId", String(o.id))} className="font-bold text-[#0B1F4D] hover:text-orange-600 dark:text-white">{o.name}</Link>
                          </td>
                          <td className="px-5 py-3 text-right tabular-nums">{o.payments}</td>
                          <td className="px-5 py-3 text-right font-bold tabular-nums text-emerald-700 dark:text-emerald-300">{money(o.total)}</td>
                        </tr>
                      ))}
                    </ListTable>
                  )}
                </Panel>
              </div>
            </>
          )}

          {/* Payments, renewals and outstanding checkouts */}
          <div className="grid gap-4 lg:grid-cols-2 2xl:grid-cols-[1.55fr_1fr_1fr]">
            <Panel title="Recent platform payments" description="Latest subscription payments submitted" Icon={ReceiptText} tone="blue" className="lg:col-span-2 2xl:col-span-1"
              action={<PanelLink to={ROUTES.SUPER_ADMIN.PAYMENTS}>All payments</PanelLink>}>
              {!d.recentPayments.length ? <Quiet>No payments yet.</Quiet> : (
                <>
                  <div className="mb-3 grid gap-3 sm:grid-cols-2">
                    <label className="relative">
                      <span className="sr-only">Search organization</span>
                      <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" aria-hidden="true" />
                      <input type="search" value={paymentQuery} onChange={(e) => setPaymentQuery(e.target.value)} placeholder="Search organization…" className={`${field} pl-9 pr-3`} />
                    </label>
                    <label>
                      <span className="sr-only">Payment status</span>
                      <select value={paymentStatus} onChange={(e) => setPaymentStatus(e.target.value)} className={`${field} px-3`}>
                        <option value="">All statuses</option>
                        {paymentStatuses.map((s) => <option key={s} value={s}>{PAYMENT_STATUS[s]?.label ?? s}</option>)}
                      </select>
                    </label>
                  </div>
                  <div className="-mx-5 -mb-5">
                    <ListTable minWidth={480} head={<>
                      <ColumnHeader label="Organization" />
                      <ColumnHeader label="Plan" />
                      <ColumnHeader label="Amount" />
                      <ColumnHeader label="Payment date" />
                      <ColumnHeader label="Status" align="center" />
                      <ColumnHeader label="Action" align="center" />
                    </>}>
                      {recentPayments.length === 0 ? (
                        <tr><td colSpan={6} className="px-5 py-6 text-center text-sm text-slate-500">No payments match these filters.</td></tr>
                      ) : recentPayments.map((p) => {
                        const details = ROUTES.SUPER_ADMIN.PAYMENT_DETAILS.replace(":paymentId", String(p.paymentId));
                        return (
                          <tr key={p.paymentId} className="text-sm hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                            <td className="px-3 py-2.5">
                              <span className="flex min-w-0 items-center gap-2.5">
                                <span aria-hidden="true" className="grid h-7 w-7 shrink-0 place-items-center rounded-full bg-[#0B1F4D]/5 text-xs font-extrabold text-[#0B1F4D] dark:bg-white/10 dark:text-white">{(p.organizationName || "?").trim().charAt(0).toUpperCase()}</span>
                                <span className="truncate font-bold text-[#0B1F4D] dark:text-white">{p.organizationName}</span>
                              </span>
                            </td>
                            <td className="px-3 py-2.5">{p.planName}</td>
                            <td className="px-3 py-2.5 font-semibold tabular-nums">{money(p.amount, p.currency)}</td>
                            <td className="whitespace-nowrap px-3 py-2.5">{formatDate(p.submittedAt)}</td>
                            <td className="px-3 py-2.5 text-center"><StatusPill value={p.status} map={PAYMENT_STATUS} /></td>
                            <td className="px-3 py-2.5 text-center">
                              <Link to={details} aria-label={`View payment from ${p.organizationName}`} className="inline-grid h-8 w-8 place-items-center rounded-full border border-slate-200 text-slate-600 transition hover:border-slate-400 hover:text-[#0B1F4D] dark:border-slate-700 dark:text-slate-300">
                                <Eye className="h-4 w-4" aria-hidden="true" />
                              </Link>
                            </td>
                          </tr>
                        );
                      })}
                    </ListTable>
                  </div>
                </>
              )}
            </Panel>

            <Panel title="Upcoming renewals" description="Subscriptions expiring soon" Icon={CalendarClock} tone="violet" className="flex flex-col">
              {!d.upcomingRenewals.length ? <Quiet>Nothing expiring soon.</Quiet> : (
                <ul className="divide-y divide-slate-100 text-sm dark:divide-slate-800">
                  {d.upcomingRenewals.slice(0, 5).map((s) => {
                    const left = daysUntil(s.expiryDate);
                    return (
                      <li key={s.subscriptionId} className="flex items-center justify-between gap-3 py-3">
                        <div className="min-w-0">
                          <Link to={ROUTES.SUPER_ADMIN.SUBSCRIPTION_DETAILS.replace(":subscriptionId", String(s.subscriptionId))} className="block truncate font-bold text-[#0B1F4D] hover:text-orange-600 dark:text-white">{s.organizationName}</Link>
                          <p className="truncate text-xs text-slate-600 dark:text-slate-400">{s.planName} • {formatDate(s.expiryDate)}</p>
                        </div>
                        <div className="flex shrink-0 items-center gap-1.5">
                          <StatusPill value={s.status} map={SUBSCRIPTION_STATUS} />
                          <span className={`whitespace-nowrap rounded-full px-2 py-1 text-[11px] font-bold ${left <= 0 ? "bg-rose-50 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300" : left <= 7 ? "bg-orange-50 text-orange-700 dark:bg-orange-500/15 dark:text-orange-300" : "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300"}`}>
                            {left < 0 ? `${plural(-left, "day")} ago` : left === 0 ? "Today" : `${plural(left, "day")} left`}
                          </span>
                        </div>
                      </li>
                    );
                  })}
                </ul>
              )}
              <FooterLink to={ROUTES.SUPER_ADMIN.SUBSCRIPTIONS}>View all renewals</FooterLink>
            </Panel>

            <Panel title="Outstanding payments" description="Payments requiring attention" Icon={Clock3} tone="orange" className="flex flex-col">
              {!d.outstandingOrders.length ? <Quiet>No outstanding checkouts.</Quiet> : (
                <ul className="divide-y divide-slate-100 text-sm dark:divide-slate-800">
                  {d.outstandingOrders.slice(0, 5).map((o) => (
                    <li key={o.orderId} className="grid grid-cols-[minmax(0,1fr)_auto_auto] items-center gap-3 py-3" title={o.orderNumber}>
                      <div className="min-w-0">
                        <p className="truncate font-bold text-[#0B1F4D] dark:text-white">{o.organizationName}</p>
                        <p className="truncate text-xs text-slate-600 dark:text-slate-400">{o.planName}</p>
                      </div>
                      <span className="font-bold tabular-nums text-[#0B1F4D] dark:text-white">{money(o.totalAmount, o.currency)}</span>
                      <StatusPill value={o.status} map={ORDER_STATUS} />
                    </li>
                  ))}
                </ul>
              )}
              <FooterLink to={ROUTES.SUPER_ADMIN.PAYMENTS}>View all outstanding payments</FooterLink>
            </Panel>
          </div>

          {/* The numbers behind the charts, for screen readers and checking. */}
          {hasCollections && (
            <details className="group overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
              <summary className="flex cursor-pointer list-none items-center gap-3 px-5 py-3 [&::-webkit-details-marker]:hidden">
                <span className="grid h-9 w-9 shrink-0 place-items-center rounded-xl bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300"><Table2 className="h-5 w-5" aria-hidden="true" /></span>
                <span className="min-w-0 flex-1">
                  <span className="block font-bold text-[#0B1F4D] dark:text-white">Monthly figures as a table</span>
                  <span className="block text-sm text-slate-600 dark:text-slate-400">The numbers behind the charts, {periodLabel.toLowerCase()}</span>
                </span>
                <span className="rounded-full border border-slate-200 px-3 py-1.5 text-sm font-bold text-[#0B1F4D] dark:border-slate-700 dark:text-white"><span className="group-open:hidden">Show</span><span className="hidden group-open:inline">Hide</span></span>
              </summary>
              <ListTable minWidth={760} head={<>
                <ColumnHeader label="Month" Icon={CalendarDays} tone="text-sky-700 dark:text-sky-300" />
                <ColumnHeader label="Collections" Icon={BadgeIndianRupee} tone="text-emerald-700 dark:text-emerald-300" align="right" />
                <ColumnHeader label="New & upgrades" Icon={Sparkles} tone="text-blue-700 dark:text-blue-300" align="right" />
                <ColumnHeader label="Renewals" Icon={Repeat} tone="text-amber-700 dark:text-amber-300" align="right" />
                <ColumnHeader label="Payments" Icon={ReceiptText} tone="text-violet-700 dark:text-violet-300" align="right" />
                <ColumnHeader label="New subscriptions" Icon={Hash} align="right" />
              </>}>
                {monthly.map((m) => (
                  <tr key={m.month} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                    <td className="px-5 py-3 font-semibold text-[#0B1F4D] dark:text-white">{monthLabel(m.month, true)}</td>
                    <td className="px-5 py-3 text-right font-bold tabular-nums text-[#0B1F4D] dark:text-white">{money(m.total)}</td>
                    <td className="px-5 py-3 text-right tabular-nums">{money(m.new)}</td>
                    <td className="px-5 py-3 text-right tabular-nums">{money(m.renewal)}</td>
                    <td className="px-5 py-3 text-right tabular-nums">{m.payments}</td>
                    <td className="px-5 py-3 text-right tabular-nums">{m.newSubscriptions}</td>
                  </tr>
                ))}
              </ListTable>
            </details>
          )}
        </>
      )}
    </ListPage>
  );
}
