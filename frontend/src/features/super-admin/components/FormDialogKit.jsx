import { ChevronDown, Info, X } from "lucide-react";
import Modal from "@shared/components/Modal";
import { fieldClass } from "./formDialogStyles";

/**
 * Shared pieces for the large Super Admin form dialogs (plan editor, announcement editor):
 * a teal side rail, a header with a round close button, a scrolling body and a fixed footer,
 * plus tinted section cards and inputs with an icon inside the left edge.
 */

export function ErrorText({ children }) {
  return children ? <span className="mt-1 block text-[11px] font-medium text-rose-600">{children}</span> : null;
}

export function Field({ label, required, error, hint, as: Tag = "label", children }) {
  return (
    <Tag className="block min-w-0">
      <span className="mb-1 block text-[13px] font-bold text-[#0B1F4D] dark:text-slate-100">
        {label}
        {required && <span className="ml-0.5 text-rose-500">*</span>}
      </span>
      {children}
      {error ? <ErrorText>{error}</ErrorText> : hint ? (
        <span className="mt-1 flex items-center gap-1 text-[11px] text-slate-500"><Info className="h-3 w-3 shrink-0" aria-hidden="true" />{hint}</span>
      ) : null}
    </Tag>
  );
}

/** An input with an icon inside its left edge. */
export function IconInput({ Icon, invalid, ...props }) {
  return (
    <span className="relative block">
      <Icon className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
      <input aria-invalid={invalid || undefined} className={fieldClass(invalid)} {...props} />
    </span>
  );
}

export function IconSelect({ Icon, invalid, children, ...props }) {
  return (
    <span className="relative block">
      <Icon className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
      <select aria-invalid={invalid || undefined} className={`${fieldClass(invalid)} appearance-none pr-9`} {...props}>{children}</select>
      <ChevronDown className="pointer-events-none absolute right-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-600" aria-hidden="true" />
    </span>
  );
}

const TONES = {
  plain: { head: "", icon: "text-[#0B1F4D] dark:text-teal-300" },
  teal: { head: "bg-gradient-to-r from-teal-50 to-cyan-50/40 dark:from-teal-500/10 dark:to-transparent", icon: "text-teal-600" },
  violet: { head: "bg-gradient-to-r from-indigo-50 to-violet-50/40 dark:from-indigo-500/10 dark:to-transparent", icon: "text-indigo-600" },
  green: { head: "bg-gradient-to-r from-emerald-50 to-green-50/40 dark:from-emerald-500/10 dark:to-transparent", icon: "text-emerald-600" },
  sky: { head: "bg-gradient-to-r from-sky-50 to-cyan-50/40 dark:from-sky-500/10 dark:to-transparent", icon: "text-sky-600" },
};

/** A bordered card with a tinted title strip (omitted when there is no title). `inline` puts the description beside the title. */
export function Section({ id, Icon, title, description, tone = "plain", inline, className = "", bodyClassName = "", children }) {
  const t = TONES[tone];
  return (
    <section data-section={id} className={`scroll-mt-3 overflow-hidden rounded-2xl border border-slate-200/80 bg-white dark:border-slate-700 dark:bg-slate-900 ${className}`}>
      {title && (
        <header className={`flex items-center gap-3 px-4 py-2.5 ${t.head}`}>
          <Icon className={`h-5 w-5 shrink-0 ${t.icon}`} aria-hidden="true" />
          <div className={inline ? "flex min-w-0 flex-wrap items-baseline gap-x-3" : "min-w-0"}>
            <h3 className="text-base font-extrabold text-[#0B1F4D] dark:text-white">{title}</h3>
            {description && <p className="text-xs text-slate-600 dark:text-slate-400">{description}</p>}
          </div>
        </header>
      )}
      <div className={`px-4 pb-4 ${title ? "pt-2" : "pt-3"} ${bodyClassName}`}>{children}</div>
    </section>
  );
}

/**
 * The dialog frame. `rail` is the teal side panel's lower content (steps, an illustration);
 * the body scrolls between the fixed header and footer. Sized to the viewport (≤ 92vw × 85dvh).
 */
export function FormDialog({ open, onClose, busy, titleId, RailIcon, railTitle, railText, rail, HeaderIcon, title, description, footer, scrollRef, onScroll, children }) {
  return (
    <Modal open={open} onClose={() => !busy && onClose()} compact size="xl" showClose={false} ariaLabelledBy={titleId}
      className="!bg-slate-50 dark:!bg-slate-900" bodyClassName="!p-0 !overflow-hidden">
      <div className="flex h-[min(85dvh,48rem)]">
        <aside className="relative hidden w-52 shrink-0 flex-col overflow-hidden bg-gradient-to-b from-[#0f5f63] via-[#127a78] to-[#1a9a90] px-3 py-5 text-white md:flex lg:w-60">
          <div className="flex flex-col items-center text-center">
            <span className="grid h-14 w-14 place-items-center rounded-2xl bg-white/15 ring-1 ring-white/25">
              <RailIcon className="h-7 w-7" aria-hidden="true" />
            </span>
            <p className="mt-2.5 text-xl font-extrabold leading-tight">{railTitle}</p>
            <p className="mt-1 px-2 text-xs leading-snug text-white/80">{railText}</p>
          </div>
          {rail}
        </aside>

        <div className="flex min-w-0 flex-1 flex-col">
          <div className="flex shrink-0 items-start gap-3 px-5 pb-2 pt-4">
            {HeaderIcon && <HeaderIcon className="mt-0.5 h-7 w-7 shrink-0 text-[#0B1F4D] dark:text-teal-300" aria-hidden="true" />}
            <div className="min-w-0 flex-1">
              <h2 id={titleId} className="truncate text-lg font-extrabold text-[#0B1F4D] dark:text-white">{title}</h2>
              {description && <p className="text-xs text-slate-600 dark:text-slate-400">{description}</p>}
            </div>
            <button type="button" onClick={onClose} disabled={busy} aria-label="Close"
              className="grid h-9 w-9 shrink-0 place-items-center rounded-full bg-white text-slate-700 shadow-md ring-1 ring-slate-200 transition hover:bg-slate-100 disabled:opacity-50 dark:bg-slate-800 dark:text-slate-200 dark:ring-slate-700">
              <X className="h-4 w-4" aria-hidden="true" />
            </button>
          </div>

          <div ref={scrollRef} onScroll={onScroll} className="min-h-0 flex-1 space-y-3 overflow-y-auto overscroll-contain px-5 pb-4 pt-1">
            {children}
          </div>

          <div className="flex shrink-0 flex-wrap justify-end gap-2.5 border-t border-slate-200/80 bg-white/70 px-5 py-3 dark:border-slate-700 dark:bg-slate-900/70">
            {footer}
          </div>
        </div>
      </div>
    </Modal>
  );
}
