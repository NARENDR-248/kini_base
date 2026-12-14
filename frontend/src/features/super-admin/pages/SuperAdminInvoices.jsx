import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import {
  BadgeCheck, BadgeIndianRupee, Building2, Calculator, CalendarCheck, CalendarDays, CalendarRange, CheckCircle2, CreditCard, Download, Eye,
  FileText, Landmark, Layers, Loader2, Mail, Percent, Printer, ReceiptText, RefreshCw, RotateCcw, Search, Tag, Wallet, X,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import { EmptyPanel, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { ColumnHeader, FieldLabel, HeaderButton, ListPage, ListPageHeader, ListPager, ListTable } from "../components/ListPageKit";
import { billingError, platformInvoicesApi } from "@shared/services/subscriptionBillingApi";
import { superAdminOrganizationsApi } from "@shared/services/organizationLifecycleApi";
import { formatDate, formatDateTime, money } from "@shared/utils/billingFormat";

const PAGE_SIZE = 20;
const EMPTY = { search: "", organizationId: "", from: "", to: "" };
const control = "mt-1.5 h-11 w-full rounded-xl border border-slate-300 bg-white px-3 text-[15px] text-slate-800 outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100";

/** Kini EduHub subscription invoices (separate from organizations' student invoices). */
export default function SuperAdminInvoices() {
  const [query, setQuery] = useState("");
  const [filters, setFilters] = useState(EMPTY);
  const [page, setPage] = useState(1);
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [orgs, setOrgs] = useState([]);
  const [viewing, setViewing] = useState(null);
  const [busy, setBusy] = useState("");

  useEffect(() => {
    const t = window.setTimeout(() => { setFilters((f) => ({ ...f, search: query.trim() })); setPage(1); }, 350);
    return () => window.clearTimeout(t);
  }, [query]);

  const load = useCallback(async () => {
    await platformInvoicesApi.list({ ...filters, page, pageSize: PAGE_SIZE })
      .then((data) => setState({ loading: false, error: "", data }),
        (e) => setState((s) => ({ ...s, loading: false, error: billingError(e, "Invoices could not be loaded.").message })));
  }, [filters, page]);

  useEffect(() => {
    // Load on filter or page change.
    load();
  }, [load]);

  useEffect(() => {
    superAdminOrganizationsApi.list({ pageSize: 100, sortBy: "name", sortDir: "asc" }).then((d) => setOrgs(d?.data ?? []), () => setOrgs([]));
  }, []);

  const set = (k, v) => { setFilters((f) => ({ ...f, [k]: v })); setPage(1); };
  const act = async (key, fn, success) => {
    setBusy(key);
    try { await fn(); if (success) toast.success(success); } catch (e) { toast.error(billingError(e).message); } finally { setBusy(""); }
  };
  const rows = state.data?.data ?? [];
  const filtered = Boolean(filters.organizationId || filters.from || filters.to || filters.search);

  return (
    <ListPage>
      <ListPageHeader title="Platform Invoices" subtitle="Invoices Kini EduHub issued for verified subscription payments. Each keeps the price and details of its purchase."
        actions={<>
          <HeaderButton onClick={load} disabled={state.loading}><RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh</HeaderButton>
          <HeaderButton primary disabled={!state.data?.totalRecords || busy === "export"} onClick={() => act("export", () => platformInvoicesApi.exportCsv(filters), "Export downloaded")}>
            {busy === "export" ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Download className="h-4 w-4" aria-hidden="true" />} Export CSV
          </HeaderButton>
        </>} />

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <div className="grid grid-cols-2 gap-x-3 gap-y-4 border-b border-slate-100 p-4 lg:grid-cols-[minmax(0,2fr)_minmax(0,1.3fr)_minmax(0,1fr)_minmax(0,1fr)_auto] lg:items-end dark:border-slate-800">
          <label className="col-span-2 block lg:col-span-1">
            <FieldLabel>Search</FieldLabel>
            <span className="relative block">
              <Search className="pointer-events-none absolute left-3.5 top-[calc(50%+3px)] h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
              <input value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Invoice number, organization or UTR" aria-label="Search invoices" className={`${control} pl-10`} />
            </span>
          </label>
          <label className="col-span-2 block lg:col-span-1"><FieldLabel>Organization</FieldLabel>
            <select value={filters.organizationId} onChange={(e) => set("organizationId", e.target.value)} className={control}>
              <option value="">All organizations</option>
              {orgs.map((o) => <option key={o.organizationId} value={o.organizationId}>{o.organizationName}</option>)}
            </select>
          </label>
          <label className="block"><FieldLabel>From</FieldLabel><input type="date" value={filters.from} onChange={(e) => set("from", e.target.value)} className={control} /></label>
          <label className="block"><FieldLabel>To</FieldLabel><input type="date" value={filters.to} min={filters.from || undefined} onChange={(e) => set("to", e.target.value)} className={control} /></label>
          <button type="button" disabled={!filtered} onClick={() => { setQuery(""); setFilters(EMPTY); setPage(1); }}
            className="col-span-2 inline-flex h-11 items-center justify-center gap-2 rounded-xl border border-slate-300 bg-white px-4 lg:col-span-1 text-sm font-bold text-[#0B1F4D] hover:border-slate-400 disabled:opacity-40 dark:border-slate-700 dark:bg-slate-900 dark:text-white">
            <RotateCcw className="h-4 w-4" aria-hidden="true" /> Clear
          </button>
        </div>

        {state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading && !state.data ? <LoadingPanel text="Loading invoices…" /> : !rows.length ? (
          <EmptyPanel title={filtered ? "No invoices match" : "No invoices"} text={filtered ? "Try other filters or clear them." : "An invoice is issued automatically when a subscription payment is verified and the plan starts."} />
        ) : (
          <div className={state.loading ? "opacity-60" : ""} aria-busy={state.loading}>
            <ListTable minWidth={1240} head={<>
              <ColumnHeader label="Invoice" Icon={FileText} tone="text-[#0B1F4D] dark:text-white" />
              <ColumnHeader label="Date" Icon={CalendarDays} tone="text-sky-700 dark:text-sky-300" />
              <ColumnHeader label="Organization" Icon={Building2} tone="text-blue-700 dark:text-blue-300" />
              <ColumnHeader label="Plan" Icon={Layers} tone="text-violet-700 dark:text-violet-300" />
              <ColumnHeader label="Period" Icon={CalendarRange} tone="text-amber-700 dark:text-amber-300" />
              <ColumnHeader label="Total" Icon={BadgeIndianRupee} tone="text-emerald-700 dark:text-emerald-300" align="right" />
              <ColumnHeader label="UTR" Icon={ReceiptText} tone="text-slate-700 dark:text-slate-200" />
              <ColumnHeader label="Actions" align="right" />
            </>}>
              {rows.map((i) => (
                <tr key={i.invoiceId} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                  <td className="px-5 py-4">
                    <button type="button" onClick={() => setViewing(i)} className="whitespace-nowrap font-mono font-bold text-[#0B1F4D] hover:text-orange-600 dark:text-white">{i.invoiceNumber}</button>
                  </td>
                  <td className="whitespace-nowrap px-5 py-4 text-slate-700 dark:text-slate-300">{formatDate(i.issuedAt)}</td>
                  <td className="px-5 py-4">
                    <p className="font-bold text-[#0B1F4D] dark:text-white">{i.buyerName}</p>
                    <p className="mt-0.5 font-mono text-xs text-slate-500">{i.buyerCode}</p>
                  </td>
                  <td className="px-5 py-4">
                    <p className="font-semibold text-slate-800 dark:text-slate-100">{i.planName}</p>
                    <p className="mt-0.5 text-xs text-slate-500">{i.billingCycle}</p>
                  </td>
                  <td className="whitespace-nowrap px-5 py-4 text-slate-700 dark:text-slate-300">{formatDate(i.periodStart)} – {formatDate(i.periodEnd)}</td>
                  <td className="px-5 py-4 text-right font-bold tabular-nums text-[#0B1F4D] dark:text-white">{money(i.totalAmount, i.currency)}</td>
                  <td className="px-5 py-4 font-mono text-sm text-slate-700 dark:text-slate-300">{i.paymentReference || "—"}</td>
                  <td className="px-5 py-4">
                    <div className="flex justify-end gap-2">
                      <Btn title="View" icon={Eye} onClick={() => setViewing(i)} />
                      <Btn title="Download PDF" icon={Download} tone="text-blue-600 dark:text-blue-400" busy={busy === `dl${i.invoiceId}`} onClick={() => act(`dl${i.invoiceId}`, () => platformInvoicesApi.download(i.invoiceId, i.invoiceNumber))} />
                      <Btn title="Print" icon={Printer} onClick={() => act(`pr${i.invoiceId}`, () => platformInvoicesApi.print(i.invoiceId))} />
                      <Btn title="Email to organization" icon={Mail} tone="text-orange-600 dark:text-orange-400" busy={busy === `em${i.invoiceId}`} onClick={() => act(`em${i.invoiceId}`, () => platformInvoicesApi.email(i.invoiceId).then(load), `Invoice emailed to ${i.buyerEmail || "the organization"}`)} />
                    </div>
                  </td>
                </tr>
              ))}
            </ListTable>
          </div>
        )}
        <ListPager page={page} pageSize={PAGE_SIZE} total={state.data?.totalRecords ?? 0} onPage={setPage} loading={state.loading} noun="invoices" />
      </section>

      <Modal open={Boolean(viewing)} onClose={() => setViewing(null)} size="lg" trapFocus ariaLabelledBy="invoice-view-title"
        bodyClassName="!p-4 sm:!p-5"
        hero={viewing && (
          <div className="flex shrink-0 items-center gap-4 bg-[#0B1F4D] px-5 py-4 text-white sm:px-6">
            <ReceiptText className="h-7 w-7 shrink-0" aria-hidden="true" />
            <span className="h-8 w-px shrink-0 bg-white/30" aria-hidden="true" />
            <h2 id="invoice-view-title" className="min-w-0 flex-1 break-words text-base font-bold leading-snug sm:text-xl">Invoice {viewing.invoiceNumber}</h2>
            <button type="button" onClick={() => setViewing(null)} aria-label="Close" className="grid h-9 w-9 shrink-0 place-items-center rounded-full transition hover:bg-white/10">
              <X className="h-5 w-5" />
            </button>
          </div>
        )}
        footer={viewing && <div className="flex flex-wrap justify-end gap-3">
          <button type="button" disabled={busy === "pv"} onClick={() => act("pv", () => platformInvoicesApi.print(viewing.invoiceId))}
            className="inline-flex h-11 items-center gap-2 rounded-full border border-[#0B1F4D] bg-white px-6 text-sm font-bold text-[#0B1F4D] transition hover:bg-slate-50 disabled:opacity-60 dark:border-slate-500 dark:bg-slate-900 dark:text-white">
            {busy === "pv" ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Printer className="h-4 w-4" aria-hidden="true" />} Print
          </button>
          <button type="button" disabled={busy === "dv"} onClick={() => act("dv", () => platformInvoicesApi.download(viewing.invoiceId, viewing.invoiceNumber))}
            className="inline-flex h-11 items-center gap-2 rounded-full bg-[#0B1F4D] px-6 text-sm font-bold text-white transition hover:bg-[#152c63] disabled:opacity-60">
            {busy === "dv" ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Download className="h-4 w-4" aria-hidden="true" />} Download PDF
          </button>
        </div>}>
        {viewing && (
          <div className="space-y-4">
            <div className="grid gap-4 sm:grid-cols-2">
              <Party icon={Landmark} label="From" name={viewing.sellerName} lines={[viewing.sellerAddress, viewing.sellerGstNumber && `GSTIN ${viewing.sellerGstNumber}`]} />
              <Party icon={FileText} label="Bill to" name={viewing.buyerName} code={viewing.buyerCode}
                lines={[viewing.buyerAddress, viewing.buyerGstNumber && `GSTIN ${viewing.buyerGstNumber}`]} />
            </div>
            <dl className="grid gap-px overflow-hidden rounded-2xl border border-slate-200 bg-slate-200 sm:grid-cols-2 lg:grid-cols-3 dark:border-slate-700 dark:bg-slate-700">
              <Detail icon={CalendarDays} label="Invoice date">{formatDate(viewing.issuedAt)}</Detail>
              <Detail icon={CalendarCheck} label="Plan">{viewing.planName} ({viewing.billingCycle})</Detail>
              <Detail icon={CalendarRange} label="Billing period">{formatDate(viewing.periodStart)} – {formatDate(viewing.periodEnd)}</Detail>
              <Detail icon={Wallet} label="Base amount">{money(viewing.baseAmount, viewing.currency)}</Detail>
              <Detail icon={Tag} label="Discount">{money(viewing.discountAmount, viewing.currency)}</Detail>
              <Detail icon={Percent} label={viewing.taxAmount > 0 ? `${viewing.taxLabel || "Tax"} (${viewing.taxPercent}%)` : "Tax"}>
                {viewing.taxAmount > 0 ? money(viewing.taxAmount, viewing.currency) : "Not applied"}
              </Detail>
              <Detail icon={Calculator} label="Total" strong>{money(viewing.totalAmount, viewing.currency)}</Detail>
              <Detail icon={CreditCard} label="Payment reference (UTR)"><span className="break-all font-mono">{viewing.paymentReference || "—"}</span></Detail>
              <Detail icon={viewing.status === "Paid" ? CheckCircle2 : BadgeCheck} label="Status" tone={viewing.status === "Paid" ? "green" : "slate"}>
                <span className={`inline-flex items-center gap-1.5 rounded-full px-3 py-1 text-sm font-bold ${viewing.status === "Paid" ? "bg-emerald-100 text-emerald-800 dark:bg-emerald-500/15 dark:text-emerald-300" : "bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-200"}`}>
                  {viewing.status === "Paid" && <CheckCircle2 className="h-4 w-4" aria-hidden="true" />}{viewing.status}
                </span>
                {viewing.emailedAt && <span className="mt-1 block text-xs font-medium text-slate-500">Emailed {formatDateTime(viewing.emailedAt)}</span>}
              </Detail>
            </dl>
          </div>
        )}
      </Modal>
    </ListPage>
  );
}

/** Seller / buyer card in the invoice view. */
function Party({ icon: Icon, label, name, code, lines }) {
  return (
    <section className="flex items-start gap-4 rounded-2xl border border-slate-200 bg-slate-50/60 p-4 sm:p-5 dark:border-slate-700 dark:bg-slate-800/40">
      <span className="grid h-14 w-14 shrink-0 place-items-center rounded-full bg-blue-100/70 text-[#1E3A8A] dark:bg-blue-500/15 dark:text-blue-200" aria-hidden="true">
        <Icon className="h-7 w-7" />
      </span>
      <div className="min-w-0">
        <h3 className="text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">{label}</h3>
        <p className="mt-0.5 break-words text-lg font-bold text-[#0B1F4D] dark:text-white">
          {name}{code && <span className="ml-1.5 font-mono text-xs font-normal text-slate-500">({code})</span>}
        </p>
        {lines.filter(Boolean).map((line) => <p key={line} className="text-sm text-slate-600 dark:text-slate-300">{line}</p>)}
      </div>
    </section>
  );
}

const DETAIL_TONES = {
  blue: "bg-blue-100/70 text-[#1E3A8A] dark:bg-blue-500/15 dark:text-blue-200",
  green: "bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300",
  slate: "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300",
};

/** One labelled figure in the invoice view's grid. */
function Detail({ icon: Icon, label, children, strong = false, tone = "blue" }) {
  return (
    <div className="flex items-center gap-3.5 bg-white px-4 py-3.5 last:sm:col-span-2 last:lg:col-span-1 dark:bg-slate-900">
      <span className={`grid h-11 w-11 shrink-0 place-items-center rounded-full ${DETAIL_TONES[tone]}`} aria-hidden="true">
        <Icon className="h-5 w-5" />
      </span>
      <div className="min-w-0">
        <dt className="text-xs font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400">{label}</dt>
        <dd className={`mt-0.5 font-bold text-[#0B1F4D] dark:text-white ${strong ? "text-lg" : "text-[15px]"}`}>{children}</dd>
      </div>
    </div>
  );
}

/** Round outlined icon button for row actions. */
function Btn({ title, icon: Icon, onClick, busy, tone = "text-slate-600 dark:text-slate-300" }) {
  return (
    <button type="button" title={title} aria-label={title} onClick={onClick} disabled={busy}
      className={`grid h-9 w-9 place-items-center rounded-full border border-slate-200 bg-white transition hover:border-slate-400 hover:bg-slate-50 disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900 dark:hover:bg-slate-800 ${tone}`}>
      {busy ? <Loader2 className="h-4 w-4 animate-spin" /> : <Icon className="h-4 w-4" />}
    </button>
  );
}
