import { useState } from "react";
import PropTypes from "prop-types";
import { CheckCircle2, ChevronDown, CircleDashed, CornerDownRight, SkipForward, Sparkles } from "lucide-react";
import { ProgressBar, ScoreChip } from "./InterviewUi";
import { formatScore, scoreExplanation } from "../utils/interview";

/** One question of the report: the answer, its score breakdown, concepts found or missed, and the model explanation. */
export default function EvaluationCard({ item, code = false, parentSequence = null, audience = "student" }) {
  const mentor = audience === "mentor";
  const [open, setOpen] = useState(false);
  const { question, evaluation } = item;
  const answered = item.isAnswered && !item.isSkipped;
  const panelId = `evaluation-${question.id}`;

  return (
    <article className={`${question.isFollowUp ? "ml-4 sm:ml-8 " : ""}rounded-2xl border border-slate-200/80 bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)]`}>
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
        aria-controls={panelId}
        className="flex w-full items-start gap-4 p-4 text-left sm:p-5"
      >
        <span className="grid h-9 w-9 shrink-0 place-items-center rounded-xl bg-[#133B5D]/[0.07] text-sm font-bold text-[var(--ci-primary)]">{question.sequence}</span>
        <span className="min-w-0 flex-1">
          <span className="block text-sm font-semibold leading-relaxed text-slate-800">{question.text}</span>
          <span className="mt-1.5 flex flex-wrap gap-1.5 text-[11px] font-medium text-slate-500">
            {question.isFollowUp && (
              <span className="inline-flex items-center gap-1 rounded-md bg-[#F39924]/15 px-2 py-0.5 text-[#9a5a08]">
                <CornerDownRight size={11} aria-hidden="true" /> {parentSequence ? `Follow-up to question ${parentSequence}` : "Follow-up"}
              </span>
            )}
            {[question.technology, question.category].filter(Boolean).map((t) => <span key={t} className="rounded-md bg-slate-100 px-2 py-0.5">{t}</span>)}
            {item.isSkipped && <span className="inline-flex items-center gap-1 rounded-md bg-slate-100 px-2 py-0.5"><SkipForward size={11} aria-hidden="true" /> Skipped</span>}
            {!item.isAnswered && !item.isSkipped && <span className="rounded-md bg-slate-100 px-2 py-0.5">Not answered</span>}
          </span>
        </span>
        <span className="flex shrink-0 items-center gap-2">
          {evaluation ? <ScoreChip score={Number(evaluation.finalScore)} /> : <ScoreChip score={0} />}
          <ChevronDown size={18} className={`text-slate-400 transition ${open ? "rotate-180" : ""}`} aria-hidden="true" />
        </span>
      </button>

      {open && (
        <div id={panelId} className="space-y-5 border-t border-slate-100 px-4 pb-5 pt-4 sm:px-5">
          <div>
            <h4 className="text-xs font-semibold uppercase tracking-wider text-slate-500">{mentor ? "Student’s answer" : "Your answer"}</h4>
            {answered ? (
              <p className={`mt-2 whitespace-pre-wrap break-words rounded-xl bg-slate-50 px-3.5 py-3 text-sm leading-relaxed text-slate-700 ${code ? "font-mono text-[13px]" : ""}`}>{item.answer}</p>
            ) : (
              <p className="mt-2 text-sm text-slate-500">{item.isSkipped ? (mentor ? "The student skipped this question." : "You skipped this question.") : "The interview ended before this question was answered."}</p>
            )}
          </div>

          {evaluation && answered && (
            <div className="grid gap-5 md:grid-cols-2">
              <div className="space-y-4">
                <CriteriaGroup title="Rubric" criteria={evaluation.criteria.filter((c) => (c.group ?? "rubric") === "rubric")} />
                <CriteriaGroup title="AI evaluation" criteria={evaluation.criteria.filter((c) => c.group === "ai")} />
                <p className="text-xs leading-relaxed text-slate-500">{scoreExplanation(evaluation)}</p>
              </div>
              <div className="space-y-4">
                {evaluation.matchedConcepts.length > 0 && (
                  <ConceptList title={mentor ? "Concepts covered" : "Concepts you covered"} items={evaluation.matchedConcepts} Icon={CheckCircle2} className="text-emerald-700" />
                )}
                {evaluation.missingConcepts.length > 0 && (
                  <ConceptList title="Concepts to add" items={evaluation.missingConcepts} Icon={CircleDashed} className="text-[#9a5a08]" />
                )}
                {evaluation.feedback && (
                  <div className="rounded-xl bg-[#133B5D]/[0.05] px-3.5 py-3">
                    <p className="flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wider text-[var(--ci-primary)]">
                      {evaluation.status === "Scored" ? <><Sparkles size={13} aria-hidden="true" /> Coach feedback (AI)</> : "Rubric feedback"}
                    </p>
                    <p className="mt-1.5 text-sm leading-relaxed text-slate-700">{evaluation.feedback}</p>
                  </div>
                )}
              </div>
            </div>
          )}

          {!answered && item.expectedConcepts?.length > 0 && (
            <ConceptList title="A good answer covers" items={item.expectedConcepts} Icon={CircleDashed} className="text-slate-600" />
          )}

          {item.referenceExplanation && (
            <div>
              <h4 className="text-xs font-semibold uppercase tracking-wider text-slate-500">Suggested answer</h4>
              <p className="mt-2 rounded-xl border border-[#133B5D]/10 bg-[#133B5D]/[0.03] px-3.5 py-3 text-sm leading-relaxed text-slate-700">{item.referenceExplanation}</p>
            </div>
          )}
        </div>
      )}
    </article>
  );
}

