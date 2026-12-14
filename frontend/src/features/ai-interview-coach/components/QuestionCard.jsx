import PropTypes from "prop-types";
import { CornerDownRight, Info } from "lucide-react";

/** The current interview question with its category, technology and difficulty. */
export default function QuestionCard({ question, total, mode }) {
  return (
    <section aria-labelledby="current-question" className="rounded-2xl border border-slate-200/80 bg-white p-5 shadow-[0_1px_2px_rgba(15,23,42,0.04)] sm:p-6">
      <div className="flex flex-wrap items-center gap-2 text-xs font-semibold">
        <span className="rounded-lg bg-[var(--ci-primary)] px-2.5 py-1 text-white">
          Question {question.sequence}{total ? ` of ${total}` : ""}
        </span>
        {question.isFollowUp && (
          <span className="inline-flex items-center gap-1 rounded-lg bg-[#F39924]/15 px-2.5 py-1 text-[#9a5a08]">
            <CornerDownRight size={12} aria-hidden="true" /> Follow-up
          </span>
        )}
        {[question.category, question.technology, question.difficulty].filter(Boolean).map((tag) => (
          <span key={tag} className="rounded-lg bg-slate-100 px-2.5 py-1 text-slate-600">{tag}</span>
        ))}
      </div>
      <h2 id="current-question" className="mt-4 text-lg font-semibold leading-relaxed text-slate-900 sm:text-xl">{question.text}</h2>
      {question.isFollowUp && (
        <p className="mt-3 text-xs leading-relaxed text-slate-500">
          A follow-up on your previous answer, about what it didn't cover yet. It is scored like any other question.
        </p>
      )}
      {mode === "Coding" && (
        <p className="mt-4 flex items-start gap-2 rounded-xl bg-[#133B5D]/[0.05] px-3.5 py-2.5 text-xs leading-relaxed text-[var(--ci-primary)]">
          <Info size={14} className="mt-0.5 shrink-0" aria-hidden="true" />
          Write your code and explain how it works and its complexity. Code is reviewed against a rubric but not executed.
        </p>
      )}
      {(mode === "HR" || mode === "Project") && (
        <p className="mt-4 flex items-start gap-2 rounded-xl bg-[#133B5D]/[0.05] px-3.5 py-2.5 text-xs leading-relaxed text-[var(--ci-primary)]">
          <Info size={14} className="mt-0.5 shrink-0" aria-hidden="true" />
          Use a real example: the situation, what you did, and the result.
        </p>
      )}
    </section>
  );
}

QuestionCard.propTypes = {
  question: PropTypes.shape({
    sequence: PropTypes.number.isRequired,
    text: PropTypes.string.isRequired,
    category: PropTypes.string,
    technology: PropTypes.string,
    difficulty: PropTypes.string,
    isFollowUp: PropTypes.bool,
  }).isRequired,
  total: PropTypes.number,
  mode: PropTypes.string,
};
