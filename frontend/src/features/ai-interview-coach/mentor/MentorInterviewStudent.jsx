import { useCallback, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { ArrowLeft, ChevronLeft, ChevronRight } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import mentorInterviewService from "@shared/services/mentorInterviewService";
import { useInterviewData } from "../hooks/useInterviewData";
import InterviewProgressPanel from "../components/InterviewProgressPanel";
import { Badge, Card, ErrorBlock, LoadingBlock, ScoreChip, secondaryButton } from "../components/InterviewUi";
import { formatDateTime, statusLabel, statusTone } from "../utils/interview";
import { mentorReviewPath } from "../utils/paths";
import MentorInterviewShell from "./MentorInterviewShell";

const PAGE_SIZE = 10;

/** Mentor view of one assigned student: progress across interviews and every interview with its review status. */
export default function MentorInterviewStudent() {
  return (
    <MentorInterviewShell>
      <MentorInterviewStudentPage />
    </MentorInterviewShell>
  );
}

function MentorInterviewStudentPage() {
  const { studentId } = useParams();
  const loadHeader = useCallback(
    () => Promise.all([mentorInterviewService.students(), mentorInterviewService.studentProgress(studentId, { limit: 20 })]).then(([students, progress]) => ({
      student: (students ?? []).find((s) => String(s.studentId) === String(studentId)) ?? null,
      progress,
    })),
    [studentId],
  );
  const { status, data, error, reload } = useInterviewData(loadHeader);

  if (status === "loading") return <LoadingBlock label="Loading the student's interviews…" rows={4} />;
  if (status === "error" || !data?.student) {
    // 403: in this institute but not assigned; 404: the app-wide tenant check (another institute or no such student).
    const notMine = error?.code === "STUDENT_NOT_ASSIGNED" || error?.status === 404 || (status !== "error" && !data?.student);
    return (
      <ErrorBlock
        title={notMine ? "This student isn't assigned to you" : "We couldn't load this student's interviews"}
        message={notMine ? "You can only see the interviews of students in your batches or assigned to you." : error?.message}
        onRetry={notMine ? undefined : reload}
      >
        <Link to={ROUTES.MENTOR.INTERVIEW_COACH} className={secondaryButton}><ArrowLeft size={16} aria-hidden="true" /> All students</Link>
      </ErrorBlock>
    );
  }

  const { student, progress } = data;
  return (
    <div className="space-y-6">
      <header className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <Link to={ROUTES.MENTOR.INTERVIEW_COACH} className="inline-flex items-center gap-1 text-sm font-semibold text-[var(--ci-primary)] hover:underline">
            <ArrowLeft size={15} aria-hidden="true" /> All students
          </Link>
          <h1 className="mt-2 text-2xl font-bold text-[var(--ci-primary)]">{student.name}</h1>
          <p className="text-sm text-slate-500">{student.batchName || "No batch"} · {student.completed} completed {student.completed === 1 ? "interview" : "interviews"}</p>
        </div>
        {student.awaitingReview > 0 && <Badge tone="amber">{student.awaitingReview} awaiting your review</Badge>}
      </header>

      {progress?.totalCompleted > 0 ? (
        <section aria-labelledby="student-progress-heading">
          <h2 id="student-progress-heading" className="mb-3 text-lg font-semibold text-[var(--ci-primary)]">Improvement over time</h2>
          <InterviewProgressPanel progress={progress} audience="mentor" reportLink={mentorReviewPath} />
        </section>
      ) : (
        <Card><p className="py-6 text-center text-sm text-slate-500">{student.name} hasn't completed an interview yet.</p></Card>
      )}

      <StudentSessions studentId={studentId} />
    </div>
  );
}

function StudentSessions({ studentId }) {
  const [page, setPage] = useState(1);
  const load = useCallback(() => mentorInterviewService.studentSessions(studentId, { page, pageSize: PAGE_SIZE }), [studentId, page]);
  const { status, data, error, reload } = useInterviewData(load);

  if (status === "loading" && !data) return <LoadingBlock label="Loading interviews…" rows={2} />;
  if (status === "error") return <ErrorBlock title="We couldn't load the interviews" message={error?.message} onRetry={reload} />;
  const items = data?.items ?? [];
  const total = data?.total ?? 0;
  const pages = Math.max(1, Math.ceil(total / (data?.pageSize || PAGE_SIZE)));

  return (
    <Card title="Interviews" description={`${total} ${total === 1 ? "interview" : "interviews"}, newest first`}>
      {items.length === 0 ? (
        <p className="py-6 text-center text-sm text-slate-500">No interviews yet.</p>
      ) : (
        <ul className={`divide-y divide-slate-100 ${status === "loading" ? "opacity-60" : ""}`} aria-busy={status === "loading"}>
          {items.map((s) => (
            <li key={s.id} className="flex flex-col gap-3 py-3.5 sm:flex-row sm:items-center sm:justify-between">
              <div className="min-w-0">
                <p className="font-semibold text-slate-800">{s.mode} · {s.jobRole} · {s.difficulty}</p>
                <p className="text-xs text-slate-500">
                  {formatDateTime(s.startedAt)} · {s.progress.answered} answered · {s.progress.skipped} skipped / {s.progress.planned}
                </p>
              </div>
              <div className="flex flex-wrap items-center gap-2">
                {s.overallScore === null || s.overallScore === undefined ? null : <ScoreChip score={Number(s.overallScore)} />}
                {s.status !== "Completed" ? (
                  <Badge tone={statusTone(s.status)}>{statusLabel(s.status)}</Badge>
                ) : s.reviewedByMe ? (
                  <Badge tone="emerald">Reviewed</Badge>
                ) : (
                  <Badge tone="amber">Awaiting review</Badge>
                )}
                {s.hasMyRecommendation && <Badge tone="slate">Next interview recommended</Badge>}
                <Link to={mentorReviewPath(s.id)} className="inline-flex items-center gap-1 text-sm font-semibold text-[var(--ci-primary)] hover:underline" aria-label={`${s.status === "Completed" ? "Review" : "View"} the ${s.mode} interview from ${formatDateTime(s.startedAt)}`}>
                  {s.status === "Completed" ? "Review" : "View"} <ChevronRight size={15} aria-hidden="true" />
                </Link>
              </div>
            </li>
          ))}
        </ul>
      )}
      {pages > 1 && (
        <div className="mt-4 flex items-center justify-between text-sm">
          <button type="button" className={secondaryButton} disabled={page <= 1} onClick={() => setPage((p) => p - 1)}><ChevronLeft size={16} aria-hidden="true" /> Previous</button>
          <span className="text-slate-500">Page {page} of {pages}</span>
          <button type="button" className={secondaryButton} disabled={page >= pages} onClick={() => setPage((p) => p + 1)}>Next <ChevronRight size={16} aria-hidden="true" /></button>
        </div>
      )}
    </Card>
  );
}
