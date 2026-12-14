import { useCallback, useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import toast from "react-hot-toast";
import {
  ArrowLeft, Building2, CalendarDays, CheckCircle2, FileText, History, Loader2, Mail, MessagesSquare, Phone, PlayCircle, RefreshCw, RotateCcw,
  Settings2, Tag, Timer, UserPlus, XCircle,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import { ErrorPanel, LoadingPanel, StatusPill } from "@shared/components/billing/BillingUi";
import { AttachmentChip, TicketComposer, TicketThread, TicketTimeline } from "@shared/components/support/TicketThread";
import { operationsError, supportApi } from "@shared/services/operationsApi";
import { formatDateTime } from "@shared/utils/billingFormat";
import { duration, SLA_STATUS, TICKET_PRIORITY, TICKET_STATUS } from "@shared/utils/operationsFormat";
import { FieldLabel, HeaderButton, ListPage, ListPageHeader, Panel } from "../components/ListPageKit";

const SUPPORT_LIST = "/super-admin/support";
const control = "h-11 w-full rounded-xl border border-slate-300 bg-white px-3 text-[15px] outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950";

/** One support ticket for platform staff: conversation, internal notes, assignment, status, SLA and timeline. */
export default function SuperAdminSupportTicket() {
  const { ticketId } = useParams();
  const [state, setState] = useState({ loading: true, error: "", t: null });
  const [agents, setAgents] = useState([]);
  const [dialog, setDialog] = useState(null);
  const [refreshing, setRefreshing] = useState(false);

  const load = useCallback(() => supportApi.get(ticketId).then(
    (t) => setState({ loading: false, error: "", t }),
    (e) => setState({ loading: false, error: operationsError(e, "The ticket could not be loaded.").message, t: null })), [ticketId]);

  useEffect(() => {
    // Load the ticket and the people it can be assigned to.
    load();
    supportApi.agents().then(setAgents, () => setAgents([]));
  }, [load]);

  const t = state.t;
  const apply = (promise, success) => promise.then((next) => { setState({ loading: false, error: "", t: next }); if (success) toast.success(success); return next; },
    (e) => { const m = operationsError(e, "The change could not be saved.").message; toast.error(m); throw new Error(m); });

  const send = ({ text, files, mode }) => apply(mode === "internal" ? supportApi.internalNote(t.ticketId, text, files) : supportApi.reply(t.ticketId, text, mode === "request", files),
    mode === "internal" ? "Internal note added" : mode === "request" ? "Sent. The SLA clock is paused until the organization replies." : "Reply sent to the organization");
  const refresh = () => { setRefreshing(true); load().finally(() => setRefreshing(false)); };
  const download = (a) => supportApi.attachment(t.ticketId, a.attachmentId, a.fileName).catch((e) => toast.error(operationsError(e, "Download failed.").message));

  if (state.loading) return <ListPage><LoadingPanel text="Loading ticket…" /></ListPage>;
  if (!t) return <ListPage><Panel><ErrorPanel message={state.error} onRetry={load} /></Panel></ListPage>;

  const modes = [...(t.can.reply ? ["reply", "request"] : []), ...(t.can.internalNote ? ["internal"] : [])];
  const open = !["Resolved", "Closed"].includes(t.status);
  const ticketFiles = t.attachments.filter((a) => !a.messageId);
  return (
    <ListPage>
      <Link to={SUPPORT_LIST} className="inline-flex items-center gap-1.5 text-sm font-bold text-[#0B1F4D] hover:text-blue-600 dark:text-white"><ArrowLeft className="h-4 w-4" aria-hidden="true" /> All tickets</Link>
      <ListPageHeader
        title={t.subject}
        crumbs={[{ label: "Support Tickets", to: SUPPORT_LIST }]}
        current={t.ticketNumber}
        subtitle={<span className="flex flex-wrap items-center gap-x-3 gap-y-1.5">
          <span className="rounded-lg bg-slate-100 px-2.5 py-0.5 font-mono text-sm font-semibold text-slate-700 dark:bg-slate-800 dark:text-slate-200">{t.ticketNumber}</span>
          <span className="inline-flex items-center gap-1.5"><Building2 className="h-4 w-4 text-slate-500" aria-hidden="true" />{t.organizationName} ({t.organizationCode ?? "no code"})</span>
          <span className="inline-flex items-center gap-1.5"><Tag className="h-4 w-4 text-slate-500" aria-hidden="true" />{t.category}{t.relatedModule ? ` · ${t.relatedModule}` : ""}</span>
        </span>}
        actions={<div className="flex flex-wrap items-center gap-2">
          <StatusPill value={t.status} map={TICKET_STATUS} className="!px-3 !py-1.5 !text-[13px]" />
          <StatusPill value={t.priority} map={TICKET_PRIORITY} className="!px-3 !py-1.5 !text-[13px]" />
          <HeaderButton onClick={refresh} disabled={refreshing}><RefreshCw className={`h-4 w-4 ${refreshing ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh</HeaderButton>
        </div>} />

      <div className="grid gap-5 lg:grid-cols-3">
        <div className="space-y-5 lg:col-span-2">
          <Panel title="Problem description" Icon={FileText} tone="violet" description={`Opened by ${t.createdByName ?? "the organization"} on ${formatDateTime(t.createdAt)}`}>
            <p className="whitespace-pre-wrap break-words text-[15px] leading-relaxed text-slate-800 dark:text-slate-100">{t.description}</p>
            {ticketFiles.length > 0 && (
              <div className="mt-4 flex flex-wrap gap-2">
                {ticketFiles.map((a) => <AttachmentChip key={a.attachmentId} attachment={a} onDownload={download} />)}
              </div>
            )}
          </Panel>
          <Panel title="Conversation" Icon={MessagesSquare} tone="blue" description="Blue messages come from Kini EduHub support. Internal notes (amber) are never shown to the organization.">
            <TicketThread messages={t.messages} viewer="platform" onDownload={download} />
            <div className="mt-5 border-t border-slate-100 pt-5 dark:border-slate-800">
              {modes.length ? <TicketComposer modes={modes} onSend={send} placeholder={t.status === "Closed" ? "Closed: only internal notes can be added." : "Write to the organization, or add an internal note…"} />
                : <p className="rounded-xl bg-slate-50 px-4 py-3 text-sm text-slate-600 dark:bg-slate-800/50 dark:text-slate-300">You can read this ticket. Replying needs it to be assigned to you or unassigned (or the support.manage permission).</p>}
            </div>
          </Panel>
        </div>

        <div className="space-y-5">
          <Panel title="Actions" Icon={Settings2} tone="orange">
            <div className="space-y-4">
              <div>
                <FieldLabel>Assigned to</FieldLabel>
                <p className="mt-1 text-[15px] font-semibold text-slate-900 dark:text-white">{t.assignedToName ?? <span className="text-amber-600">Unassigned</span>}</p>
                {t.can.assign && (
                  <select aria-label="Assign to" value={t.assignedToId ?? ""} onChange={(e) => setDialog({ kind: "assign", assigneeId: e.target.value ? Number(e.target.value) : null })} className={`${control} mt-2`}>
                    <option value="">Unassigned</option>
                    {agents.map((a) => <option key={a.superAdminId} value={a.superAdminId}>{a.name}</option>)}
                  </select>
                )}
              </div>
              {t.can.priority && open && (
                <div>
                  <FieldLabel>Priority</FieldLabel>
                  <select aria-label="Priority" value={t.priority} onChange={(e) => setDialog({ kind: "priority", priority: e.target.value })} className={`${control} mt-2`}>
                    {Object.keys(TICKET_PRIORITY).map((p) => <option key={p} value={p}>{p}</option>)}
                  </select>
                </div>
              )}
              {t.can.status && (
                <div className="flex flex-wrap gap-2 border-t border-slate-100 pt-4 dark:border-slate-800">
                  {open && t.status !== "InProgress" && <ActionButton Icon={PlayCircle} onClick={() => apply(supportApi.status(t.ticketId, "InProgress"), "Marked in progress")}>Mark in progress</ActionButton>}
                  {open && <ActionButton Icon={CheckCircle2} tone="good" onClick={() => setDialog({ kind: "Resolved" })}>Resolve</ActionButton>}
                  {t.status !== "Closed" && <ActionButton Icon={XCircle} onClick={() => setDialog({ kind: "Closed" })}>Close</ActionButton>}
                  {t.canReopen && <ActionButton Icon={RotateCcw} tone="warning" onClick={() => setDialog({ kind: "Reopened" })}>Reopen</ActionButton>}
                </div>
              )}
              {t.can.assignSelf && t.assignedToId == null && (
                <p className="flex items-center gap-1.5 text-sm text-slate-500"><UserPlus className="h-4 w-4" aria-hidden="true" />Replying publicly assigns the ticket to you.</p>
              )}
            </div>
          </Panel>

          <Panel title="Service level" Icon={Timer} tone="green" description="From the ticket's timestamps and the configured targets.">
            <dl className="divide-y divide-slate-100 rounded-xl border border-slate-100 dark:divide-slate-800 dark:border-slate-800">
              <SlaRow label="Overall" value={t.sla.overall} />
              <SlaRow label="First response" value={t.sla.firstResponse}
                detail={t.firstResponseAt ? `after ${duration(t.sla.firstResponseMinutes)}` : t.sla.firstResponseDueAt ? `due ${formatDateTime(t.sla.firstResponseDueAt)}` : ""} />
              <SlaRow label="Resolution" value={t.sla.resolution}
                detail={t.resolvedAt ? `after ${duration(t.sla.resolutionMinutes)}` : t.sla.resolutionDueAt ? `due ${formatDateTime(t.sla.resolutionDueAt)}` : ""} />
            </dl>
            {t.sla.paused && <p className="mt-3 text-sm text-slate-500">Paused while waiting for the organization; due times move forward by the waiting time.</p>}
          </Panel>

          <Panel title="Organization" Icon={Building2} tone="violet">
            <dl className="space-y-3 text-[15px]">
              <Info Icon={Building2} label="Institute"><Link to={`/super-admin/organizations/${t.organizationId}`} className="font-semibold text-blue-600 hover:underline">{t.organizationName}</Link> <span className="text-slate-500">· {t.organizationStatus}</span></Info>
              <Info Icon={Mail} label="Contact email">{t.contactEmail}</Info>
              <Info Icon={Phone} label="Organization email / phone">{t.organizationEmail} · {t.organizationPhone}</Info>
              <Info Icon={CalendarDays} label="Created / last updated">{formatDateTime(t.createdAt)} · {formatDateTime(t.updatedAt)}</Info>
              {t.reopenCount > 0 && <Info Icon={RotateCcw} label="Reopened">{t.reopenCount} time{t.reopenCount === 1 ? "" : "s"}</Info>}
            </dl>
          </Panel>

          <Panel title="Activity" Icon={History} tone="slate"><TicketTimeline history={t.history} /></Panel>
        </div>
      </div>

      {dialog && <ChangeDialog dialog={dialog} ticket={t} agents={agents} onClose={() => setDialog(null)}
        onConfirm={(note) => {
          const run = dialog.kind === "assign" ? supportApi.assign(t.ticketId, dialog.assigneeId, note)
            : dialog.kind === "priority" ? supportApi.priority(t.ticketId, dialog.priority, note)
              : supportApi.status(t.ticketId, dialog.kind, note);
          return apply(run, dialog.kind === "assign" ? "Assignment saved" : dialog.kind === "priority" ? "Priority changed; SLA due times recalculated" : `Ticket ${dialog.kind.toLowerCase()}`).then(() => setDialog(null));
        }} />}
    </ListPage>
  );
}

function SlaRow({ label, value, detail }) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-2 px-4 py-3">
      <dt className="text-sm font-semibold text-slate-700 dark:text-slate-300">{label}</dt>
      <dd className="flex items-center gap-2">
        {detail && <span className="text-sm text-slate-500">{detail}</span>}
        <StatusPill value={value} map={SLA_STATUS} className="!px-3 !text-xs" />
      </dd>
    </div>
  );
}

function Info({ Icon, label, children }) {
  return (
    <div className="flex items-start gap-3">
      <Icon className="mt-0.5 h-4 w-4 shrink-0 text-slate-500" aria-hidden="true" />
      <div className="min-w-0">
        <dt className="text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">{label}</dt>
        <dd className="mt-0.5 break-words text-slate-800 dark:text-slate-100">{children ?? "—"}</dd>
      </div>
    </div>
  );
}

function ActionButton({ children, onClick, tone, Icon }) {
  const [busy, setBusy] = useState(false);
  const cls = tone === "good" ? "border-emerald-600 bg-emerald-600 text-white hover:bg-emerald-700"
    : tone === "warning" ? "border-amber-500 bg-amber-500 text-white hover:bg-amber-600"
      : "border-slate-300 bg-white text-[#0B1F4D] hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-white";
  return (
    <button type="button" disabled={busy} onClick={async () => { setBusy(true); try { await onClick(); } catch { /* toast shown */ } finally { setBusy(false); } }}
      className={`inline-flex h-10 items-center gap-2 rounded-xl border px-4 text-sm font-bold transition disabled:opacity-60 ${cls}`}>
      {busy ? <Loader2 className="h-4 w-4 animate-spin" /> : Icon && <Icon className="h-4 w-4" aria-hidden="true" />}{children}
    </button>
  );
}

function ChangeDialog({ dialog, ticket, agents, onClose, onConfirm }) {
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);
  const needsNote = dialog.kind === "Resolved";
  const titles = {
    assign: dialog.assigneeId ? `Assign to ${agents.find((a) => a.superAdminId === dialog.assigneeId)?.name ?? "user"}` : "Remove assignee",
    priority: `Change priority to ${dialog.priority}`,
    Resolved: "Resolve ticket", Closed: "Close ticket", Reopened: "Reopen ticket",
  };
  const descriptions = {
    Resolved: "The summary is sent to the organization as a reply. They can reopen it if the problem isn't fixed.",
    Closed: "Closed tickets accept no replies until reopened. Nothing is deleted.",
    priority: "First-response and resolution due times are recalculated for the new priority.",
  };
  return (
    <Modal open onClose={() => !busy && onClose()} title={`${titles[dialog.kind]} · ${ticket.ticketNumber}`} description={descriptions[dialog.kind]}
      footer={<div className="flex justify-end gap-2">
        <button type="button" onClick={onClose} disabled={busy} className="h-10 rounded-xl border border-slate-300 px-4 text-sm font-bold dark:border-slate-700">Cancel</button>
        <button type="button" disabled={busy || (needsNote && note.trim().length < 3)} onClick={async () => { setBusy(true); try { await onConfirm(note.trim() || null); } catch { /* toast shown */ } finally { setBusy(false); } }}
          className="inline-flex h-10 items-center gap-2 rounded-xl bg-[#0B1F4D] px-5 text-sm font-bold text-white transition hover:bg-[#13306e] disabled:opacity-60">{busy && <Loader2 className="h-4 w-4 animate-spin" />}Confirm</button>
      </div>}>
      <label className="block text-sm">
        <span className="mb-1 block text-xs font-bold">{needsNote ? "Resolution summary *" : "Note (optional)"}</span>
        <textarea rows={3} maxLength={500} value={note} onChange={(e) => setNote(e.target.value)} className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950" />
      </label>
    </Modal>
  );
}
