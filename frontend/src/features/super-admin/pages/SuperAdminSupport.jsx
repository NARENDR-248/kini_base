import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import toast from "react-hot-toast";
import {
  AlarmClock, AlertTriangle, Building2, CalendarDays, CheckCircle2, CircleDot, Clock3, Download, Eye, Folder, Hourglass, Inbox, Lock, MoreHorizontal,
  PauseCircle, Play, RefreshCw, Search, Siren, Timer, UserCheck, UserPlus, Users, X,
} from "lucide-react";
import KPI from "@/components/common/KPI";
import { EmptyPanel, ErrorPanel, LoadingPanel, StatusPill } from "@shared/components/billing/BillingUi";
import { operationsError, platformSettingsApi, reportsApi, supportApi } from "@shared/services/operationsApi";
import { usePlatformPermissions } from "@shared/hooks/useAccess";
import { formatDateTime } from "@shared/utils/billingFormat";
import { duration, SLA_STATUS, TICKET_PRIORITY, TICKET_STATUS } from "@shared/utils/operationsFormat";
import { HeaderButton, ListPage, ListPageHeader, ListPager, ListTabs, Panel } from "../components/ListPageKit";

const VIEWS = [
  { key: "open", label: "Open", params: { status: "open" } },
  { key: "mine", label: "My tickets", params: { assignee: "me", status: "open" } },
  { key: "unassigned", label: "Unassigned", params: { assignee: "unassigned", status: "open" } },
  { key: "overdue", label: "Overdue", params: { sla: "overdue" } },
  { key: "all", label: "All tickets", params: {} },
];

const SORTS = [["newest", "Newest first"], ["oldest", "Oldest first"], ["updated", "Recently updated"], ["priority", "Priority"], ["due", "Due soonest"]];
// Created-date window for the list and exports. Ticket counts in the cards are always all-time.
const PERIODS = [["", "All time"], ["7", "Last 7 days"], ["30", "Last 30 days"], ["90", "Last 90 days"]];
const PAGE_SIZES = [10, 20, 50];
const SLA_GOOD = new Set(["OnTrack", "Met"]);
const SLA_BAD = new Set(["Overdue", "Breached"]);
const control = "h-10 w-full rounded-xl border border-slate-300 bg-white px-3 text-sm outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950";
const ticketUrl = (t) => `/super-admin/support/${t.ticketId}`;
const initial = (name) => (name || "?").trim().charAt(0).toUpperCase();
const daysAgoIso = (days) => new Date(Date.now() - Number(days) * 86400000).toISOString();
const currentAdmin = () => {
  try { return JSON.parse(localStorage.getItem("superAdmin") || "{}"); } catch { return {}; }
};

/** Date on the first line, time on the second ("29 Nov 2026" / "11:41 am"). */
function Stamp({ value }) {
  const [date, time] = String(formatDateTime(value)).split(", ");
  return (
    <span className="flex items-start gap-2">
      <CalendarDays className="mt-0.5 h-4 w-4 shrink-0 text-slate-400" aria-hidden="true" />
      <span className="leading-snug"><span className="block whitespace-nowrap">{date}</span>{time && <span className="block whitespace-nowrap text-slate-500 dark:text-slate-400">{time}</span>}</span>
    </span>
  );
}

