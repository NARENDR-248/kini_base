import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import {
  Activity, Archive, Building2, CalendarClock, CalendarX2, Eye, FilePenLine, FileText, History, Megaphone, Paperclip, Plus, RefreshCw,
  Search, Send, Tag, Timer, Undo2, Users,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import KPI from "@/components/common/KPI";
import { EmptyPanel, ErrorPanel, LoadingPanel, StatusPill } from "@shared/components/billing/BillingUi";
import { announcementsApi, operationsError } from "@shared/services/operationsApi";
import { usePlatformPermissions } from "@shared/hooks/useAccess";
import { formatDateTime } from "@shared/utils/billingFormat";
import { ANNOUNCEMENT_STATUS, ANNOUNCEMENT_TYPE_LABEL, AUDIENCE_LABEL } from "@shared/utils/operationsFormat";
import { ColumnHeader, HeaderButton, ListPage, ListPageHeader, ListPager, ListTable, ListTabs } from "../components/ListPageKit";
import AnnouncementEditorDialog from "../components/AnnouncementEditorDialog";

const PAGE_SIZE = 20;
const TABS = ["", "Draft", "Scheduled", "Published", "Expired", "Unpublished", "Archived"];

/** Platform announcements: draft, preview, schedule, publish, unpublish and archive, with server-side targeting. */
export default function SuperAdminAnnouncements() {
  const [tab, setTab] = useState("");
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [stats, setStats] = useState(null);
  const [options, setOptions] = useState(null);
  const [dialog, setDialog] = useState(null);
  const me = usePlatformPermissions("super-admin");

  const load = useCallback(() => Promise.all([announcementsApi.list({ status: tab, search, page, pageSize: PAGE_SIZE }), announcementsApi.stats()]).then(
    ([data, st]) => { setState({ loading: false, error: "", data }); setStats(st); },
    (e) => setState({ loading: false, error: operationsError(e, "Announcements could not be loaded.").message, data: null })), [tab, search, page]);

  useEffect(() => {
    // Reload when filters change.
    load();
  }, [load]);

  useEffect(() => {
    announcementsApi.options().then(setOptions, () => setOptions(null));
  }, []);

  const act = async (fn, a, message) => {
    try { await fn(a.announcementId); toast.success(message); load(); } catch (e) { toast.error(operationsError(e, "That didn't work.").message); }
  };

  const rows = state.data?.data ?? [];
  const total = state.data?.totalRecords ?? 0;
  // Counts the stats endpoint gives; the selected tab shows the list's own total.
  const tabs = TABS.map((s) => {
    const known = stats ? (s ? stats[s.charAt(0).toLowerCase() + s.slice(1)] : stats.total) : undefined;
    return { value: s, label: s ? ANNOUNCEMENT_STATUS[s].label : "All", count: s === tab && !state.loading ? total : known };
  });
  return (
    <ListPage>
      <ListPageHeader title="Announcements" subtitle="Notices for institutes, their users and platform staff. Targeting is enforced by the server."
        actions={<>
          <HeaderButton onClick={load}><RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh</HeaderButton>
          {me.can("announcements.create") && <HeaderButton primary disabled={!options} onClick={() => setDialog({ kind: "edit" })}><Plus className="h-4 w-4" aria-hidden="true" /> New announcement</HeaderButton>}
        </>} />

      {stats && (
        <div className="grid grid-cols-2 gap-3 md:grid-cols-5">
          <KPI label="Total" value={stats.total} icon={Megaphone} accent="navy" onClick={() => { setPage(1); setTab(""); }} />
          <KPI label="Published" value={stats.published} icon={Send} accent="green" onClick={() => { setPage(1); setTab("Published"); }} />
          <KPI label="Scheduled" value={stats.scheduled} icon={CalendarClock} accent="blue" onClick={() => { setPage(1); setTab("Scheduled"); }} />
          <KPI label="Drafts" value={stats.draft} icon={FilePenLine} accent="purple" onClick={() => { setPage(1); setTab("Draft"); }} />
          <KPI label="Expired" value={stats.expired} icon={Timer} accent="orange" onClick={() => { setPage(1); setTab("Expired"); }} />
        </div>
      )}

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <ListTabs label="Announcement status" tabs={tabs} value={tab} onChange={(s) => { setPage(1); setTab(s); }} className="border-b border-slate-100 px-4 pt-3 dark:border-slate-800" />
        <div className="p-4">
          <label className="relative block">
            <span className="sr-only">Search titles</span>
            <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
            <input value={search} onChange={(e) => { setPage(1); setSearch(e.target.value); }} placeholder="Search titles"
              className="h-11 w-full rounded-xl border border-slate-300 bg-white pl-10 pr-3 text-[15px] outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950" />
          </label>
        </div>
        {state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading && !state.data ? <LoadingPanel text="Loading announcements…" /> : rows.length === 0 ? (
          <EmptyPanel title="No announcements" text="Create one to inform institutes about maintenance, new features or billing." />
        ) : (
          <ListTable minWidth={1280} head={<>
            <ColumnHeader label="Title" Icon={Megaphone} tone="text-violet-600 dark:text-violet-300" />
            <ColumnHeader label="Type" Icon={Tag} tone="text-blue-600 dark:text-blue-300" />
            <ColumnHeader label="Audience" Icon={Users} tone="text-blue-600 dark:text-blue-300" />
            <ColumnHeader label="Target" Icon={Building2} tone="text-emerald-600 dark:text-emerald-300" />
            <ColumnHeader label="Publish" Icon={CalendarClock} tone="text-orange-500 dark:text-orange-300" />
            <ColumnHeader label="Expires" Icon={CalendarX2} tone="text-rose-600 dark:text-rose-300" />
            <ColumnHeader label="Read by" Icon={Eye} tone="text-emerald-600 dark:text-emerald-300" align="right" />
            <ColumnHeader label="Status" Icon={Activity} tone="text-violet-600 dark:text-violet-300" />
            <ColumnHeader label="Actions" align="center" tone="text-[#0B1F4D] dark:text-slate-200" />
          </>}>
                {rows.map((a) => (
                  <tr key={a.announcementId} className="align-top text-slate-800 transition hover:bg-slate-50/70 dark:text-slate-100 dark:hover:bg-slate-800/30">
                    <td className="max-w-[300px] px-5 py-4">
                      <button type="button" onClick={() => setDialog({ kind: "preview", a })} className="block max-w-full truncate text-left font-bold text-[#0B1F4D] hover:text-blue-600 dark:text-white" title={a.title}>{a.title}</button>
                      <p className="mt-1 flex flex-wrap items-center gap-2 text-[13px] text-slate-500 dark:text-slate-400">
                        <span className={`rounded-md px-2 py-0.5 font-semibold ${PRIORITY_TONE[a.priority] ?? PRIORITY_TONE.Normal}`}>{a.priority} priority</span>
                        {a.attachmentName && <span className="inline-flex items-center gap-1"><Paperclip className="h-3.5 w-3.5" aria-hidden="true" />Attachment</span>}
                      </p>
                    </td>
                    <td className="px-5 py-4">{ANNOUNCEMENT_TYPE_LABEL[a.type] ?? a.type}</td>
                    <td className="max-w-[220px] px-5 py-4 text-slate-700 dark:text-slate-300">{a.audience.map((x) => AUDIENCE_LABEL[x] ?? x).join(", ")}</td>
                    <td className="max-w-[220px] px-5 py-4 text-slate-700 dark:text-slate-300">{a.targetScope === "All" ? "All organizations" : a.targets.map((t) => t.name).join(", ")}</td>
                    <td className="whitespace-nowrap px-5 py-4 text-slate-700 dark:text-slate-300">{a.publishedAt ? formatDateTime(a.publishedAt) : a.publishAt ? <>{formatDateTime(a.publishAt)}<p className="text-[13px] text-blue-600">Planned</p></> : <span className="text-slate-500">On publish</span>}</td>
                    <td className="whitespace-nowrap px-5 py-4 text-slate-700 dark:text-slate-300">{a.expiresAt ? formatDateTime(a.expiresAt) : <span className="text-slate-500">Never</span>}</td>
                    <td className="px-5 py-4 text-right tabular-nums">{a.readCount}</td>
                    <td className="px-5 py-4"><StatusPill value={a.displayStatus} map={ANNOUNCEMENT_STATUS} className="!px-3 !text-xs" /></td>
                    <td className="px-5 py-4">
                      <div className="flex flex-nowrap justify-center gap-1.5">
                        <IconButton label="Preview" onClick={() => setDialog({ kind: "preview", a })}><Eye className="h-4 w-4" /></IconButton>
                        <IconButton label="History" onClick={() => setDialog({ kind: "history", a })}><History className="h-4 w-4" /></IconButton>
                        {me.can("announcements.edit") && a.status !== "Archived" && <IconButton label="Edit" onClick={() => setDialog({ kind: "edit", a })}><FilePenLine className="h-4 w-4" /></IconButton>}
                        {me.can("announcements.publish") && ["Draft", "Unpublished"].includes(a.status) && <IconButton label={a.publishAt && new Date(a.publishAt) > new Date() ? "Schedule" : "Publish"} tone="text-emerald-600" onClick={() => act(announcementsApi.publish, a, a.publishAt && new Date(a.publishAt) > new Date() ? "Scheduled" : "Published")}><Send className="h-4 w-4" /></IconButton>}
                        {me.can("announcements.publish") && ["Published", "Scheduled"].includes(a.status) && <IconButton label="Unpublish" onClick={() => act(announcementsApi.unpublish, a, "Unpublished")}><Undo2 className="h-4 w-4" /></IconButton>}
                        {me.can("announcements.archive") && a.status !== "Archived" && <IconButton label="Archive" tone="text-rose-600" onClick={() => setDialog({ kind: "archive", a })}><Archive className="h-4 w-4" /></IconButton>}
                      </div>
                    </td>
                  </tr>
                ))}
          </ListTable>
        )}
        <ListPager page={page} pageSize={PAGE_SIZE} total={total} loading={state.loading} onPage={setPage} noun="announcements" />
      </section>

      {dialog?.kind === "edit" && options && <AnnouncementEditorDialog options={options} existing={dialog.a} onClose={() => setDialog(null)} onSaved={() => { setDialog(null); load(); }} />}
      {dialog?.kind === "preview" && <PreviewDialog a={dialog.a} onClose={() => setDialog(null)} />}
      {dialog?.kind === "history" && <HistoryDialog a={dialog.a} onClose={() => setDialog(null)} />}
      {dialog?.kind === "archive" && (
        <Modal open onClose={() => setDialog(null)} title={`Archive "${dialog.a.title}"?`} description="It disappears for everyone and can't be published again. The record and its history are kept."
          footer={<div className="flex justify-end gap-2"><button type="button" onClick={() => setDialog(null)} className="h-10 rounded-xl border border-slate-300 px-4 text-sm font-bold dark:border-slate-700">Cancel</button>
            <button type="button" onClick={() => { act(announcementsApi.archive, dialog.a, "Archived"); setDialog(null); }} className="h-10 rounded-xl bg-rose-600 px-4 text-sm font-bold text-white hover:bg-rose-700">Archive</button></div>} />
      )}
    </ListPage>
  );
}

const PRIORITY_TONE = {
  Low: "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300",
  Normal: "bg-blue-50 text-blue-700 dark:bg-blue-500/15 dark:text-blue-300",
  High: "bg-amber-50 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300",
  Critical: "bg-rose-50 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300",
  Urgent: "bg-rose-50 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300",
};

function IconButton({ label, onClick, children, tone = "text-slate-600 dark:text-slate-300" }) {
  return (
    <button type="button" title={label} aria-label={label} onClick={onClick}
      className={`grid h-9 w-9 place-items-center rounded-full border border-slate-200 bg-white transition hover:border-slate-400 hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:hover:bg-slate-800 ${tone}`}>{children}</button>
  );
}

function PreviewDialog({ a, onClose }) {
  return (
    <Modal open onClose={onClose} title="Preview" description="This is how signed-in users in the audience see it.">
      <article className="rounded-2xl border border-orange-200 bg-orange-50/60 p-4 dark:border-orange-500/30 dark:bg-orange-500/10">
        <p className="text-[11px] font-bold uppercase tracking-wide text-orange-700 dark:text-orange-300">{ANNOUNCEMENT_TYPE_LABEL[a.type] ?? a.type} · {a.priority}</p>
        <h3 className="mt-1 text-base font-bold text-slate-900 dark:text-white">{a.title}</h3>
        <p className="mt-2 whitespace-pre-wrap break-words text-sm text-slate-700 dark:text-slate-200">{a.body}</p>
        {a.attachmentName && <p className="mt-2 inline-flex items-center gap-1 text-xs font-semibold text-blue-700"><FileText className="h-3.5 w-3.5" />{a.attachmentName}</p>}
      </article>
      <p className="mt-3 text-xs text-slate-500">Audience: {a.audience.map((x) => AUDIENCE_LABEL[x] ?? x).join(", ")} · {a.targetScope === "All" ? "all organizations" : a.targets.map((t) => t.name).join(", ")}</p>
    </Modal>
  );
}

function HistoryDialog({ a, onClose }) {
  const [rows, setRows] = useState(null);
  useEffect(() => {
    announcementsApi.history(a.announcementId).then(setRows, () => setRows([]));
  }, [a.announcementId]);
  return (
    <Modal open onClose={onClose} title={`History · ${a.title}`}>
      {rows === null ? <LoadingPanel /> : rows.length === 0 ? <p className="text-sm text-slate-500">No recorded changes.</p> : (
        <ol className="space-y-2">{rows.map((r, i) => (
          <li key={i} className="rounded-xl bg-slate-50 px-3 py-2 text-sm dark:bg-slate-800/50">
            <p className="font-semibold">{r.action.replace("Announcement.", "")}</p>
            <p className="text-xs text-slate-500">{r.actor ?? "System"} · {formatDateTime(r.createdAt)}{r.details ? ` · ${r.details}` : ""}</p>
          </li>))}</ol>)}
    </Modal>
  );
}
