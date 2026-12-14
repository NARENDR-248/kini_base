import { useRef, useState } from "react";
import { Building2, Download, FileText, Headset, Loader2, Lock, Paperclip, Send, X } from "lucide-react";
import { formatDateTime } from "@shared/utils/billingFormat";
import { ALLOWED_UPLOAD, bytes, uploadError } from "@shared/utils/operationsFormat";

/** Conversation of a support ticket. Organization messages on the left, Kini support on the right, internal notes marked. */
export function TicketThread({ messages, onDownload, viewer = "platform" }) {
  if (!messages?.length) return <p className="px-1 py-6 text-center text-sm text-slate-500">No messages yet.</p>;
  return (
    <ol className="space-y-4" aria-label="Conversation">
      {messages.map((m) => {
        const fromOrg = m.authorType === "Organization";
        const mine = viewer === "organization" ? fromOrg : !fromOrg;
        const internal = m.isInternal;
        return (
          <li key={m.messageId} className={`flex gap-3 ${mine ? "flex-row-reverse" : ""}`}>
            <span className={`mt-1 grid h-8 w-8 shrink-0 place-items-center rounded-full ${fromOrg ? "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300" : "bg-blue-50 text-blue-700 dark:bg-blue-500/15 dark:text-blue-300"}`} aria-hidden="true">
              {fromOrg ? <Building2 className="h-4 w-4" /> : <Headset className="h-4 w-4" />}
            </span>
            <div className={`min-w-0 max-w-[85%] sm:max-w-[75%] ${mine ? "items-end text-right" : ""}`}>
              <p className="mb-1 text-xs text-slate-500">
                <span className="font-semibold text-slate-700 dark:text-slate-200">{m.authorName || (fromOrg ? "Organization" : "Kini EduHub Support")}</span>
                {" · "}{fromOrg ? "Organization" : "Kini EduHub Support"}{" · "}{formatDateTime(m.createdAt)}
              </p>
              <div className={`rounded-2xl px-4 py-3 text-left text-sm leading-relaxed ${internal
                ? "border border-dashed border-amber-300 bg-amber-50 text-amber-900 dark:border-amber-500/40 dark:bg-amber-500/10 dark:text-amber-100"
                : fromOrg ? "bg-slate-100 text-slate-800 dark:bg-slate-800 dark:text-slate-100" : "bg-blue-600 text-white"}`}>
                {internal && <p className="mb-1 flex items-center gap-1 text-[11px] font-bold uppercase tracking-wide"><Lock className="h-3 w-3" /> Internal note · not visible to the organization</p>}
                <p className="whitespace-pre-wrap break-words">{m.body}</p>
              </div>
              {m.attachments?.length > 0 && (
                <div className={`mt-2 flex flex-wrap gap-2 ${mine ? "justify-end" : ""}`}>
                  {m.attachments.map((a) => <AttachmentChip key={a.attachmentId} attachment={a} onDownload={onDownload} />)}
                </div>
              )}
            </div>
          </li>
        );
      })}
    </ol>
  );
}

export function AttachmentChip({ attachment, onDownload }) {
  const [busy, setBusy] = useState(false);
  return (
    <button type="button" disabled={busy}
      onClick={async () => { setBusy(true); try { await onDownload(attachment); } finally { setBusy(false); } }}
      className="inline-flex max-w-full items-center gap-2 rounded-xl border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 hover:border-blue-300 disabled:opacity-60 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"
      title={`Download ${attachment.fileName}`}>
      {busy ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <FileText className="h-3.5 w-3.5 text-blue-600" />}
      <span className="truncate">{attachment.fileName}</span>
      <span className="text-slate-400">{bytes(attachment.sizeBytes)}</span>
      {attachment.isInternal && <Lock className="h-3 w-3 text-amber-600" aria-label="Internal" />}
      <Download className="h-3.5 w-3.5 text-slate-400" />
    </button>
  );
}