function CriteriaGroup({ title, criteria }) {
  if (!criteria.length) return null;
  return (
    <div>
      <h4 className="text-xs font-semibold uppercase tracking-wider text-slate-500">{title}</h4>
      <ul className="mt-2.5 space-y-3">
        {criteria.map((c) => (
          <li key={c.key}>
            <div className="mb-1 flex justify-between text-xs">
              <span className="font-medium text-slate-700">{c.label} <span className="text-slate-400">({Math.round(Number(c.weight) * 100)}%)</span></span>
              <span className="font-semibold text-slate-700">{formatScore(Number(c.score))}</span>
            </div>
            <ProgressBar value={Number(c.score)} label={`${title} – ${c.label}: ${formatScore(Number(c.score))} out of 100`} />
          </li>
        ))}
      </ul>
    </div>
  );
}
CriteriaGroup.propTypes = { title: PropTypes.string.isRequired, criteria: PropTypes.arrayOf(PropTypes.object).isRequired };

function ConceptList({ title, items, Icon, className }) {
  return (
    <div>
      <h4 className="text-xs font-semibold uppercase tracking-wider text-slate-500">{title}</h4>
      <ul className="mt-2 space-y-1.5">
        {items.map((c) => (
          <li key={c} className={`flex items-start gap-2 text-sm ${className}`}>
            <Icon size={15} className="mt-0.5 shrink-0" aria-hidden="true" />
            <span className="text-slate-700">{c}</span>
          </li>
        ))}
      </ul>
    </div>
  );
}
ConceptList.propTypes = { title: PropTypes.string.isRequired, items: PropTypes.arrayOf(PropTypes.string).isRequired, Icon: PropTypes.elementType.isRequired, className: PropTypes.string };

EvaluationCard.propTypes = {
  item: PropTypes.shape({
    question: PropTypes.object.isRequired,
    answer: PropTypes.string,
    isSkipped: PropTypes.bool,
    isAnswered: PropTypes.bool,
    evaluation: PropTypes.object,
    expectedConcepts: PropTypes.arrayOf(PropTypes.string),
    referenceExplanation: PropTypes.string,
  }).isRequired,
  code: PropTypes.bool,
  parentSequence: PropTypes.number,
  audience: PropTypes.oneOf(["student", "mentor"]),
};
