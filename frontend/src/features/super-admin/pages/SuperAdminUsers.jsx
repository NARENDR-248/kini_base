import { useCallback, useEffect, useMemo, useState } from "react";
import { Briefcase, Building2, CircleDot, Mail, RefreshCw, Search, UserCheck, UserX, Users } from "lucide-react";
import { employeeApi, getApiErrorMessage } from "@shared/services/apiServices";
import KPI from "@/components/common/KPI";
import { EmptyPanel, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { ColumnHeader, FieldLabel, HeaderButton, ListPage, ListPageHeader, ListPager, ListTable, ListTabs } from "../components/ListPageKit";

const PAGE_SIZE = 20;
const isActive = (u) => String(u.status).toLowerCase() === "active";
const STATUS_TONE = {
  active: "bg-emerald-50 text-emerald-700 ring-emerald-200 dark:bg-emerald-500/15 dark:text-emerald-300 dark:ring-emerald-500/30",
  inactive: "bg-slate-100 text-slate-600 ring-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:ring-slate-700",
  suspended: "bg-rose-50 text-rose-700 ring-rose-200 dark:bg-rose-500/15 dark:text-rose-300 dark:ring-rose-500/30",
};
const initials = (name) => String(name || "?").split(/\s+/).filter(Boolean).slice(0, 2).map((w) => w[0].toUpperCase()).join("");

/** Organization employee accounts across the platform, with their access status. */
export default function SuperAdminUsers() {
  const [users, setUsers] = useState([]);
  const [query, setQuery] = useState("");
  const [tab, setTab] = useState("");
  const [org, setOrg] = useState("");
  const [page, setPage] = useState(1);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);

  const load = useCallback(() => employeeApi.list()
    .then((rows) => {
      setError("");
      setUsers((Array.isArray(rows) ? rows : []).map((u) => ({
        ...u,
        id: u.employeeId ?? u.id,
        name: [u.firstName, u.lastName].filter(Boolean).join(" ") || u.email,
        role: u.designation ?? u.role ?? "Employee",
        organization: u.organizationName ?? "Organization",
        status: u.status ?? "Active",
      })));
    })
    .catch((e) => setError(getApiErrorMessage(e, "Platform users could not be loaded")))
    .finally(() => setLoading(false)), []);

  useEffect(() => {
    // Load once on open.
    load();
  }, [load]);

  const refresh = () => { setLoading(true); load(); };
  const orgs = useMemo(() => [...new Set(users.map((u) => u.organization))].sort((a, b) => a.localeCompare(b)), [users]);
  const active = users.filter(isActive).length;
  const filtered = useMemo(() => users.filter((u) =>
    (!tab || (tab === "active" ? isActive(u) : !isActive(u)))
    && (!org || u.organization === org)
    && `${u.name} ${u.email} ${u.role}`.toLowerCase().includes(query.toLowerCase())), [users, tab, org, query]);
  const pages = Math.max(1, Math.ceil(filtered.length / PAGE_SIZE));
  const current = Math.min(page, pages);
  const rows = filtered.slice((current - 1) * PAGE_SIZE, current * PAGE_SIZE);
  const show = (v) => { setTab(v); setPage(1); };
  const tabs = [
    { value: "", label: "All users", count: users.length },
    { value: "active", label: "Active", count: active },
    { value: "inactive", label: "Not active", count: users.length - active, highlight: true },
  ];
  const control = "mt-1.5 h-11 w-full rounded-xl border border-slate-300 bg-white px-3 text-[15px] text-slate-800 outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100";

  return (
    <ListPage>
      <ListPageHeader title="Global Users" subtitle="Review organization employee accounts and access status."
        actions={<HeaderButton onClick={refresh} disabled={loading}><RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh</HeaderButton>} />

      <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
        <KPI label="Total users" value={users.length} icon={Users} accent="blue" loading={loading && !users.length} onClick={() => show("")} />
        <KPI label="Active" value={active} icon={UserCheck} accent="green" loading={loading && !users.length} onClick={() => show("active")} />
        <KPI label="Not active" value={users.length - active} icon={UserX} accent="red" loading={loading && !users.length} onClick={() => show("inactive")} />
        <KPI label="Organizations" value={orgs.length} description="With at least one user" icon={Building2} accent="navy" loading={loading && !users.length} />
      </div>

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <ListTabs label="User status" tabs={tabs} value={tab} onChange={show} className="border-b border-slate-100 px-4 pt-3 dark:border-slate-800" />
        <div className="grid gap-4 border-b border-slate-100 p-4 sm:grid-cols-[minmax(0,2fr)_minmax(0,1fr)] sm:items-end dark:border-slate-800">
          <label className="block">
            <FieldLabel>Search</FieldLabel>
            <span className="relative block">
              <Search className="pointer-events-none absolute left-3.5 top-[calc(50%+3px)] h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
              <input value={query} onChange={(e) => { setQuery(e.target.value); setPage(1); }} placeholder="Name, email or role" aria-label="Search users" className={`${control} pl-10`} />
            </span>
          </label>
          <label className="block"><FieldLabel>Organization</FieldLabel>
            <select value={org} onChange={(e) => { setOrg(e.target.value); setPage(1); }} className={control}>
              <option value="">All organizations</option>
              {orgs.map((o) => <option key={o} value={o}>{o}</option>)}
            </select>
          </label>
        </div>

        {error ? <ErrorPanel message={error} onRetry={refresh} /> : loading && !users.length ? <LoadingPanel text="Loading users…" /> : !rows.length ? (
          <EmptyPanel title={users.length ? "No users match" : "No users yet"} text={users.length ? "Try another search, status or organization." : "Organization employee accounts appear here once they are created."} />
        ) : (
          <div className={loading ? "opacity-60" : ""} aria-busy={loading}>
            <ListTable minWidth={860} head={<>
              <ColumnHeader label="User" Icon={Users} tone="text-[#0B1F4D] dark:text-white" />
              <ColumnHeader label="Role" Icon={Briefcase} tone="text-violet-700 dark:text-violet-300" />
              <ColumnHeader label="Organization" Icon={Building2} tone="text-blue-700 dark:text-blue-300" />
              <ColumnHeader label="Status" Icon={CircleDot} tone="text-emerald-700 dark:text-emerald-300" />
            </>}>
              {rows.map((u) => (
                <tr key={u.id} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                  <td className="px-5 py-4">
                    <div className="flex items-center gap-3">
                      <span aria-hidden="true" className="grid h-10 w-10 shrink-0 place-items-center rounded-full bg-[#0B1F4D] text-sm font-extrabold text-white">{initials(u.name)}</span>
                      <div className="min-w-0">
                        <p className="font-bold text-[#0B1F4D] dark:text-white">{u.name}</p>
                        <p className="mt-0.5 flex items-center gap-1.5 text-sm text-slate-500 dark:text-slate-400"><Mail className="h-3.5 w-3.5 shrink-0" aria-hidden="true" /><span className="truncate">{u.email}</span></p>
                      </div>
                    </div>
                  </td>
                  <td className="px-5 py-4">
                    <span className="rounded-full bg-violet-50 px-2.5 py-1 text-xs font-bold text-violet-700 dark:bg-violet-500/15 dark:text-violet-300">{u.role}</span>
                  </td>
                  <td className="px-5 py-4 font-semibold text-slate-700 dark:text-slate-300">{u.organization}</td>
                  <td className="px-5 py-4">
                    <span className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-xs font-bold ring-1 ${STATUS_TONE[String(u.status).toLowerCase()] ?? STATUS_TONE.inactive}`}>
                      <span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-current" />{u.status}
                    </span>
                  </td>
                </tr>
              ))}
            </ListTable>
          </div>
        )}
        <ListPager page={current} pageSize={PAGE_SIZE} total={filtered.length} loading={false} onPage={setPage} noun="users" />
      </section>
    </ListPage>
  );
}
