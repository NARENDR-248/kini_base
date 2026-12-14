import { useCallback, useEffect, useState } from "react";
import {
  Activity, AlertTriangle, Building2, CalendarDays, CheckCircle2, CreditCard, Download, FileText, Globe, KeyRound, LifeBuoy, Loader2,
  LogIn, LogOut, Megaphone, RefreshCw, Search, Settings, ShieldCheck, User, XCircle,
} from "lucide-react";
import apiClient from "@shared/services/apiClient";
import { API_ENDPOINTS } from "@/api/endpoints";
import getApiErrorMessage from "@/utils/getApiErrorMessage";
import { ColumnHeader, HeaderButton, ListPage, ListPageHeader, ListPager, ListTable, ListTabs } from "../components/ListPageKit";

const PAGE_SIZE = 20;

/** Plain-language labels for the sign-in and two-step codes; other codes are turned into words below. */
const ACTIONS = {
  "SignIn.Succeeded": { label: "Signed in", tone: "good", icon: LogIn },
  "SignIn.PasswordAccepted": { label: "Password accepted, waiting for code", tone: "neutral", icon: KeyRound },
  "SignIn.MfaSetupRequired": { label: "Signed in, two-step setup required", tone: "neutral", icon: KeyRound },
  "SignIn.Failed": { label: "Sign-in failed", tone: "bad", icon: XCircle },
  "SignIn.LockedOut": { label: "Account locked after failed attempts", tone: "bad", icon: AlertTriangle },
  "SignIn.Blocked": { label: "Sign-in blocked (account locked)", tone: "bad", icon: AlertTriangle },
  "SignIn.Refused": { label: "Sign-in refused", tone: "bad", icon: XCircle },
  SignOut: { label: "Signed out", tone: "neutral", icon: LogOut },
  "Mfa.SetupStarted": { label: "Two-step setup started", tone: "neutral", icon: ShieldCheck },
  "Mfa.SetupCodeRejected": { label: "Two-step setup code rejected", tone: "bad", icon: XCircle },
  "Mfa.Enabled": { label: "Two-step sign-in turned on", tone: "good", icon: ShieldCheck },
};

/** Area of each code (its first part), with the icon and the name shown in the "Area" pill. */
const AREAS = {
  SignIn: { name: "Security", icon: LogIn },
  SignOut: { name: "Security", icon: LogOut },
  Mfa: { name: "Security", icon: ShieldCheck },
  Password: { name: "Security", icon: KeyRound },
  Organization: { name: "Institute", icon: Building2 },
  Subscription: { name: "Subscription", icon: CreditCard },
  Plan: { name: "Plans", icon: CreditCard },
  Payment: { name: "Payment", icon: CreditCard },
  PaymentSettings: { name: "Settings", icon: Settings },
  PlatformSettings: { name: "Settings", icon: Settings },
  Invoice: { name: "Billing", icon: FileText },
  Support: { name: "Support", icon: LifeBuoy },
  Announcement: { name: "Announcement", icon: Megaphone },
  Report: { name: "Reports", icon: FileText },
};

/** Tabs filter by the start of the code (the API matches "starts with"). */
const FILTERS = [
  { value: "", label: "All events" },
  { value: "SignIn", label: "Sign-in" },
  { value: "Mfa", label: "Two-step sign-in" },
  { value: "Organization", label: "Institutes" },
  { value: "Subscription", label: "Subscriptions" },
  { value: "Payment", label: "Payments" },
  { value: "Support", label: "Support" },
];

const TONES = {
  good: "bg-emerald-50 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300",
  bad: "bg-rose-50 text-rose-700 dark:bg-rose-500/10 dark:text-rose-300",
  neutral: "bg-blue-50 text-blue-700 dark:bg-blue-500/10 dark:text-blue-300",
};
const GOOD = /(Approved|Activated|Verified|Published|Restored|Resolved|Enabled|Succeeded|Renewed|TrialStarted)$/;
const BAD = /(Rejected|Suspended|Archived|Failed|LockedOut|Blocked|Refused|TakenOffline|Cancelled|Expired)$/;

