import { useCallback, useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import {
  BadgeIndianRupee, Building2, CalendarCheck, CheckCircle2, Clock3, Eye, Hash, Image, Layers, ListChecks, ReceiptText, RefreshCw, Search,
  Send, ShieldCheck, Wallet, XCircle,
} from "lucide-react";
import KPI from "@/components/common/KPI";
import { EmptyPanel, ErrorPanel, LoadingPanel, StatusPill } from "@shared/components/billing/BillingUi";
import { ProofDialog, RejectDialog, VerifyDialog } from "../components/PlatformPaymentDialogs";
import { ColumnHeader, HeaderButton, ListPage, ListPageHeader, ListPager, ListTable, ListTabs } from "../components/ListPageKit";
import { ROUTES } from "@shared/constants/routeConstants";
import { billingError, platformPaymentsApi } from "@shared/services/subscriptionBillingApi";
import { formatDate, formatDateTime, money, PAYMENT_STATUS } from "@shared/utils/billingFormat";

const PAGE_SIZE = 20;
const TABS = [
  { value: "PendingVerification", label: "Pending verification" },
  { value: "Verified", label: "Verified" },
  { value: "Rejected", label: "Rejected" },
  { value: "", label: "All payments" },
];

/** Round outlined icon button for row actions. */
function IconButton({ label, onClick, children, tone = "text-slate-600 dark:text-slate-300" }) {
  return (
    <button type="button" title={label} aria-label={label} onClick={onClick}
      className={`grid h-9 w-9 place-items-center rounded-full border border-slate-200 bg-white transition hover:border-slate-400 hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:hover:bg-slate-800 ${tone}`}>{children}</button>
  );
}

/** Kini EduHub subscription payments (never student course fees). */
export default function SuperAdminPlatformPayments() {
  const navigate = useNavigate();
  const [status, setStatus] = useState("PendingVerification");
  const [query, setQuery] = useState("");
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [dialog, setDialog] = useState(null); // { kind: proof|verify|reject, payment }

  useEffect(() => {
    const t = window.setTimeout(() => { setSearch(query.trim()); setPage(1); }, 350);
    return () => window.clearTimeout(t);
  }, [query]);

  const load = useCallback(async () => {
    await platformPaymentsApi.list({ status, search, page, pageSize: PAGE_SIZE })
      .then((data) => setState({ loading: false, error: "", data }),
        (e) => setState((s) => ({ ...s, loading: false, error: billingError(e, "Payments could not be loaded.").message })));
  }, [status, search, page]);

  useEffect(() => {
    // Load on tab, search or page change.
    load();
  }, [load]);

  const counts = state.data?.counts ?? {};
  const all = Object.values(counts).reduce((a, b) => a + Number(b || 0), 0);
  const rows = state.data?.data ?? [];
  const done = () => { setDialog(null); load(); };
  const show = (s) => { setStatus(s); setPage(1); };
  const tabs = TABS.map((t) => ({ ...t, count: t.value ? counts[t.value] ?? 0 : all, highlight: t.value === "PendingVerification" }));

  return (
    <ListPage>
      <ListPageHeader title="Platform Payments" subtitle="Subscription payments to Kini EduHub. Verify each one against the bank account before it activates a plan."
        actions={<HeaderButton onClick={load} disabled={state.loading}><RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh</HeaderButton>} />

      {state.data && (
        <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
          <KPI label="Pending verification" value={counts.PendingVerification ?? 0} description="Check against the bank account" icon={Clock3} accent="orange" onClick={() => show("PendingVerification")} />
          <KPI label="Verified" value={counts.Verified ?? 0} description="Plan activated" icon={ShieldCheck} accent="green" onClick={() => show("Verified")} />
          <KPI label="Rejected" value={counts.Rejected ?? 0} description="Returned to the institute" icon={XCircle} accent="red" onClick={() => show("Rejected")} />
          <KPI label="All payments" value={all} description="Every status" icon={Wallet} accent="navy" onClick={() => show("")} />
        </div>
      )}

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <ListTabs label="Payment status" tabs={tabs} value={status} onChange={show} className="border-b border-slate-100 px-4 pt-3 dark:border-slate-800" />
        <div className="p-4">
          <label className="relative block">
            <span className="sr-only">Search payments</span>
            <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
            <input value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Search by UTR, organization, code or order number"
              className="h-11 w-full rounded-xl border border-slate-300 bg-white pl-10 pr-3 text-[15px] outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950" />
          </label>
        </div>

        {state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading && !state.data ? <LoadingPanel text="Loading payments…" /> : !rows.length ? (
          <EmptyPanel title={status === "PendingVerification" && !search ? "Nothing to verify" : "No payments found"} text={status === "PendingVerification" && !search ? "New subscription payments appear here as soon as an institute submits them." : undefined} />
        ) : (
          <div className={state.loading ? "opacity-60" : ""} aria-busy={state.loading}>
            <ListTable minWidth={1320} head={<>
              <ColumnHeader label="ID" Icon={Hash} tone="text-slate-600 dark:text-slate-300" />
              <ColumnHeader label="Organization" Icon={Building2} tone="text-[#0B1F4D] dark:text-white" />
              <ColumnHeader label="Plan" Icon={Layers} tone="text-violet-700 dark:text-violet-300" />
              <ColumnHeader label="Amount" Icon={BadgeIndianRupee} tone="text-emerald-700 dark:text-emerald-300" align="right" />
              <ColumnHeader label="UTR" Icon={ReceiptText} tone="text-slate-700 dark:text-slate-200" />
              <ColumnHeader label="Paid on" Icon={CalendarCheck} tone="text-sky-700 dark:text-sky-300" />
              <ColumnHeader label="Submitted" Icon={Send} tone="text-blue-700 dark:text-blue-300" />
              <ColumnHeader label="Proof" Icon={Image} tone="text-amber-700 dark:text-amber-300" />
              <ColumnHeader label="Status" Icon={ListChecks} tone="text-teal-700 dark:text-teal-300" />
              <ColumnHeader label="Actions" align="right" />
            </>}>
              {rows.map((p) => {
                const mismatch = Number(p.amount) !== Number(p.expectedAmount);
                return (
                  <tr key={p.paymentId} className="align-top hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                    <td className="px-5 py-4 font-mono text-sm text-slate-500">#{p.paymentId}</td>
                    <td className="px-5 py-4">
                      <p className="font-bold text-[#0B1F4D] dark:text-white">{p.organizationName}</p>
                      <p className="mt-0.5 font-mono text-xs text-slate-500">{p.organizationCode}
                        {p.organizationStatus !== "Active" && <span className="ml-1.5 rounded-full bg-amber-50 px-1.5 py-0.5 font-sans text-[11px] font-bold text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">{p.organizationStatus}</span>}
                      </p>
                    </td>
                    <td className="px-5 py-4">
                      <p className="font-semibold text-slate-800 dark:text-slate-100">{p.planName}</p>
                      <p className="mt-0.5 text-xs text-slate-500">{p.kind} · {p.billingCycle}</p>
                    </td>
                    <td className="px-5 py-4 text-right">
                      <p className="font-bold tabular-nums text-[#0B1F4D] dark:text-white">{money(p.amount, p.currency)}</p>
                      {mismatch && <p className="mt-1 inline-block rounded-full bg-rose-50 px-2 py-0.5 text-[11px] font-bold text-rose-700 dark:bg-rose-500/15 dark:text-rose-300">Expected {money(p.expectedAmount, p.currency)}</p>}
                    </td>
                    <td className="px-5 py-4 font-mono text-sm text-slate-700 dark:text-slate-300">{p.utr}</td>
                    <td className="whitespace-nowrap px-5 py-4 text-slate-700 dark:text-slate-300">{formatDate(p.paidOn)}</td>
                    <td className="whitespace-nowrap px-5 py-4 text-slate-500">{formatDateTime(p.submittedAt)}</td>
                    <td className="px-5 py-4">{p.hasProof
                      ? <button type="button" onClick={() => setDialog({ kind: "proof", payment: p })} className="inline-flex items-center gap-1.5 rounded-full border border-slate-200 bg-white px-3 py-1.5 text-xs font-bold text-[#0B1F4D] hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-white"><Image className="h-3.5 w-3.5" aria-hidden="true" /> View</button>
                      : <span className="rounded-full bg-blue-50 px-2.5 py-1 text-[11px] font-bold text-blue-700 dark:bg-blue-500/10 dark:text-blue-300" title="Detected by the YOUPI gateway; no screenshot">YOUPI</span>}</td>
                    <td className="px-5 py-4"><StatusPill value={p.status} map={PAYMENT_STATUS} />{p.rejectionReason && <p className="mt-1.5 max-w-[200px] text-xs text-slate-500">{p.rejectionReason}</p>}</td>
                    <td className="px-5 py-4">
                      <div className="flex justify-end gap-2">
                        <IconButton label={`Payment ${p.paymentId} details`} onClick={() => navigate(ROUTES.SUPER_ADMIN.PAYMENT_DETAILS.replace(":paymentId", String(p.paymentId)))}><Eye className="h-4 w-4" /></IconButton>
                        {p.status === "PendingVerification" && <>
                          <IconButton label={`Verify payment ${p.paymentId}`} onClick={() => setDialog({ kind: "verify", payment: p })} tone="text-emerald-600 dark:text-emerald-400"><CheckCircle2 className="h-4 w-4" /></IconButton>
                          <IconButton label={`Reject payment ${p.paymentId}`} onClick={() => setDialog({ kind: "reject", payment: p })} tone="text-rose-600 dark:text-rose-400"><XCircle className="h-4 w-4" /></IconButton>
                        </>}
                      </div>
                    </td>
                  </tr>
                );
              })}
            </ListTable>
          </div>
        )}
        <ListPager page={page} pageSize={PAGE_SIZE} total={state.data?.totalRecords ?? 0} onPage={setPage} loading={state.loading} noun="payments" />
      </section>

      {dialog?.kind === "proof" && <ProofDialog payment={dialog.payment} onClose={() => setDialog(null)} />}
      {dialog?.kind === "verify" && <VerifyDialog payment={dialog.payment} onClose={() => setDialog(null)} onDone={done} />}
      {dialog?.kind === "reject" && <RejectDialog payment={dialog.payment} onClose={() => setDialog(null)} onDone={done} />}
    </ListPage>
  );
}
