import { useCallback, useEffect, useState } from "react";
import { useSearchParams } from "react-router-dom";
import toast from "react-hot-toast";
import {
  Activity, Archive, BarChart3, BookOpen, Briefcase, Building2, CalendarDays, CalendarRange, CheckCircle2, Clock, Download,
  FileSpreadsheet, FileText, Filter, Hash, IndianRupee, Info, Layers, LifeBuoy, LineChart, Loader2, PauseCircle, Percent, PlusCircle, RefreshCw,
  Repeat, RotateCcw, Sparkles, Table2, Type, UserCheck, Users, XCircle,
} from "lucide-react";
import KPI from "@/components/common/KPI";
import { ErrorPanel, LoadingPanel, EmptyPanel } from "@shared/components/billing/BillingUi";
import { ReportChart } from "@shared/components/reports/ReportBlocks";
import { operationsError, reportsApi } from "@shared/services/operationsApi";
import { formatDateTime } from "@shared/utils/billingFormat";
import { formatValue } from "@shared/utils/operationsFormat";
import { ColumnHeader, FieldLabel, HeaderButton, ListPage, ListPageHeader, ListTable, ListTabs, Panel } from "../components/ListPageKit";

const SECTION_LABEL = {
  overview: "Platform overview", organizations: "Organizations", subscriptions: "Subscriptions", payments: "Payments", revenue: "Revenue",
  students: "Students", mentors: "Mentors", employees: "Employees", courses: "Courses", batches: "Batches", features: "Feature usage",
  support: "Support tickets", monitoring: "Activity monitoring",
};
const EXPORT_FOR = { overview: "organizations", organizations: "organizations", subscriptions: "subscriptions", payments: "payments", revenue: "revenue",
  students: "students", mentors: "mentors", employees: "employees", courses: "courses", batches: "batches", features: "features", support: "support", monitoring: "monitoring" };
const EMPTY = { from: "", to: "", organizationId: "", organizationStatus: "", planId: "", subscriptionStatus: "", paymentStatus: "" };
const EXPORTS = [
  { format: "csv", label: "CSV", Icon: FileText },
  { format: "xlsx", label: "Excel", Icon: FileSpreadsheet },
  { format: "pdf", label: "PDF", Icon: Download },
];

// Icon and accent for a metric card, picked from words in its label (labels come from the server).
const METRIC_LOOKS = [
  [/suspend/i, PauseCircle, "red"],
  [/reject|fail|cancel/i, XCircle, "red"],
  [/archiv/i, Archive, "navy"],
  [/new |new$|this month/i, PlusCircle, "blue"],
  [/pending|waiting|overdue/i, Clock, "orange"],
  [/active|live/i, CheckCircle2, "green"],
  [/collect|revenue|payment|amount|₹|paid|mrr|arr/i, IndianRupee, "teal"],
  [/subscri/i, Repeat, "purple"],
  [/organi[sz]ation|institute/i, Building2, "navy"],
  [/student/i, Users, "blue"],
  [/mentor/i, UserCheck, "purple"],
  [/employee|staff/i, Briefcase, "cyan"],
  [/course/i, BookOpen, "orange"],
  [/batch/i, Layers, "teal"],
  [/ticket|support/i, LifeBuoy, "red"],
  [/feature|usage/i, Sparkles, "purple"],
  [/sign|login|activity|event/i, Activity, "cyan"],
];
const metricLook = (label) => {
  const hit = METRIC_LOOKS.find(([re]) => re.test(label));
  return hit ? { Icon: hit[1], accent: hit[2] } : { Icon: BarChart3, accent: "blue" };
};

// Column header icon and colour by value format.
const COLUMN_LOOKS = {
  currency: [IndianRupee, "text-emerald-700 dark:text-emerald-300"],
  number: [Hash, "text-blue-700 dark:text-blue-300"],
  percent: [Percent, "text-violet-700 dark:text-violet-300"],
  minutes: [Clock, "text-amber-700 dark:text-amber-300"],
  date: [CalendarDays, "text-sky-700 dark:text-sky-300"],
};
const NUMERIC = ["number", "currency", "percent", "minutes"];

const FILTER_NAMES = { from: "From", to: "To", organizationId: "Organization", organizationStatus: "Org status", planId: "Plan", subscriptionStatus: "Subscription", paymentStatus: "Payment" };

/** Card frame for charts, matching the Super Admin panels. */
function ChartFrame({ title, description, children }) {
  return <Panel title={title} description={description} Icon={LineChart} tone="blue">{children}</Panel>;
}

