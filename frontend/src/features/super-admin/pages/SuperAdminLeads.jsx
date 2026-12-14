import { useCallback, useEffect, useState } from "react";
import { CalendarDays, FileText, Info, Mail, Phone, RefreshCw, Search, Tag, User } from "lucide-react";
import { EmptyPanel, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { operationsError, platformLeadsApi } from "@shared/services/operationsApi";
import { formatDateTime } from "@shared/utils/billingFormat";
import { ColumnHeader, HeaderButton, ListPage, ListPageHeader, ListPager, ListTable, ListTabs } from "../components/ListPageKit";

const SOURCES = [
  { value: "", label: "All Leads" },
  { value: "platform-demo", label: "Demo Requests" },
  { value: "platform-contact", label: "Questions" },
];
const SOURCE_LABEL = { "platform-demo": "Demo request", "platform-contact": "Question" };
const SOURCE_TONE = {
  "platform-demo": "bg-blue-50 text-blue-700 dark:bg-blue-500/15 dark:text-blue-300",
  "platform-contact": "bg-amber-50 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300",
};
const PAGE_SIZE = 20;

/**
 * Kini EduHub's own leads: "Book a demo" and questions sent from the public /platform page.
 * Read-only. Institute website enquiries are the institute's and never appear here.
 */
export default function SuperAdminLeads() {
  const [source, setSource] = useState("");
  const [draft, setDraft] = useState("");
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [open, setOpen] = useState(null);
  const [state, setState] = useState({ loading: true, error: "", data: null });

  const key = JSON.stringify({ source, search, page, pageSize: PAGE_SIZE });
  const load = useCallback(() => {
    setState((s) => ({ ...s, loading: true }));
    return platformLeadsApi.list(JSON.parse(key)).then(
      (data) => setState({ loading: false, error: "", data }),
      (e) => setState({ loading: false, error: operationsError(e, "Leads could not be loaded.").message, data: null }));
  }, [key]);

  useEffect(() => {
    const t = setTimeout(load, 0);
    return () => clearTimeout(t);
  }, [load]);

  const rows = state.data?.data ?? [];
  const total = state.data?.totalRecords ?? 0;
  const submit = (event) => {
    event.preventDefault();
    setPage(1);
    if (draft.trim() === search) load();
    else setSearch(draft.trim());
  };
  // Only the selected tab knows its count (the list API returns one total).
  const tabs = SOURCES.map((s) => ({ ...s, count: s.value === source && !state.loading && total > 0 ? total : undefined }));

  return (
    <ListPage>
      <ListPageHeader title="Leads" subtitle="Demo requests and questions sent from the Kini EduHub website (/platform)."
        actions={<HeaderButton onClick={load}><RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh</HeaderButton>} />

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <ListTabs label="Lead type" tabs={tabs} value={source} className="border-b border-slate-100 px-4 pt-3 dark:border-slate-800"
          onChange={(v) => { setPage(1); setOpen(null); setSource(v); }} />

        <form onSubmit={submit} className="flex flex-wrap gap-3 p-4">
          <label className="relative min-w-[220px] flex-1">
            <span className="sr-only">Search leads</span>
            <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
            <input value={draft} onChange={(e) => setDraft(e.target.value)} placeholder="Name, email, mobile or institute"
              className="h-11 w-full rounded-xl border border-slate-300 bg-white pl-10 pr-3 text-[15px] outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950" />
          </label>
          <button type="submit" className="inline-flex h-11 items-center gap-2 rounded-xl bg-[#0B1F4D] px-6 text-[15px] font-bold text-white transition hover:bg-[#13306e]">
            <Search className="h-4 w-4" aria-hidden="true" /> Search
          </button>
        </form>

        {state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading && !state.data ? <LoadingPanel text="Loading leads…" /> : rows.length === 0 ? (
          <EmptyPanel title={search ? "No matching leads" : "No leads yet"} text={search ? "Try another name, email, mobile or institute." : "Requests from the Book a demo form on /platform appear here."} />
        ) : (
          <ListTable minWidth={960} head={<>
            <ColumnHeader label="Received" Icon={Mail} tone="text-violet-600 dark:text-violet-300" />
            <ColumnHeader label="Type" Icon={FileText} tone="text-blue-600 dark:text-blue-300" />
            <ColumnHeader label="Name" Icon={User} tone="text-blue-600 dark:text-blue-300" />
            <ColumnHeader label="Contact" Icon={Phone} tone="text-orange-500 dark:text-orange-300" />
            <ColumnHeader label="Subject" Icon={Tag} tone="text-emerald-600 dark:text-emerald-300" />
            <ColumnHeader label="Actions" align="center" tone="text-[#0B1F4D] dark:text-slate-200" />
          </>}>
            {rows.map((l) => (
              <LeadRow key={l.id} lead={l} open={open === l.id} onToggle={() => setOpen(open === l.id ? null : l.id)} />
            ))}
          </ListTable>
        )}
        <ListPager page={page} pageSize={PAGE_SIZE} total={total} loading={state.loading} onPage={(p) => { setOpen(null); setPage(p); }} />
      </section>
    </ListPage>
  );
}

function LeadRow({ lead, open, onToggle }) {
  return (
    <>
      <tr className="text-slate-800 transition hover:bg-slate-50/70 dark:text-slate-100 dark:hover:bg-slate-800/30">
        <td className="whitespace-nowrap px-5 py-4">
          <span className="inline-flex items-center gap-2.5"><CalendarDays className="h-4 w-4 text-slate-600 dark:text-slate-300" aria-hidden="true" />{formatDateTime(lead.createdAt)}</span>
        </td>
        <td className="px-5 py-4">
          <span className={`inline-flex whitespace-nowrap rounded-lg px-3 py-1 text-[15px] font-semibold ${SOURCE_TONE[lead.source] ?? "bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-200"}`}>{SOURCE_LABEL[lead.source] ?? lead.source}</span>
        </td>
        <td className="px-5 py-4 font-medium">{lead.name}</td>
        <td className="px-5 py-4">
          <a href={`mailto:${lead.email}`} className="flex items-center gap-2.5 hover:text-blue-600"><Mail className="h-4 w-4 shrink-0 text-slate-600 dark:text-slate-300" aria-hidden="true" />{lead.email}</a>
          <a href={`tel:+91${lead.mobile}`} className="mt-1 flex items-center gap-2.5 hover:text-blue-600"><Phone className="h-4 w-4 shrink-0 text-slate-600 dark:text-slate-300" aria-hidden="true" />{lead.mobile}</a>
        </td>
        <td className="max-w-[340px] px-5 py-4">{lead.subject}</td>
        <td className="px-5 py-4 text-center">
          <button type="button" onClick={onToggle} aria-expanded={open}
            className="inline-flex items-center gap-2 rounded-full border border-slate-400 bg-white px-4 py-2 text-[15px] font-semibold text-[#0B1F4D] transition hover:border-[#0B1F4D] dark:border-slate-600 dark:bg-slate-900 dark:text-white">
            <Info className="h-4 w-4" aria-hidden="true" /> {open ? "Hide" : "Details"}
          </button>
        </td>
      </tr>
      {open && (
        <tr className="bg-slate-50/70 dark:bg-slate-800/30">
          <td colSpan={6} className="px-5 py-4">
            <p className="text-xs font-bold uppercase tracking-wide text-slate-500">Message</p>
            <p className="mt-1 whitespace-pre-wrap text-slate-700 dark:text-slate-200">{lead.message || "No message."}</p>
          </td>
        </tr>
      )}
    </>
  );
}
