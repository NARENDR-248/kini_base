import { useCallback, useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import {
  Area, AreaChart, Bar, BarChart, CartesianGrid, Cell, Pie, PieChart, ReferenceDot, ResponsiveContainer, Tooltip, XAxis, YAxis,
} from "recharts";
import {
  Activity, AlertTriangle, ArrowRight, Ban, BarChart3, Building2, CalendarClock, CalendarX2, CheckCircle2, ClipboardCheck, CreditCard,
  GraduationCap, Layers, PieChart as PieIcon, RefreshCw, UserCheck, Users,
} from "lucide-react";
import KPI from "@/components/common/KPI";
import { HeaderButton, ListPage, Panel } from "../components/ListPageKit";
import { ROUTES } from "@shared/constants/routeConstants";
import { useAuth } from "@shared/hooks/useAuth";
import { dashboardApi } from "@shared/services/apiServices";
import getApiErrorMessage from "@/utils/getApiErrorMessage";
import SuperAdminDemoDashboard from "./SuperAdminDemoDashboard";

// One brand hue for every single-series chart (the title names the series, so no legend).
const SERIES = "#1D5BF0";
const SERIES_SOFT = "#93B4FA";
const GRID = "rgba(148,163,184,0.25)";
const AXIS = { fontSize: 12, fill: "#64748b" };
const inr = new Intl.NumberFormat("en-IN", { style: "currency", currency: "INR", maximumFractionDigits: 0 });

const STATUS_LABEL = { PendingApproval: "Pending Approval", Active: "Active", Suspended: "Suspended", Rejected: "Rejected", Archived: "Archived" };
// Each status always shows with its name and count beside the colour.
const STATUS_COLOR = { PendingApproval: "#F59E0B", Active: "#16A34A", Suspended: "#94A3B8", Rejected: "#9333EA", Archived: "#2563EB" };
const RANGES = [{ value: 12, label: "Last 12 Months" }, { value: 6, label: "Last 6 Months" }, { value: 3, label: "Last 3 Months" }];

const ACTIVITY_LABEL = {
  "SignIn.Succeeded": "Super Admin signed in",
  "SignIn.Failed": "Failed Super Admin sign-in",
  "SignIn.LockedOut": "Super Admin account locked",
  SignOut: "Super Admin signed out",
  "Mfa.Enabled": "Two-step sign-in turned on",
  "Password.Changed": "Super Admin password changed",
  "Password.Reset": "Super Admin password reset",
  "Organization.Applied": "New institute registration",
  "Organization.Created": "Organization added",
  "Organization.Approved": "Organization approved",
  "Organization.Rejected": "Organization rejected",
  "Organization.Suspended": "Organization suspended",
  "Organization.Reactivated": "Organization reactivated",
  "Organization.OwnerActivated": "Institute owner activated account",
  "Organization.ActivationResent": "Activation link resent",
  "SignIn.PasswordAccepted": "Password accepted, waiting for code",
  "Organization.WebsitePublished": "Institute website published",
  "Organization.WebsiteAddressSet": "Website address set",
};
// Unknown codes read as words: "Organization.WebsiteUnpublished" -> "Organization: website unpublished".
const activityLabel = (code) => ACTIVITY_LABEL[code] ?? String(code).split(".").map((part, i) => {
  const words = part.replace(/([a-z])([A-Z])/g, "$1 $2");
  return i === 0 ? words : words.toLowerCase();
}).join(": ");

const toDate = (value) => new Date(String(value).endsWith("Z") ? value : `${value}Z`);
const monthLabel = (key) => {
  const [y, m] = String(key).split("-").map(Number);
  return new Date(Date.UTC(y, (m || 1) - 1, 1)).toLocaleString("en-IN", { month: "short", timeZone: "UTC" });
};
const formatDate = (value) => {
  if (!value) return "—";
  const d = toDate(value);
  return Number.isNaN(d.getTime()) ? "—" : d.toLocaleDateString("en-IN", { day: "2-digit", month: "short", year: "numeric" });
};
const formatDateTime = (value) => {
  if (!value) return "—";
  const d = toDate(value);
  return Number.isNaN(d.getTime()) ? "—" : d.toLocaleString("en-IN", { day: "2-digit", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" });
};
const compactMoney = (v) => (v >= 100000 ? `₹${(v / 100000).toFixed(1)}L` : `₹${Math.round(v / 1000)}k`);
const series = (data, months) => (data ?? []).slice(-months).map((p) => ({ month: monthLabel(p.month), value: Number(p.value) || 0 }));
const peakOf = (rows) => rows.reduce((best, r, i) => (r.value > (best?.value ?? 0) ? { ...r, index: i } : best), null);

function ChartTooltip({ active, payload, label, money }) {
  if (!active || !payload?.length) return null;
  return (
    <div className="rounded-lg border border-slate-200 bg-white px-3 py-2 text-xs shadow-md dark:border-slate-700 dark:bg-slate-900">
      <p className="font-semibold text-slate-500">{label}</p>
      <p className="mt-0.5 text-sm font-bold text-slate-900 dark:text-white">{money ? inr.format(payload[0].value) : payload[0].value}</p>
    </div>
  );
}

/** Navy value badge drawn above the highest point of a chart. */
function PeakBadge({ viewBox, text, end = false }) {
  if (!viewBox) return null;
  const width = Math.max(28, text.length * 8 + 16);
  // On the last point the badge sits to the left of the dot so it stays inside the chart.
  const x = viewBox.x + (viewBox.width ?? 0) / 2 - (end ? width / 2 - 12 : 0);
  const y = viewBox.y;
  return (
    <g>
      <rect x={x - width / 2} y={y - 32} width={width} height={22} rx={6} fill="#0B1F4D" />
      <text x={x} y={y - 17} textAnchor="middle" fill="#fff" fontSize={12} fontWeight={700}>{text}</text>
    </g>
  );
}

function Empty({ children }) {
  return <p className="grid h-[230px] place-items-center text-center text-sm text-slate-500">{children}</p>;
}

function RangeSelect({ value, onChange, label }) {
  return (
    <select value={value} onChange={(e) => onChange(Number(e.target.value))} aria-label={`${label} period`}
      className="h-9 rounded-xl border border-slate-200 bg-white px-3 text-sm font-semibold text-[#0B1F4D] outline-none focus:border-blue-500 dark:border-slate-700 dark:bg-slate-900 dark:text-white">
      {RANGES.map((r) => <option key={r.value} value={r.value}>{r.label}</option>)}
    </select>
  );
}

/** Line with a soft area fill and a badge on the highest month. */
function TrendLine({ data, money, id }) {
  const peak = peakOf(data);
  if (!peak) return <Empty>Nothing recorded in this period yet.</Empty>;
  return (
    <ResponsiveContainer width="100%" height={230}>
      <AreaChart data={data} margin={{ top: 36, right: 16, left: 0, bottom: 0 }}>
        <defs>
          <linearGradient id={id} x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor={SERIES} stopOpacity={0.22} />
            <stop offset="100%" stopColor={SERIES} stopOpacity={0} />
          </linearGradient>
        </defs>
        <CartesianGrid vertical={false} stroke={GRID} />
        <XAxis dataKey="month" tick={AXIS} tickLine={false} axisLine={false} />
        <YAxis tick={AXIS} tickLine={false} axisLine={false} width={money ? 52 : 32} allowDecimals={false} tickFormatter={money ? compactMoney : undefined} />
        <Tooltip cursor={{ stroke: SERIES, strokeDasharray: "3 3" }} content={<ChartTooltip money={money} />} />
        <Area isAnimationActive={false} type="linear" dataKey="value" stroke={SERIES} strokeWidth={2.5} fill={`url(#${id})`} dot={{ r: 4, fill: SERIES, stroke: "#fff", strokeWidth: 2 }} activeDot={{ r: 6 }} />
        <ReferenceDot x={peak.month} y={peak.value} r={6} fill={SERIES} stroke="#fff" strokeWidth={2} label={<PeakBadge end={peak.index === data.length - 1} text={money ? inr.format(peak.value) : String(peak.value)} />} />
      </AreaChart>
    </ResponsiveContainer>
  );
}

/** Columns; the highest month is solid and badged, the rest lighter. */
function GrowthBars({ data }) {
  const peak = peakOf(data);
  if (!peak) return <Empty>No new organizations in this period.</Empty>;
  return (
    <ResponsiveContainer width="100%" height={230}>
      <BarChart data={data} margin={{ top: 36, right: 8, left: 0, bottom: 0 }}>
        <CartesianGrid vertical={false} stroke={GRID} />
        <XAxis dataKey="month" tick={AXIS} tickLine={false} axisLine={false} />
        <YAxis tick={AXIS} tickLine={false} axisLine={false} width={32} allowDecimals={false} />
        <Tooltip cursor={{ fill: "rgba(29,91,240,0.06)" }} content={<ChartTooltip />} />
        <Bar isAnimationActive={false} dataKey="value" radius={[4, 4, 0, 0]} maxBarSize={30}>
          {data.map((r, i) => <Cell key={r.month} fill={i === peak.index ? SERIES : SERIES_SOFT} />)}
        </Bar>
        <ReferenceDot x={peak.month} y={peak.value} r={0} label={<PeakBadge end={peak.index === data.length - 1} text={String(peak.value)} />} />
      </BarChart>
    </ResponsiveContainer>
  );
}

function StatusDonut({ rows }) {
  const total = rows.reduce((s, r) => s + r.count, 0);
  const shown = rows.filter((r) => r.count > 0);
  return (
    <div className="flex flex-col items-center gap-6 sm:flex-row sm:justify-around">
      <div className="relative h-[190px] w-[190px] shrink-0">
        <ResponsiveContainer width="100%" height="100%">
          <PieChart>
            <Pie isAnimationActive={false} data={shown.length ? shown : [{ name: "none", count: 1 }]} dataKey="count" nameKey="label" innerRadius={62} outerRadius={88} paddingAngle={shown.length > 1 ? 2 : 0} stroke="#fff" strokeWidth={2} startAngle={90} endAngle={-270}>
              {(shown.length ? shown : [{ name: "none" }]).map((r) => <Cell key={r.name} fill={STATUS_COLOR[r.name] ?? "#E2E8F0"} />)}
            </Pie>
            {shown.length > 0 && <Tooltip formatter={(v, n) => [v, n]} />}
          </PieChart>
        </ResponsiveContainer>
        <div className="pointer-events-none absolute inset-0 grid place-items-center text-center">
          <div><p className="text-4xl font-extrabold leading-none text-[#0B1F4D] dark:text-white">{total}</p><p className="mt-1 text-sm font-semibold text-slate-500">Total</p></div>
        </div>
      </div>
      <ul className="w-full max-w-[220px] space-y-3">
        {rows.map((r) => (
          <li key={r.name} className="flex items-center justify-between gap-3 text-sm">
            <span className="flex items-center gap-2.5 text-slate-700 dark:text-slate-200"><span aria-hidden="true" className="h-3 w-3 rounded-full" style={{ background: STATUS_COLOR[r.name] ?? "#94A3B8" }} />{r.label}</span>
            <span className="font-bold tabular-nums text-[#0B1F4D] dark:text-white">{r.count}</span>
          </li>
        ))}
      </ul>
    </div>
  );
}

function PlanBars({ rows }) {
  const max = Math.max(1, ...rows.map((r) => r.count));
  if (!rows.length) return <Empty>No active subscriptions.</Empty>;
  return (
    <ul className="space-y-5 py-2">
      {rows.map((r) => (
        <li key={r.name} className="grid grid-cols-[minmax(0,7rem)_1fr_auto] items-center gap-4 text-sm" title={`${r.name}: ${r.count}`}>
          <span className="truncate font-semibold text-slate-700 dark:text-slate-200">{r.name}</span>
          <span className="h-2.5 rounded-full bg-slate-100 dark:bg-slate-800">
            <span className="block h-2.5 rounded-full" style={{ width: `${(r.count / max) * 100}%`, minWidth: r.count ? 8 : 0, background: SERIES }} />
          </span>
          <span className="w-6 text-right font-bold tabular-nums text-[#0B1F4D] dark:text-white">{r.count}</span>
        </li>
      ))}
    </ul>
  );
}

/** A compact three-column list with a header row (not a <table>, so the global table styles stay out). */
function MiniTable({ columns, rows, empty }) {
  if (!rows.length) return <p className="py-8 text-center text-sm text-slate-500">{empty}</p>;
  const grid = { gridTemplateColumns: columns.map((c) => c.width ?? "minmax(0,1fr)").join(" ") };
  return (
    <div role="table" className="text-sm">
      <div role="row" className="grid gap-3 border-b border-slate-100 pb-2 text-xs font-bold text-slate-500 dark:border-slate-800" style={grid}>
        {columns.map((c) => <span key={c.label} role="columnheader" className={c.align === "right" ? "text-right" : ""}>{c.label}</span>)}
      </div>
      {rows.map((row) => (
        <div key={row.key} role="row" className="grid items-center gap-3 border-b border-slate-100 py-2.5 last:border-0 dark:border-slate-800" style={grid}>
          {row.cells.map((cell, i) => <span key={i} role="cell" className={`min-w-0 ${columns[i].align === "right" ? "text-right" : ""}`}>{cell}</span>)}
        </div>
      ))}
    </div>
  );
}

function ViewAll({ to }) {
  return <Link to={to} className="inline-flex items-center gap-1 text-sm font-bold text-blue-600 hover:text-blue-700 dark:text-blue-400">View All <ArrowRight className="h-4 w-4" aria-hidden="true" /></Link>;
}

function LiveDashboard() {
  const navigate = useNavigate();
  const { user } = useAuth();
  const [state, setState] = useState({ status: "loading" });
  const [revenueMonths, setRevenueMonths] = useState(12);
  const [growthMonths, setGrowthMonths] = useState(12);
  const [studentMonths, setStudentMonths] = useState(12);

  const load = useCallback(async () => {
    setState((s) => ({ ...s, status: s.data ? "refreshing" : "loading" }));
    try {
      const data = await dashboardApi.superAdminDashboard();
      setState({ status: "success", data });
    } catch (error) {
      setState({ status: "error", error: getApiErrorMessage(error, "Platform figures could not be loaded.") });
    }
  }, []);

  useEffect(() => {
    // Initial load of the platform figures.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    load();
  }, [load]);

  const name = String(user?.name || user?.fullName || "Super Admin");
  const header = (
    <header className="flex flex-wrap items-start justify-between gap-4">
      <div>
        <h1 className="text-3xl font-extrabold tracking-tight text-[#0B1F4D] dark:text-white">Welcome back, {name}!</h1>
        <p className="mt-1.5 text-[15px] text-slate-600 dark:text-slate-300">
          Here&apos;s what&apos;s happening with your Kini EduHub platform.
          {state.data?.generatedAt && <span className="ml-1 text-slate-500">Updated {formatDateTime(state.data.generatedAt)}.</span>}
        </p>
      </div>
      <HeaderButton onClick={load} disabled={state.status === "loading" || state.status === "refreshing"}>
        <RefreshCw className={`h-4 w-4 ${state.status === "refreshing" ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh
      </HeaderButton>
    </header>
  );

  if (state.status === "loading") {
    return (
      <ListPage>
        {header}
        <div className="grid grid-cols-2 gap-3 xl:grid-cols-4" aria-busy="true" aria-label="Loading dashboard">
          {Array.from({ length: 8 }, (_, i) => <div key={i} className="h-24 animate-pulse rounded-2xl bg-slate-200/70 dark:bg-slate-800" />)}
        </div>
      </ListPage>
    );
  }
  if (state.status === "error") {
    return (
      <ListPage>
        {header}
        <div role="alert" className="flex flex-col items-center gap-3 rounded-2xl border border-slate-200 bg-white p-10 text-center dark:border-slate-800 dark:bg-slate-900">
          <AlertTriangle className="h-6 w-6 text-rose-500" />
          <p className="text-sm text-slate-600 dark:text-slate-300">{state.error}</p>
          <button type="button" onClick={load} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Try again</button>
        </div>
      </ListPage>
    );
  }

  const d = state.data;
  const canRevenue = d.canViewRevenue !== false;
  const canAudit = d.canViewAudit !== false;
  const R = ROUTES.SUPER_ADMIN;
  const newThisMonth = Number(d.organizationGrowth?.at(-1)?.value ?? 0);
  const cards = [
    { icon: Building2, label: "Total Organizations", value: d.totalOrganizations, accent: "blue", path: R.ORGANIZATIONS, trend: newThisMonth > 0 ? `+${newThisMonth} this month` : undefined },
    { icon: CheckCircle2, label: "Organizations on a Plan", value: d.activeOrganizations, accent: "green", path: R.ORGANIZATIONS },
    { icon: ClipboardCheck, label: "Pending Approvals", value: d.pendingApprovals, accent: "orange", path: R.APPROVALS },
    { icon: Ban, label: "Suspended Organizations", value: d.suspendedOrganizations, accent: "red", path: R.ORGANIZATIONS },
    { icon: CalendarX2, label: "Expired Subscriptions", value: d.expiredSubscriptions, accent: "purple", path: R.SUBSCRIPTIONS },
    { icon: CreditCard, label: "Active Subscriptions", value: d.activeSubscriptions, accent: "cyan", path: R.SUBSCRIPTIONS },
    { icon: GraduationCap, label: "Total Students", value: d.totalStudents, accent: "blue" },
    { icon: UserCheck, label: "Total Mentors", value: d.totalMentors, accent: "purple" },
  ];

  const revenue = series(d.monthlyRevenue, revenueMonths);
  const revenueTotal = revenue.reduce((s, r) => s + r.value, 0);
  const growth = series(d.organizationGrowth, growthMonths);
  const students = series(d.enrollmentGrowth, studentMonths);
  const statusRows = (d.organizationStatus ?? []).map((s) => ({ ...s, label: STATUS_LABEL[s.name] ?? s.name }));
  const planRows = d.planDistribution ?? [];

  return (
    <ListPage>
      {header}

      <div className="grid grid-cols-2 gap-3 xl:grid-cols-4">
        {cards.map((c) => (
          <KPI key={c.label} label={c.label} value={c.value} icon={c.icon} accent={c.accent} trend={c.trend} trendType="positive"
            onClick={c.path ? () => navigate(c.path) : undefined} showArrow={Boolean(c.path)} />
        ))}
      </div>

      <div className="grid gap-5 xl:grid-cols-2">
        {canRevenue && (
          <Panel title="Monthly Revenue" Icon={BarChart3} tone="blue"
            description={`Verified subscription payments by verification month · ${inr.format(revenueTotal)} in this period`}
            action={<RangeSelect value={revenueMonths} onChange={setRevenueMonths} label="Monthly revenue" />}>
            <TrendLine data={revenue} money id="revenueFill" />
          </Panel>
        )}
        <Panel title="Organization Growth" description="New organizations per month" Icon={BarChart3} tone="blue" className={canRevenue ? "" : "xl:col-span-2"}
          action={<RangeSelect value={growthMonths} onChange={setGrowthMonths} label="Organization growth" />}>
          <GrowthBars data={growth} />
        </Panel>
      </div>

      <div className="grid gap-5 lg:grid-cols-2 xl:grid-cols-[1.15fr_1.15fr_1fr]">
        <Panel title="Student Growth" description="New course enrollments per month, all institutes" Icon={BarChart3} tone="blue"
          action={<RangeSelect value={studentMonths} onChange={setStudentMonths} label="Student growth" />}>
          <TrendLine data={students} id="studentFill" />
        </Panel>
        <Panel title="Organizations by Status" description="Active vs inactive" Icon={PieIcon} tone="blue">
          <StatusDonut rows={statusRows} />
        </Panel>
        <Panel title="Subscription Plans" description="Active subscriptions per plan" Icon={Layers} tone="blue" className="lg:col-span-2 xl:col-span-1">
          <PlanBars rows={planRows} />
        </Panel>
      </div>

      <div className="grid gap-5 lg:grid-cols-2 xl:grid-cols-[1fr_1fr_1fr]">
        <Panel title="Recent Pending Approvals" Icon={ClipboardCheck} tone="blue" action={<ViewAll to={R.APPROVALS} />}>
          <MiniTable empty="No applications waiting."
            columns={[{ label: "Institute Name" }, { label: "Registration Date" }, { label: "Status", width: "5.5rem", align: "right" }]}
            rows={(d.pendingApprovalsList ?? []).map((o) => ({
              key: o.organizationId,
              cells: [
                <span className="block truncate font-semibold text-slate-800 dark:text-slate-100" title={o.organizationName}>{o.organizationName}</span>,
                <span className="text-slate-600 dark:text-slate-300">{formatDateTime(o.createdDate)}</span>,
                <span className="rounded-full bg-orange-50 px-2.5 py-1 text-xs font-bold text-orange-700 dark:bg-orange-500/15 dark:text-orange-300">Pending</span>,
              ],
            }))} />
        </Panel>
        <Panel title="Upcoming Renewals" Icon={CalendarClock} tone="blue" action={<ViewAll to={R.SUBSCRIPTIONS} />}>
          <MiniTable empty="No renewals due in the next 30 days."
            columns={[{ label: "Institute Name" }, { label: "Renewal Date" }, { label: "Days Left", width: "5.5rem", align: "right" }]}
            rows={(d.upcomingRenewals ?? []).map((s) => ({
              key: s.subscriptionId,
              cells: [
                <span className="block min-w-0">
                  <span className="block truncate font-semibold text-slate-800 dark:text-slate-100" title={s.organizationName}>{s.organizationName}</span>
                  <span className="block truncate text-xs text-slate-500">{s.planName}{canRevenue && s.price ? ` · ${inr.format(s.price)}` : ""}</span>
                </span>,
                <span className="text-slate-600 dark:text-slate-300">{formatDate(s.expiryDate)}</span>,
                <span className={`rounded-full px-2.5 py-1 text-xs font-bold ${s.daysLeft <= 7 ? "bg-rose-50 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300" : "bg-blue-50 text-blue-700 dark:bg-blue-500/15 dark:text-blue-300"}`}>{s.daysLeft} days</span>,
              ],
            }))} />
        </Panel>
        <section className="relative overflow-hidden rounded-2xl border border-blue-100 bg-gradient-to-r from-white to-blue-50 shadow-sm lg:col-span-2 xl:col-span-1 dark:border-slate-800 dark:from-slate-900 dark:to-slate-900">
          <div className="grid h-full min-h-[230px] grid-cols-[42%_1fr]">
            <div className="relative">
              <img src="/platform/pirnav-office.webp" width="1360" height="1020" loading="lazy" alt="Team members working on laptops at rows of desks in a bright, colourful office."
                className="absolute inset-0 h-full w-full object-cover object-[35%_65%]" />
              <span aria-hidden="true" className="absolute inset-y-0 right-0 w-16 bg-gradient-to-r from-transparent to-white dark:to-slate-900" />
            </div>
            <div className="flex flex-col justify-center gap-3 p-5">
              <h2 className="text-xl font-extrabold leading-snug text-[#0B1F4D] dark:text-white">Grow your institute with Kini EduHub</h2>
              <p className="text-sm text-slate-600 dark:text-slate-300">Powerful platform to manage your institute and reach more students.</p>
              <Link to={ROUTES.AUTH.REGISTER_INSTITUTE} className="inline-flex w-fit items-center gap-2 rounded-full bg-orange-500 px-4 py-2.5 text-sm font-bold text-white shadow-sm hover:bg-orange-600">
                Register Your Institute <ArrowRight className="h-4 w-4" aria-hidden="true" />
              </Link>
            </div>
          </div>
        </section>
      </div>

      <div className="grid gap-5 xl:grid-cols-2">
        <Panel title="Recently Registered" description="Newest organizations" Icon={Users} tone="blue" action={<ViewAll to={R.ORGANIZATIONS} />}>
          <MiniTable empty="No organizations yet."
            columns={[{ label: "Institute Name" }, { label: "Plan" }, { label: "Registered", width: "7rem", align: "right" }]}
            rows={(d.recentOrganizations ?? []).map((o) => ({
              key: o.organizationId,
              cells: [
                <button type="button" className="block max-w-full truncate text-left font-semibold text-slate-800 hover:text-orange-600 dark:text-slate-100"
                  onClick={() => navigate(R.ORGANIZATION_DETAILS.replace(":organizationId", String(o.organizationId)))}>{o.organizationName}</button>,
                <span className="text-slate-600 dark:text-slate-300">{o.planName || "No plan"}</span>,
                <span className="text-slate-600 dark:text-slate-300">{formatDate(o.createdDate)}</span>,
              ],
            }))} />
        </Panel>
        {canAudit && (
          <Panel title="Recent Platform Activity" description="From the audit log" Icon={Activity} tone="blue" action={<ViewAll to={R.AUDIT_LOGS} />}>
            {d.recentActivity?.length ? (
              <ul className="divide-y divide-slate-100 dark:divide-slate-800">
                {d.recentActivity.map((a) => (
                  <li key={a.id} className="flex items-center justify-between gap-3 py-2.5 text-sm">
                    <span className="min-w-0 truncate">
                      <span className="font-semibold text-slate-800 dark:text-slate-100">{activityLabel(a.action)}</span>
                      {a.details && <span className="ml-2 text-xs text-slate-500">{a.details}</span>}
                    </span>
                    <time className="shrink-0 text-xs text-slate-500" dateTime={a.createdAt}>{formatDateTime(a.createdAt)}</time>
                  </li>
                ))}
              </ul>
            ) : <p className="py-8 text-center text-sm text-slate-500">No activity recorded yet.</p>}
          </Panel>
        )}
      </div>
    </ListPage>
  );
}

/**
 * Super Admin dashboard. Real sessions see only live API data; the demo
 * login keeps its sample dashboard.
 */
export default function SuperAdminDashboard() {
  const { user } = useAuth();
  const isDemoSession = Boolean(user?.isDemo || String(user?.email || "").includes("demo"));
  return isDemoSession ? <SuperAdminDemoDashboard /> : <LiveDashboard />;
}
