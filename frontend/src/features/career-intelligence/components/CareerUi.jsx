import { useId, useState } from "react";
import PropTypes from "prop-types";
import { Check, Loader2, Plus, X } from "lucide-react";

// Shared building blocks for the Career Intelligence screens (Kini navy #133B5D, orange #F39924).

export function Card({ title, description, action, children, className = "" }) {
  return (
    <section className={`rounded-2xl border border-slate-200/80 bg-white p-5 shadow-[0_1px_2px_rgba(15,23,42,0.04)] sm:p-6 ${className}`}>
      {(title || action) && (
        <header className="mb-5 flex flex-wrap items-start justify-between gap-3">
          <div className="min-w-0">
            {title && <h2 className="text-base font-semibold text-[var(--ci-primary)]">{title}</h2>}
            {description && <p className="mt-1 text-sm text-slate-500">{description}</p>}
          </div>
          {action}
        </header>
      )}
      {children}
    </section>
  );
}
Card.propTypes = { title: PropTypes.node, description: PropTypes.node, action: PropTypes.node, children: PropTypes.node, className: PropTypes.string };

const control =
  "w-full rounded-xl border bg-white px-3.5 py-2.5 text-sm text-slate-800 outline-none transition placeholder:text-slate-400 focus:border-[var(--ci-primary)] focus:ring-4 focus:ring-[#133B5D]/10";

/** Label, control, hint and error, wired together for screen readers. */
export function Field({ label, error, hint, required, children, className = "" }) {
  const id = useId();
  const describedBy = error ? `${id}-error` : hint ? `${id}-hint` : undefined;
  return (
    <div className={className}>
      <label htmlFor={id} className="mb-1.5 block text-sm font-medium text-slate-700">
        {label}
        {required && <span className="text-[var(--ci-accent)]"> *</span>}
      </label>
      {children({ id, "aria-invalid": Boolean(error) || undefined, "aria-describedby": describedBy, className: `${control} ${error ? "border-red-400" : "border-slate-200"}` })}
      {error ? (
        <p id={`${id}-error`} className="mt-1.5 text-xs font-medium text-red-600">{error}</p>
      ) : (
        hint && <p id={`${id}-hint`} className="mt-1.5 text-xs text-slate-500">{hint}</p>
      )}
    </div>
  );
}
Field.propTypes = { label: PropTypes.node.isRequired, error: PropTypes.string, hint: PropTypes.node, required: PropTypes.bool, children: PropTypes.func.isRequired, className: PropTypes.string };

/** Thin progress bar. `value` is 0-100. */
export function ProgressBar({ value, label, tone = "primary", className = "" }) {
  const v = Math.max(0, Math.min(100, Number(value) || 0));
  return (
    <div className={className} role="progressbar" aria-valuenow={v} aria-valuemin={0} aria-valuemax={100} aria-label={label}>
      <div className="h-2 overflow-hidden rounded-full bg-slate-100">
        <div
          className={`h-full rounded-full transition-[width] duration-500 ${v === 100 ? "bg-emerald-500" : tone === "accent" ? "bg-[var(--ci-accent)]" : "bg-[var(--ci-primary)]"}`}
          style={{ width: `${v}%` }}
        />
      </div>
    </div>
  );
}
ProgressBar.propTypes = { value: PropTypes.number, label: PropTypes.string.isRequired, tone: PropTypes.oneOf(["primary", "accent"]), className: PropTypes.string };

/** Circular completion indicator. */
export function CompletionRing({ value, size = 132, stroke = 12, caption = "complete", light = false }) {
  const v = Math.max(0, Math.min(100, Number(value) || 0));
  const r = (size - stroke) / 2;
  const c = 2 * Math.PI * r;
  return (
    <div className="relative inline-grid shrink-0 place-items-center" style={{ width: size, height: size }} role="img" aria-label={`Profile ${v}% complete`}>
      <svg width={size} height={size} className="-rotate-90" aria-hidden="true">
        <circle cx={size / 2} cy={size / 2} r={r} fill="none" strokeWidth={stroke} className={light ? "stroke-white/15" : "stroke-slate-100"} />
        <circle
          cx={size / 2} cy={size / 2} r={r} fill="none" strokeWidth={stroke} strokeLinecap="round"
          strokeDasharray={c} strokeDashoffset={c - (c * v) / 100}
          className={`transition-[stroke-dashoffset] duration-700 ${v === 100 ? "stroke-emerald-400" : "stroke-[var(--ci-accent)]"}`}
        />
      </svg>
      <span className="absolute text-center" aria-hidden="true">
        <span className={`block text-3xl font-bold leading-none ${light ? "text-white" : "text-[var(--ci-primary)]"}`}>{v}%</span>
        <span className={`mt-1 block text-[11px] font-medium uppercase tracking-wider ${light ? "text-white/70" : "text-slate-500"}`}>{caption}</span>
      </span>
    </div>
  );
}
CompletionRing.propTypes = { value: PropTypes.number, size: PropTypes.number, stroke: PropTypes.number, caption: PropTypes.string, light: PropTypes.bool };

const norm = (s) => String(s).replace(/\s+/g, " ").trim();

/**
 * Tag picker: type and press Enter (or comma) to add, click × or Backspace to remove,
 * or tap a suggestion. Duplicates are ignored case-insensitively.
 */