function SlaBadge({ value }) {
  const meta = SLA_STATUS[value] ?? { label: value || "—" };
  const Icon = SLA_GOOD.has(value) ? CheckCircle2 : SLA_BAD.has(value) ? AlertTriangle : value === "Paused" ? PauseCircle : Clock3;
  const tone = SLA_GOOD.has(value)
    ? "bg-emerald-50 text-emerald-700 ring-emerald-200 dark:bg-emerald-500/10 dark:text-emerald-300 dark:ring-emerald-500/30"
    : SLA_BAD.has(value)
      ? "bg-rose-50 text-rose-700 ring-rose-200 dark:bg-rose-500/10 dark:text-rose-300 dark:ring-rose-500/30"
      : value === "AtRisk"
        ? "bg-amber-50 text-amber-700 ring-amber-200 dark:bg-amber-500/10 dark:text-amber-300 dark:ring-amber-500/30"
        : "bg-slate-100 text-slate-600 ring-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:ring-slate-700";
  const label = SLA_GOOD.has(value) && value === "OnTrack" ? "Within SLA" : meta.label;
  return <span className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-2.5 py-1 text-xs font-bold ring-1 ${tone}`}><Icon className="h-3.5 w-3.5" aria-hidden="true" />{label}</span>;
}

/** Platform support desk: every institute's tickets, SLA state and workload. */
export default function SuperAdminSupport() {
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const view = VIEWS.find((v) => v.key === params.get("view")) ?? VIEWS[0];
  const [filters, setFilters] = useState({ search: "", priority: "", status: "", category: "", assignee: "", sort: "newest" });
  // { days, from }: `from` is fixed when the period is picked, so it doesn't change on every render.
  const [period, setPeriodState] = useState({ days: "", from: "" });
  const setPeriod = (days) => setPeriodState({ days, from: days ? daysAgoIso(days) : "" });
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [state, setState] = useState({ loading: true, error: "", data: null, stats: null });
  const [exporting, setExporting] = useState("");
  const [agents, setAgents] = useState([]);
  const [categories, setCategories] = useState([]);
  const [selected, setSelected] = useState(() => new Set());
  const [bulkAgent, setBulkAgent] = useState("");
  const [busy, setBusy] = useState(false);
  const [menu, setMenu] = useState(null); // { id, top|bottom, right } of the open row menu
  const menuRef = useRef(null);
  const me = usePlatformPermissions("super-admin");
  const canExport = me.can("support.export") || me.can("reports.export");
  const canAssign = me.can("support.assign");
  const canChangeStatus = me.can("support.resolve");

  const { from } = period;
  const query = { ...view.params, ...Object.fromEntries(Object.entries({ ...filters, from }).filter(([, v]) => v)), page, pageSize };
  const key = JSON.stringify(query);

  const load = useCallback(() => {
    const q = JSON.parse(key);
    return Promise.all([supportApi.list(q), supportApi.stats()]).then(
      ([data, stats]) => { setState({ loading: false, error: "", data, stats }); setSelected(new Set()); },
      (e) => setState((s) => ({ ...s, loading: false, error: operationsError(e, "Tickets could not be loaded.").message, data: null })));
  }, [key, setState, setSelected]);

  useEffect(() => {
    // Reload when the view, filters, period or page change.
    load();
  }, [load]);

  useEffect(() => {
    // Filter options: support agents, and the ticket categories from platform settings (when this user may read them).
    supportApi.agents().then((list) => setAgents(list ?? []), () => {});
    platformSettingsApi.get().then((all) => setCategories(all?.support?.categories ?? []), () => {});
  }, []);

  useEffect(() => {
    if (menu === null) return undefined;
    // Close on Escape, a click outside the menu (its own ⋯ button toggles it), or scrolling (the menu is fixed to the button's old spot).
    const close = (e) => {
      if (e.type === "keydown" && e.key !== "Escape") return;
      if (e.type === "pointerdown" && (menuRef.current?.contains(e.target) || e.target.closest?.("[data-row-menu-trigger]"))) return;
      setMenu(null);
    };
    document.addEventListener("pointerdown", close);
    document.addEventListener("keydown", close);
    window.addEventListener("scroll", close, true);
    window.addEventListener("resize", close);
    return () => {
      document.removeEventListener("pointerdown", close); document.removeEventListener("keydown", close);
      window.removeEventListener("scroll", close, true); window.removeEventListener("resize", close);
    };
  }, [menu]);

  const setView = (k) => { setPage(1); setParams(k === "open" ? {} : { view: k }); };
  const setFilter = (k, v) => { setPage(1); setFilters((f) => ({ ...f, [k]: v })); };
  const hasFilters = Boolean(filters.search || filters.priority || filters.status || filters.category || filters.assignee);
  const refresh = () => { setState((s) => ({ ...s, loading: true })); load(); };

  const self = currentAdmin();
  const myAgentId = useMemo(() => agents.find((a) => a.superAdminId === (self.superAdminId ?? self.id) || (self.email && a.email?.toLowerCase() === self.email.toLowerCase()))?.superAdminId,
    [agents, self.superAdminId, self.id, self.email]);

  const exportAs = async (format) => {
    setExporting(format);
    try {
      await reportsApi.export("support", format, from ? { from } : {});
      toast.success("Export downloaded. It's recorded in the audit log.");
    } catch (e) {
      toast.error(operationsError(e, "The export failed.").message);
    } finally {
      setExporting("");
    }
  };

  /** Runs one ticket action per ticket, then reports how many worked. */
  const runOnTickets = async (ids, action, done) => {
    setBusy(true);
    const results = await Promise.allSettled(ids.map(action));
    const failed = results.filter((r) => r.status === "rejected");
    if (failed.length < ids.length) toast.success(done(ids.length - failed.length));
    if (failed.length) toast.error(operationsError(failed[0].reason, `${failed.length} ticket${failed.length === 1 ? "" : "s"} couldn't be updated.`).message);
    setBusy(false);
    setMenu(null);
    refresh();
  };
  const assignTo = (ids, agentId) => runOnTickets(ids, (id) => supportApi.assign(id, agentId), (n) => `${n} ticket${n === 1 ? "" : "s"} assigned`);
  const markInProgress = (id) => runOnTickets([id], (t) => supportApi.status(t, "InProgress"), () => "Marked in progress");

  const rows = state.data?.data ?? [];
  const total = state.data?.totalRecords ?? 0;
  const stats = state.stats;
  // Counts the stats endpoint gives directly; the selected tab shows the list's own total.
  const known = stats ? { mine: stats.mine, unassigned: stats.unassigned, overdue: stats.overdue, all: stats.total } : {};
  const tabs = VIEWS.map((v) => ({
    value: v.key, label: v.label,
    count: v.key === view.key && !state.loading ? total : known[v.key],
    highlight: v.key === "overdue" || v.key === "unassigned",
  }));
  const allOnPage = rows.length > 0 && rows.every((t) => selected.has(t.ticketId));
  const toggle = (id) => setSelected((s) => { const n = new Set(s); if (n.has(id)) n.delete(id); else n.add(id); return n; });
  const toggleAll = () => setSelected(allOnPage ? new Set() : new Set(rows.map((t) => t.ticketId)));

  const th = "whitespace-nowrap px-3 py-3 text-left text-[13px] font-bold text-[#0B1F4D] dark:text-slate-200";
  const td = "px-3 py-3 align-middle";

  return (
    <ListPage>
      <ListPageHeader title="Support Tickets" subtitle="Help requests from institutes. SLA times are calculated from the ticket's own timestamps."
        actions={<>
          <label className="relative inline-flex items-center">
            <span className="sr-only">Created in</span>
            <CalendarDays className="pointer-events-none absolute left-3 h-4 w-4 text-slate-500" aria-hidden="true" />
            <select value={period.days} onChange={(e) => { setPage(1); setPeriod(e.target.value); }}
              className="appearance-none rounded-2xl border border-slate-300 bg-white py-2.5 pl-9 pr-9 text-sm font-bold text-[#0B1F4D] shadow-sm outline-none focus:border-blue-500 dark:border-slate-700 dark:bg-slate-900 dark:text-white">
              {PERIODS.map(([v, l]) => <option key={v} value={v}>{l}</option>)}
            </select>
            <svg className="pointer-events-none absolute right-3 h-4 w-4 text-slate-500" viewBox="0 0 20 20" fill="currentColor" aria-hidden="true"><path d="M5.3 7.3a1 1 0 0 1 1.4 0L10 10.6l3.3-3.3a1 1 0 1 1 1.4 1.4l-4 4a1 1 0 0 1-1.4 0l-4-4a1 1 0 0 1 0-1.4Z" /></svg>
          </label>
          <HeaderButton onClick={refresh}>
            <RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh
          </HeaderButton>
          {canExport && ["csv", "xlsx", "pdf"].map((f) => (
            <HeaderButton key={f} disabled={Boolean(exporting)} onClick={() => exportAs(f)}>
              <Download className={`h-4 w-4 ${exporting === f ? "animate-bounce" : ""}`} aria-hidden="true" /> {f === "xlsx" ? "Excel" : f.toUpperCase()}
            </HeaderButton>
          ))}
        </>} />

      {stats && (
        <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-5">
          <KPI label="Total tickets" value={stats.total} description="All support requests" icon={Inbox} accent="blue" onClick={() => setView("all")} />
          <KPI label="Open" value={stats.open + stats.reopened} description={`${stats.unassigned} unassigned`} icon={CircleDot} accent="teal" onClick={() => setView("open")} />
          <KPI label="In progress" value={stats.inProgress + stats.assigned} description="Actively being worked on" icon={Clock3} accent="orange" />
          <KPI label="Waiting for organization" value={stats.waitingForOrganization} description="SLA paused" icon={Hourglass} accent="purple" />
          <KPI label="Resolved" value={stats.resolved} description="Completed tickets" icon={CheckCircle2} accent="green" />
          <KPI label="Closed" value={stats.closed} description="No further action" icon={Lock} accent="blue" />
          <KPI label="Critical (open)" value={stats.critical} description="High priority & open" icon={Siren} accent="red" />
          <KPI label="Overdue" value={stats.overdue} description="Past SLA deadline" icon={AlarmClock} accent="red" onClick={() => setView("overdue")} />
          <KPI label="Avg first response" value={duration(stats.averageFirstResponseMinutes)} icon={Timer} accent="cyan"
            description={stats.firstResponseSlaMetPercent === null ? "No responses yet" : (
              <span className={`inline-flex items-center gap-1 rounded-full px-2 py-0.5 font-semibold ${stats.firstResponseSlaMetPercent >= 90 ? "bg-emerald-50 text-emerald-700" : "bg-amber-50 text-amber-700"}`}>
                <CheckCircle2 className="h-3 w-3" aria-hidden="true" />Within SLA ({stats.firstResponseSlaMetPercent}%)
              </span>
            )} />
          <KPI label="Avg resolution" value={stats.averageResolutionMinutes == null ? "—" : duration(stats.averageResolutionMinutes)}
            description={stats.averageResolutionMinutes == null ? "No resolved tickets" : "From open to resolved"} icon={UserCheck} accent="purple" />
        </div>
      )}

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <ListTabs label="Ticket views" tabs={tabs} value={view.key} onChange={setView} className="border-b border-slate-100 px-4 pt-3 dark:border-slate-800" />

        <div className="space-y-3 p-4">
          <label className="relative block">
            <span className="sr-only">Search tickets</span>
            <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
            <input value={filters.search} onChange={(e) => setFilter("search", e.target.value)} placeholder="Search by ticket number, subject, organization or code…"
              className={`${control} pl-10`} />
          </label>
          <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-5">
            <Select label="Status" value={filters.status} onChange={(v) => setFilter("status", v)} options={Object.entries(TICKET_STATUS).map(([k, v]) => [k, v.label])} />
            <Select label="Priority" value={filters.priority} onChange={(v) => setFilter("priority", v)} options={Object.keys(TICKET_PRIORITY).map((k) => [k, k])} />
            <Select label="Category" value={filters.category} onChange={(v) => setFilter("category", v)} options={categories.map((c) => [c, c])} />
            <Select label="Assigned to" value={filters.assignee} onChange={(v) => setFilter("assignee", v)}
              options={[["me", "Me"], ["unassigned", "Unassigned"], ...agents.map((a) => [String(a.superAdminId), a.name])]} />
            <Select label="Sort by" value={filters.sort} onChange={(v) => setFilter("sort", v)} allLabel={null} options={SORTS} />
          </div>
          {hasFilters && (
            <button type="button" onClick={() => { setPage(1); setFilters((f) => ({ ...f, search: "", priority: "", status: "", category: "", assignee: "" })); }}
              className="inline-flex items-center gap-1 rounded-lg px-2 py-1 text-sm font-semibold text-blue-600 hover:bg-blue-50 dark:hover:bg-blue-500/10"><X className="h-4 w-4" aria-hidden="true" />Clear filters</button>
          )}
        </div>

        {canAssign && selected.size > 0 && (
          <div className="mx-4 mb-3 flex flex-wrap items-center gap-3 rounded-xl border border-blue-200 bg-blue-50/70 px-4 py-2.5 text-sm dark:border-blue-500/30 dark:bg-blue-500/10">
            <span className="font-bold text-[#0B1F4D] dark:text-white">{selected.size} selected</span>
            <label className="flex items-center gap-2">
              <span className="text-slate-700 dark:text-slate-300">Assign to</span>
              <select value={bulkAgent} onChange={(e) => setBulkAgent(e.target.value)} className="h-9 rounded-lg border border-slate-300 bg-white px-2 text-sm dark:border-slate-700 dark:bg-slate-950">
                <option value="">Choose a person…</option>
                {agents.map((a) => <option key={a.superAdminId} value={a.superAdminId}>{a.name}</option>)}
              </select>
            </label>
            <button type="button" disabled={!bulkAgent || busy} onClick={() => assignTo([...selected], Number(bulkAgent))}
              className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#0B1F4D] px-3 font-bold text-white disabled:opacity-50"><UserPlus className="h-4 w-4" aria-hidden="true" />Assign</button>
            <button type="button" onClick={() => setSelected(new Set())} className="ml-auto font-semibold text-slate-600 hover:text-slate-900 dark:text-slate-300">Clear selection</button>
          </div>
        )}

        {state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading && !state.data ? <LoadingPanel text="Loading tickets…" /> : rows.length === 0 ? (
          <EmptyPanel title="No tickets here" text="Tickets created by institutes appear here. Try another view, period or clear the filters." />
        ) : (
          <div className="overflow-x-auto px-4">
            <table data-table-header="plain" className="w-full text-left text-sm" style={{ minWidth: "calc(1080px * var(--ui-text, 1))" }}>
              <thead className="bg-slate-100/80 dark:bg-slate-800/60">
                <tr>
                  <th scope="col" className="w-10 rounded-l-xl px-3 py-3">
                    <input type="checkbox" checked={allOnPage} onChange={toggleAll} aria-label="Select all tickets on this page" className="h-4 w-4 cursor-pointer accent-[#0B1F4D]" />
                  </th>
                  <th scope="col" className={th}>Ticket</th>
                  <th scope="col" className={th}>Organization</th>
                  <th scope="col" className={th}>Category</th>
                  <th scope="col" className={th}>Priority</th>
                  <th scope="col" className={th}>Assigned to</th>
                  <th scope="col" className={th}>Created</th>
                  <th scope="col" className={th}>Updated</th>
                  <th scope="col" className={th}>SLA</th>
                  <th scope="col" className={`${th} rounded-r-xl text-center`}>Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                {rows.map((t) => {
                  const canStart = canChangeStatus && t.assignedToName && ["Open", "Assigned", "Reopened"].includes(t.status);
                  const canTake = canAssign && myAgentId && t.assignedToId !== myAgentId && !["Resolved", "Closed"].includes(t.status);
                  return (
                    <tr key={t.ticketId} className={`text-slate-800 transition hover:bg-slate-50/70 dark:text-slate-100 dark:hover:bg-slate-800/30 ${selected.has(t.ticketId) ? "bg-blue-50/50 dark:bg-blue-500/5" : ""}`}>
                      <td className="px-3 py-3">
                        <input type="checkbox" checked={selected.has(t.ticketId)} onChange={() => toggle(t.ticketId)} aria-label={`Select ${t.ticketNumber}`} className="h-4 w-4 cursor-pointer accent-[#0B1F4D]" />
                      </td>
                      <td className={`${td} max-w-[300px]`}>
                        <Link to={ticketUrl(t)} title={t.subject} className="block truncate font-bold text-[#0B6E8A] hover:text-blue-600 dark:text-sky-300">{t.subject}</Link>
                        <span className="mt-1 flex flex-wrap items-center gap-1.5">
                          <span className="rounded-md bg-slate-100 px-2 py-0.5 font-mono text-xs font-semibold text-slate-600 dark:bg-slate-800 dark:text-slate-300">{t.ticketNumber}</span>
                          {/* Status lives here so the "All tickets" view still shows it without its own column. */}
                          {!["Open"].includes(t.status) && <StatusPill value={t.status} map={TICKET_STATUS} className="!px-2 !py-0.5 !text-[11px]" />}
                        </span>
                      </td>
                      <td className={td}>
                        <span className="flex items-start gap-2">
                          <Building2 className="mt-0.5 h-4 w-4 shrink-0 text-slate-400" aria-hidden="true" />
                          <span className="min-w-0">
                            <span className="block truncate font-semibold">{t.organizationName}</span>
                            {t.organizationCode && <span className="block font-mono text-xs text-slate-500">{t.organizationCode}</span>}
                          </span>
                        </span>
                      </td>
                      <td className={td}>
                        {t.category && <span className="inline-flex items-center gap-1.5 whitespace-nowrap rounded-lg bg-amber-50/70 px-2 py-1 text-[13px] text-slate-700 dark:bg-amber-500/10 dark:text-slate-200"><Folder className="h-3.5 w-3.5 text-amber-600" aria-hidden="true" />{t.category}</span>}
                      </td>
                      <td className={td}><StatusPill value={t.priority} map={TICKET_PRIORITY} className="!px-3 !text-xs" /></td>
                      <td className={td}>
                        {t.assignedToName ? (
                          <span className="flex min-w-0 items-center gap-2">
                            <span aria-hidden="true" className="grid h-7 w-7 shrink-0 place-items-center rounded-full bg-slate-100 text-xs font-bold text-slate-700 dark:bg-slate-800 dark:text-slate-200">{initial(t.assignedToName)}</span>
                            <span className="max-w-[180px] truncate" title={t.assignedToName}>{t.assignedToName}</span>
                          </span>
                        ) : <span className="font-semibold text-amber-600">Unassigned</span>}
                      </td>
                      <td className={`${td} text-slate-700 dark:text-slate-300`}><Stamp value={t.createdAt} /></td>
                      <td className={`${td} text-slate-700 dark:text-slate-300`}><Stamp value={t.updatedAt} /></td>
                      <td className={td}><SlaBadge value={t.sla?.overall} /></td>
                      <td className={`${td} text-center`}>
                        <span className="inline-flex items-center gap-2">
                          <Link to={ticketUrl(t)} aria-label={`Open ${t.ticketNumber}`} title="Open ticket"
                            className="grid h-8 w-8 place-items-center rounded-full border border-slate-200 bg-white text-slate-700 transition hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"><Eye className="h-4 w-4" aria-hidden="true" /></Link>
                          <button type="button" data-row-menu-trigger aria-label={`More actions for ${t.ticketNumber}`} aria-haspopup="menu" aria-expanded={menu?.id === t.ticketId}
                            onClick={(e) => {
                              if (menu?.id === t.ticketId) { setMenu(null); return; }
                              const r = e.currentTarget.getBoundingClientRect();
                              const up = window.innerHeight - r.bottom < 140; // not enough room below: open upwards
                              setMenu({ id: t.ticketId, right: window.innerWidth - r.right, top: up ? undefined : r.bottom + 6, bottom: up ? window.innerHeight - r.top + 6 : undefined });
                            }}
                            className="grid h-8 w-8 place-items-center rounded-full border border-slate-200 bg-white text-slate-700 transition hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"><MoreHorizontal className="h-4 w-4" aria-hidden="true" /></button>
                          {/* Rendered into <body> so the table's scroll area can't clip it. */}
                          {menu?.id === t.ticketId && createPortal(
                            <span ref={menuRef} role="menu" aria-label={`Actions for ${t.ticketNumber}`} style={{ top: menu.top, bottom: menu.bottom, right: menu.right }}
                              className="fixed z-[70] w-48 overflow-hidden rounded-xl border border-slate-200 bg-white py-1 text-left text-sm shadow-lg dark:border-slate-700 dark:bg-slate-900">
                              <MenuItem Icon={Eye} onClick={() => navigate(ticketUrl(t))}>Open ticket</MenuItem>
                              {canTake && <MenuItem Icon={UserPlus} disabled={busy} onClick={() => assignTo([t.ticketId], myAgentId)}>Assign to me</MenuItem>}
                              {canStart && <MenuItem Icon={Play} disabled={busy} onClick={() => markInProgress(t.ticketId)}>Mark in progress</MenuItem>}
                            </span>,
                            document.body,
                          )}
                        </span>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
        <ListPager page={page} pageSize={pageSize} total={total} loading={state.loading} onPage={setPage} noun="tickets"
          pageSizes={PAGE_SIZES} onPageSize={(n) => { setPage(1); setPageSize(n); }} />
      </section>

      {stats?.workload?.length > 0 && (
        <Panel title="Support workload" description="Open tickets per assignee." Icon={Users} tone="blue">
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            {stats.workload.map((w) => (
              <div key={w.superAdminId} className="flex items-center gap-3 rounded-xl border border-slate-100 bg-slate-50/70 px-4 py-3 dark:border-slate-800 dark:bg-slate-800/50">
                <span className="grid h-10 w-10 shrink-0 place-items-center rounded-full bg-[#0B1F4D] text-sm font-bold text-white">{(w.name || "?").split(/\s+/).map((p) => p[0]).slice(0, 2).join("").toUpperCase()}</span>
                <div className="min-w-0">
                  <p className="truncate font-semibold text-[#0B1F4D] dark:text-white">{w.name}</p>
                  <p className="text-sm text-slate-600 dark:text-slate-400">{w.open} open{w.overdue ? <span className="font-semibold text-rose-600"> · {w.overdue} overdue</span> : ""}</p>
                </div>
              </div>
            ))}
          </div>
        </Panel>
      )}
    </ListPage>
  );
}

function MenuItem({ Icon, children, ...props }) {
  return (
    <button type="button" role="menuitem" {...props} className="flex w-full items-center gap-2 px-3 py-2 text-slate-700 hover:bg-slate-50 disabled:opacity-50 dark:text-slate-200 dark:hover:bg-slate-800">
      <Icon className="h-4 w-4 text-slate-500" aria-hidden="true" />{children}
    </button>
  );
}

function Select({ label, value, onChange, options, allLabel = "All" }) {
  return (
    <label className="block text-sm font-semibold text-slate-700 dark:text-slate-300">{label}
      <select value={value} onChange={(e) => onChange(e.target.value)} className={`${control} mt-1 block`}>
        {allLabel !== null && <option value="">{allLabel}</option>}
        {options.map(([v, l]) => <option key={v} value={v}>{l}</option>)}
      </select>
    </label>
  );
}
