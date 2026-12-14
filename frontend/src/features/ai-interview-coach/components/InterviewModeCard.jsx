import PropTypes from "prop-types";
import { Check, HelpCircle } from "lucide-react";
import { MODE_INFO } from "../constants/interviewOptions";

/** One selectable interview mode inside a role="radiogroup". `questions` is the live count from the API. */
export default function InterviewModeCard({ mode, questions, selected, onSelect, disabled = false }) {
  const info = MODE_INFO[mode] ?? { title: mode, Icon: HelpCircle, blurb: "" };
  const { Icon } = info;
  return (
    <button
      type="button"
      role="radio"
      aria-checked={selected}
      disabled={disabled}
      onClick={() => onSelect(mode)}
      className={`group relative flex h-full w-full flex-col rounded-2xl border p-4 text-left transition focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-[#133B5D]/20 disabled:cursor-not-allowed disabled:opacity-50 ${
        selected ? "border-[var(--ci-primary)] bg-[#133B5D]/[0.04] shadow-[0_0_0_1px_var(--ci-primary)]" : "border-slate-200 bg-white hover:border-slate-300 hover:shadow-sm"
      }`}
    >
      <span className="flex items-start justify-between gap-3">
        <span className={`grid h-10 w-10 place-items-center rounded-xl ${selected ? "bg-[var(--ci-primary)] text-white" : "bg-[#133B5D]/[0.07] text-[var(--ci-primary)]"}`}>
          <Icon size={19} aria-hidden="true" />
        </span>
        <span className={`grid h-5 w-5 place-items-center rounded-full border ${selected ? "border-[var(--ci-primary)] bg-[var(--ci-primary)] text-white" : "border-slate-300"}`} aria-hidden="true">
          {selected && <Check size={12} strokeWidth={3} />}
        </span>
      </span>
      <span className="mt-3 text-sm font-semibold text-slate-800">{info.title}</span>
      <span className="mt-1 flex-1 text-xs leading-relaxed text-slate-500">{info.blurb}</span>
      <span className="mt-3 text-[11px] font-semibold uppercase tracking-wider text-slate-400">
        {questions} {questions === 1 ? "question" : "questions"}
      </span>
    </button>
  );
}

InterviewModeCard.propTypes = {
  mode: PropTypes.string.isRequired,
  questions: PropTypes.number.isRequired,
  selected: PropTypes.bool.isRequired,
  onSelect: PropTypes.func.isRequired,
  disabled: PropTypes.bool,
};