/** Message box with attachments. `modes` decides the send buttons (reply, request info, internal note). */
export function TicketComposer({ modes = ["reply"], onSend, maxMb = 5, maxFiles = 5, disabled, placeholder = "Write a reply…" }) {
  const [text, setText] = useState("");
  const [files, setFiles] = useState([]);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState("");
  const input = useRef(null);

  const addFiles = (list) => {
    const picked = Array.from(list || []);
    const problem = picked.map((f) => uploadError(f, maxMb)).find(Boolean);
    if (problem) { setError(problem); return; }
    if (files.length + picked.length > maxFiles) { setError(`Attach at most ${maxFiles} files.`); return; }
    setError("");
    setFiles((f) => [...f, ...picked]);
  };

  const send = async (mode) => {
    if (!text.trim() && !(mode === "reply" && files.length)) { setError("Write a message first."); return; }
    setBusy(mode);
    setError("");
    try {
      await onSend({ text: text.trim(), files, mode });
      setText("");
      setFiles([]);
    } catch (e) {
      setError(e?.message || "The message could not be sent.");
    } finally {
      setBusy("");
    }
  };

  const labels = { reply: "Send reply", request: "Ask for information", internal: "Add internal note" };
  return (
    <div className="rounded-2xl border border-slate-200 bg-white p-3 dark:border-slate-700 dark:bg-slate-900">
      <label className="sr-only" htmlFor="ticket-composer">Message</label>
      <textarea id="ticket-composer" rows={4} maxLength={8000} value={text} disabled={disabled} onChange={(e) => setText(e.target.value)} placeholder={placeholder}
        className="w-full resize-y rounded-xl border-0 bg-transparent p-2 text-sm outline-none focus:ring-0 dark:text-slate-100" />
      {files.length > 0 && (
        <ul className="mb-2 flex flex-wrap gap-2">
          {files.map((f, i) => (
            <li key={`${f.name}-${i}`} className="inline-flex items-center gap-1.5 rounded-lg bg-slate-100 px-2 py-1 text-xs dark:bg-slate-800">
              <FileText className="h-3.5 w-3.5" />{f.name} <span className="text-slate-400">{bytes(f.size)}</span>
              <button type="button" aria-label={`Remove ${f.name}`} onClick={() => setFiles((x) => x.filter((_, j) => j !== i))}><X className="h-3.5 w-3.5" /></button>
            </li>
          ))}
        </ul>
      )}
      {error && <p role="alert" className="mb-2 text-sm font-medium text-rose-600">{error}</p>}
      <div className="flex flex-wrap items-center justify-between gap-2 border-t border-slate-100 pt-2 dark:border-slate-800">
        <div>
          <input ref={input} type="file" multiple accept={ALLOWED_UPLOAD} className="hidden" onChange={(e) => { addFiles(e.target.files); e.target.value = ""; }} />
          <button type="button" disabled={disabled} onClick={() => input.current?.click()} className="inline-flex items-center gap-1.5 rounded-lg px-2 py-1.5 text-xs font-semibold text-slate-600 hover:bg-slate-100 disabled:opacity-50 dark:text-slate-300 dark:hover:bg-slate-800">
            <Paperclip className="h-4 w-4" /> Attach (PDF, PNG, JPG · {maxMb} MB)
          </button>
        </div>
        <div className="flex flex-wrap gap-2">
          {modes.map((mode) => (
            <button key={mode} type="button" disabled={disabled || Boolean(busy)} onClick={() => send(mode)}
              className={`inline-flex items-center gap-1.5 rounded-xl px-3 py-2 text-xs font-bold disabled:opacity-50 ${mode === "reply" ? "bg-blue-600 text-white" : mode === "internal" ? "border border-amber-300 bg-amber-50 text-amber-900 dark:border-amber-500/40 dark:bg-amber-500/10 dark:text-amber-100" : "border border-slate-300 text-slate-700 dark:border-slate-700 dark:text-slate-200"}`}>
              {busy === mode ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : mode === "internal" ? <Lock className="h-3.5 w-3.5" /> : <Send className="h-3.5 w-3.5" />}{labels[mode]}
            </button>
          ))}
        </div>
      </div>
    </div>
  );
}

/** Activity timeline (history rows). */
export function TicketTimeline({ history }) {
  const label = (h) => {
    switch (h.action) {
      case "Created": return "Ticket created";
      case "StatusChanged": return `Status: ${h.fromValue ?? "—"} → ${h.toValue}`;
      case "PriorityChanged": return `Priority: ${h.fromValue} → ${h.toValue}`;
      case "Assigned": return h.toValue ? `Assigned to ${h.toValue}` : "Assigned to support";
      case "Reassigned": return h.toValue ? `Reassigned to ${h.toValue}` : "Reassigned";
      case "Unassigned": return "Unassigned";
      case "Reopened": return "Reopened";
      case "PublicReply": return "Support replied";
      case "InformationRequested": return "Support asked for more information";
      case "InternalNote": return "Internal note added";
      default: return h.action;
    }
  };
  if (!history?.length) return null;
  return (
    <ol className="relative space-y-3 border-l border-slate-200 pl-4 dark:border-slate-700">
      {history.slice().reverse().map((h, i) => (
        <li key={i} className="text-sm">
          <span className="absolute -left-[5px] mt-1.5 h-2.5 w-2.5 rounded-full bg-blue-500 ring-4 ring-white dark:ring-slate-900" aria-hidden="true" />
          <p className="font-semibold text-slate-800 dark:text-slate-100">{label(h)}</p>
          <p className="text-xs text-slate-500">{h.actorName ? `${h.actorName} · ` : ""}{formatDateTime(h.createdAt)}</p>
          {h.note && <p className="mt-0.5 text-xs text-slate-600 dark:text-slate-300">“{h.note}”</p>}
        </li>
      ))}
    </ol>
  );
}