function ReportTableView({ table }) {
  return (
    <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
      <div className="flex items-start gap-3 p-5">
        <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-violet-50 text-violet-600 dark:bg-violet-500/15 dark:text-violet-300"><Table2 className="h-5 w-5" aria-hidden="true" /></span>
        <div className="min-w-0">
          <h2 className="text-lg font-bold text-[#0B1F4D] dark:text-white">{table.title}</h2>
          {table.note && <p className="mt-0.5 text-sm text-slate-600 dark:text-slate-400">{table.note}</p>}
        </div>
        <span className="ml-auto shrink-0 rounded-full bg-slate-100 px-2.5 py-1 text-xs font-bold text-slate-600 dark:bg-slate-800 dark:text-slate-300">{table.rows.length} rows</span>
      </div>
      {table.rows.length === 0 ? <EmptyPanel title="Nothing to show" text="No records match these filters." /> : (
        <ListTable minWidth={Math.max(640, table.columns.length * 150)}
          head={table.columns.map((c) => {
            const [Icon, tone] = COLUMN_LOOKS[c.format] ?? [Type, undefined];
            return <ColumnHeader key={c.key} label={c.label} Icon={Icon} tone={tone} align={NUMERIC.includes(c.format) ? "right" : "left"} />;
          })}>
          {table.rows.map((r, i) => (
            <tr key={i} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
              {table.columns.map((c, ci) => (
                <td key={c.key} className={`px-5 py-3.5 ${NUMERIC.includes(c.format) ? "text-right tabular-nums" : ""} ${ci === 0 ? "font-semibold text-[#0B1F4D] dark:text-white" : "text-slate-700 dark:text-slate-300"} ${c.key === "flags" && r[c.key] ? "!text-amber-700 dark:!text-amber-300" : ""}`}>
                  {formatValue(r[c.key], c.format)}
                </td>
              ))}
            </tr>
          ))}
        </ListTable>
      )}
    </section>
  );
}

