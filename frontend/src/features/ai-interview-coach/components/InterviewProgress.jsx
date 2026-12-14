import PropTypes from "prop-types";

/**
 * Progress through the planned questions: one segment per question
 * (answered = navy, skipped = grey stripes, current = orange, upcoming = light).
 */
export default function InterviewProgress({ progress, currentSequence }) {
  const planned = Math.max(progress?.planned ?? 0, progress?.asked ?? 0);
  const done = (progress?.answered ?? 0) + (progress?.skipped ?? 0);
  const segments = Array.from({ length: planned }, (_, i) => i + 1);
  return (
    <div>
      <div className="flex flex-wrap items-baseline justify-between gap-2 text-sm">
        <p className="font-semibold text-[var(--ci-primary)]">
          {done} of {planned} done
        </p>
        <p className="text-xs text-slate-500">
          {progress?.answered ?? 0} answered · {progress?.skipped ?? 0} skipped · {progress?.remaining ?? 0} remaining
        </p>
      </div>
      <ol className="mt-2 flex gap-1.5" aria-label={`${done} of ${planned} questions done`}>
        {segments.map((n) => {
          const state = n === currentSequence ? "current" : n <= done ? "done" : "upcoming";
          return (
            <li
              key={n}
              aria-label={`Question ${n}: ${state === "current" ? "current" : state === "done" ? "done" : "not reached"}`}
              aria-current={state === "current" ? "step" : undefined}
              className={`h-2 flex-1 rounded-full ${state === "current" ? "bg-[var(--ci-accent)]" : state === "done" ? "bg-[var(--ci-primary)]" : "bg-slate-200"}`}
            />
          );
        })}
      </ol>
    </div>
  );
}

InterviewProgress.propTypes = {
  progress: PropTypes.shape({ asked: PropTypes.number, answered: PropTypes.number, skipped: PropTypes.number, planned: PropTypes.number, remaining: PropTypes.number }),
  currentSequence: PropTypes.number,
};
