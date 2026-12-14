import PropTypes from "prop-types";
import { BookOpenCheck, TrendingDown, TrendingUp } from "lucide-react";
import { Card, PracticeNote } from "./InterviewUi";

/** Strengths, areas to improve and what to study next, from the report. */
export default function FeedbackPanel({ report, audience = "student" }) {
  const strong = report.strongAreas ?? [];
  const weak = report.weakAreas ?? [];
  const topics = report.recommendedTopics ?? [];
  const missing = report.missingConcepts ?? [];

  return (
    <Card title="Feedback" description="Based on the rubric scores of each answer.">
      <div className="grid gap-4 sm:grid-cols-2">
        <Group title="Strong areas" Icon={TrendingUp} tone="text-emerald-700 bg-emerald-50" items={strong} empty="No area reached 70 yet. Keep practising." />
        <Group title="Needs work" Icon={TrendingDown} tone="text-red-700 bg-red-50" items={weak} empty="No area scored below 50." />
      </div>

      {topics.length > 0 && (
        <div className="mt-5">
          <h3 className="flex items-center gap-2 text-sm font-semibold text-slate-800">
            <BookOpenCheck size={16} className="text-[var(--ci-accent)]" aria-hidden="true" /> Study next
          </h3>
          <ul className="mt-2.5 flex flex-wrap gap-2">
            {topics.map((t) => <li key={t} className="rounded-full bg-[#F39924]/12 px-3 py-1 text-xs font-semibold text-[#9a5a08] ring-1 ring-inset ring-[#F39924]/30">{t}</li>)}
          </ul>
        </div>
      )}

      {missing.length > 0 && (
        <div className="mt-5">
          <h3 className="text-sm font-semibold text-slate-800">{audience === "mentor" ? "Concepts missed" : "Concepts you missed"}</h3>
          <ul className="mt-2.5 flex flex-wrap gap-2">
            {missing.map((c) => <li key={c} className="rounded-full bg-slate-100 px-3 py-1 text-xs font-medium text-slate-600">{c}</li>)}
          </ul>
        </div>
      )}

      <div className="mt-5"><PracticeNote text={report.disclaimer} /></div>
    </Card>
  );
}

function Group({ title, Icon, tone, items, empty }) {
  return (
    <div className="rounded-xl border border-slate-100 p-4">
      <h3 className="flex items-center gap-2 text-sm font-semibold text-slate-800">
        <span className={`grid h-7 w-7 place-items-center rounded-lg ${tone}`}><Icon size={15} aria-hidden="true" /></span>
        {title}
      </h3>
      {items.length ? (
        <ul className="mt-3 space-y-1.5">{items.map((a) => <li key={a} className="text-sm text-slate-700">{a}</li>)}</ul>
      ) : (
        <p className="mt-3 text-sm text-slate-500">{empty}</p>
      )}
    </div>
  );
}
Group.propTypes = { title: PropTypes.string.isRequired, Icon: PropTypes.elementType.isRequired, tone: PropTypes.string.isRequired, items: PropTypes.arrayOf(PropTypes.string).isRequired, empty: PropTypes.string.isRequired };

FeedbackPanel.propTypes = {
  audience: PropTypes.oneOf(["student", "mentor"]),
  report: PropTypes.shape({
    strongAreas: PropTypes.arrayOf(PropTypes.string),
    weakAreas: PropTypes.arrayOf(PropTypes.string),
    recommendedTopics: PropTypes.arrayOf(PropTypes.string),
    missingConcepts: PropTypes.arrayOf(PropTypes.string),
    disclaimer: PropTypes.string,
  }).isRequired,
};
