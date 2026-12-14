import { useCallback, useState } from "react";
import { Link } from "react-router-dom";
import { ChevronLeft, ChevronRight, PlusCircle } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import interviewService from "@shared/services/interviewService";
import { useInterviewData } from "../hooks/useInterviewData";
import InterviewProgressPanel from "../components/InterviewProgressPanel";
import { Badge, Card, ErrorBlock, LoadingBlock, ScoreChip, primaryButton, secondaryButton } from "../components/InterviewUi";
import { formatDateTime, statusLabel, statusTone } from "../utils/interview";
import { reportPath, sessionPath } from "../utils/paths";

const PAGE_SIZE = 10;

const loadProgress = () => interviewService.progress({ limit: 20 });

/** Progress charts across completed interviews, then every interview the student has taken. */
export default function InterviewHistory() {
  return (
    <div className="space-y-6">
      <ProgressSection />
      <HistoryList />
    </div>
  );
}

function ProgressSection() {
  const { status, data, error, reload } = useInterviewData(loadProgress);
  if (status === "loading") return <LoadingBlock label="Loading your progress…" rows={2} />;
  if (status === "error") return <ErrorBlock title="We couldn't load your progress charts" message={error?.message} onRetry={reload} />;
  if (!data?.totalCompleted) return null;
  return (
    <section aria-labelledby="interview-progress-heading">
      <h2 id="interview-progress-heading" className="mb-3 text-lg font-semibold text-[var(--ci-primary)]">Your progress</h2>
      <InterviewProgressPanel progress={data} />
    </section>
  );
}

/** Every interview the student has taken, newest first, with links to resume or view the report. */
function HistoryList() {
  const [page, setPage] = useState(1);
  const load = useCallback(() => interviewService.history({ page, pageSize: PAGE_SIZE }), [page]);
  const { status, data, error, reload } = useInterviewData(load);

  if (status === "loading" && !data) return <LoadingBlock label="Loading your interview history…" />;
  if (status === "error") return <ErrorBlock title="We couldn't load your interview history" message={error?.message} onRetry={reload} />;

  const items = data?.items ?? [];
  const total = data?.total ?? 0;
  const pages = Math.max(1, Math.ceil(total / (data?.pageSize || PAGE_SIZE)));
  const loadingPage = status === "loading";

  if (total === 0)
    return (
      <Card>
        <div className="px-4 py-12 text-center">
          <p className="text-base font-semibold text-slate-800">No interviews yet</p>
          <p className="mt-1 text-sm text-slate-500">Your interviews and their reports will appear here.</p>
          <Link to={ROUTES.STUDENT.INTERVIEW_SETUP} className={`${primaryButton} mt-5`}><PlusCircle size={16} aria-hidden="true" /> Start an interview</Link>
        </div>
      </Card>
    );

  return (
    <Card title="Interview history" description={`${total} ${total === 1 ? "interview" : "interviews"}`}>
      <div className={loadingPage ? "opacity-60 transition-opacity" : ""} aria-busy={loadingPage}>
        <div className="hidden overflow-x-auto md:block">
          <table className="w-full text-left text-sm">
            <thead>
              <tr className="border-b border-slate-200 text-xs uppercase tracking-wider text-slate-500">
                <th scope="col" className="py-2.5 pr-4 font-semibold">Started</th>
                <th scope="col" className="py-2.5 pr-4 font-semibold">Interview</th>
                <th scope="col" className="py-2.5 pr-4 font-semibold">Questions</th>
                <th scope="col" className="py-2.5 pr-4 font-semibold">Score</th>
                <th scope="col" className="py-2.5 pr-4 font-semibold">Status</th>
                <th scope="col" className="py-2.5 text-right font-semibold"><span className="sr-only">Action</span></th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {items.map((s) => (
                <tr key={s.id}>
                  <td className="whitespace-nowrap py-3 pr-4 text-slate-600">{formatDateTime(s.startedAt)}</td>
                  <td className="py-3 pr-4">
                    <p className="font-semibold text-slate-800">{s.mode} · {s.jobRole}</p>
                    <p className="text-xs text-slate-500">{s.difficulty}{s.technologies?.length ? ` · ${s.technologies.join(", ")}` : ""}</p>
                  </td>
                  <td className="whitespace-nowrap py-3 pr-4 text-slate-600">{s.progress.answered} answered · {s.progress.skipped} skipped / {s.progress.planned}</td>
                  <td className="py-3 pr-4">{s.overallScore === null || s.overallScore === undefined ? <span className="text-slate-400">—</span> : <ScoreChip score={Number(s.overallScore)} />}</td>
                  <td className="py-3 pr-4"><Badge tone={statusTone(s.status)}>{statusLabel(s.status)}</Badge></td>
                  <td className="py-3 text-right"><RowAction session={s} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        <ul className="space-y-3 md:hidden">
          {items.map((s) => (
            <li key={s.id} className="rounded-xl border border-slate-200 p-4">
              <div className="flex items-start justify-between gap-3">
                <div className="min-w-0">
                  <p className="font-semibold text-slate-800">{s.mode} · {s.jobRole}</p>
                  <p className="text-xs text-slate-500">{s.difficulty} · {formatDateTime(s.startedAt)}</p>
                </div>
                <Badge tone={statusTone(s.status)}>{statusLabel(s.status)}</Badge>
              </div>
              <div className="mt-3 flex items-center justify-between gap-3">
                {s.overallScore === null || s.overallScore === undefined ? (
                  <span className="text-xs text-slate-500">{s.progress.answered + s.progress.skipped} of {s.progress.planned} done</span>
                ) : (
                  <ScoreChip score={Number(s.overallScore)} />
                )}
                <RowAction session={s} />
              </div>
            </li>
          ))}
        </ul>
      </div>

      {pages > 1 && (
        <nav aria-label="Interview history pages" className="mt-5 flex items-center justify-between gap-3 border-t border-slate-100 pt-4">
          <button type="button" onClick={() => setPage((p) => p - 1)} disabled={page <= 1 || loadingPage} className={secondaryButton}>
            <ChevronLeft size={16} aria-hidden="true" /> Previous
          </button>
          <p className="text-sm text-slate-500" aria-live="polite">Page {page} of {pages}</p>
          <button type="button" onClick={() => setPage((p) => p + 1)} disabled={page >= pages || loadingPage} className={secondaryButton}>
            Next <ChevronRight size={16} aria-hidden="true" />
          </button>
        </nav>
      )}
    </Card>
  );
}

function RowAction({ session }) {
  const completed = session.status === "Completed";
  return (
    <Link
      to={completed ? reportPath(session.id) : sessionPath(session.id)}
      aria-label={`${completed ? "View report for" : "Resume"} ${session.mode} interview started ${formatDateTime(session.startedAt)}`}
      className="text-sm font-semibold text-[var(--ci-primary)] hover:underline"
    >
      {completed ? "View report" : "Resume"}
    </Link>
  );
}