export function TagInput({ label, values, onChange, suggestions = [], max = 30, maxLength = 50, placeholder = "Type and press Enter", error, hint }) {
  const [text, setText] = useState("");
  const [localError, setLocalError] = useState("");
  const id = useId();
  const has = (v) => values.some((x) => x.toLowerCase() === v.toLowerCase());

  const add = (raw) => {
    const v = norm(raw);
    if (!v) return;
    if (v.length > maxLength) return setLocalError(`Keep each entry under ${maxLength} characters.`);
    if (has(v)) return setText("");
    if (values.length >= max) return setLocalError(`You can add up to ${max}.`);
    onChange([...values, v]);
    setText("");
    setLocalError("");
  };
  const remove = (v) => {
    onChange(values.filter((x) => x !== v));
    setLocalError("");
  };
  const toggle = (s) => (has(s) ? remove(values.find((x) => x.toLowerCase() === s.toLowerCase())) : add(s));
  const shownError = localError || error;
  const open = suggestions.filter((s) => !has(s));

  return (
    <div>
      <div className="mb-1.5 flex items-baseline justify-between gap-2">
        <label htmlFor={id} className="text-sm font-medium text-slate-700">{label}</label>
        <span className="text-xs text-slate-400">{values.length}/{max}</span>
      </div>
      <div
        className={`flex min-h-[48px] flex-wrap items-center gap-2 rounded-xl border bg-white px-2.5 py-2 transition focus-within:border-[var(--ci-primary)] focus-within:ring-4 focus-within:ring-[#133B5D]/10 ${shownError ? "border-red-400" : "border-slate-200"}`}
      >
        {values.map((v) => (
          <span key={v} className="inline-flex items-center gap-1 rounded-lg bg-[#133B5D]/[0.07] py-1 pl-2.5 pr-1 text-sm font-medium text-[var(--ci-primary)]">
            {v}
            <button type="button" onClick={() => remove(v)} aria-label={`Remove ${v}`} className="grid h-5 w-5 place-items-center rounded-md text-[var(--ci-primary)]/70 hover:bg-[#133B5D]/10 hover:text-[var(--ci-primary)]">
              <X size={13} aria-hidden="true" />
            </button>
          </span>
        ))}
        <input
          id={id}
          value={text}
          onChange={(e) => setText(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === "Enter" || e.key === ",") {
              e.preventDefault();
              add(text);
            } else if (e.key === "Backspace" && !text && values.length) {
              remove(values[values.length - 1]);
            }
          }}
          onBlur={() => text && add(text)}
          placeholder={values.length ? "" : placeholder}
          maxLength={maxLength + 10}
          aria-invalid={Boolean(shownError) || undefined}
          aria-describedby={shownError ? `${id}-error` : hint ? `${id}-hint` : undefined}
          className="min-w-[140px] flex-1 bg-transparent px-1 py-1 text-sm outline-none placeholder:text-slate-400"
        />
      </div>
      {shownError ? (
        <p id={`${id}-error`} className="mt-1.5 text-xs font-medium text-red-600">{shownError}</p>
      ) : (
        hint && <p id={`${id}-hint`} className="mt-1.5 text-xs text-slate-500">{hint}</p>
      )}
      {open.length > 0 && (
        <div className="mt-3 flex flex-wrap gap-2" aria-label={`Suggestions for ${label}`} role="group">
          {open.map((s) => (
            <button
              key={s}
              type="button"
              onClick={() => toggle(s)}
              className="inline-flex items-center gap-1 rounded-full border border-dashed border-slate-300 px-3 py-1 text-xs font-medium text-slate-600 transition hover:border-[var(--ci-accent)] hover:bg-[#F39924]/10 hover:text-[#9a5a08]"
            >
              <Plus size={12} aria-hidden="true" /> {s}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
TagInput.propTypes = {
  label: PropTypes.string.isRequired, values: PropTypes.arrayOf(PropTypes.string).isRequired, onChange: PropTypes.func.isRequired,
  suggestions: PropTypes.arrayOf(PropTypes.string), max: PropTypes.number, maxLength: PropTypes.number, placeholder: PropTypes.string, error: PropTypes.string, hint: PropTypes.node,
};

/** Sticky save bar shown under each form. */
export function SaveBar({ dirty, saving, onSave, onDiscard, isNew }) {
  return (
    <div className="sticky bottom-3 z-10 mt-6 flex flex-col gap-3 rounded-2xl border border-slate-200 bg-white/95 p-3 shadow-[0_10px_30px_-12px_rgba(19,59,93,0.35)] backdrop-blur sm:flex-row sm:items-center sm:justify-between sm:px-5">
      <p className="text-sm text-slate-600" aria-live="polite">
        {saving ? "Saving your profile…" : dirty ? "You have unsaved changes." : isNew ? "Save to create your career profile." : (
          <span className="inline-flex items-center gap-1.5 text-emerald-700"><Check size={15} aria-hidden="true" /> All changes saved</span>
        )}
      </p>
      <div className="flex gap-2">
        <button type="button" onClick={onDiscard} disabled={!dirty || saving} className="flex-1 rounded-xl border border-slate-200 px-4 py-2.5 text-sm font-semibold text-slate-700 transition hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-50 sm:flex-none">
          Discard
        </button>
        <button type="button" onClick={onSave} disabled={saving || (!dirty && !isNew)} className="inline-flex flex-1 items-center justify-center gap-2 rounded-xl bg-[var(--ci-primary)] px-5 py-2.5 text-sm font-semibold text-white shadow-sm transition hover:bg-[#0f3150] disabled:cursor-not-allowed disabled:opacity-60 sm:flex-none">
          {saving && <Loader2 size={16} className="animate-spin" aria-hidden="true" />}
          {isNew ? "Create profile" : "Save changes"}
        </button>
      </div>
    </div>
  );
}
SaveBar.propTypes = { dirty: PropTypes.bool, saving: PropTypes.bool, onSave: PropTypes.func.isRequired, onDiscard: PropTypes.func.isRequired, isNew: PropTypes.bool };
