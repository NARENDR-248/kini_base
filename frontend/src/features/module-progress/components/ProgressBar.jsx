import PropTypes from "prop-types";
import { formatPercent } from "../services/moduleProgressApi";

const TONES = {
  blue: "bg-[#0f55f7]",
  green: "bg-emerald-500",
  orange: "bg-[#f97316]",
};

// A single server-computed percentage. A course without modules has no meaningful
// percentage, so it shows "—" and an empty track instead of a misleading 0%.
export default function ProgressBar({ value, label, tone = "blue", showValue = true }) {
  const hasModules = value?.hasModules !== false && value != null;
  const percent = hasModules ? Math.min(100, Math.max(0, Number(value?.percentage) || 0)) : 0;
  return (
    <div className="flex min-w-0 items-center gap-2">
      <div
        className="h-2 min-w-0 flex-1 overflow-hidden rounded-full bg-slate-100 dark:bg-slate-800"
        role="progressbar"
        aria-label={label}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={percent}
        aria-valuetext={hasModules ? `${formatPercent(percent)} (${value.completed} of ${value.total} modules)` : "No modules"}
      >
        <div className={`h-full rounded-full ${TONES[tone] ?? TONES.blue}`} style={{ width: `${percent}%` }} />
      </div>
      {showValue && (
        <span className="w-12 shrink-0 text-right text-xs font-bold tabular-nums text-slate-700 dark:text-slate-200">
          {hasModules ? formatPercent(percent) : "—"}
        </span>
      )}
    </div>
  );
}

ProgressBar.propTypes = {
  value: PropTypes.shape({ completed: PropTypes.number, total: PropTypes.number, percentage: PropTypes.oneOfType([PropTypes.number, PropTypes.string]), hasModules: PropTypes.bool }),
  label: PropTypes.string.isRequired,
  tone: PropTypes.oneOf(["blue", "green", "orange"]),
  showValue: PropTypes.bool,
};
