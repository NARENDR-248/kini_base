import { useRef } from "react";
import PropTypes from "prop-types";
import { DIFFICULTY_INFO } from "../constants/interviewOptions";

const LEVEL_BARS = { Beginner: 1, Intermediate: 2, Advanced: 3 };

/** Segmented radio group for the difficulty level; arrow keys move between options. */
export default function DifficultySelector({ value, onChange, options, label = "Difficulty", error }) {
  const refs = useRef([]);
  const move = (index, delta) => {
    const next = (index + delta + options.length) % options.length;
    onChange(options[next]);
    refs.current[next]?.focus();
  };

  return (
    <div>
      <p id="difficulty-label" className="mb-1.5 text-sm font-medium text-slate-700">{label}</p>
      <div role="radiogroup" aria-labelledby="difficulty-label" aria-describedby={error ? "difficulty-error" : undefined} className="grid gap-2 sm:grid-cols-3">
        {options.map((option, i) => {
          const selected = option === value;
          return (
            <button
              key={option}
              ref={(el) => { refs.current[i] = el; }}
              type="button"
              role="radio"
              aria-checked={selected}
              tabIndex={selected || (!value && i === 0) ? 0 : -1}
              onClick={() => onChange(option)}
              onKeyDown={(e) => {
                if (e.key === "ArrowRight" || e.key === "ArrowDown") { e.preventDefault(); move(i, 1); }
                if (e.key === "ArrowLeft" || e.key === "ArrowUp") { e.preventDefault(); move(i, -1); }
              }}
              className={`rounded-xl border px-3.5 py-3 text-left transition focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-[#133B5D]/20 ${
                selected ? "border-[var(--ci-primary)] bg-[var(--ci-primary)] text-white" : "border-slate-200 bg-white text-slate-700 hover:border-slate-300"
              }`}
            >
              <span className="flex items-center justify-between gap-2">
                <span className="text-sm font-semibold">{option}</span>
                <span className="flex items-end gap-0.5" aria-hidden="true">
                  {[1, 2, 3].map((n) => (
                    <span key={n} className={`w-1 rounded-sm ${n === 1 ? "h-2" : n === 2 ? "h-3" : "h-4"} ${n <= (LEVEL_BARS[option] ?? 0) ? (selected ? "bg-[var(--ci-accent)]" : "bg-[var(--ci-primary)]") : selected ? "bg-white/25" : "bg-slate-200"}`} />
                  ))}
                </span>
              </span>
              {DIFFICULTY_INFO[option] && <span className={`mt-1 block text-xs ${selected ? "text-white/75" : "text-slate-500"}`}>{DIFFICULTY_INFO[option]}</span>}
            </button>
          );
        })}
      </div>
      {error && <p id="difficulty-error" className="mt-1.5 text-xs font-medium text-red-600">{error}</p>}
    </div>
  );
}

DifficultySelector.propTypes = {
  value: PropTypes.string,
  onChange: PropTypes.func.isRequired,
  options: PropTypes.arrayOf(PropTypes.string).isRequired,
  label: PropTypes.string,
  error: PropTypes.string,
};
