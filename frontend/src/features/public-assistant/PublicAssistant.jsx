import { useEffect, useMemo, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { useNavigate } from "react-router-dom";
import { MessageCircle, X } from "lucide-react";
import AssistantPanel from "./components/AssistantPanel";
import { usePublicAssistant } from "./hooks/usePublicAssistant";
import { brandStyle } from "./assistantFormat";
import { courseLinks } from "./assistantRoutes";

/**
 * The public AI admission assistant: a launcher at the bottom right and a chat panel (about 430 × 640 px on
 * desktop, full screen on phones). One component for every institute; name, logo, colours, texts and data all
 * come from the server for the institute whose page this is. `slug` is that institute's website address
 * (omit it on the main site).
 */
export default function PublicAssistant({ slug }) {
  const [open, setOpen] = useState(false);
  const assistant = usePublicAssistant(slug, open);
  const navigate = useNavigate();
  const launcher = useRef(null);
  const panel = useRef(null);
  const { config } = assistant;
  const links = useMemo(() => (config ? courseLinks(config, navigate) : null), [config, navigate]);

  useEffect(() => {
    if (!open) return undefined;
    const onKey = (event) => { if (event.key === "Escape") { setOpen(false); launcher.current?.focus(); } };
    window.addEventListener("keydown", onKey);
    panel.current?.querySelector("textarea, button")?.focus();
    return () => window.removeEventListener("keydown", onKey);
  }, [open]);

  if (!config || typeof document === "undefined") return null;

  const close = () => { setOpen(false); launcher.current?.focus(); };

  return createPortal(
    <div style={brandStyle(config)}>
      {open ? (
        <section ref={panel} role="dialog" aria-label={`${config.assistantName} chat`}
          className="fixed inset-0 z-[90] flex flex-col bg-white pb-[env(safe-area-inset-bottom)] sm:inset-auto sm:bottom-24 sm:right-6 sm:h-[min(640px,calc(100dvh-7.5rem))] sm:w-[430px] sm:overflow-hidden sm:rounded-3xl sm:border sm:border-slate-200 sm:pb-0 sm:shadow-[0_24px_70px_rgba(15,23,42,0.28)]">
          <AssistantPanel
            config={config} messages={assistant.messages} quickReplies={assistant.quickReplies} sending={assistant.sending}
            status={assistant.status === "idle" ? "loading" : assistant.status} error={assistant.error} links={links}
            onSend={assistant.send} onAction={assistant.runAction} onRate={assistant.rate} onRetry={assistant.retry}
            onLead={assistant.submitLead} onResend={assistant.resend} onClose={close} />
        </section>
      ) : null}
      <button ref={launcher} type="button" onClick={() => setOpen((v) => !v)} aria-expanded={open} aria-label={open ? "Close chat" : `Chat with ${config.assistantName}`}
        className={`fixed bottom-20 right-4 z-[80] h-14 w-14 place-items-center rounded-full bg-[var(--pa-primary)] text-[var(--pa-on-primary)] shadow-[0_12px_32px_rgba(15,23,42,0.3)] ring-2 ring-white transition hover:brightness-110 focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-[var(--pa-primary)] sm:bottom-6 sm:right-6 ${open ? "hidden sm:grid" : "grid"}`}>
        {open ? <X className="h-6 w-6" aria-hidden="true" /> : <MessageCircle className="h-6 w-6" aria-hidden="true" />}
      </button>
    </div>,
    document.body,
  );
}
