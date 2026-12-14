import { useCallback, useEffect, useId, useState } from "react";
import { useNavigate, useSearchParams } from "react-router-dom";
import { AlertCircle, ArrowLeftRight, ArrowRight, BookOpen, CalendarDays, Check, Coins, Copy, CreditCard, Download, Eye, FileText, Filter, Hourglass, RefreshCw, Search, TriangleAlert, Upload } from "lucide-react";
import toast from "react-hot-toast";
import Modal from "@shared/components/Modal";
import { getApiErrorMessage } from "@shared/services/apiServices";
import { courseService } from "@shared/services/courseService";
import { FINANCE_CHANGED_EVENT, getFinanceSummary, getPaymentHistory } from "@shared/services/financeService";
import UpiPaymentVerification from "@features/organization/components/upi/UpiPaymentVerification";

// Every figure on this page comes from the backend (organization taken from the
// signed-in user): GET /api/v1/organization/finance/summary and
// GET /api/v1/organization/payments. No demo or fallback records are shown.

const TAB_KEYS = { overview: "Overview", overdue: "Overdue Payments", upi: "UPI Payments", emi: "EMI Tracking", "fee-structure": "Fee Structure", coupons: "Coupons / Discounts", payments: "Student Payments", invoices: "Invoices / Receipts", "payment-history": "Payment History", pending: "Pending Payments" };
const keyFor = (label) => Object.entries(TAB_KEYS).find(([, value]) => value === label)?.[0] || "overview";
const money = (value) => `₹${Number(value || 0).toLocaleString("en-IN")}`;
const HISTORY_PAGE_SIZE = 10;
const STATUS_FILTERS = [["all", "All"], ["Verified", "Verified"], ["PendingVerification", "Pending verification"], ["Rejected", "Rejected"]];

// Server timestamps are UTC without a zone marker.
const formatDate = (value, withTime = false) => {
  if (!value) return "—";
  const text = String(value);
  const date = new Date(/[zZ]|[+-]\d{2}:?\d{2}$/.test(text) || /^\d{4}-\d{2}-\d{2}$/.test(text) ? text : `${text}Z`);
  if (Number.isNaN(date.getTime())) return text;
  return new Intl.DateTimeFormat("en-IN", withTime ? { day: "numeric", month: "short", year: "numeric", hour: "numeric", minute: "2-digit" } : { day: "numeric", month: "short", year: "numeric" }).format(date);
};

