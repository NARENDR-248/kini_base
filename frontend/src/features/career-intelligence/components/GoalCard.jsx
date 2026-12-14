import PropTypes from "prop-types";
import { CalendarClock, Star, Target } from "lucide-react";

/** Read-only card for one career goal (target role). */
export default function GoalCard({ goal }) {
  return (
    <article
      className={`relative overflow-hidden rounded-2xl border p-5 transition ${
        goal.isPrimary ? "border-[var(--ci-primary)] bg-gradient-to-br from-[#133B5D] to-[#1d527f] text-white shadow-[0_12px_30px_-16px_rgba(19,59,93,0.8)]" : "border-slate-200 bg-white"
      }`}
    >
      <div className="flex items-start justify-between gap-3">
        <span className={`grid h-10 w-10 shrink-0 place-items-center rounded-xl ${goal.isPrimary ? "bg-white/15 text-[var(--ci-accent)]" : "bg-[#F39924]/12 text-[#c9760f]"}`}>
          <Target size={20} aria-hidden="true" />
        </span>
        {goal.isPrimary && (
          <span className="inline-flex items-center gap-1 rounded-full bg-[var(--ci-accent)] px-2.5 py-1 text-[11px] font-bold uppercase tracking-wide text-[#3b2200]">
            <Star size={12} aria-hidden="true" /> Primary goal
          </span>
        )}
      </div>
      <h3 className={`mt-4 text-lg font-semibold ${goal.isPrimary ? "text-white" : "text-[var(--ci-primary)]"}`}>{goal.targetRole}</h3>
      {goal.timeframe && (
        <p className={`mt-1 inline-flex items-center gap-1.5 text-sm ${goal.isPrimary ? "text-white/80" : "text-slate-500"}`}>
          <CalendarClock size={14} aria-hidden="true" /> Target: {goal.timeframe}
        </p>
      )}
      {goal.notes && <p className={`mt-3 line-clamp-3 text-sm ${goal.isPrimary ? "text-white/75" : "text-slate-600"}`}>{goal.notes}</p>}
    </article>
  );
}

GoalCard.propTypes = {
  goal: PropTypes.shape({ targetRole: PropTypes.string, timeframe: PropTypes.string, notes: PropTypes.string, isPrimary: PropTypes.bool }).isRequired,
};
