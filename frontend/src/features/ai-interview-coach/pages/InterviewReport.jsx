import { useCallback } from "react";
import { Link, useParams } from "react-router-dom";
import { History, PlayCircle, RotateCcw } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import interviewService from "@shared/services/interviewService";
import { useInterviewData } from "../hooks/useInterviewData";
import ReportView from "../components/ReportView";
import { MentorFeedbackPanel } from "../components/MentorFeedback";
import { ErrorBlock, LoadingBlock, accentButton, primaryButton, secondaryButton } from "../components/InterviewUi";
import { sessionPath } from "../utils/paths";

/** The finished interview's report: overall score, area scores, feedback and a per-question breakdown. */
export default function InterviewReport() {
  const { sessionId } = useParams();
  const load = useCallback(() => interviewService.report(sessionId), [sessionId]);
  const { status, data: report, error, reload } = useInterviewData(load);

  if (status === "loading") return <LoadingBlock label="Loading your report…" rows={4} />;
  if (status === "error") {
    if (error?.code === "SESSION_NOT_COMPLETED")
      return (
        <ErrorBlock title="This interview isn't finished yet" message="Finish the interview to see its report.">
          <Link to={sessionPath(sessionId)} className={primaryButton}><PlayCircle size={16} aria-hidden="true" /> Continue the interview</Link>
        </ErrorBlock>
      );
    return (
      <ErrorBlock title={error?.status === 404 ? "Report not found" : "We couldn't load this report"} message={error?.message} onRetry={error?.status === 404 ? undefined : reload}>
        <Link to={ROUTES.STUDENT.INTERVIEW_HISTORY} className={secondaryButton}>Interview history</Link>
      </ErrorBlock>
    );
  }

  return (
    <div className="space-y-5">
      <ReportView report={report}>
        <MentorFeedbackPanel feedback={report.mentorFeedback} />
      </ReportView>
      <div className="flex flex-col gap-2 sm:flex-row sm:justify-end">
        <Link to={ROUTES.STUDENT.INTERVIEW_HISTORY} className={secondaryButton}><History size={16} aria-hidden="true" /> All interviews</Link>
        <Link to={ROUTES.STUDENT.INTERVIEW_SETUP} className={accentButton}><RotateCcw size={16} aria-hidden="true" /> Practise again</Link>
      </div>
    </div>
  );
}