const STATUS_STYLE = {
  verified: "bg-[#DDF6E8] text-[#0B7A47]",
  paid: "bg-[#DDF6E8] text-[#0B7A47]",
  "partially paid": "bg-[#E3EEFF] text-[#1554C0]",
  pendingverification: "bg-[#FDEBC8] text-[#8A5A00]",
  pending: "bg-[#FDEBC8] text-[#8A5A00]",
  rejected: "bg-[#FDE2E2] text-[#C81E1E]",
  overdue: "bg-[#FDE2E2] text-[#C81E1E]",
};
const POSITIVE_STATUS = new Set(["verified", "paid"]);
const statusLabel = (status) => (String(status) === "PendingVerification" ? "Pending verification" : String(status || "—"));
const StatusPill = ({ status }) => {
  const key = String(status).toLowerCase();
  return <span className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-3 py-1 text-xs font-bold ${STATUS_STYLE[key] ?? "bg-slate-100 text-slate-700"}`}>{POSITIVE_STATUS.has(key) && <Check className="h-3.5 w-3.5" aria-hidden="true"/>}{statusLabel(status)}</span>;
};

const AVATAR_COLORS = ["#3B82F6", "#8B5CF6", "#F97316", "#10B981", "#EC4899", "#0EA5E9", "#6366F1", "#14B8A6"];
const avatarColor = (name) => {
  const key = String(name ?? "");
  let hash = 0;
  for (let i = 0; i < key.length; i += 1) hash = (hash * 31 + key.charCodeAt(i)) >>> 0;
  return AVATAR_COLORS[hash % AVATAR_COLORS.length];
};
const initialsOf = (name) => String(name ?? "").trim().split(/\s+/).filter(Boolean).slice(0, 2).map((part) => part[0]).join("").toUpperCase() || "?";

function useFinanceSummary() {
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [reloadKey, setReloadKey] = useState(0);
  const reload = useCallback(() => {
    setState((current) => ({ ...current, loading: true, error: "" }));
    setReloadKey((key) => key + 1);
  }, []);
  useEffect(() => {
    const controller = new AbortController();
    getFinanceSummary(controller.signal)
      .then((data) => setState({ loading: false, error: "", data }))
      .catch((error) => { if (!controller.signal.aborted) setState({ loading: false, error: getApiErrorMessage(error, "Unable to load finance data."), data: null }); });
    return () => controller.abort();
  }, [reloadKey]);
  // Refresh as soon as a payment is verified or rejected (UPI tab), without a page reload.
  useEffect(() => {
    window.addEventListener(FINANCE_CHANGED_EVENT, reload);
    return () => window.removeEventListener(FINANCE_CHANGED_EVENT, reload);
  }, [reload]);
  return { ...state, reload };
}

function usePaymentHistory({ status, search, page, enabled, refreshKey }) {
  const [state, setState] = useState({ loading: true, error: "", rows: [], total: 0 });
  useEffect(() => {
    if (!enabled) return undefined;
    const controller = new AbortController();
    const timer = window.setTimeout(() => {
      setState((current) => ({ ...current, loading: true, error: "" }));
      getPaymentHistory({ status, search, page, pageSize: HISTORY_PAGE_SIZE, signal: controller.signal })
        .then(({ rows, total }) => setState({ loading: false, error: "", rows, total }))
        .catch((error) => { if (!controller.signal.aborted) setState({ loading: false, error: getApiErrorMessage(error, "Unable to load payment history."), rows: [], total: 0 }); });
    }, search ? 300 : 0);
    return () => { window.clearTimeout(timer); controller.abort(); };
  }, [status, search, page, enabled, refreshKey]);
  return state;
}

function useCourses(enabled) {
  const [state, setState] = useState({ loading: true, error: "", rows: [] });
  useEffect(() => {
    if (!enabled) return undefined;
    let active = true;
    courseService.getCourses({ pageSize: 100 })
      .then((page) => { if (active) setState({ loading: false, error: "", rows: Array.isArray(page?.data) ? page.data : [] }); })
      .catch((error) => { if (active) setState({ loading: false, error: getApiErrorMessage(error, "Unable to load courses."), rows: [] }); });
    return () => { active = false; };
  }, [enabled]);
  return state;
}

const downloadCsv = (fileName, header, rows) => {
  const csv = [header, ...rows].map((row) => row.map((v) => `"${String(v ?? "").replaceAll('"', '""')}"`).join(",")).join("\n");
  const url = URL.createObjectURL(new Blob([csv], { type: "text/csv;charset=utf-8" }));
  const link = document.createElement("a"); link.href = url; link.download = fileName; document.body.appendChild(link); link.click(); link.remove(); setTimeout(() => URL.revokeObjectURL(url), 1000);
};

