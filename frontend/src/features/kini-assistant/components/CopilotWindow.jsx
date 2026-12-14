import { useEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { AnimatePresence, motion } from "framer-motion";
import {
  AlertTriangle, Bot, Check, ChevronDown, Copy, History, Loader2, MessageSquarePlus, RefreshCw, Send, Sparkles, Square,
  ThumbsDown, ThumbsUp, Trash2, X,
} from "lucide-react";
import CopilotBlocks, { CopilotMarkdown } from "./CopilotBlocks";
import { accentOf } from "../services/copilotFormat";

const toolLabel = (name) => String(name || "").replace(/_/g, " ");

const iconButton = "grid h-9 w-9 place-items-center rounded-full text-slate-500 transition hover:bg-slate-100 hover:text-slate-900 disabled:cursor-not-allowed disabled:opacity-40 dark:text-slate-400 dark:hover:bg-slate-900 dark:hover:text-white";
const actionButton = "grid h-7 w-7 place-items-center rounded-full border border-slate-200 bg-white text-slate-500 transition hover:text-slate-900 disabled:opacity-40 dark:border-slate-800 dark:bg-slate-950 dark:text-slate-400 dark:hover:text-white";

function AnswerActions({ message, canRegenerate, onRegenerate, onRate }) {
  const [copied, setCopied] = useState(false);
  const copy = async () => {
    try { await navigator.clipboard.writeText(message.content || ""); setCopied(true); setTimeout(() => setCopied(false), 1500); } catch { /* best effort */ }
  };
  const saved = typeof message.id === "number";
  return (
    <div className="flex items-center gap-1.5">
      <button type="button" className={actionButton} onClick={copy} aria-label="Copy answer" title="Copy">{copied ? <Check className="h-3.5 w-3.5" /> : <Copy className="h-3.5 w-3.5" />}</button>
      {canRegenerate ? <button type="button" className={actionButton} onClick={() => onRegenerate(message)} aria-label="Regenerate answer" title="Regenerate"><RefreshCw className="h-3.5 w-3.5" /></button> : null}
      {saved ? (
        <>
          <button type="button" className={`${actionButton} ${message.feedback === 1 ? "border-emerald-300 text-emerald-600" : ""}`} onClick={() => onRate(message, 1)} aria-label="Helpful" aria-pressed={message.feedback === 1} title="Helpful"><ThumbsUp className="h-3.5 w-3.5" /></button>
          <button type="button" className={`${actionButton} ${message.feedback === -1 ? "border-rose-300 text-rose-600" : ""}`} onClick={() => onRate(message, -1)} aria-label="Not helpful" aria-pressed={message.feedback === -1} title="Not helpful"><ThumbsDown className="h-3.5 w-3.5" /></button>
        </>
      ) : null}
    </div>
  );
}

function Message({ message, accent, statusText, canRegenerate, onRegenerate, onRate }) {
  const a = accentOf(accent);
  if (message.sender === "user") {
    return (
      <article className="flex justify-end">
        <p className={`max-w-[min(40rem,85%)] whitespace-pre-wrap rounded-[1.4rem] rounded-br-md bg-gradient-to-br ${a.bubble} px-4 py-2.5 text-sm leading-6 text-white shadow-sm`}>{message.content}</p>
      </article>
    );
  }
  const streaming = message.status === "streaming";
  const running = Object.entries(message.running || {});
  return (
    <article className="flex min-w-0 items-start gap-2" aria-busy={streaming}>
      <span className={`grid h-8 w-8 shrink-0 place-items-center rounded-xl ${a.soft}`}><Bot className="h-4 w-4" /></span>
      <div className="flex min-w-0 flex-1 flex-col gap-2">
        {streaming && running.length ? (
          <ul className="flex flex-wrap gap-1.5" aria-label="Data being checked">
            {running.map(([name, status]) => (
              <li key={name} className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2 py-0.5 text-[11px] text-slate-600 dark:bg-slate-900 dark:text-slate-300">
                {status === "running" ? <Loader2 className="h-3 w-3 animate-spin" /> : status === "ok" ? <Check className="h-3 w-3 text-emerald-600" /> : <AlertTriangle className="h-3 w-3 text-amber-600" />}
                {toolLabel(name)}
              </li>
            ))}
          </ul>
        ) : null}
        <CopilotBlocks blocks={message.blocks} accent={accent} />
        {message.content || message.status === "error" || (streaming && !message.blocks?.length) ? (
          <div className={`rounded-[1.4rem] rounded-tl-md border px-4 py-3 text-sm leading-6 ${message.status === "error" ? "border-rose-200 bg-rose-50 text-rose-700 dark:border-rose-900/50 dark:bg-rose-950/40 dark:text-rose-200" : "border-slate-200 bg-white text-slate-800 dark:border-slate-800 dark:bg-slate-900 dark:text-slate-100"}`}>
            {message.content ? <CopilotMarkdown content={message.content} /> : null}
            {streaming && !message.content ? (
              <p className="flex items-center gap-2 text-slate-500 dark:text-slate-400" role="status"><Loader2 className="h-3.5 w-3.5 animate-spin" />{statusText || "Thinking"}…</p>
            ) : null}
            {message.status === "error" ? <p role="alert">{message.error}</p> : null}
          </div>
        ) : null}
        {!streaming && message.status !== "error" ? (
          <div className="flex flex-wrap items-center gap-2">
            <AnswerActions message={message} canRegenerate={canRegenerate} onRegenerate={onRegenerate} onRate={onRate} />
            {message.failureCode === "STOPPED" ? <span className="text-[11px] text-slate-500">Stopped</span> : null}
            {message.failureCode === "AI_UNAVAILABLE" || message.failureCode === "AI_BUDGET_EXCEEDED" ? <span className="text-[11px] text-amber-700 dark:text-amber-300">Data only, no AI explanation</span> : null}
          </div>
        ) : null}
      </div>
    </article>
  );
}

function Suggestions({ title, items, onPick, accent, disabled }) {
  if (!items?.length) return null;
  const a = accentOf(accent);
  return (
    <section aria-label={title}>
      <h3 className="mb-2 text-[11px] font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400">{title}</h3>
      <div className="flex flex-wrap gap-2">
        {items.map((s) => (
          <button key={s.id} type="button" disabled={disabled} onClick={() => onPick(s)}
            className={`rounded-full border border-slate-200 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 transition disabled:opacity-50 dark:border-slate-800 dark:bg-slate-900 dark:text-slate-200 ${a.chip}`}>
            {s.label}
          </button>
        ))}
      </div>
    </section>
  );
}

function HistoryList({ copilot, onPicked }) {
  const { conversations, activeId, openConversation, isStreaming } = copilot;
  return (
    <nav aria-label="Conversation history" className="flex min-h-0 flex-col gap-1 overflow-y-auto p-3">
      <h3 className="px-2 pb-1 text-[11px] font-semibold uppercase tracking-wide text-slate-500">Recent conversations</h3>
      {conversations.length ? conversations.map((c) => (
        <button key={c.id} type="button" disabled={isStreaming} onClick={() => { openConversation(c.id); onPicked?.(); }}
          aria-current={c.id === activeId ? "true" : undefined}
          className={`truncate rounded-xl px-2.5 py-2 text-left text-xs transition disabled:opacity-50 ${c.id === activeId ? "bg-white font-semibold text-slate-900 shadow-sm dark:bg-slate-900 dark:text-white" : "text-slate-600 hover:bg-white/70 dark:text-slate-300 dark:hover:bg-slate-900/70"}`}>
          {c.title}
        </button>
      )) : <p className="px-2 text-xs text-slate-500">No conversations yet.</p>}
    </nav>
  );
}

export default function CopilotWindow({ copilot, open, setOpen }) {
  const { profile, profileError, messages, input, setInput, isStreaming, statusText, notice, latestAnswerId, activeId, loadingConversation } = copilot;
  const accent = profile?.accent || "blue";
  const a = accentOf(accent);
  const [historyOpen, setHistoryOpen] = useState(false);
  // The conversation waiting for delete confirmation; switching conversations cancels it.
  const [confirmDeleteId, setConfirmDeleteId] = useState(null);
  const confirmDelete = confirmDeleteId != null && confirmDeleteId === activeId;
  const [hasOpenDialog, setHasOpenDialog] = useState(false);
  const [showJump, setShowJump] = useState(false);
  const scrollRef = useRef(null);
  const textareaRef = useRef(null);
  const max = profile?.maxInputChars || 2000;

  useEffect(() => { if (open) textareaRef.current?.focus(); }, [open]);
  useEffect(() => {
    const el = textareaRef.current;
    if (!el) return;
    el.style.height = "auto";
    el.style.height = `${Math.min(el.scrollHeight, 132)}px`;
  }, [input]);
  useEffect(() => {
    const onKey = (e) => { if (e.key === "Escape") setOpen(false); };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [setOpen]);
  useEffect(() => {
    if (typeof document === "undefined") return undefined;
    const update = () => setHasOpenDialog(Boolean(document.querySelector('[role="dialog"][aria-modal="true"]')));
    update();
    const observer = new MutationObserver(update);
    observer.observe(document.body, { subtree: true, childList: true, attributes: true, attributeFilter: ["role", "aria-modal"] });
    return () => observer.disconnect();
  }, []);
  useEffect(() => {
    const el = scrollRef.current;
    if (el && typeof el.scrollTo === "function") el.scrollTo({ top: el.scrollHeight, behavior: "smooth" });
  }, [messages, open]);

  const submit = () => copilot.send({ text: input });
  const empty = !messages.length;
  const portal = (
    <>
      {!open && !hasOpenDialog ? (
        <motion.button type="button" onClick={() => setOpen(true)} aria-label={`Open ${profile?.title || "Kini Assistant"}`} aria-expanded={open}
          whileHover={{ scale: 1.04 }} whileTap={{ scale: 0.97 }}
          className={`fixed bottom-20 right-4 z-[80] grid h-12 w-12 place-items-center rounded-2xl bg-gradient-to-br ${a.gradient} text-white shadow-[0_14px_36px_rgba(15,23,42,0.24)] ring-1 ring-white/50 sm:bottom-6 sm:right-6`}>
          <Sparkles className="h-5 w-5" />
        </motion.button>
      ) : null}

      <AnimatePresence>
        {open ? (
          <motion.section role="dialog" aria-label={profile?.title || "Kini Assistant"}
            initial={{ opacity: 0, y: 18, scale: 0.98 }} animate={{ opacity: 1, y: 0, scale: 1 }} exit={{ opacity: 0, y: 18, scale: 0.98 }}
            transition={{ duration: 0.22, ease: [0.16, 1, 0.3, 1] }}
            className="fixed inset-x-0 bottom-0 z-[90] flex h-[92dvh] w-full flex-col overflow-hidden rounded-t-[2rem] border border-slate-200 bg-white/95 shadow-[0_-24px_80px_rgba(15,23,42,0.22)] backdrop-blur-2xl dark:border-slate-800 dark:bg-slate-950/95 sm:inset-auto sm:bottom-[5.75rem] sm:right-6 sm:h-[min(82dvh,46rem)] sm:w-[min(64rem,calc(100vw-1.5rem))] sm:rounded-[1.8rem]">
            <header className="flex shrink-0 items-center justify-between gap-3 border-b border-slate-200/80 px-4 py-3 dark:border-slate-800/80">
              <div className="flex min-w-0 items-center gap-2.5">
                <span className={`grid h-10 w-10 shrink-0 place-items-center rounded-2xl bg-gradient-to-br ${a.gradient} text-white`}><Sparkles className="h-4.5 w-4.5" /></span>
                <div className="min-w-0">
                  <h2 className="truncate text-[15px] font-semibold tracking-tight text-slate-950 dark:text-white">{profile?.title || "Kini Assistant"}</h2>
                  <p className="flex flex-wrap items-center gap-2 text-xs text-slate-500 dark:text-slate-400">
                    <span className={`rounded-full px-2 py-0.5 font-medium ${a.soft}`}>{profile?.subtitle || "AI Copilot"}</span>
                    {profile && !profile.aiAvailable ? <span className="text-amber-700 dark:text-amber-300" title={profile.aiUnavailableReason || ""}>Live data only</span> : null}
                  </p>
                </div>
              </div>
              <div className="flex shrink-0 items-center gap-1">
                <button type="button" className={`${iconButton} lg:hidden`} onClick={() => setHistoryOpen((v) => !v)} aria-label="Conversation history" aria-expanded={historyOpen} title="History"><History className="h-4 w-4" /></button>
                <button type="button" className={iconButton} onClick={copilot.newConversation} disabled={isStreaming} aria-label="New conversation" title="New conversation"><MessageSquarePlus className="h-4 w-4" /></button>
                {confirmDelete ? (
                  <span className="flex items-center gap-1 rounded-full bg-rose-50 px-2 py-1 text-xs text-rose-700 dark:bg-rose-950/40 dark:text-rose-200" role="group" aria-label="Confirm delete">
                    Delete this conversation?
                    <button type="button" className="rounded-full bg-rose-600 px-2 py-0.5 font-semibold text-white" onClick={() => { copilot.deleteConversation(); setConfirmDeleteId(null); }}>Delete</button>
                    <button type="button" className="rounded-full px-2 py-0.5 font-semibold" onClick={() => setConfirmDeleteId(null)}>Cancel</button>
                  </span>
                ) : (
                  <button type="button" className={iconButton} onClick={() => setConfirmDeleteId(activeId)} disabled={!activeId || isStreaming} aria-label="Delete conversation" title="Delete conversation"><Trash2 className="h-4 w-4" /></button>
                )}
                <button type="button" className={iconButton} onClick={() => setOpen(false)} aria-label="Close assistant" title="Close"><X className="h-4 w-4" /></button>
              </div>
            </header>

            <div className="relative grid min-h-0 flex-1 grid-cols-[minmax(0,1fr)] lg:grid-cols-[14rem_minmax(0,1fr)]">
              <aside className={`${historyOpen ? "absolute inset-y-0 left-0 z-10 flex w-64 shadow-xl" : "hidden"} min-h-0 flex-col border-r border-slate-200/80 bg-slate-50/95 dark:border-slate-800/80 dark:bg-slate-950/95 lg:static lg:flex lg:w-auto lg:shadow-none`}>
                <HistoryList copilot={copilot} onPicked={() => setHistoryOpen(false)} />
              </aside>

              <div className="flex min-h-0 min-w-0 flex-col">
                <div ref={scrollRef} onScroll={(e) => { const t = e.currentTarget; setShowJump(t.scrollHeight - t.scrollTop - t.clientHeight > 120); }}
                  className="relative min-h-0 flex-1 overflow-y-auto px-3 py-4 sm:px-5" aria-live="polite">
                  <div className="mx-auto flex w-full max-w-3xl flex-col gap-4">
                    {profileError ? <p role="alert" className="rounded-xl bg-rose-50 px-3 py-2 text-sm text-rose-700 dark:bg-rose-950/40 dark:text-rose-200">{profileError}</p> : null}
                    {!profile && !profileError ? <p className="flex items-center gap-2 text-sm text-slate-500" role="status"><Loader2 className="h-4 w-4 animate-spin" />Loading…</p> : null}
                    {loadingConversation ? <p className="flex items-center gap-2 text-sm text-slate-500" role="status"><Loader2 className="h-4 w-4 animate-spin" />Opening conversation…</p> : null}
                    {profile && empty && !loadingConversation ? (
                      <div className="flex flex-col gap-5 pt-2">
                        <div className={`rounded-2xl p-4 text-sm leading-6 ${a.soft}`}>{profile.welcome}</div>
                        {profile.aiAvailable ? null : <p className="text-xs text-amber-700 dark:text-amber-300">{profile.aiUnavailableReason} The suggested questions still show live Kini data.</p>}
                        <Suggestions title="On this page" items={profile.pageSuggestions} onPick={(s) => copilot.send({ suggestion: s })} accent={accent} disabled={isStreaming} />
                        <Suggestions title="Try asking" items={profile.suggestions} onPick={(s) => copilot.send({ suggestion: s })} accent={accent} disabled={isStreaming} />
                      </div>
                    ) : null}
                    {messages.map((m) => (
                      <Message key={m.id} message={m} accent={accent} statusText={statusText}
                        canRegenerate={!isStreaming && m.id === latestAnswerId && typeof m.id === "number"}
                        onRegenerate={copilot.regenerate} onRate={copilot.rate} />
                    ))}
                    {!empty && profile?.pageSuggestions?.length && !isStreaming ? (
                      <Suggestions title="On this page" items={profile.pageSuggestions} onPick={(s) => copilot.send({ suggestion: s })} accent={accent} disabled={isStreaming} />
                    ) : null}
                  </div>
                  {showJump ? (
                    <button type="button" onClick={() => scrollRef.current?.scrollTo({ top: scrollRef.current.scrollHeight, behavior: "smooth" })}
                      className="sticky bottom-2 left-full ml-auto flex items-center gap-1 rounded-full border border-slate-200 bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 shadow dark:border-slate-800 dark:bg-slate-950 dark:text-slate-200">
                      <ChevronDown className="h-3.5 w-3.5" />Latest
                    </button>
                  ) : null}
                </div>

                <div className="border-t border-slate-200 px-3 py-3 dark:border-slate-800 sm:px-4">
                  {notice ? <p role="alert" className="mb-2 text-xs text-rose-600 dark:text-rose-300">{notice}</p> : null}
                  <div className={`flex items-end gap-2 rounded-[1.35rem] border border-slate-200 bg-slate-50 px-2.5 py-2 transition focus-within:ring-2 dark:border-slate-800 dark:bg-slate-900 ${a.ring}`}>
                    <label className="sr-only" htmlFor="kini-copilot-input">Message {profile?.title || "Kini Assistant"}</label>
                    <textarea id="kini-copilot-input" ref={textareaRef} value={input} rows={1} maxLength={max}
                      onChange={(e) => setInput(e.target.value)}
                      onKeyDown={(e) => { if (e.key === "Enter" && !e.shiftKey) { e.preventDefault(); if (!isStreaming) submit(); } }}
                      placeholder={profile?.placeholder || "Ask anything…"}
                      className="max-h-36 min-w-0 flex-1 resize-none border-0 bg-transparent px-2 py-2 text-[15px] leading-6 text-slate-900 outline-none placeholder:text-slate-400 dark:text-white" />
                    {isStreaming ? (
                      <button type="button" onClick={copilot.stop} aria-label="Stop answer" title="Stop"
                        className="grid h-11 w-11 shrink-0 place-items-center rounded-[1.1rem] bg-slate-900 text-white dark:bg-white dark:text-slate-900">
                        <Square className="h-4 w-4 fill-current" />
                      </button>
                    ) : (
                      <button type="button" onClick={submit} disabled={!input.trim() || !profile} aria-label="Send message" title="Send"
                        className={`grid h-11 w-11 shrink-0 place-items-center rounded-[1.1rem] bg-gradient-to-br ${a.gradient} text-white transition disabled:cursor-not-allowed disabled:opacity-40`}>
                        <Send className="h-4 w-4" />
                      </button>
                    )}
                  </div>
                  <p className="mt-1.5 flex justify-between px-1 text-[11px] text-slate-400">
                    <span>Answers use your Kini data. AI can make mistakes; check important details.</span>
                    {input.length > max * 0.8 ? <span>{input.length}/{max}</span> : null}
                  </p>
                </div>
              </div>
            </div>
          </motion.section>
        ) : null}
      </AnimatePresence>
    </>
  );

  return typeof document !== "undefined" ? createPortal(portal, document.body) : null;
}
