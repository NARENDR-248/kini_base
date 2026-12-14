import { useState } from "react";
import PropTypes from "prop-types";
import { Link } from "react-router-dom";
import { Card, PracticeNote, ProgressBar } from "./InterviewUi";
import ScoreTrendChart from "./ScoreTrendChart";
import DimensionScores from "./DimensionScores";
import { MODE_INFO, MODE_ORDER } from "../constants/interviewOptions";
import { formatScore, trendStats } from "../utils/interview";
import { reportPath } from "../utils/paths";

/** History charts: how the student's practice scores have moved across their completed interviews. */
export default function InterviewProgressPanel({ progress, audience = "student", reportLink = reportPath }) {
  const mentor = audience === "mentor";
  const [mode, setMode] = useState("All");
  const all = progress.sessions ?? [];
  const modes = MODE_ORDER.filter((m) => all.some((p) => p.mode === m));
  const points = mode === "All" ? all : all.filter((p) => p.mode === mode);
  const stats = trendStats(points);
  const latest = all[all.length - 1];
  const before = all.length > 1 ? all[all.length - 2] : null;
  const shown = all.length < progress.totalCompleted ? ` (the latest ${all.length} of ${progress.totalCompleted})` : "";

  return (
    <div className="space-y-5">
      <dl className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <Stat term="Latest score" value={formatScore(stats.latest)} />
        <Stat term="Best score" value={formatScore(stats.best)} />
        <Stat term="Average" value={formatScore(stats.average)} />
        <Stat term="Change since previous" value={stats.change === null ? "—" : `${stats.change > 0 ? "+" : ""}${formatScore(stats.change)}`} />
      </dl>

      <Card
        title="Overall score over time"
        description={`Completed interviews, oldest to newest${shown}. Scores are out of 100.`}
        action={modes.length > 1 && (
          <div role="group" aria-label="Filter by interview mode" className="flex flex-wrap gap-1.5">
            {["All", ...modes].map((m) => (
              <button
                key={m}
                type="button"
                aria-pressed={mode === m}
                onClick={() => setMode(m)}
                className={`rounded-full border px-3 py-1 text-xs font-semibold transition ${mode === m ? "border-[var(--ci-primary)] bg-[var(--ci-primary)] text-white" : "border-slate-200 text-slate-600 hover:bg-slate-50"}`}
              >
                {m === "All" ? "All modes" : MODE_INFO[m]?.title ?? m}
              </button>
            ))}
          </div>
        )}
      >
        <ScoreTrendChart points={points} />
      </Card>

      <div className="grid gap-5 xl:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
        {latest && (
          <Card
            title="Skill dimensions"
            description={before ? `${mentor ? "The" : "Your"} latest interview, compared with the one before it.` : `From ${mentor ? "the" : "your"} latest interview.`}
            action={<Link to={reportLink(latest.sessionId)} className="text-sm font-semibold text-[var(--ci-primary)] hover:underline">View report</Link>}
          >
            <DimensionScores dimensions={latest.dimensions} previous={before?.dimensions ?? null} />
          </Card>
        )}

        <div className="space-y-5">
          {progress.areas?.length > 0 && (
            <Card title="Technologies" description="Average score per technology, weakest first.">
              <ul className="space-y-3">
                {progress.areas.slice(0, 6).map((a) => (
                  <li key={a.area}>
                    <div className="mb-1 flex items-baseline justify-between gap-3 text-sm">
                      <span className="font-medium text-slate-700">{a.area}</span>
                      <span className="shrink-0 text-slate-500"><span className="font-semibold text-slate-900">{formatScore(Number(a.score))}</span> · {a.questions} {a.questions === 1 ? "question" : "questions"}</span>
                    </div>
                    <ProgressBar value={Number(a.score)} label={`${a.area}: ${formatScore(Number(a.score))} out of 100`} />
                  </li>
                ))}
              </ul>
            </Card>
          )}

          {progress.recurringMissingConcepts?.length > 0 && (
            <Card title={mentor ? "Concepts missed most often" : "Concepts you miss most"} description={mentor ? "Good topics for the next practice interview." : "Practise these next."}>
              <ul className="flex flex-wrap gap-2">
                {progress.recurringMissingConcepts.map((c) => (
                  <li key={c.concept} className="rounded-lg border border-slate-200 bg-slate-50 px-2.5 py-1.5 text-xs text-slate-700">
                    <span className="font-semibold">{c.concept}</span>
                    <span className="text-slate-500"> · missed in {c.sessions} {c.sessions === 1 ? "interview" : "interviews"}</span>
                  </li>
                ))}
              </ul>
            </Card>
          )}
        </div>
      </div>

      <PracticeNote text={progress.disclaimer} />
    </div>
  );
}

function Stat({ term, value }) {
  return (
    <div className="rounded-2xl border border-slate-200/80 bg-white px-4 py-3.5 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
      <dt className="text-xs font-medium text-slate-500">{term}</dt>
      <dd className="mt-1 text-2xl font-bold text-[var(--ci-primary)]">{value}</dd>
    </div>
  );
}

InterviewProgressPanel.propTypes = {
  audience: PropTypes.oneOf(["student", "mentor"]),
  reportLink: PropTypes.func,
  progress: PropTypes.shape({
    totalCompleted: PropTypes.number,
    sessions: PropTypes.array,
    dimensionAverages: PropTypes.array,
    areas: PropTypes.array,
    recurringMissingConcepts: PropTypes.array,
    disclaimer: PropTypes.string,
  }).isRequired,
};
Stat.propTypes = { term: PropTypes.string.isRequired, value: PropTypes.string.isRequired };
