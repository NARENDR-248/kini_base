import { useEffect, useState } from "react";
import toast from "react-hot-toast";
import { AlertTriangle, LogOut, Monitor, MonitorSmartphone, Search, ShieldAlert, ShieldCheck, Smartphone, Tablet, UserX } from "lucide-react";
import PageHeader from "@shared/components/PageHeader";
import KPI from "@/components/common/KPI";
import { Card, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { studentSecurityApi } from "@shared/services/studentSecurityApi";

const PAGE_SIZE = 20;
const TABS = [
  { value: "active", label: "Active sessions" },
  { value: "history", label: "Session history" },
  { value: "attempts", label: "Sign-in attempts" },
  { value: "flagged", label: "Flagged" },
];
const END_REASONS = {
  Replaced: "Signed in on another device",
  Logout: "Signed out",
  Idle: "Expired (inactive)",
  ForcedByAdmin: "Signed out by the institute",
  PasswordChanged: "Password changed",
  AccountDeleted: "Account deleted",
};
const utc = (iso) => (iso ? new Date(/Z|[+-]\d\d:\d\d$/.test(iso) ? iso : `${iso}Z`) : null);
const when = (iso) => utc(iso)?.toLocaleString("en-IN", { day: "numeric", month: "short", hour: "numeric", minute: "2-digit" }) ?? "—";
const ago = (iso) => {
  const d = utc(iso);
  if (!d) return "—";
  const m = Math.max(0, Math.round((Date.now() - d.getTime()) / 60000));
  return m < 1 ? "just now" : m < 60 ? `${m} min ago` : m < 1440 ? `${Math.round(m / 60)} h ago` : when(iso);
};
const DeviceIcon = ({ type }) => {
  const Icon = type === "Mobile" ? Smartphone : type === "Tablet" ? Tablet : type === "Desktop" ? Monitor : MonitorSmartphone;
  return <Icon className="h-4 w-4 shrink-0 text-slate-500" aria-hidden="true" />;
};
const deviceText = (r) => [r.browser, r.operatingSystem].filter(Boolean).join(" on ") || r.deviceType || "Unknown device";

function Pill({ tone, children }) {
  const tones = {
    green: "bg-emerald-50 text-emerald-700 ring-emerald-200 dark:bg-emerald-500/10 dark:text-emerald-300 dark:ring-emerald-500/30",
    slate: "bg-slate-100 text-slate-600 ring-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:ring-slate-700",
    red: "bg-rose-50 text-rose-700 ring-rose-200 dark:bg-rose-500/10 dark:text-rose-300 dark:ring-rose-500/30",
    amber: "bg-amber-50 text-amber-800 ring-amber-200 dark:bg-amber-500/10 dark:text-amber-300 dark:ring-amber-500/30",
  };
  return <span className={`inline-flex items-center gap-1 whitespace-nowrap rounded-full px-2.5 py-0.5 text-xs font-bold ring-1 ${tones[tone]}`}>{children}</span>;
}

/**
 * Organization → Students → Login Security (Phase 7I). Each student account can be used on one device at a time;
 * this page shows who is signed in where, the sign-in history, flagged activity, and lets the institute sign a
 * student out. The server limits everything to this institute's students.
 */
export default function OrganizationStudentSecurity() {
  const [tab, setTab] = useState("active");
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState("");
  const [refresh, setRefresh] = useState(0);
  const [summary, setSummary] = useState(null);
  const [confirming, setConfirming] = useState(null);
  const [revoking, setRevoking] = useState(null);
  const key = `${tab}|${page}|${query}|${refresh}`;
  const [state, setState] = useState({ key: null, data: null, error: "" });

  useEffect(() => {
    let alive = true;
    studentSecurityApi.summary().then((s) => alive && setSummary(s), () => {});
    return () => { alive = false; };
  }, [refresh]);

  useEffect(() => {
    let alive = true;
    const params = { page, pageSize: PAGE_SIZE, search: query || undefined };
    const request = tab === "active" || tab === "history"
      ? studentSecurityApi.sessions({ ...params, view: tab })
      : studentSecurityApi.events({ ...params, suspicious: tab === "flagged" || undefined });
    request.then(
      (data) => alive && setState({ key, data, error: "" }),
      (e) => alive && setState({ key, data: null, error: e?.response?.data?.message || "Login security could not be loaded." }));
    return () => { alive = false; };
  }, [key, tab, page, query]);

  const loading = state.key !== key;
  const data = state.key === key ? state.data : null;
  const pages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;
  const switchTab = (t) => { setTab(t); setPage(1); setConfirming(null); };

  const revoke = async (row) => {
    setRevoking(row.id);
    try {
      await studentSecurityApi.revoke(row.id);
      toast.success(`${row.studentName} has been signed out of that device.`);
      setConfirming(null);
      setRefresh((n) => n + 1);
    } catch (e) {
      toast.error(e?.response?.data?.message || "The student could not be signed out.");
    } finally {
      setRevoking(null);
    }
  };

  const sessionsTab = tab === "active" || tab === "history";

  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <PageHeader title="Login Security" subtitle="Each student account can be used on one device at a time. A new sign-in signs the other device out." />

      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <KPI label="Active sessions" value={summary?.activeSessions ?? "—"} icon={ShieldCheck} accent="green" loading={!summary} description="Students signed in right now" />
        <KPI label="Sign-ins (24 h)" value={summary?.signInsLast24Hours ?? "—"} icon={LogOut} accent="blue" loading={!summary} description="Successful student sign-ins" />
        <KPI label="Failed sign-ins (24 h)" value={summary?.failedLast24Hours ?? "—"} icon={UserX} accent="orange" loading={!summary} description="Wrong password and similar" />
        <KPI label="Flagged (7 days)" value={summary?.suspiciousLast7Days ?? "—"} icon={ShieldAlert} accent="red" loading={!summary} description="Many devices or failed attempts" onClick={() => switchTab("flagged")} />
      </div>

      <Card>
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div role="tablist" aria-label="Login security" className="flex gap-1 overflow-x-auto rounded-xl bg-slate-100 p-1 dark:bg-slate-800">
            {TABS.map((t) => (
              <button key={t.value} type="button" role="tab" aria-selected={tab === t.value} onClick={() => switchTab(t.value)}
                className={`shrink-0 rounded-lg px-3.5 py-2 text-sm font-bold transition ${tab === t.value ? "bg-white text-slate-900 shadow-sm dark:bg-slate-950 dark:text-white" : "text-slate-600 hover:text-slate-900 dark:text-slate-300"}`}>
                {t.label}
              </button>
            ))}
          </div>
          <form className="flex min-w-[260px] flex-1 items-center gap-2 sm:max-w-md" onSubmit={(e) => { e.preventDefault(); setPage(1); setQuery(search.trim()); }}>
            <label className="flex min-w-0 flex-1 items-center gap-2 rounded-xl border border-slate-300 px-3 dark:border-slate-700">
              <Search className="h-4 w-4 text-slate-400" aria-hidden="true" />
              <input value={search} onChange={(e) => setSearch(e.target.value)} aria-label="Search students" placeholder="Search student name, email or IP" className="min-w-0 flex-1 bg-transparent py-2.5 text-sm outline-none" />
            </label>
            <button type="submit" className="rounded-xl bg-[#0B1F4D] px-4 py-2.5 text-sm font-bold text-white">Search</button>
          </form>
        </div>
        {summary && tab === "active" && <p className="mt-3 text-xs text-slate-500">Sessions end after {summary.idleTimeoutMinutes} minutes without activity. Flags are for review only; nothing is blocked automatically.</p>}
      </Card>

      {state.error && !loading ? <ErrorPanel message={state.error} onRetry={() => setRefresh((n) => n + 1)} />
        : !data ? <LoadingPanel text="Loading…" />
          : data.items.length === 0 ? (
            <Card>
              <div className="grid place-items-center gap-2 py-10 text-center">
                <ShieldCheck className="h-8 w-8 text-slate-400" aria-hidden="true" />
                <p className="font-bold">{query ? "Nothing matches your search" : tab === "active" ? "No students are signed in right now" : tab === "flagged" ? "Nothing flagged" : "No sign-ins yet"}</p>
              </div>
            </Card>
          ) : (
            <Card className="overflow-hidden !p-0">
              <div className="overflow-x-auto" data-table-header="plain">
                <table className="w-full min-w-[860px] text-left text-sm">
                  <thead className="bg-slate-50 text-xs font-bold uppercase tracking-wide text-slate-500 dark:bg-slate-800/60">
                    <tr>
                      <th className="px-5 py-3">Student</th>
                      <th className="px-5 py-3">Device</th>
                      <th className="px-5 py-3">IP address</th>
                      {sessionsTab ? <><th className="px-5 py-3">Signed in</th><th className="px-5 py-3">Last active</th><th className="px-5 py-3">Status</th><th className="px-5 py-3 text-right">Action</th></>
                        : <><th className="px-5 py-3">When</th><th className="px-5 py-3">Result</th><th className="px-5 py-3">Flag</th></>}
                    </tr>
                  </thead>
                  <tbody className={`divide-y divide-slate-100 dark:divide-slate-800 ${loading ? "opacity-60" : ""}`}>
                    {data.items.map((r) => (
                      <tr key={r.id} className="align-top">
                        <td className="px-5 py-3.5"><p className="font-bold text-slate-900 dark:text-white">{r.studentName}</p><p className="text-xs text-slate-500">{r.email}</p></td>
                        <td className="px-5 py-3.5">
                          <p className="flex items-center gap-2 font-medium"><DeviceIcon type={r.deviceType} />{deviceText(r)}</p>
                          {r.device && <p className="mt-0.5 pl-6 font-mono text-xs text-slate-500">{r.device}</p>}
                        </td>
                        <td className="px-5 py-3.5 font-mono text-xs text-slate-600 dark:text-slate-300">{r.ipAddress || "—"}</td>
                        {sessionsTab ? (
                          <>
                            <td className="px-5 py-3.5 whitespace-nowrap">{when(r.signedInAt)}</td>
                            <td className="px-5 py-3.5 whitespace-nowrap">{ago(r.lastActivityAt)}</td>
                            <td className="px-5 py-3.5">
                              {r.active ? <Pill tone="green">● Active</Pill> : <Pill tone="slate">{END_REASONS[r.endReason] ?? "Ended"}</Pill>}
                              {!r.active && r.endedAt && <p className="mt-1 text-xs text-slate-500">{when(r.endedAt)}</p>}
                            </td>
                            <td className="px-5 py-3.5 text-right">
                              {r.active && (confirming === r.id ? (
                                <span className="inline-flex flex-wrap justify-end gap-2">
                                  <button type="button" disabled={revoking === r.id} onClick={() => revoke(r)} className="rounded-xl bg-rose-600 px-3 py-1.5 text-xs font-bold text-white disabled:opacity-60">{revoking === r.id ? "Signing out…" : "Confirm"}</button>
                                  <button type="button" onClick={() => setConfirming(null)} className="rounded-xl border px-3 py-1.5 text-xs font-bold dark:border-slate-700">Cancel</button>
                                </span>
                              ) : (
                                <button type="button" onClick={() => setConfirming(r.id)} className="inline-flex items-center gap-1.5 rounded-xl border border-rose-200 px-3 py-1.5 text-xs font-bold text-rose-700 hover:bg-rose-50 dark:border-rose-500/30 dark:text-rose-300 dark:hover:bg-rose-500/10">
                                  <LogOut className="h-3.5 w-3.5" aria-hidden="true" /> Force logout
                                </button>
                              ))}
                            </td>
                          </>
                        ) : (
                          <>
                            <td className="px-5 py-3.5 whitespace-nowrap">{when(r.createdAt)}</td>
                            <td className="px-5 py-3.5">
                              {r.outcome === "Failed" ? <Pill tone="red">Failed{r.detail === "WrongPassword" ? " · wrong password" : ""}</Pill>
                                : <Pill tone="green">Signed in{r.detail === "ReplacedOtherDevice" ? " · other device signed out" : ""}</Pill>}
                            </td>
                            <td className="px-5 py-3.5">{r.suspicious ? <span className="inline-flex items-start gap-1.5 text-xs font-semibold text-amber-800 dark:text-amber-300"><AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden="true" />{r.suspiciousReason}</span> : <span className="text-xs text-slate-400">—</span>}</td>
                          </>
                        )}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </Card>
          )}

      {data && pages > 1 && (
        <div className="flex items-center justify-end gap-2 text-sm">
          <button type="button" disabled={page <= 1 || loading} onClick={() => setPage((p) => p - 1)} className="rounded-xl border px-3 py-2 font-bold disabled:opacity-50 dark:border-slate-700">Previous</button>
          <span className="text-slate-500">Page {page} of {pages}</span>
          <button type="button" disabled={page >= pages || loading} onClick={() => setPage((p) => p + 1)} className="rounded-xl border px-3 py-2 font-bold disabled:opacity-50 dark:border-slate-700">Next</button>
        </div>
      )}
    </div>
  );
}
