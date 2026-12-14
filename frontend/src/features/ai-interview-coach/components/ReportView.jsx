import PropTypes from "prop-types";
import EvaluationCard from "./EvaluationCard";
import FeedbackPanel from "./FeedbackPanel";
import DimensionScores from "./DimensionScores";
import { Badge, Card, ProgressBar, ScoreRing } from "./InterviewUi";
import { MODE_INFO } from "../constants/interviewOptions";
import { formatClock, formatDateTime, formatScore, parseUtc, scoreBand } from "../utils/interview";

/**
 * A finished interview's report: overall score, skill dimensions, area scores, feedback and the per-question
 * breakdown. Shared by the student's report page and the mentor review page (`audience` changes the wording).
 * `children` render between the summary and the question breakdown (for example mentor feedback).
 */
export default function ReportView({ report, audience = "student", children = null }) {
  const started = parseUtc(report.startedAt);
  const ended = parseUtc(report.completedAt);
  const duration = started && ended ? formatClock((ended - started) / 1000) : null;
  const band = scoreBand(report.overallScore);
  const followUps = report.questions.filter((q) => q.question.isFollowUp).length;
  // Follow-ups add to the planned questions, as on the backend.
  const totalQuestions = Math.max(report.questionsPlanned + followUps, report.questionsAsked);
  const sequenceOf = new Map(report.questions.map((q) => [q.question.id, q.question.sequence]));

  return (
    <div className="space-y-5">
      <section data-surface="dark" className="rounded-3xl bg-[var(--ci-primary)] px-6 py-7 text-white sm:px-8">
        <div className="flex flex-col gap-6 md:flex-row md:items-center">
          <ScoreRing score={Number(report.overallScore)} size={140} light />
          <div className="min-w-0 flex-1">
            <div className="flex flex-wrap items-center gap-2">
              <span className="rounded-full bg-[rgba(255,255,255,0.1)] px-3 py-1 text-xs font-semibold">{MODE_INFO[report.mode]?.title ?? report.mode} interview</span>
              <Badge tone={report.completionStatus === "Complete" ? "emerald" : "amber"}>{report.completionStatus === "Complete" ? "All questions answered" : "Partially answered"}</Badge>
            </div>
            <h1 className="mt-3 text-2xl font-bold">{report.jobRole} · {report.difficulty}</h1>
            <p className="mt-1 text-sm text-white/75">
              {band.label} overall · finished {formatDateTime(report.completedAt)}{duration ? ` · took ${duration}` : ""}{followUps ? ` · ${followUps} follow-up question${followUps > 1 ? "s" : ""}` : ""}
            </p>
            <dl className="mt-5 grid grid-cols-2 gap-3 sm:grid-cols-4">
              <Fact term="Answered" value={`${report.questionsAnswered} / ${totalQuestions}`} />
              <Fact term="Skipped" value={String(report.questionsSkipped)} />
              <Fact term="Rubric average" value={formatScore(Number(report.rubricAverage))} />
              <Fact term="AI evaluation" value={report.aiAverage === null || report.aiAverage === undefined ? (report.questions.some((q) => q.evaluation?.status === "AiUnavailable") ? "Unavailable" : "Not used") : formatScore(Number(report.aiAverage))} />
            </dl>
          </div>
        </div>
      </section>

      {report.dimensions?.length > 0 && (
        <Card title="Skill dimensions" description={`Averaged over the questions ${audience === "mentor" ? "asked" : "you were asked"}; skipped questions count as 0.`}>
          <DimensionScores dimensions={report.dimensions} />
        </Card>
      )}

      <div className="grid gap-5 lg:grid-cols-[1fr_1.2fr]">
        <Card title="Scores by area" description="Average score of the questions in each area.">
          {report.areaScores.length === 0 ? (
            <p className="text-sm text-slate-500">No area scores for this interview.</p>
          ) : (
            <ul className="space-y-4">
              {report.areaScores.map((a) => (
                <li key={a.area}>
                  <div className="mb-1.5 flex items-baseline justify-between gap-2 text-sm">
                    <span className="font-medium text-slate-700">{a.area} <span className="text-xs text-slate-400">({a.questions} {a.questions === 1 ? "question" : "questions"})</span></span>
                    <span className="font-semibold text-[var(--ci-primary)]">{formatScore(Number(a.score))}</span>
                  </div>
                  <ProgressBar value={Number(a.score)} label={`${a.area}: ${formatScore(Number(a.score))} out of 100`} tone={Number(a.score) < 50 ? "accent" : "primary"} />
                </li>
              ))}
            </ul>
          )}
        </Card>
        <FeedbackPanel report={report} audience={audience} />
      </div>

      {children}
      <section aria-labelledby="question-breakdown" className="space-y-3">
        <div className="flex flex-wrap items-end justify-between gap-2">
          <div>
            <h2 id="question-breakdown" className="text-base font-semibold text-[var(--ci-primary)]">Question by question</h2>
            <p className="text-sm text-slate-500">{audience === "mentor" ? "Open a question to see the student’s answer, its score breakdown, the AI feedback and a suggested answer." : "Open a question to see your answer, its score breakdown and a suggested answer."}</p>
          </div>
        </div>
        {report.questions.map((item) => (
          <EvaluationCard key={item.question.id} item={item} audience={audience} code={report.mode === "Coding"} parentSequence={sequenceOf.get(item.question.parentQuestionId) ?? null} />
        ))}
      </section>
    </div>
  );
}

ReportView.propTypes = {
  report: PropTypes.object.isRequired,
  audience: PropTypes.oneOf(["student", "mentor"]),
  children: PropTypes.node,
};

function Fact({ term, value }) {
  return (
    <div className="rounded-xl bg-[rgba(255,255,255,0.1)] px-3 py-2.5">
      <dt className="text-[11px] font-medium uppercase tracking-wider text-white/60">{term}</dt>
      <dd className="mt-0.5 text-base font-semibold">{value}</dd>
    </div>
  );
}