/** "Organization.WebsiteAddressSet" → "Website address set". */
const words = (code) => {
  const text = code.replace(/([a-z0-9])([A-Z])/g, "$1 $2").replace(/([A-Z])([A-Z][a-z])/g, "$1 $2").toLowerCase();
  return text.charAt(0).toUpperCase() + text.slice(1);
};

/** Who did it, when there is no email: "SuperAdmin" → "Super Admin", "OrganizationOwner" → "Institute owner". */
const ACTORS = { SuperAdmin: "Super Admin", Anonymous: "Unknown account", Organization: "Institute admin", OrganizationAdmin: "Institute admin", OrganizationOwner: "Institute owner", Applicant: "Applicant", System: "System" };
const actorName = (type) => ACTORS[type] ?? (type ? words(type) : "Super Admin");

const describe = (action = "") => {
  const [areaCode, rest] = action.split(".");
  const area = AREAS[areaCode] ?? { name: words(areaCode || "Other"), icon: Activity };
  const known = ACTIONS[action];
  if (known) return { ...known, area: area.name };
  const tone = GOOD.test(action) ? "good" : BAD.test(action) ? "bad" : "neutral";
  return { label: rest ? words(rest) : words(areaCode || action), tone, icon: area.icon, area: area.name };
};

const formatTime = (value) => {
  const date = new Date(String(value).endsWith("Z") ? value : `${value}Z`);
  return Number.isNaN(date.getTime())
    ? "—"
    : date.toLocaleString("en-IN", { day: "2-digit", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" });
};

export default function SuperAdminAuditLogs() {
  const [query, setQuery] = useState("");
  const [search, setSearch] = useState("");
  const [action, setAction] = useState("");
  const [page, setPage] = useState(1);
  const [state, setState] = useState({ status: "loading", rows: [], total: 0, error: "" });

  // Debounced search so typing doesn't send a request per key.
  useEffect(() => {
    const timer = window.setTimeout(() => { setSearch(query.trim()); setPage(1); }, 350);
    return () => window.clearTimeout(timer);
  }, [query]);

  const load = useCallback(async () => {
    setState((value) => ({ ...value, status: "loading", error: "" }));
    try {
      const response = await apiClient.get(API_ENDPOINTS.superAdmin.auditLogs, {
        params: { page, pageSize: PAGE_SIZE, action: action || undefined, search: search || undefined },
      });
      const body = response?.data?.data && !Array.isArray(response.data.data) ? response.data.data : response?.data;
      setState({ status: "success", rows: Array.isArray(body?.data) ? body.data : [], total: Number(body?.totalRecords) || 0, error: "" });
    } catch (error) {
      setState({ status: "error", rows: [], total: 0, error: getApiErrorMessage(error, "Audit logs could not be loaded.") });
    }
  }, [page, action, search]);

  useEffect(() => {
    // Fetch whenever the page, filter or search changes.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    load();
  }, [load]);

  const loading = state.status === "loading";
  const download = () => {
    const blob = new Blob([JSON.stringify(state.rows, null, 2)], { type: "application/json" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = `super-admin-audit-logs-page-${page}.json`;
    a.click();
    URL.revokeObjectURL(url);
  };
  // The API returns one total, so only the selected tab shows a count.
  const tabs = FILTERS.map((f) => ({ ...f, count: f.value === action && !loading && state.total > 0 ? state.total : undefined }));

  return (
    <ListPage>
      <ListPageHeader title="Audit Logs" subtitle="Read only. Every Super Admin sign-in, security change and institute action, newest first."
        actions={<>
          <HeaderButton onClick={load} disabled={loading}>
            <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh
          </HeaderButton>
          <HeaderButton onClick={download} disabled={!state.rows.length}>
            <Download className="h-4 w-4" aria-hidden="true" /> Export page
          </HeaderButton>
        </>} />

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <ListTabs label="Event type" tabs={tabs} value={action} className="border-b border-slate-100 px-4 pt-3 dark:border-slate-800"
          onChange={(v) => { setAction(v); setPage(1); }} />

        <div className="p-4">
          <label className="relative block">
            <span className="sr-only">Search audit events</span>
            <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
            <input value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Search by email, IP address or detail…"
              className="h-11 w-full rounded-xl border border-slate-300 bg-white pl-10 pr-3 text-[15px] outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950" />
          </label>
        </div>

        {state.status === "error" ? (
          <div role="alert" className="flex flex-col items-center gap-3 px-5 py-12 text-center">
            <AlertTriangle className="h-6 w-6 text-rose-500" />
            <p className="text-sm text-slate-600 dark:text-slate-300">{state.error}</p>
            <button type="button" onClick={load} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Try again</button>
          </div>
        ) : loading && !state.rows.length ? (
          <div className="flex items-center justify-center gap-2 px-5 py-12 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" /> Loading audit events…</div>
        ) : !state.rows.length ? (
          <div className="px-5 py-12 text-center text-sm text-slate-500">{search || action ? "No events match this search." : "No audit events recorded yet."}</div>
        ) : (
          <ListTable minWidth={1100} head={<>
            <ColumnHeader label="Event" Icon={Activity} tone="text-violet-600 dark:text-violet-300" />
            <ColumnHeader label="By" Icon={User} tone="text-blue-600 dark:text-blue-300" />
            <ColumnHeader label="Details" Icon={FileText} tone="text-emerald-600 dark:text-emerald-300" />
            <ColumnHeader label="IP address" Icon={Globe} tone="text-orange-500 dark:text-orange-300" />
            <ColumnHeader label="When" Icon={CalendarDays} tone="text-violet-600 dark:text-violet-300" />
          </>}>
            {state.rows.map((log) => {
              const meta = describe(log.action);
              const Icon = meta.icon ?? CheckCircle2;
              return (
                <tr key={log.id} className="align-top text-slate-800 transition hover:bg-slate-50/70 dark:text-slate-100 dark:hover:bg-slate-800/30">
                  <td className="px-5 py-4">
                    <div className="flex items-start gap-3">
                      <span className={`grid h-10 w-10 shrink-0 place-items-center rounded-xl ${TONES[meta.tone]}`}><Icon className="h-5 w-5" aria-hidden="true" /></span>
                      <div className="min-w-0">
                        <p className="font-bold text-[#0B1F4D] dark:text-white">{meta.label}</p>
                        <p className="mt-1 flex flex-wrap items-center gap-2 text-[13px] text-slate-500 dark:text-slate-400">
                          <span className="rounded-md bg-slate-100 px-2 py-0.5 font-semibold text-slate-600 dark:bg-slate-800 dark:text-slate-300">{meta.area}</span>
                          <span className="font-mono text-xs" title="Event code">{log.action}</span>
                        </p>
                      </div>
                    </div>
                  </td>
                  <td className="max-w-[260px] break-words px-5 py-4">
                    {log.actorEmail || actorName(log.actorType)}
                    {log.actorEmail && log.actorType && log.actorType !== "SuperAdmin" && <p className="mt-0.5 text-[13px] text-slate-500 dark:text-slate-400">{actorName(log.actorType)}</p>}
                  </td>
                  <td className="max-w-[420px] break-words px-5 py-4 text-slate-700 dark:text-slate-300">{log.details || <span className="text-slate-400">—</span>}</td>
                  <td className="whitespace-nowrap px-5 py-4 font-mono text-sm text-slate-600 dark:text-slate-300">{log.ipAddress || "—"}</td>
                  <td className="whitespace-nowrap px-5 py-4">
                    <time className="inline-flex items-center gap-2" dateTime={log.createdAt}><CalendarDays className="h-4 w-4 text-slate-500" aria-hidden="true" />{formatTime(log.createdAt)}</time>
                  </td>
                </tr>
              );
            })}
          </ListTable>
        )}

        <ListPager page={page} pageSize={PAGE_SIZE} total={state.total} loading={loading} onPage={setPage} noun="events" />
      </section>
    </ListPage>
  );
}
