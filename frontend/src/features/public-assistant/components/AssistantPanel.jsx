import { useEffect, useRef, useState } from "react";
import { BookOpen, CalendarDays, Compass, IndianRupee, Loader2, Phone, RefreshCw, Send, ThumbsDown, ThumbsUp, Users, X } from "lucide-react";
import { resolvePhotoUrl } from "@shared/services/profilePhotoService";
import AssistantCards from "./AssistantCards";
import CounselorForm from "./CounselorForm";
import { brandStyle, initials } from "../assistantFormat";

const ACTION_ICONS = {
  explore_courses: BookOpen, fees_duration: IndianRupee, find_course: Compass, meet_mentors: Users, upcoming_batches: CalendarDays, talk_counselor: Phone,
};

/** Bold (**text**) and "- " lists only; everything is rendered as text, never as HTML. */
function RichText({ text }) {
  const bold = (line) => line.split(/(\*\*[^*]+\*\*)/g).map((part, i) =>
    (part.startsWith("**") && part.endsWith("**") && part.length > 4 ? <strong key={i}>{part.slice(2, -2)}</strong> : part));
  const blocks = [];
  let list = null;
  String(text || "").split("\n").forEach((raw) => {
    const line = raw.trim();
    const item = /^[-*•]\s+(.*)$/.exec(line);
    if (item) { if (!list) { list = []; blocks.push(list); } list.push(item[1]); return; }
    list = null;
    if (line) blocks.push(line);
  });
  return blocks.map((block, i) => (Array.isArray(block)
    ? <ul key={i} className="list-disc space-y-1 pl-5">{block.map((item, j) => <li key={j}>{bold(item)}</li>)}</ul>
    : <p key={i}>{bold(block)}</p>));
}

function Avatar({ config, size = "h-10 w-10" }) {
  const [failed, setFailed] = useState(false);
  const src = config.logoUrl && !failed ? resolvePhotoUrl(config.logoUrl) : "";
  return src
    ? <img src={src} alt="" width="40" height="40" loading="lazy" onError={() => setFailed(true)} className={`${size} shrink-0 rounded-full bg-white object-contain p-0.5`} />
    : <span className={`grid ${size} shrink-0 place-items-center rounded-full bg-[var(--pa-accent)] text-xs font-bold text-[var(--pa-on-accent)]`} aria-hidden="true">{initials(config.instituteName)}</span>;
}

function Answer({ message, links, onCounselor, onRate }) {
  const rate = "grid h-8 w-8 place-items-center rounded-full border border-slate-200 bg-white text-slate-500 transition hover:text-slate-900 focus-visible:outline-2 focus-visible:outline-[var(--pa-primary)]";
  return (
    <li className="space-y-2">
      <div className="max-w-[92%] space-y-2 rounded-2xl rounded-tl-md border border-slate-200 bg-white px-3.5 py-2.5 text-sm leading-6 text-slate-800 shadow-sm"><RichText text={message.content} /></div>
      <AssistantCards cards={message.cards} links={links} onCounselor={onCounselor} />
      {typeof message.id === "number" && onRate ? (
        <div className="flex gap-1.5">
          <button type="button" className={`${rate} ${message.feedback === 1 ? "border-emerald-400 text-emerald-700" : ""}`} aria-label="Helpful" aria-pressed={message.feedback === 1} onClick={() => onRate(message, message.feedback === 1 ? 0 : 1)}><ThumbsUp className="h-3.5 w-3.5" /></button>
          <button type="button" className={`${rate} ${message.feedback === -1 ? "border-rose-400 text-rose-700" : ""}`} aria-label="Not helpful" aria-pressed={message.feedback === -1} onClick={() => onRate(message, message.feedback === -1 ? 0 : -1)}><ThumbsDown className="h-3.5 w-3.5" /></button>
        </div>
      ) : null}
    </li>
  );
}

/**
 * The assistant panel itself, with no network code: the live widget and the settings page's live preview both
 * render it. Everything visitors see (name, logo, colours, texts, questions) comes from `config`.
 */
