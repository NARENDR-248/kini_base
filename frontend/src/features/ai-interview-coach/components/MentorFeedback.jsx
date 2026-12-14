import PropTypes from "prop-types";
import { Link } from "react-router-dom";
import { ArrowRight, CheckCircle2, UserCheck } from "lucide-react";
import { formatDate, recommendationLabel } from "../utils/interview";
import { recommendedSetupPath } from "../utils/paths";
import { Card } from "./InterviewUi";

function Recommendation({ item }) {
  return (
    <div className="flex flex-col gap-2 rounded-xl border border-[#F39924]/40 bg-[#F39924]/10 px-4 py-3 sm:flex-row sm:items-center sm:justify-between">
      <p className="text-sm text-slate-700">
        <span className="font-semibold text-slate-900">Recommended next:</span> {recommendationLabel(item)}
      </p>
      <Link to={recommendedSetupPath(item)} className="inline-flex items-center gap-1 text-sm font-semibold text-[var(--ci-primary)] hover:underline">
        Start this interview <ArrowRight size={15} aria-hidden="true" />
      </Link>
    </div>
  );
}

/** On the student's report: which mentors reviewed it and what they recommend. Mentor comments are private and never sent. */
export function MentorFeedbackPanel({ feedback }) {
  if (!feedback?.length) return null;
  return (
    <Card title="Mentor review">
      <ul className="space-y-3">
        {feedback.map((f) => (
          <li key={`${f.sessionId}-${f.mentorName}`} className="space-y-2">
            <p className="flex flex-wrap items-center gap-2 text-sm text-slate-700">
              {f.isReviewed ? (
                <CheckCircle2 size={16} className="text-emerald-600" aria-hidden="true" />
              ) : (
                <UserCheck size={16} className="text-slate-500" aria-hidden="true" />
              )}
              <span>
                {f.isReviewed ? "Reviewed by " : "Recommendation from "}
                <span className="font-semibold text-slate-900">{f.mentorName}</span>
              </span>
              <span className="text-xs text-slate-500">· {formatDate(f.updatedAt)}</span>
            </p>
            {f.recommendedMode && <Recommendation item={f} />}
          </li>
        ))}
      </ul>
    </Card>
  );
}

/** On the Interview Coach home: the latest interviews mentors recommended. */
export function MentorRecommendationsCard({ items }) {
  if (!items?.length) return null;
  return (
    <Card title="Recommended by your mentor">
      <ul className="space-y-3">
        {items.map((r) => (
          <li key={`${r.sessionId}-${r.mentorName}`} className="space-y-1">
            <p className="text-xs text-slate-500">{r.mentorName} · {formatDate(r.updatedAt)}</p>
            <Recommendation item={r} />
          </li>
        ))}
      </ul>
    </Card>
  );
}

const feedbackShape = PropTypes.shape({
  sessionId: PropTypes.number.isRequired,
  mentorName: PropTypes.string,
  isReviewed: PropTypes.bool,
  recommendedMode: PropTypes.string,
  recommendedDifficulty: PropTypes.string,
  recommendedTopic: PropTypes.string,
  updatedAt: PropTypes.string,
});
Recommendation.propTypes = { item: feedbackShape.isRequired };
MentorFeedbackPanel.propTypes = { feedback: PropTypes.arrayOf(feedbackShape) };
MentorRecommendationsCard.propTypes = { items: PropTypes.arrayOf(feedbackShape) };