/** Platform reports and analytics from live database figures, with CSV, Excel and PDF exports. */
export default function SuperAdminReports() {
  const [params, setParams] = useSearchParams();
  const [options, setOptions] = useState(null);
  const [draft, setDraft] = useState(EMPTY);
  const [filters, setFilters] = useState(EMPTY);
  const [state, setState] = useState({ loading: true, error: "", report: null });
  const [exporting, setExporting] = useState("");
  const section = params.get("section") || "overview";

  useEffect(() => {
    reportsApi.options().then(setOptions, (e) => setState({ loading: false, error: operationsError(e, "Reports could not be loaded.").message, report: null }));
  }, []);

  const allowed = options?.sections ?? [];
  const active = allowed.includes(section) ? section : allowed[0];
  const key = `${active}|${JSON.stringify(filters)}`;

  const load = useCallback(() => {
    const [s, f] = [key.split("|")[0], JSON.parse(key.slice(key.indexOf("|") + 1))];
    if (!s || s === "undefined") return Promise.resolve();
    return reportsApi.get(s, f).then((report) => setState({ loading: false, error: "", report }),
      (e) => setState({ loading: false, error: operationsError(e, "This report could not be loaded.").message, report: null }));
  }, [key]);

  useEffect(() => {
    // Reload when the section or applied filters change.
    if (options) load();
  }, [load, options]);

  const exportAs = async (format) => {
    const type = EXPORT_FOR[active];
    setExporting(format);
    try {
      await reportsApi.export(type, format, filters);
      toast.success("Export downloaded. It's recorded in the audit log.");
    } catch (e) {
      toast.error(operationsError(e, "The export failed.").message);
    } finally {
      setExporting("");
    }
  };

  const r = state.report;
  const canExport = options?.exports?.includes(EXPORT_FOR[active]);
  const activeFilters = Object.entries(filters).filter(([, v]) => v).length;
  const field = "mt-1.5 h-11 w-full rounded-xl border border-slate-300 bg-white px-3 text-sm text-slate-800 outline-none transition focus:border-orange-400 focus:ring-2 focus:ring-orange-100 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100 dark:focus:ring-orange-500/20";
  const set = (k) => (e) => setDraft({ ...draft, [k]: e.target.value });
  const choice = (k, label, items) => (
    <label className="block"><FieldLabel>{label}</FieldLabel>
      <select value={draft[k]} onChange={set(k)} className={field}>
        <option value="">All</option>{items.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
      </select>
    </label>
  );
  const plain = (list) => list.map((s) => ({ value: s, label: s }));

  return (
    <ListPage>
      <ListPageHeader title="Reports & Analytics" subtitle="Live figures from the platform database. Each report explains how its numbers are calculated."
        actions={<>
          <HeaderButton onClick={() => { setState((s) => ({ ...s, loading: true })); load(); }}><RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh</HeaderButton>
          {canExport && EXPORTS.map(({ format, label, Icon }) => (
            <HeaderButton key={format} primary={format === "xlsx"} disabled={Boolean(exporting)} onClick={() => exportAs(format)} aria-label={`Export as ${label}`}>
              {exporting === format ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Icon className="h-4 w-4" aria-hidden="true" />} {label}
            </HeaderButton>
          ))}
        </>} />

      {!options ? (state.error ? <Panel><ErrorPanel message={state.error} /></Panel> : <LoadingPanel />) : (
        <>
          <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
            <ListTabs label="Report sections" value={active} className="border-b border-slate-100 px-4 pt-3 dark:border-slate-800"
              tabs={allowed.map((s) => ({ value: s, label: SECTION_LABEL[s] ?? s }))}
              onChange={(s) => { setState((x) => ({ ...x, loading: true })); setParams({ section: s }); }} />
            <form className="p-5" onSubmit={(e) => { e.preventDefault(); setState((x) => ({ ...x, loading: true })); setFilters(draft); }}>
              <div className="mb-4 flex flex-wrap items-center gap-2">
                <Filter className="h-4 w-4 text-orange-500" aria-hidden="true" />
                <h2 className="text-base font-bold text-[#0B1F4D] dark:text-white">Filters</h2>
                {activeFilters > 0 && <span className="rounded-full bg-orange-500 px-2 py-0.5 text-[11px] font-bold text-white">{activeFilters} applied</span>}
              </div>
              <div className="grid grid-cols-2 gap-x-3 gap-y-4 lg:grid-cols-4 2xl:grid-cols-7">
                <label className="block"><FieldLabel>From</FieldLabel><input type="date" value={draft.from} onChange={set("from")} className={field} /></label>
                <label className="block"><FieldLabel>To</FieldLabel><input type="date" value={draft.to} onChange={set("to")} className={field} /></label>
                {choice("organizationId", "Organization", options.organizations.map((o) => ({ value: o.id, label: o.name })))}
                {choice("organizationStatus", "Org status", plain(options.organizationStatuses))}
                {choice("planId", "Plan", options.plans.map((p) => ({ value: p.id, label: p.name })))}
                {choice("subscriptionStatus", "Subscription", plain(options.subscriptionStatuses))}
                {choice("paymentStatus", "Payment", plain(options.paymentStatuses))}
              </div>
              <div className="mt-4 flex flex-wrap justify-end gap-2">
                <button type="button" onClick={() => { setDraft(EMPTY); setFilters(EMPTY); }}
                  className="inline-flex h-11 items-center gap-2 rounded-xl border border-slate-300 bg-white px-4 text-sm font-bold text-[#0B1F4D] hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-white">
                  <RotateCcw className="h-4 w-4" aria-hidden="true" /> Clear
                </button>
                <button type="submit" className="inline-flex h-11 items-center gap-2 rounded-xl bg-orange-500 px-5 text-sm font-bold text-white shadow-sm hover:bg-orange-600">
                  <Filter className="h-4 w-4" aria-hidden="true" /> Apply filters
                </button>
              </div>
            </form>
          </section>

          {state.error && !r ? <Panel><ErrorPanel message={state.error} onRetry={load} /></Panel> : !r ? <LoadingPanel text="Calculating…" /> : (
            <div className={`space-y-5 ${state.loading ? "opacity-60" : ""}`} aria-busy={state.loading}>
              <div className="flex flex-wrap items-end justify-between gap-3">
                <h2 className="flex items-center gap-2.5 text-2xl font-extrabold tracking-tight text-[#0B1F4D] dark:text-white">
                  <BarChart3 className="h-6 w-6 text-orange-500" aria-hidden="true" />{r.title}
                </h2>
                <div className="flex flex-wrap items-center gap-2 text-xs">
                  <span className="inline-flex items-center gap-1.5 rounded-full bg-slate-100 px-2.5 py-1 font-semibold text-slate-600 dark:bg-slate-800 dark:text-slate-300">
                    <Clock className="h-3.5 w-3.5" aria-hidden="true" /> Generated {formatDateTime(r.generatedAt)}
                  </span>
                  {Object.entries(r.appliedFilters).map(([k, v]) => (
                    <span key={k} className="inline-flex items-center gap-1.5 rounded-full bg-blue-50 px-2.5 py-1 font-semibold text-blue-700 dark:bg-blue-500/15 dark:text-blue-300">
                      {/range|date/i.test(k) && <CalendarRange className="h-3.5 w-3.5" aria-hidden="true" />}{FILTER_NAMES[k] ?? k}: {v}
                    </span>
                  ))}
                </div>
              </div>

              {r.metrics.length > 0 && (
                <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-4">
                  {r.metrics.map((m) => {
                    const { Icon, accent } = metricLook(m.label);
                    return <KPI key={m.key} label={m.label} value={m.value === null ? "Not enough data" : formatValue(m.value, m.format)} description={m.note} icon={Icon} accent={accent} />;
                  })}
                </div>
              )}
              {r.charts.length > 0 && <div className="grid gap-5 xl:grid-cols-2">{r.charts.map((c) => <ReportChart key={c.key} chart={c} frame={ChartFrame} />)}</div>}
              {r.tables.map((t) => <ReportTableView key={t.key} table={t} />)}
              {r.notes.length > 0 && (
                <Panel title="How these figures are calculated" Icon={Info} tone="slate">
                  <ul className="space-y-2 text-sm text-slate-700 dark:text-slate-300">
                    {r.notes.map((n) => <li key={n} className="flex gap-2.5"><span aria-hidden="true" className="mt-2 h-1.5 w-1.5 shrink-0 rounded-full bg-orange-500" />{n}</li>)}
                  </ul>
                </Panel>
              )}
            </div>
          )}
        </>
      )}
    </ListPage>
  );
}
