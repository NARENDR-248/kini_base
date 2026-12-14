import { useId } from "react";
import PropTypes from "prop-types";
import { MAX_ANSWER_LENGTH } from "../constants/interviewOptions";
import { countWords } from "../utils/interview";

/** Answer text area with live word and character counts. Ctrl/⌘ + Enter submits. */
export default function AnswerEditor({ value, onChange, onSubmit, disabled = false, code = false, error, maxLength = MAX_ANSWER_LENGTH }) {
  const id = useId();
  const words = countWords(value);
  const near = value.length > maxLength * 0.9;
  return (
    <div>
      <div className="mb-1.5 flex items-baseline justify-between gap-2">
        <label htmlFor={id} className="text-sm font-medium text-slate-700">Your answer</label>
        <span className="text-xs text-slate-400" aria-hidden="true">Ctrl + Enter to submit</span>
      </div>
      <textarea
        id={id}
        value={value}
        disabled={disabled}
        maxLength={maxLength}
        onChange={(e) => onChange(e.target.value)}
        onKeyDown={(e) => {
          if ((e.ctrlKey || e.metaKey) && e.key === "Enter" && onSubmit) {
            e.preventDefault();
            onSubmit();
          }
        }}
        rows={code ? 14 : 10}
        spellCheck={!code}
        placeholder={code ? "// Write your solution, then explain it in a few sentences." : "Explain your answer in your own words. Use an example where you can."}
        aria-invalid={Boolean(error) || undefined}
        aria-describedby={`${id}-count${error ? ` ${id}-error` : ""}`}
        className={`w-full resize-y rounded-xl border bg-white px-4 py-3 text-sm leading-relaxed text-slate-800 outline-none transition placeholder:text-slate-400 focus:border-[var(--ci-primary)] focus:ring-4 focus:ring-[#133B5D]/10 disabled:bg-slate-50 disabled:text-slate-500 ${
          code ? "font-mono text-[13px]" : ""
        } ${error ? "border-red-400" : "border-slate-200"}`}
      />
      <div className="mt-1.5 flex flex-wrap items-center justify-between gap-2 text-xs">
        {error ? <p id={`${id}-error`} className="font-medium text-red-600">{error}</p> : <span />}
        <p id={`${id}-count`} className={near ? "font-medium text-[#9a5a08]" : "text-slate-500"}>
          {words} {words === 1 ? "word" : "words"} · {value.length.toLocaleString()}/{maxLength.toLocaleString()} characters
        </p>
      </div>
    </div>
  );
}

AnswerEditor.propTypes = {
  value: PropTypes.string.isRequired,
  onChange: PropTypes.func.isRequired,
  onSubmit: PropTypes.func,
  disabled: PropTypes.bool,
  code: PropTypes.bool,
  error: PropTypes.string,
  maxLength: PropTypes.number,
};