export default function FinanceManagement() {
  const [params, setParams] = useSearchParams();
  const navigate = useNavigate();
  const tabKey = Object.hasOwn(TAB_KEYS, params.get("tab")) ? params.get("tab") : "overview";
  const tab = TAB_KEYS[tabKey];
  const summary = useFinanceSummary();

  const isHistory = tabKey === "payments" || tabKey === "payment-history";
  const [statusFilter, setStatusFilter] = useState("all");
  const [search, setSearch] = useState(() => params.get("student") || "");
  const [page, setPage] = useState(1);
  const [refreshKey, setRefreshKey] = useState(0);
  useEffect(() => {
    const bump = () => setRefreshKey((key) => key + 1);
    window.addEventListener(FINANCE_CHANGED_EVENT, bump);
    return () => window.removeEventListener(FINANCE_CHANGED_EVENT, bump);
  }, []);
  const history = usePaymentHistory({ status: isHistory ? statusFilter : "PendingVerification", search: isHistory ? search : "", page: isHistory ? page : 1, enabled: isHistory || tabKey === "pending", refreshKey });
  const courses = useCourses(tabKey === "fee-structure");
  const [details, setDetails] = useState(null);
  // Overview only: narrows the recent payments already on screen.
  const [recentQuery, setRecentQuery] = useState("");
  const [recentCourse, setRecentCourse] = useState("all");
  const [recentStatus, setRecentStatus] = useState("all");
  const recentSearchId = useId();

  const selectTab = (label) => { const next = new URLSearchParams(params); next.set("tab", keyFor(label)); next.delete("student"); setParams(next); setPage(1); };
  const data = summary.data;

  const exportCsv = () => {
    if (isHistory) return downloadCsv(`payment-history-page-${page}.csv`, ["Student", "Course", "Amount", "Method", "UTR / Transaction ID", "Payment date", "Status"], history.rows.map((p) => [p.studentName, p.courseName, p.amount, p.method, p.transactionId, formatDate(p.reviewedAt || p.submittedAt), statusLabel(p.status)]));
    if (tabKey === "overdue") return downloadCsv("overdue-payments.csv", ["Invoice", "Student", "Course", "Balance", "Due date", "Days overdue"], (data?.overdueInvoices ?? []).map((i) => [i.invoiceNumber, i.studentName, i.courseName, i.balanceAmount, formatDate(i.dueDate), i.daysOverdue]));
    return downloadCsv("recent-payments.csv", ["Student", "Course", "Amount", "Method", "UTR / Transaction ID", "Payment date", "Status"], (data?.recentPayments ?? []).map((p) => [p.studentName, p.courseName, p.amount, p.paymentMethod, p.transactionId, formatDate(p.paidAt), p.status]));
  };

  const cards = [
    [Coins, "Total Collected", data ? money(data.totalCollected) : "—", "from-[#F6F2FF] to-white", "bg-[#EDE5FF] text-[#6D4AD6]"],
    [Hourglass, "Pending Amount", data ? money(data.pendingAmount) : "—", "from-[#FFF7EA] to-white", "bg-[#FDEBC8] text-[#D97706]"],
    [TriangleAlert, "Overdue Amount", data ? money(data.overdueAmount) : "—", "from-[#FFF3F3] to-white", "bg-[#FDE2E2] text-[#DC2626]"],
    [ArrowLeftRight, "Total Transactions", data ? data.totalTransactions.toLocaleString("en-IN") : "—", "from-[#F1F6FF] to-white", "bg-[#DCE9FD] text-[#1668E3]"],
  ];

  const recentAll = data?.recentPayments ?? [];
  const recentCourses = [...new Set(recentAll.map((p) => p.courseName).filter(Boolean))].sort((a, b) => a.localeCompare(b));
  const recentStatuses = [...new Set(recentAll.map((p) => String(p.status ?? "")).filter(Boolean))];
  const recentNeedle = recentQuery.trim().toLowerCase();
  const recentRows = recentAll.filter((p) =>
    (recentCourse === "all" || p.courseName === recentCourse)
    && (recentStatus === "all" || String(p.status) === recentStatus)
    && (!recentNeedle || [p.studentName, p.courseName, p.transactionId].some((value) => String(value ?? "").toLowerCase().includes(recentNeedle))));
  const recentFiltered = Boolean(recentNeedle) || recentCourse !== "all" || recentStatus !== "all";

  const content = () => {
    if (isHistory) return <PaymentHistory history={history} statusFilter={statusFilter} onStatus={(value) => { setStatusFilter(value); setPage(1); }} search={search} onSearch={(value) => { setSearch(value); setPage(1); }} page={page} onPage={setPage} onView={setDetails} />;
    if (tabKey === "fee-structure") return <FeeStructure courses={courses} />;
    if (tabKey === "pending") return <PendingPayments history={history} invoices={data?.pendingInvoices ?? []} summary={summary} onView={setDetails} onOpenUpi={() => selectTab(TAB_KEYS.upi)} />;
    if (tabKey === "overdue") return <OverdueInvoices summary={summary} />;
    if (tabKey === "emi") return <Notice title="No EMI plans" text="Installment plans are not recorded in the system yet, so there is nothing to track." />;
    if (tabKey === "coupons") return <Notice title="No coupons" text="No coupon or discount records exist in the system yet." />;
    if (tabKey === "invoices") return <div className="flex flex-col items-center px-5 py-12 text-center"><FileText className="h-10 w-10 text-blue-500"/><h3 className="mt-3 font-bold text-slate-900 dark:text-white">Invoices and receipts</h3><p className="mt-1 max-w-md text-sm text-slate-500">View, create, and download professionally branded PDF invoices.</p><button onClick={() => navigate("/organization/invoices?tab=invoice-list")} className="mt-4 rounded-xl bg-blue-600 px-4 py-2 text-sm font-bold text-white hover:bg-blue-700">Open invoices</button></div>;
    return <RecentPayments summary={summary} rows={recentRows} filtered={recentFiltered} onView={setDetails} onViewAll={() => selectTab(TAB_KEYS["payment-history"])} />;
  };

  const sectionTitle = tabKey === "overview" ? "Recent Payments" : tab;
  const sectionHint = tabKey === "overview" ? "Latest 5 verified or completed payments, newest first." : isHistory ? "All UPI payment records, newest first" : "From your organization's payment records";

  const filterField = "h-11 rounded-full border border-[#DCE4EE] bg-white text-sm font-bold text-[#0F2A4A] focus:border-[#1668E3] focus:outline-none dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100";

  return <main className="mx-auto w-full max-w-[1680px] space-y-4 overflow-x-hidden px-3 pb-6 sm:px-4 lg:px-5">
    <header className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-[#E6EDF6] bg-gradient-to-r from-[#F3F7FF] to-white px-5 py-4 shadow-[0_4px_16px_rgba(15,42,74,.05)] dark:border-slate-700 dark:from-slate-900 dark:to-slate-900">
      <div className="flex min-w-0 items-center gap-4">
        <span className="grid h-14 w-14 shrink-0 place-items-center rounded-2xl bg-[#DCE9FD] text-[#1668E3]" aria-hidden="true"><CreditCard className="h-7 w-7"/></span>
        <div className="min-w-0"><h1 className="text-[26px] font-extrabold leading-tight text-[#0F2A4A] dark:text-white">Fees & Payments</h1><p className="mt-1 text-sm text-[#475569] dark:text-slate-400">Track collections, dues, installments and receipts for this organization.</p></div>
      </div>
      <button onClick={exportCsv} disabled={tabKey === "upi"} className="inline-flex h-11 items-center gap-2 rounded-full border border-[#E2E8F0] bg-white px-5 text-sm font-bold text-[#0F2A4A] shadow-[0_2px_8px_rgba(15,42,74,.08)] transition hover:border-[#1668E3] hover:text-[#1668E3] disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"><Download className="h-4 w-4"/>Export CSV</button>
    </header>
    <nav aria-label="Fees and payments sections" className="flex gap-1 overflow-x-auto rounded-full border border-[#E6EDF6] bg-white p-1.5 shadow-[0_4px_16px_rgba(15,42,74,.05)] dark:border-slate-700 dark:bg-slate-900">{Object.values(TAB_KEYS).map((item) => <button key={item} onClick={() => selectTab(item)} aria-current={tab === item ? "page" : undefined} className={`h-10 shrink-0 whitespace-nowrap rounded-full px-5 text-sm font-bold transition ${tab === item ? "bg-[#1668E3] text-white shadow-md shadow-blue-600/20" : "text-[#0F2A4A] hover:bg-[#EEF4FD] dark:text-slate-300 dark:hover:bg-slate-800"}`}>{item}</button>)}</nav>
    {tabKey === "upi" ? <UpiPaymentVerification /> : <>
    <section aria-label="Finance summary" aria-busy={summary.loading} className="grid gap-3.5 sm:grid-cols-2 xl:grid-cols-4">{cards.map(([Icon,label,value,cardTone,iconTone]) => <article key={label} className={`flex min-h-[104px] items-center gap-4 rounded-2xl border border-[#E6EDF6] bg-gradient-to-br px-5 py-4 shadow-[0_4px_16px_rgba(15,42,74,.05)] dark:border-slate-700 dark:from-slate-900 dark:to-slate-900 ${cardTone}`}><span className={`grid h-14 w-14 shrink-0 place-items-center rounded-2xl ${iconTone}`} aria-hidden="true"><Icon className="h-7 w-7"/></span><div className="min-w-0"><p className="text-sm font-semibold text-[#0F2A4A] dark:text-slate-300">{label}</p><p className="mt-1 text-[26px] font-extrabold leading-tight text-[#0F2A4A] dark:text-white">{summary.loading && !data ? "…" : value}</p></div></article>)}</section>
    {summary.error && <ErrorBanner message={summary.error} onRetry={summary.reload} />}
    <section className="overflow-hidden rounded-2xl border border-[#E6EDF6] bg-white shadow-[0_4px_16px_rgba(15,42,74,.05)] dark:border-slate-700 dark:bg-slate-900">
      <header className="flex flex-wrap items-center justify-between gap-4 px-5 py-4">
        <div className="flex min-w-0 items-center gap-4">
          <span className="grid h-12 w-12 shrink-0 place-items-center rounded-xl bg-[#EAF1FE] text-[#1668E3]" aria-hidden="true"><FileText className="h-6 w-6"/></span>
          <div className="min-w-0"><h2 className="text-xl font-extrabold text-[#0F2A4A] dark:text-white">{sectionTitle}</h2><p className="mt-0.5 text-sm text-[#475569] dark:text-slate-400">{sectionHint}</p></div>
        </div>
        {tabKey === "overview" && recentAll.length > 0 && <div className="flex flex-wrap items-center gap-3">
          <label className="relative block"><span className="sr-only">Filter recent payments by course</span><BookOpen className="pointer-events-none absolute left-4 top-1/2 h-4 w-4 -translate-y-1/2 text-[#0F2A4A] dark:text-slate-300" aria-hidden="true"/><select value={recentCourse} onChange={(event) => setRecentCourse(event.target.value)} className={`${filterField} max-w-[200px] cursor-pointer pl-10 pr-8`}><option value="all">All Courses</option>{recentCourses.map((name) => <option key={name} value={name}>{name}</option>)}</select></label>
          <label className="relative block"><span className="sr-only">Filter recent payments by status</span><Filter className="pointer-events-none absolute left-4 top-1/2 h-4 w-4 -translate-y-1/2 text-[#0F2A4A] dark:text-slate-300" aria-hidden="true"/><select value={recentStatus} onChange={(event) => setRecentStatus(event.target.value)} className={`${filterField} max-w-[200px] cursor-pointer pl-10 pr-8`}><option value="all">All Status</option>{recentStatuses.map((value) => <option key={value} value={value}>{statusLabel(value)}</option>)}</select></label>
          <div className="relative"><label htmlFor={recentSearchId} className="sr-only">Search recent payments</label><Search className="pointer-events-none absolute left-4 top-1/2 h-4 w-4 -translate-y-1/2 text-[#0F2A4A] dark:text-slate-300" aria-hidden="true"/><input id={recentSearchId} type="search" value={recentQuery} onChange={(event) => setRecentQuery(event.target.value)} placeholder="Search by student, course or transaction ID..." className={`${filterField} w-full pl-11 pr-4 font-medium! placeholder:text-[#475569] sm:w-[340px]`}/></div>
        </div>}
      </header>
      {content()}
    </section>
    </>}
    {details && <PaymentDetails payment={details} onClose={() => setDetails(null)} />}
  </main>;
}

function ErrorBanner({ message, onRetry }) {
  return <div role="alert" className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700"><span className="flex items-center gap-2"><AlertCircle className="h-4 w-4"/>{message}</span><button onClick={onRetry} className="inline-flex items-center gap-1.5 rounded-lg border border-red-200 bg-white px-3 py-1.5 text-xs font-bold"><RefreshCw className="h-3.5 w-3.5"/>Retry</button></div>;
}

function Empty({ children }) {
  return <p className="px-5 py-10 text-center text-sm font-semibold text-slate-500">{children}</p>;
}

function Notice({ title, text }) {
  return <div className="flex flex-col items-center px-5 py-12 text-center"><FileText className="h-10 w-10 text-slate-300"/><h3 className="mt-3 font-bold text-slate-900 dark:text-white">{title}</h3><p className="mt-1 max-w-md text-sm text-slate-500">{text}</p></div>;
}

const TH = "px-4 py-3.5 text-left text-sm font-bold text-[#1554C0] dark:text-blue-300";
const TD = "px-4 py-3.5 text-sm text-[#0F2A4A] dark:text-slate-200";

const copyTransactionId = async (value) => {
  try { await navigator.clipboard.writeText(String(value)); toast.success("Transaction ID copied."); }
  catch { toast.error("Could not copy the transaction ID."); }
};

function PaymentTable({ rows, onView }) {
  return <div className="overflow-x-auto px-2.5"><table className="w-full min-w-[980px]"><thead><tr className="bg-[#EAF1FE] dark:bg-slate-800/60"><th scope="col" className={`${TH} rounded-l-xl pl-6`}>#</th><th scope="col" className={TH}>Student</th><th scope="col" className={TH}>Course</th><th scope="col" className={TH}>Amount</th><th scope="col" className={TH}>Method</th><th scope="col" className={TH}>UTR / Transaction ID</th><th scope="col" className={TH}>Payment Date</th><th scope="col" className={TH}>Status</th><th scope="col" className={`${TH} rounded-r-xl`}>Action</th></tr></thead>
    <tbody className="divide-y divide-[#EEF2F7] dark:divide-slate-700">{rows.map((p, index) => { const method = p.method ?? p.paymentMethod; return <tr key={`${p.source ?? "UPI"}-${p.id}`} className="hover:bg-[#F7FAFE] dark:hover:bg-slate-800/40">
      {/* A row header, so the student stays the first data cell of the row. */}
      <th scope="row" className={`${TD} pl-6 text-left font-extrabold`}>{index + 1}</th>
      {/* Initials are drawn from data-initials, keeping the cell's text the student's name. */}
      <td className={TD}><span className="flex items-center gap-3"><span aria-hidden="true" data-initials={initialsOf(p.studentName)} style={{ backgroundColor: avatarColor(p.studentName) }} className="grid h-9 w-9 shrink-0 place-items-center rounded-full text-xs font-bold text-white before:content-[attr(data-initials)]"/><span className="font-bold text-[#0F2A4A] dark:text-white">{p.studentName || "—"}</span></span></td>
      <td className={TD}>{p.courseName || "—"}</td>
      <td className={`${TD} whitespace-nowrap text-[15px] font-extrabold`}>{money(p.amount)}</td>
      <td className={TD}>{method ? <span className="inline-flex items-center gap-1.5 whitespace-nowrap rounded-full bg-[#F1F0FE] px-3 py-1 text-xs font-bold text-[#0F2A4A] dark:bg-slate-800 dark:text-slate-100"><Upload className="h-3.5 w-3.5 text-[#6D4AD6]" aria-hidden="true"/>{method}</span> : "—"}</td>
      <td className={TD}>{p.transactionId ? <span className="inline-flex items-center gap-2"><span className="break-all text-[13px]">{p.transactionId}</span><button type="button" onClick={() => copyTransactionId(p.transactionId)} aria-label={`Copy transaction ID ${p.transactionId}`} title="Copy transaction ID" className="grid h-7 w-7 shrink-0 place-items-center rounded-md text-[#475569] hover:bg-[#EEF4FD] hover:text-[#1668E3] dark:text-slate-400 dark:hover:bg-slate-800"><Copy className="h-4 w-4" aria-hidden="true"/></button></span> : "—"}</td>
      <td className={`${TD} whitespace-nowrap`}><span className="inline-flex items-center gap-2"><CalendarDays className="h-4 w-4 text-[#0F2A4A] dark:text-slate-300" aria-hidden="true"/>{formatDate(p.paidAt ?? (p.reviewedAt || p.submittedAt))}</span></td>
      <td className={TD}><StatusPill status={p.status}/></td>
      <td className={TD}><button onClick={() => onView(p)} className="inline-flex h-9 items-center gap-2 whitespace-nowrap rounded-full border border-[#DCE4EE] bg-white px-4 text-[13px] font-bold text-[#1554C0] shadow-[0_1px_3px_rgba(15,42,74,.06)] hover:border-[#1668E3] hover:bg-[#F3F8FF] dark:border-slate-700 dark:bg-slate-900 dark:text-blue-300"><Eye className="h-4 w-4" aria-hidden="true"/>View Details<span className="sr-only">: {p.studentName}</span></button></td>
    </tr>; })}</tbody></table></div>;
}

function RecentPayments({ summary, rows, filtered, onView, onViewAll }) {
  if (summary.loading && !summary.data) return <Empty>Loading recent payments…</Empty>;
  if (summary.error && !summary.data) return <Empty>Recent payments could not be loaded.</Empty>;
  if (!(summary.data?.recentPayments ?? []).length) return <Empty>No recent payments found.</Empty>;
  return <>{rows.length ? <PaymentTable rows={rows} onView={onView}/> : <Empty>{filtered ? "No recent payments match these filters." : "No recent payments found."}</Empty>}<div className="mx-5 mt-1 flex justify-end border-t border-[#EEF2F7] py-5 dark:border-slate-700"><button onClick={onViewAll} className="inline-flex items-center gap-2 text-sm font-bold text-[#1554C0] hover:underline dark:text-blue-300">View payment history <ArrowRight className="h-4 w-4" aria-hidden="true"/></button></div></>;
}

function PaymentHistory({ history, statusFilter, onStatus, search, onSearch, page, onPage, onView }) {
  const pages = Math.max(1, Math.ceil(history.total / HISTORY_PAGE_SIZE));
  return <>
    <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 px-5 py-3 dark:border-slate-700">
      <div role="tablist" aria-label="Filter by status" className="flex flex-wrap gap-1.5">{STATUS_FILTERS.map(([value, label]) => <button key={value} role="tab" aria-selected={statusFilter === value} onClick={() => onStatus(value)} className={`rounded-lg px-3 py-1.5 text-xs font-bold ${statusFilter === value ? "bg-blue-600 text-white" : "bg-slate-100 text-slate-600 hover:bg-slate-200 dark:bg-slate-800 dark:text-slate-300"}`}>{label}</button>)}</div>
      <label className="flex min-w-[240px] items-center gap-2 rounded-xl border border-slate-200 px-3 py-2 dark:border-slate-700"><Search className="h-4 w-4 text-slate-400"/><span className="sr-only">Search payments</span><input value={search} onChange={(event) => onSearch(event.target.value)} placeholder="Search name, UTR, enrollment no…" className="w-full border-0! bg-transparent text-sm outline-none! shadow-none! ring-0!"/></label>
    </div>
    {history.error ? <Empty>{history.error}</Empty> : history.loading && !history.rows.length ? <Empty>Loading payments…</Empty> : !history.rows.length ? <Empty>No payments found.</Empty> : <PaymentTable rows={history.rows} onView={onView}/>}
    <footer className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 px-5 py-3 text-xs text-slate-500 dark:border-slate-700"><span>{history.total} payment{history.total === 1 ? "" : "s"}</span><div className="flex items-center gap-2"><button disabled={page <= 1 || history.loading} onClick={() => onPage(page - 1)} className="rounded-lg border border-slate-200 px-3 py-1.5 font-bold disabled:opacity-40 dark:border-slate-700">Previous</button><span>Page {page} of {pages}</span><button disabled={page >= pages || history.loading} onClick={() => onPage(page + 1)} className="rounded-lg border border-slate-200 px-3 py-1.5 font-bold disabled:opacity-40 dark:border-slate-700">Next</button></div></footer>
  </>;
}

function InvoiceRows({ rows, overdue }) {
  return <div className="divide-y divide-slate-100 dark:divide-slate-700">{rows.map((i) => <div key={i.invoiceId} className="grid grid-cols-[minmax(0,1fr)_auto] gap-4 px-5 py-4"><div className="min-w-0"><p className="text-sm font-bold text-slate-900 dark:text-white">{i.studentName}</p><p className="truncate text-xs text-slate-500">{i.courseName} · {i.invoiceNumber} · due {formatDate(i.dueDate)}</p></div><div className="text-right"><p className="text-sm font-bold text-slate-900 dark:text-white">{money(i.balanceAmount)}</p><p className={`text-xs font-semibold ${overdue ? "text-red-600" : "text-amber-600"}`}>{overdue ? `${i.daysOverdue} day${i.daysOverdue === 1 ? "" : "s"} overdue` : "Balance due"}</p></div></div>)}</div>;
}

function PendingPayments({ history, invoices, summary, onView, onOpenUpi }) {
  const loading = history.loading || (summary.loading && !summary.data);
  if (loading && !history.rows.length && !invoices.length) return <Empty>Loading pending payments…</Empty>;
  if (!history.rows.length && !invoices.length) return <Empty>No pending payments.</Empty>;
  return <>
    {history.rows.length > 0 && <><p className="flex items-center justify-between bg-amber-50/60 px-5 py-2 text-xs font-bold text-amber-800">UPI payments awaiting verification ({history.total})<button onClick={onOpenUpi} className="text-blue-700 hover:underline">Verify in UPI Payments →</button></p><PaymentTable rows={history.rows} onView={onView}/></>}
    {invoices.length > 0 && <><p className="bg-amber-50/60 px-5 py-2 text-xs font-bold text-amber-800">Invoice balances not yet due</p><InvoiceRows rows={invoices}/></>}
  </>;
}

function OverdueInvoices({ summary }) {
  if (summary.loading && !summary.data) return <Empty>Loading overdue payments…</Empty>;
  const rows = summary.data?.overdueInvoices ?? [];
  if (!rows.length) return <Empty>No overdue payments.</Empty>;
  return <InvoiceRows rows={rows} overdue/>;
}

function FeeStructure({ courses }) {
  if (courses.loading) return <Empty>Loading courses…</Empty>;
  if (courses.error) return <Empty>{courses.error}</Empty>;
  if (!courses.rows.length) return <Empty>No courses found.</Empty>;
  return <div className="divide-y divide-slate-100 dark:divide-slate-700">{courses.rows.map((c) => <div key={c.courseId ?? c.id} className="grid grid-cols-[minmax(0,1fr)_auto] gap-4 px-5 py-4"><div className="min-w-0"><p className="text-sm font-bold text-slate-900 dark:text-white">{c.courseName ?? c.name ?? c.title}</p><p className="truncate text-xs text-slate-500">{[c.level, c.duration].filter(Boolean).join(" · ")}</p></div><p className="text-sm font-bold text-slate-900 dark:text-white">{money(c.price ?? c.fee ?? c.courseFee)}</p></div>)}</div>;
}

function PaymentDetails({ payment, onClose }) {
  const rows = [
    ["Student", payment.studentName],
    ["Course", payment.courseName],
    ["Amount", money(payment.amount)],
    ["Payment method", payment.method ?? payment.paymentMethod],
    [payment.source === "Invoice" ? "Invoice number" : "UTR / Transaction ID", payment.transactionId],
    ["Enrollment number", payment.enrollmentNumber],
    ["Status", statusLabel(payment.status)],
    ["Submitted", payment.submittedAt ? formatDate(payment.submittedAt, true) : null],
    [String(payment.status) === "Rejected" ? "Rejected on" : "Verified / paid on", formatDate(payment.paidAt ?? payment.reviewedAt, true)],
    ["Email", payment.email],
    ["Phone", payment.phone],
    ["Rejection reason", payment.rejectionReason],
  ].filter(([, value]) => value && value !== "—");
  return <Modal open trapFocus size="md" title="Payment details" onClose={onClose}>
    <dl className="divide-y divide-slate-100 dark:divide-slate-700">{rows.map(([label, value]) => <div key={label} className="grid grid-cols-[150px_minmax(0,1fr)] gap-3 py-2.5 text-sm"><dt className="text-slate-500">{label}</dt><dd className="break-words font-semibold text-slate-900 dark:text-white">{value}</dd></div>)}</dl>
  </Modal>;
}
