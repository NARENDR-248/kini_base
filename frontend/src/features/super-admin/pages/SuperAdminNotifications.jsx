import { useCallback, useEffect, useState } from "react";
import { Link } from "react-router-dom";
import toast from "react-hot-toast";
import {
  AlertTriangle, Bell, BellRing, Building2, CalendarDays, Check, CheckCheck, CreditCard, LifeBuoy, Loader2, Mail, Megaphone, RefreshCw, Save, Wrench,
} from "lucide-react";
import { EmptyPanel, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { myNotificationsApi, operationsError } from "@shared/services/operationsApi";
import { formatDateTime } from "@shared/utils/billingFormat";
import { ColumnHeader, HeaderButton, ListPage, ListPageHeader, ListPager, ListTable, ListTabs } from "../components/ListPageKit";

const PAGE_SIZE = 20;
const notifyNotificationsChanged = () => window.dispatchEvent(new Event("kini:notifications-changed"));
const TYPE_LABEL = {
  OrganizationRegistered: "New organization registration", OrganizationPendingApproval: "Organization waiting for approval", OrganizationApproved: "Organization approved",
  OrganizationRejected: "Organization rejected", SubscriptionPaymentSubmitted: "Subscription payment submitted", SubscriptionPaymentVerified: "Payment verified",
  SubscriptionPaymentRejected: "Payment rejected", SubscriptionExpiring: "Subscription expiring", SubscriptionExpired: "Subscription expired",
  SubscriptionRenewed: "Subscription renewed", UsageLimitReached: "Usage limit reached", SupportTicketCreated: "New support ticket",
  SupportTicketAssigned: "Ticket assigned or overdue", SupportTicketReply: "Ticket reply", SupportTicketResolved: "Ticket resolved",
  PlatformAnnouncement: "New announcement", PlatformMaintenance: "Platform maintenance",
};

/** Icon and colour per kind of event, so the feed can be scanned at a glance. */
const KINDS = {
  institute: { Icon: Building2, chip: "bg-violet-50 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300" },
  approved: { Icon: Building2, chip: "bg-emerald-50 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300" },
  payment: { Icon: CreditCard, chip: "bg-orange-50 text-orange-700 dark:bg-orange-500/15 dark:text-orange-300" },
  good: { Icon: CreditCard, chip: "bg-emerald-50 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300" },
  warning: { Icon: AlertTriangle, chip: "bg-rose-50 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300" },
  support: { Icon: LifeBuoy, chip: "bg-blue-50 text-blue-700 dark:bg-blue-500/15 dark:text-blue-300" },
  announcement: { Icon: Megaphone, chip: "bg-amber-50 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300" },
  maintenance: { Icon: Wrench, chip: "bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300" },
  other: { Icon: Bell, chip: "bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300" },
};
const KIND_OF = {
  OrganizationRegistered: "institute", OrganizationPendingApproval: "institute", OrganizationApproved: "approved", OrganizationRejected: "warning",
  SubscriptionPaymentSubmitted: "payment", SubscriptionPaymentVerified: "good", SubscriptionPaymentRejected: "warning", SubscriptionExpiring: "warning",
  SubscriptionExpired: "warning", SubscriptionRenewed: "good", UsageLimitReached: "warning", SupportTicketCreated: "support",
  SupportTicketAssigned: "support", SupportTicketReply: "support", SupportTicketResolved: "support",
  PlatformAnnouncement: "announcement", PlatformMaintenance: "maintenance",
};
const kindOf = (type) => KINDS[KIND_OF[type]] ?? KINDS.other;

const control = "h-11 rounded-xl border border-slate-300 bg-white px-3 text-[15px] outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950";

/** Notification centre for Kini EduHub staff: history, read state and per-type preferences. */
export default function SuperAdminNotifications() {
  const [tab, setTab] = useState("all");
  const [type, setType] = useState("");
  const [page, setPage] = useState(1);
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [unread, setUnread] = useState(null);

  const loadUnread = useCallback(() => myNotificationsApi.unreadCount().then((r) => setUnread(Number(r?.count) || 0), () => {}), []);
  const load = useCallback(() => {
    loadUnread();
    return myNotificationsApi.list({ unreadOnly: tab === "unread", type, page, pageSize: PAGE_SIZE }).then(
      (data) => setState({ loading: false, error: "", data }),
      (e) => setState({ loading: false, error: operationsError(e, "Notifications could not be loaded.").message, data: null }));
  }, [tab, type, page, loadUnread]);

  useEffect(() => {
    // Reload when the filter or page changes.
    if (tab !== "preferences") load();
    else loadUnread();
  }, [load, loadUnread, tab]);

  const markRead = async (n) => {
    if (n.isRead) return;
    try { await myNotificationsApi.read(n.id); notifyNotificationsChanged(); load(); } catch (e) { toast.error(operationsError(e, "Couldn't mark it as read.").message); }
  };
  const markAll = async () => {
    try { const r = await myNotificationsApi.readAll(); toast.success(`${r.updated} marked as read`); notifyNotificationsChanged(); load(); } catch (e) { toast.error(operationsError(e, "Couldn't mark them as read.").message); }
  };

  const rows = state.data?.data ?? [];
  const total = state.data?.totalRecords ?? 0;
  const tabs = [
    { value: "all", label: "All", count: tab === "all" && !state.loading && total > 0 ? total : undefined },
    { value: "unread", label: "Unread", count: unread ?? undefined, highlight: true },
    { value: "preferences", label: "Preferences" },
  ];

  return (
    <ListPage>
      <ListPageHeader title="Notifications" subtitle="Platform events for you: registrations, payments, renewals, support tickets and announcements."
        actions={tab !== "preferences" && <>
          <HeaderButton onClick={load}><RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh</HeaderButton>
          <HeaderButton primary onClick={markAll} disabled={unread === 0}><CheckCheck className="h-4 w-4" aria-hidden="true" /> Mark all as read</HeaderButton>
        </>} />

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <div className="flex flex-col gap-3 border-b border-slate-100 px-4 pt-3 dark:border-slate-800 sm:flex-row sm:items-end sm:justify-between">
          <ListTabs label="Notifications" tabs={tabs} value={tab} onChange={(v) => { setPage(1); setTab(v); }} />
          {tab !== "preferences" && (
            <div className="flex items-center gap-2 pb-3">
              {type && <button type="button" onClick={() => { setPage(1); setType(""); }} className="h-11 shrink-0 rounded-xl px-3 text-sm font-semibold text-blue-600 hover:bg-blue-50 dark:hover:bg-blue-500/10">Clear</button>}
              <label className="flex w-full items-center gap-2 text-sm font-semibold text-slate-700 dark:text-slate-300 sm:w-auto">
                <span className="shrink-0">Type</span>
                <select value={type} onChange={(e) => { setPage(1); setType(e.target.value); }} className={`${control} w-full sm:w-[260px]`}>
                  <option value="">All types</option>{Object.entries(TYPE_LABEL).map(([k, l]) => <option key={k} value={k}>{l}</option>)}
                </select>
              </label>
            </div>
          )}
        </div>

        {tab === "preferences" ? <Preferences /> : state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading && !state.data ? <LoadingPanel text="Loading notifications…" /> : rows.length === 0 ? (
          <EmptyPanel title={tab === "unread" ? "You're all caught up" : "No notifications yet"} text="Events you have permission to act on appear here." />
        ) : (
          <ul className="divide-y divide-slate-100 border-t border-slate-100 dark:divide-slate-800 dark:border-slate-800">
            {rows.map((n) => {
              const { Icon, chip } = kindOf(n.type);
              return (
                <li key={n.id} className={`relative flex flex-wrap items-center gap-x-4 gap-y-2 px-5 py-3 transition sm:flex-nowrap ${n.isRead ? "hover:bg-slate-50/70 dark:hover:bg-slate-800/30" : "bg-blue-50/40 hover:bg-blue-50/70 dark:bg-blue-500/5"}`}>
                  {!n.isRead && <span aria-hidden="true" className="absolute inset-y-0 left-0 w-1 bg-orange-500" />}
                  <span className={`grid h-9 w-9 shrink-0 place-items-center self-start rounded-lg ${chip}`}><Icon className="h-[18px] w-[18px]" aria-hidden="true" /></span>
                  {/* Two lines per event: type + title, then the message. */}
                  <div className="min-w-0 flex-1 basis-[calc(100%-3.25rem)] sm:basis-0">
                    <div className="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
                      <span className={`shrink-0 rounded-md px-2 py-0.5 text-[12px] font-semibold ${chip}`}>{TYPE_LABEL[n.type] ?? n.type}</span>
                      {n.link
                        ? <Link to={n.link} onClick={() => markRead(n)} className="min-w-0 truncate text-[15px] font-bold text-[#0B1F4D] hover:text-blue-600 dark:text-white">{n.title}</Link>
                        : <p className="min-w-0 truncate text-[15px] font-bold text-[#0B1F4D] dark:text-white">{n.title}</p>}
                      {!n.isRead && <span className="inline-flex shrink-0 items-center gap-1 text-[12px] font-bold text-orange-600 dark:text-orange-300"><span className="h-1.5 w-1.5 rounded-full bg-orange-500" aria-hidden="true" />New</span>}
                    </div>
                    <p className="mt-0.5 whitespace-pre-wrap break-words text-[14px] text-slate-600 dark:text-slate-300">{n.message}</p>
                  </div>
                  {/* Time and action on one line, so a row is only as tall as its text. */}
                  <div className="flex w-full shrink-0 items-center justify-between gap-3 pl-[3.25rem] sm:w-auto sm:justify-end sm:pl-0">
                    <time className="inline-flex items-center gap-1.5 whitespace-nowrap text-[13px] text-slate-500 dark:text-slate-400" dateTime={n.createdAt}>
                      <CalendarDays className="h-3.5 w-3.5" aria-hidden="true" />{formatDateTime(n.createdAt)}
                    </time>
                    {n.isRead
                      ? <span className="inline-flex w-[6.5rem] items-center justify-center gap-1 text-[13px] font-medium text-slate-400 dark:text-slate-500"><Check className="h-3.5 w-3.5" aria-hidden="true" /> Read</span>
                      : (
                        <button type="button" onClick={() => markRead(n)}
                          className="inline-flex w-[6.5rem] items-center justify-center gap-1.5 rounded-full border border-slate-300 bg-white py-1 text-[13px] font-semibold text-[#0B1F4D] transition hover:border-[#0B1F4D] hover:bg-slate-50 dark:border-slate-600 dark:bg-slate-900 dark:text-white">
                          <Check className="h-3.5 w-3.5" aria-hidden="true" /> Mark read
                        </button>
                      )}
                  </div>
                </li>
              );
            })}
          </ul>
        )}
        {tab !== "preferences" && <ListPager page={page} pageSize={PAGE_SIZE} total={total} loading={state.loading} onPage={setPage} noun="notifications" />}
      </section>
    </ListPage>
  );
}

function Preferences() {
  const [rows, setRows] = useState(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  useEffect(() => {
    myNotificationsApi.preferences().then(setRows, (e) => setError(operationsError(e, "Preferences could not be loaded.").message));
  }, []);
  const set = (i, k, v) => setRows((r) => r.map((x, j) => (j === i ? { ...x, [k]: v } : x)));
  const save = async () => {
    setBusy(true);
    try { setRows(await myNotificationsApi.savePreferences(rows)); toast.success("Preferences saved"); } catch (e) { toast.error(operationsError(e, "Preferences could not be saved.").message); } finally { setBusy(false); }
  };
  if (error) return <ErrorPanel message={error} />;
  if (!rows) return <LoadingPanel />;
  const box = "h-5 w-5 cursor-pointer accent-[#0B1F4D]";
  return (
    <>
      <p className="px-5 py-4 text-[15px] text-slate-600 dark:text-slate-300">Choose how you hear about each event. Platform-wide switches in Settings can turn a channel off for everyone.</p>
      <ListTable minWidth={560} head={<>
        <ColumnHeader label="Event" Icon={BellRing} tone="text-violet-600 dark:text-violet-300" />
        <ColumnHeader label="In-app" Icon={Bell} tone="text-blue-600 dark:text-blue-300" align="center" />
        <ColumnHeader label="Email" Icon={Mail} tone="text-orange-500 dark:text-orange-300" align="center" />
      </>}>
        {rows.map((r, i) => {
          const { Icon, chip } = kindOf(r.notificationType);
          const label = TYPE_LABEL[r.notificationType] ?? r.notificationType;
          return (
            <tr key={r.notificationType} className="text-slate-800 transition hover:bg-slate-50/70 dark:text-slate-100 dark:hover:bg-slate-800/30">
              <td className="px-5 py-3">
                <span className="flex items-center gap-3"><span className={`grid h-8 w-8 shrink-0 place-items-center rounded-lg ${chip}`}><Icon className="h-4 w-4" aria-hidden="true" /></span>{label}</span>
              </td>
              <td className="px-5 py-3 text-center"><input type="checkbox" className={box} aria-label={`In-app: ${label}`} checked={r.inApp} onChange={(e) => set(i, "inApp", e.target.checked)} /></td>
              <td className="px-5 py-3 text-center"><input type="checkbox" className={box} aria-label={`Email: ${label}`} checked={r.email} onChange={(e) => set(i, "email", e.target.checked)} /></td>
            </tr>
          );
        })}
      </ListTable>
      <div className="flex justify-end border-t border-slate-100 px-5 py-4 dark:border-slate-800">
        <button type="button" disabled={busy} onClick={save} className="inline-flex h-11 items-center gap-2 rounded-xl bg-[#0B1F4D] px-6 text-[15px] font-bold text-white transition hover:bg-[#13306e] disabled:opacity-60">
          {busy ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Save preferences
        </button>
      </div>
    </>
  );
}
