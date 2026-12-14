import PropTypes from "prop-types";
import { AlertTriangle, Info, RefreshCw } from "lucide-react";
import { formatScore, scoreBand } from "../utils/interview";

// Small shared pieces for the Interview Coach screens. Cards, fields and progress bars come from
// Career Intelligence's kit so both AI modules look the same.
export { Card, ProgressBar } from "@features/career-intelligence/components/CareerUi";

const TONES = {
  emerald: { ring: "stroke-emerald-500", text: "text-emerald-700", chip: "bg-emerald-50 text-emerald-700 ring-emerald-200" },
  amber: { ring: "stroke-[var(--ci-accent)]", text: "text-[#9a5a08]", chip: "bg-amber-50 text-[#9a5a08] ring-amber-200" },
  red: { ring: "stroke-red-500", text: "text-red-700", chip: "bg-red-50 text-red-700 ring-red-200" },
  slate: { ring: "stroke-slate-300", text: "text-slate-500", chip: "bg-slate-100 text-slate-600 ring-slate-200" },
};
const toneClasses = (tone) => TONES[tone] ?? TONES.slate;

/** Circular score (0-100) with its band. */
export function ScoreRing({ score, size = 128, stroke = 11, label = "Overall score", light = false }) {
  const band = scoreBand(score);
  const v = Math.max(0, Math.min(100, Number(score) || 0));
  const r = (size - stroke) / 2;
  const c = 2 * Math.PI * r;
  const tone = toneClasses(band.tone);
  return (
    <div className="relative inline-grid shrink-0 place-items-center" style={{ width: size, height: size }} role="img" aria-label={`${label}: ${formatScore(score)} out of 100 (${band.label})`}>
      <svg width={size} height={size} className="-rotate-90" aria-hidden="true">
        <circle cx={size / 2} cy={size / 2} r={r} fill="none" strokeWidth={stroke} className={light ? "stroke-white/15" : "stroke-slate-100"} />
        <circle cx={size / 2} cy={size / 2} r={r} fill="none" strokeWidth={stroke} strokeLinecap="round" strokeDasharray={c} strokeDashoffset={c - (c * v) / 100} className={`transition-[stroke-dashoffset] duration-700 ${tone.ring}`} />
      </svg>
      <span className="absolute text-center" aria-hidden="true">
        <span className={`block font-bold leading-none ${size >= 110 ? "text-3xl" : "text-xl"} ${light ? "text-white" : "text-[var(--ci-primary)]"}`}>{formatScore(score)}</span>
        <span className={`mt-1 block text-[10px] font-semibold uppercase tracking-wider ${light ? "text-white/70" : "text-slate-500"}`}>/ 100</span>
      </span>
    </div>
  );
}
ScoreRing.propTypes = { score: PropTypes.number, size: PropTypes.number, stroke: PropTypes.number, label: PropTypes.string, light: PropTypes.bool };

/** Score chip such as "72 · Strong". */
export function ScoreChip({ score, className = "" }) {
  const band = scoreBand(score);
  return (
    <span className={`inline-flex items-center gap-1 whitespace-nowrap rounded-full px-2.5 py-0.5 text-xs font-semibold ring-1 ring-inset ${toneClasses(band.tone).chip} ${className}`}>
      {formatScore(score)}<span className="font-medium opacity-80">· {band.label}</span>
    </span>
  );
}
ScoreChip.propTypes = { score: PropTypes.number, className: PropTypes.string };

export function Badge({ children, tone = "slate" }) {
  return <span className={`inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-semibold ring-1 ring-inset ${toneClasses(tone).chip}`}>{children}</span>;
}
Badge.propTypes = { children: PropTypes.node, tone: PropTypes.oneOf(["emerald", "amber", "red", "slate"]) };


export function LoadingBlock({ label, rows = 3 }) {
  return (
    <div className="space-y-4" aria-busy="true" aria-live="polite">
      <span className="sr-only">{label}</span>
      <div className="h-36 animate-pulse rounded-2xl bg-slate-200/70" />
      {Array.from({ length: rows - 1 }, (_, i) => <div key={i} className="h-24 animate-pulse rounded-2xl bg-slate-200/60" />)}
    </div>
  );
}
LoadingBlock.propTypes = { label: PropTypes.string.isRequired, rows: PropTypes.number };

export function ErrorBlock({ title, message, onRetry, children }) {
  return (
    <div role="alert" className="flex flex-col items-center rounded-2xl border border-red-200 bg-white px-6 py-12 text-center">
      <span className="grid h-12 w-12 place-items-center rounded-full bg-red-50 text-red-600"><AlertTriangle aria-hidden="true" /></span>
      <h2 className="mt-4 text-lg font-semibold text-slate-800">{title}</h2>
      {message && <p className="mt-1 max-w-md text-sm text-slate-500">{message}</p>}
      <div className="mt-5 flex flex-wrap justify-center gap-2">
        {onRetry && (
          <button type="button" onClick={onRetry} className="inline-flex items-center gap-2 rounded-xl bg-[var(--ci-primary)] px-5 py-2.5 text-sm font-semibold text-white hover:bg-[#0f3150]">
            <RefreshCw size={16} aria-hidden="true" /> Try again
          </button>
        )}
        {children}
      </div>
    </div>
  );
}
ErrorBlock.propTypes = { title: PropTypes.string.isRequired, message: PropTypes.string, onRetry: PropTypes.func, children: PropTypes.node };

/** The standing reminder that scores are practice feedback. */
export function PracticeNote({ text }) {
  return (
    <p className="flex items-start gap-2 rounded-xl bg-slate-100/80 px-3.5 py-2.5 text-xs leading-relaxed text-slate-600">
      <Info size={14} className="mt-0.5 shrink-0" aria-hidden="true" />
      <span>{text || "Scores are practice feedback from an automated rubric. They are not a validated measure of job readiness or employability."}</span>
    </p>
  );
}
PracticeNote.propTypes = { text: PropTypes.string };

export const primaryButton =
  "inline-flex items-center justify-center gap-2 rounded-xl bg-[var(--ci-primary)] px-5 py-2.5 text-sm font-semibold text-white shadow-sm transition hover:bg-[#0f3150] disabled:cursor-not-allowed disabled:opacity-60";
export const secondaryButton =
  "inline-flex items-center justify-center gap-2 rounded-xl border border-slate-200 bg-white px-4 py-2.5 text-sm font-semibold text-slate-700 transition hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-50";
export const accentButton =
  "inline-flex items-center justify-center gap-2 rounded-xl bg-[var(--ci-accent)] px-5 py-2.5 text-sm font-semibold text-[#3d2604] shadow-sm transition hover:bg-[#e08a17] disabled:cursor-not-allowed disabled:opacity-60";