export default function AssistantPanel({
  config, messages = [], quickReplies = [], sending = false, status = "ready", error = "", links,
  onSend, onAction, onRate, onRetry, onResend, onLead, onClose, className = "",
}) {
  const [input, setInput] = useState("");
  const [formOpen, setFormOpen] = useState(false);
  const scroller = useRef(null);
  const textarea = useRef(null);
  const max = config.maxInputChars || 600;
  const chatting = messages.length > 0;

  useEffect(() => {
    const el = scroller.current;
    if (el) el.scrollTop = el.scrollHeight;
  }, [messages, sending, formOpen]);

  useEffect(() => {
    const el = textarea.current;
    if (!el) return;
    el.style.height = "auto";
    el.style.height = `${Math.min(el.scrollHeight, 112)}px`;
  }, [input]);

  const send = () => {
    const text = input.trim();
    if (!text || sending || status !== "ready") return;
    setInput("");
    onSend?.(text);
  };

  const act = (action) => {
    if (sending || status !== "ready") return;
    if (action.id === "talk_counselor" && config.leadCapture) { setFormOpen(true); return; }
    onAction?.(action);
  };

  const chip = "rounded-full border border-slate-300 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 transition hover:border-[var(--pa-primary)] hover:text-[var(--pa-primary)] focus-visible:outline-2 focus-visible:outline-[var(--pa-primary)] disabled:opacity-50";

  return (
    <div style={brandStyle(config)} className={`flex h-full min-h-0 w-full flex-col overflow-hidden bg-slate-50 text-slate-900 ${className}`}>
      <header className="flex shrink-0 items-center gap-3 bg-[var(--pa-primary)] px-4 py-3 text-[var(--pa-on-primary)]">
        <Avatar config={config} />
        <div className="min-w-0 flex-1">
          <h2 className="truncate text-sm font-bold leading-5">{config.assistantName}</h2>
          <p className="truncate text-xs opacity-85">{config.subtitle}</p>
        </div>
        {onClose ? (
          <button type="button" onClick={onClose} aria-label="Close chat" className="grid h-10 w-10 shrink-0 place-items-center rounded-full transition hover:bg-black/15 focus-visible:outline-2 focus-visible:outline-current"><X className="h-5 w-5" /></button>
        ) : null}
      </header>

      {formOpen ? (
        <div className="min-h-0 flex-1 bg-white">
          <CounselorForm instituteName={config.instituteName} courses={config.courses} onSubmit={(payload) => onLead?.(payload)} onClose={() => setFormOpen(false)} />
        </div>
      ) : (
        <>
          <div ref={scroller} className="min-h-0 flex-1 overflow-y-auto overscroll-contain px-3.5 py-4">
            {status === "loading" ? (
              <p role="status" className="flex h-full items-center justify-center gap-2 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />Starting the chat…</p>
            ) : status === "error" ? (
              <div role="alert" className="flex h-full flex-col items-center justify-center gap-3 text-center">
                <p className="max-w-64 text-sm text-slate-700">{error || "The chat couldn't start. Please check your connection and try again."}</p>
                {onRetry ? <button type="button" onClick={onRetry} className="inline-flex items-center gap-2 rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm font-bold text-slate-800"><RefreshCw className="h-4 w-4" aria-hidden="true" />Try again</button> : null}
              </div>
            ) : !chatting ? (
              <div className="space-y-4">
                <div className="max-w-[92%] rounded-2xl rounded-tl-md border border-slate-200 bg-white px-3.5 py-2.5 text-sm leading-6 text-slate-800 shadow-sm">{config.welcomeMessage}</div>
                <ul className="grid grid-cols-2 gap-2" aria-label="Quick actions">
                  {(config.quickActions || []).map((action) => {
                    const Icon = ACTION_ICONS[action.id] || Compass;
                    return (
                      <li key={action.id}>
                        <button type="button" onClick={() => act(action)}
                          className="flex h-full min-h-16 w-full flex-col items-start gap-1.5 rounded-2xl border border-slate-200 bg-white p-3 text-left text-xs font-bold text-slate-800 shadow-sm transition hover:border-[var(--pa-primary)] focus-visible:outline-2 focus-visible:outline-[var(--pa-primary)]">
                          <Icon className="h-4 w-4 text-[var(--pa-primary)]" aria-hidden="true" />{action.label}
                        </button>
                      </li>
                    );
                  })}
                </ul>
                {config.suggestedQuestions?.length ? (
                  <div>
                    <p className="mb-2 text-xs font-semibold text-slate-500">People also ask</p>
                    <ul className="flex flex-wrap gap-2">
                      {config.suggestedQuestions.map((q) => <li key={q}><button type="button" className={chip} onClick={() => onSend?.(q)}>{q}</button></li>)}
                    </ul>
                  </div>
                ) : null}
              </div>
            ) : (
              <ol className="space-y-3" aria-live="polite" aria-label="Conversation">
                {messages.map((m) => (m.sender === "visitor" ? (
                  <li key={m.key ?? m.id} className="flex justify-end">
                    <p className="max-w-[85%] whitespace-pre-wrap break-words rounded-2xl rounded-br-md bg-[var(--pa-primary)] px-3.5 py-2.5 text-sm leading-6 text-[var(--pa-on-primary)]">{m.content}</p>
                  </li>
                ) : m.sender === "error" ? (
                  <li key={m.key} role="alert" className="max-w-[92%] rounded-2xl border border-rose-200 bg-rose-50 px-3.5 py-2.5 text-sm text-rose-800">
                    {m.content}
                    {m.retryable && onResend ? <button type="button" onClick={() => onResend(m)} className="ml-2 font-bold underline underline-offset-2">Try again</button> : null}
                  </li>
                ) : (
                  <Answer key={m.key ?? m.id} message={m} links={links} onCounselor={() => setFormOpen(true)} onRate={onRate} />
                )))}
                {sending ? (
                  <li role="status" className="inline-flex items-center gap-2 rounded-2xl rounded-tl-md border border-slate-200 bg-white px-3.5 py-2.5 text-sm text-slate-500 shadow-sm">
                    <Loader2 className="h-3.5 w-3.5 animate-spin" aria-hidden="true" />Typing…
                  </li>
                ) : null}
                {!sending && quickReplies.length ? (
                  <li><ul className="flex flex-wrap gap-2" aria-label="Suggested next questions">
                    {quickReplies.map((action) => <li key={action.id}><button type="button" className={chip} onClick={() => act(action)}>{action.label}</button></li>)}
                  </ul></li>
                ) : null}
              </ol>
            )}
          </div>

          <form className="shrink-0 border-t border-slate-200 bg-white p-3" onSubmit={(e) => { e.preventDefault(); send(); }}>
            <div className="flex items-end gap-2 rounded-2xl border border-slate-300 bg-white px-3 py-1.5 focus-within:border-[var(--pa-primary)] focus-within:outline-2 focus-within:outline-[var(--pa-primary)]">
              <label htmlFor="public-assistant-input" className="sr-only">Your question</label>
              <textarea id="public-assistant-input" ref={textarea} rows={1} value={input} maxLength={max} disabled={status !== "ready"}
                onChange={(e) => setInput(e.target.value)}
                onKeyDown={(e) => { if (e.key === "Enter" && !e.shiftKey && !e.nativeEvent.isComposing) { e.preventDefault(); send(); } }}
                placeholder={config.placeholder} className="max-h-28 min-h-9 flex-1 resize-none bg-transparent py-1.5 text-base text-slate-900 placeholder:text-slate-400 focus:outline-none sm:text-sm" />
              <button type="submit" disabled={!input.trim() || sending || status !== "ready"} aria-label="Send"
                className="grid h-10 w-10 shrink-0 place-items-center rounded-full bg-[var(--pa-primary)] text-[var(--pa-on-primary)] transition disabled:opacity-40 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--pa-primary)]">
                {sending ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Send className="h-4 w-4" aria-hidden="true" />}
              </button>
            </div>
            <p className="mt-1.5 text-center text-[11px] text-slate-500">Answers come from {config.instituteName}&apos;s published information. Confirm fees and dates with the institute.</p>
          </form>
        </>
      )}
    </div>
  );
}
