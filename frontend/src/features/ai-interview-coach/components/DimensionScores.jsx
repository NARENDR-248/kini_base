import PropTypes from "prop-types";
import { ArrowDownRight, ArrowUpRight, Minus } from "lucide-react";
import { ProgressBar } from "./InterviewUi";
import { dimensionBasis, formatScore } from "../utils/interview";

/**
 * The four skill dimensions (technical accuracy, problem solving, explanation quality, practical understanding)
 * as meters. With `previous`, each row also shows the change since that interview.
 */
export default function DimensionScores({ dimensions, previous = null }) {
  const before = Object.fromEntries((previous ?? []).map((d) => [d.key, d.score]));
  return (
    <ul className="grid gap-4 sm:grid-cols-2">
      {dimensions.map((d) => {
        const tested = d.score !== null && d.score !== undefined;
        const prior = before[d.key];
        const change = tested && prior !== null && prior !== undefined ? Math.round((Number(d.score) - Number(prior)) * 10) / 10 : null;
        return (
          <li key={d.key} className="rounded-xl border border-slate-200/80 p-4">
            <div className="flex items-baseline justify-between gap-3">
              <p className="text-sm font-semibold text-slate-800">{d.label}</p>
              <p className="shrink-0 text-lg font-bold text-[var(--ci-primary)]">{tested ? formatScore(Number(d.score)) : <span className="text-sm font-medium text-slate-400">—</span>}</p>
            </div>
            <ProgressBar value={tested ? Number(d.score) : 0} label={`${d.label}: ${tested ? `${formatScore(Number(d.score))} out of 100` : "not tested"}`} className="mt-2" />
            <div className="mt-2 flex flex-wrap items-center justify-between gap-2 text-xs text-slate-500">
              <span title={d.description}>{dimensionBasis(d)}</span>
              {change !== null && <Change value={change} />}
            </div>
          </li>
        );
      })}
    </ul>
  );
}

function Change({ value }) {
  const Icon = value > 0 ? ArrowUpRight : value < 0 ? ArrowDownRight : Minus;
  const tone = value > 0 ? "text-emerald-700" : value < 0 ? "text-red-700" : "text-slate-500";
  const text = value > 0 ? `+${value}` : `${value}`;
  return (
    <span className={`inline-flex items-center gap-0.5 font-semibold ${tone}`}>
      <Icon size={13} aria-hidden="true" /> {text} <span className="font-normal text-slate-500">since the interview before</span>
    </span>
  );
}

const dimension = PropTypes.shape({
  key: PropTypes.string.isRequired,
  label: PropTypes.string.isRequired,
  description: PropTypes.string,
  score: PropTypes.number,
  questions: PropTypes.number,
  basis: PropTypes.string,
});
DimensionScores.propTypes = { dimensions: PropTypes.arrayOf(dimension).isRequired, previous: PropTypes.arrayOf(dimension) };
Change.propTypes = { value: PropTypes.number.isRequired };
