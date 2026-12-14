import { useCallback, useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import toast from "react-hot-toast";
import { ArrowLeft, CheckCircle2, Loader2, RotateCcw } from "lucide-react";
import PageHeader from "@shared/components/PageHeader";
import Modal from "@shared/components/Modal";
import { Card, ErrorPanel, Field, LoadingPanel, StatusPill } from "@shared/components/billing/BillingUi";
import { AttachmentChip, TicketComposer, TicketThread, TicketTimeline } from "@shared/components/support/TicketThread";
import { operationsError, organizationSupportApi } from "@shared/services/operationsApi";
import { formatDateTime } from "@shared/utils/billingFormat";
import { TICKET_PRIORITY, TICKET_STATUS } from "@shared/utils/operationsFormat";

/** One of the institute's support tickets: conversation with Kini EduHub support. */
export default function OrganizationSupportTicket() {
  const { ticketId } = useParams();
  const [state, setState] = useState({ loading: true, error: "", t: null });
  const [options, setOptions] = useState({ maxAttachmentMb: 5, maxFiles: 5, reopenDays: 14 });
  const [reopening, setReopening] = useState(false);
  const [closing, setClosing] = useState(false);

  const load = useCallback(() => organizationSupportApi.get(ticketId).then(
    (t) => setState({ loading: false, error: "", t }),
    (e) => setState({ loading: false, error: operationsError(e, "The ticket could not be loaded.").message, t: null })), [ticketId]);

  useEffect(() => {
    // Load the ticket and upload limits.
    load();
    organizationSupportApi.options().then(setOptions, () => {});
  }, [load]);

  const t = state.t;
  const download = (a) => organizationSupportApi.attachment(t.ticketId, a.attachmentId, a.fileName).catch((e) => toast.error(operationsError(e, "Download failed.").message));
  const reply = ({ text, files }) => organizationSupportApi.reply(t.ticketId, text, files).then(
    (next) => { setState({ loading: false, error: "", t: next }); toast.success("Message sent to Kini EduHub support"); },
    (e) => { throw new Error(operationsError(e, "The message could not be sent.").message); });

  if (state.loading) return <div className="p-4"><LoadingPanel /></div>;
  if (!t) return <div className="p-4"><Card><ErrorPanel message={state.error} onRetry={load} /></Card></div>;

  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <Link to="/organization/support" className="inline-flex items-center gap-1 text-sm font-semibold text-blue-600 hover:underline"><ArrowLeft className="h-4 w-4" /> All tickets</Link>
      <PageHeader title={`${t.ticketNumber} · ${t.subject}`} subtitle={`${t.category}${t.relatedModule ? ` · ${t.relatedModule}` : ""} · opened ${formatDateTime(t.createdAt)}`}
        actions={<div className="flex flex-wrap items-center gap-2">
          <StatusPill value={t.status} map={TICKET_STATUS} />
          <StatusPill value={t.priority} map={TICKET_PRIORITY} />
          {t.can.close && <button type="button" onClick={() => setClosing(true)} className="inline-flex items-center gap-1.5 rounded-xl bg-emerald-600 px-3 py-2 text-xs font-bold text-white"><CheckCircle2 className="h-4 w-4" /> Problem solved, close</button>}
          {t.can.reopen && <button type="button" onClick={() => setReopening(true)} className="inline-flex items-center gap-1.5 rounded-xl border border-amber-400 px-3 py-2 text-xs font-bold text-amber-700 dark:text-amber-300"><RotateCcw className="h-4 w-4" /> Reopen</button>}
        </div>} />

      <div className="grid gap-3 lg:grid-cols-3">
        <div className="space-y-3 lg:col-span-2">
          <Card title="Your request">
            <p className="whitespace-pre-wrap break-words text-sm leading-relaxed">{t.description}</p>
            {t.attachments.filter((a) => !a.messageId).length > 0 && (
              <div className="mt-3 flex flex-wrap gap-2">{t.attachments.filter((a) => !a.messageId).map((a) => <AttachmentChip key={a.attachmentId} attachment={a} onDownload={download} />)}</div>
            )}
          </Card>
          <Card title="Conversation">
            <TicketThread messages={t.messages} onDownload={download} viewer="organization" />
            <div className="mt-4">
              {t.can.reply ? <TicketComposer modes={["reply"]} onSend={reply} maxMb={options.maxAttachmentMb} maxFiles={options.maxFiles} placeholder="Reply to Kini EduHub support…" />
                : <p className="rounded-xl bg-slate-50 px-4 py-3 text-sm text-slate-600 dark:bg-slate-800/50 dark:text-slate-300">
                    This ticket is closed.{t.canReopen ? " Reopen it if the problem came back." : " Create a new ticket if you need more help."}</p>}
            </div>
          </Card>
        </div>
        <div className="space-y-3">
          <Card title="Details">
            <div className="grid gap-2">
              <Field label="Status"><StatusPill value={t.status} map={TICKET_STATUS} /></Field>
              <Field label="Handled by">{t.assignedToName ?? "Waiting for the support team"}</Field>
              <Field label="Contact email">{t.contactEmail}</Field>
              <Field label="First response">{t.firstResponseAt ? formatDateTime(t.firstResponseAt) : "Not yet"}</Field>
              <Field label="Resolved">{t.resolvedAt ? formatDateTime(t.resolvedAt) : "—"}</Field>
              <Field label="Last updated">{formatDateTime(t.updatedAt)}</Field>
            </div>
          </Card>
          <Card title="Activity"><TicketTimeline history={t.history} /></Card>
        </div>
      </div>

      {reopening && <ReasonDialog title="Reopen ticket" description="Tell us what still isn't working." confirm="Reopen" onClose={() => setReopening(false)}
        onConfirm={(reason) => organizationSupportApi.reopen(t.ticketId, reason).then((next) => { setState({ loading: false, error: "", t: next }); setReopening(false); toast.success("Ticket reopened"); })} />}
      {closing && <ReasonDialog title="Close ticket" description="Close it if the problem is solved. You can't reply to a closed ticket." confirm="Close ticket" noReason onClose={() => setClosing(false)}
        onConfirm={() => organizationSupportApi.close(t.ticketId).then((next) => { setState({ loading: false, error: "", t: next }); setClosing(false); toast.success("Ticket closed. Thank you!"); })} />}
    </div>
  );
}

function ReasonDialog({ title, description, confirm, onClose, onConfirm, noReason }) {
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  return (
    <Modal open onClose={() => !busy && onClose()} title={title} description={description}
      footer={<div className="flex justify-end gap-2">
        <button type="button" onClick={onClose} disabled={busy} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Cancel</button>
        <button type="button" disabled={busy || (!noReason && reason.trim().length < 3)}
          onClick={async () => { setBusy(true); setError(""); try { await onConfirm(reason.trim()); } catch (e) { setError(operationsError(e, "That didn't work.").message); } finally { setBusy(false); } }}
          className="inline-flex items-center gap-2 rounded-xl bg-blue-600 px-4 py-2 text-sm font-bold text-white disabled:opacity-60">{busy && <Loader2 className="h-4 w-4 animate-spin" />}{confirm}</button>
      </div>}>
      {!noReason && <textarea rows={3} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} aria-label="Reason"
        className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950" />}
      {error && <p role="alert" className="mt-2 text-sm text-rose-600">{error}</p>}
    </Modal>
  );
}
