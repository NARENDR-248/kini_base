import { useCallback, useState } from "react";
import { Link, Navigate, useNavigate, useParams } from "react-router-dom";
import { AlertCircle, CheckCircle2, Flag, Loader2, Send, SkipForward } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import interviewService from "@shared/services/interviewService";
import { describeRequestError } from "@shared/services/requestErrors";
import { useInterviewData } from "../hooks/useInterviewData";
import QuestionCard from "../components/QuestionCard";
import AnswerEditor from "../components/AnswerEditor";
import InterviewTimer from "../components/InterviewTimer";
import InterviewProgress from "../components/InterviewProgress";
import { Card, ErrorBlock, LoadingBlock, PracticeNote, accentButton, primaryButton, secondaryButton } from "../components/InterviewUi";
import { MODE_INFO } from "../constants/interviewOptions";
import { parseUtc, readDraft, writeDraft } from "../utils/interview";
import { reportPath } from "../utils/paths";

/** Codes after which the page must reload the interview from the server instead of trusting its own copy. */
const STALE_CODES = new Set(["ALREADY_ANSWERED", "NOT_CURRENT_QUESTION", "QUESTION_NOT_FOUND", "CONCURRENT_UPDATE"]);

export default function ActiveInterview() {
  const { sessionId } = useParams();
  const load = useCallback(() => interviewService.get(sessionId), [sessionId]);
  const { status, data, error, reload, setData } = useInterviewData(load);

  if (status === "loading" && !data) return <LoadingBlock label="Loading your interview…" />;
  if (status === "error")
    return (
      <ErrorBlock title={error?.status === 404 ? "Interview not found" : "We couldn't load this interview"} message={error?.message} onRetry={error?.status === 404 ? undefined : reload}>
        <Link to={ROUTES.STUDENT.INTERVIEW_COACH} className={secondaryButton}>Back to Interview Coach</Link>
      </ErrorBlock>
    );
  if (data.status === "Completed") return <Navigate to={reportPath(data.id)} replace />;
  return <InterviewRunner session={data} setSession={setData} reload={reload} />;
}

function InterviewRunner({ session, setSession, reload }) {
  const navigate = useNavigate();
  const question = session.currentQuestion;
  const code = session.mode === "Coding";

  // The answer box follows the current question; drafts survive a reload (sessionStorage, this tab only).
  const [draft, setDraft] = useState({ questionId: question?.id, text: question ? readDraft(session.id, question.id) : "" });
  if (draft.questionId !== question?.id) setDraft({ questionId: question?.id, text: question ? readDraft(session.id, question.id) : "" });

  const [busy, setBusy] = useState(null); // "answer" | "skip" | "complete"
  const [confirm, setConfirm] = useState(null); // "skip" | "end"
  const [problem, setProblem] = useState(null);
  const [answerError, setAnswerError] = useState("");

  const changeText = (text) => {
    setDraft({ questionId: question.id, text });
    writeDraft(session.id, question.id, text);
    if (answerError) setAnswerError("");
  };

  const fail = (err, fallback) => {
    const info = describeRequestError(err, fallback);
    if (info.code === "SESSION_NOT_IN_PROGRESS") return navigate(reportPath(session.id), { replace: true });
    setProblem(STALE_CODES.has(info.code) ? { ...info, message: `${info.message} The interview has been reloaded with its latest state.` } : info);
    if (STALE_CODES.has(info.code)) reload();
    if (info.fieldErrors?.answer) setAnswerError(info.fieldErrors.answer);
  };

  const submit = async (skip) => {
    if (!question || busy) return;
    if (!skip && !draft.text.trim()) {
      setAnswerError("Write an answer, or skip this question.");
      return;
    }
    setBusy(skip ? "skip" : "answer");
    setProblem(null);
    setConfirm(null);
    const asked = parseUtc(question.askedAt);
    const timeTakenSeconds = asked ? Math.max(0, Math.round((Date.now() - asked.getTime()) / 1000)) : undefined;
    try {
      const result = await interviewService.answer(session.id, { questionId: question.id, answer: skip ? null : draft.text, skip, timeTakenSeconds });
      writeDraft(session.id, question.id, "");
      setSession((s) => ({
        ...s,
        progress: result.progress,
        currentQuestion: result.nextQuestion,
        questions: [
          ...s.questions.filter((q) => q.question.id !== question.id && (!result.nextQuestion || q.question.id !== result.nextQuestion.id)),
          { question, answer: skip ? null : draft.text, isSkipped: skip, isAnswered: !skip },
          ...(result.nextQuestion ? [{ question: result.nextQuestion, answer: null, isSkipped: false, isAnswered: false }] : []),
        ],
      }));
    } catch (err) {
      fail(err, "We couldn't save your answer. Your text is still here; try again.");
    } finally {
      setBusy(null);
    }
  };

  const complete = async () => {
    setBusy("complete");
    setProblem(null);
    try {
      await interviewService.complete(session.id);
      navigate(reportPath(session.id), { replace: true });
    } catch (err) {
      fail(err, "We couldn't finish the interview.");
      setBusy(null);
    }
  };

  const done = (session.progress?.answered ?? 0) + (session.progress?.skipped ?? 0);
  const unanswered = Math.max(0, (session.progress?.planned ?? 0) - done);
  const previous = session.questions.filter((q) => q.isAnswered || q.isSkipped).sort((a, b) => a.question.sequence - b.question.sequence);

  return (
    <div className="grid gap-5 lg:grid-cols-[1fr_300px]">
      <div className="space-y-4">
        {problem && (
          <div role="alert" className="flex gap-2 rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
            <AlertCircle size={16} className="mt-0.5 shrink-0" aria-hidden="true" /> <p>{problem.message}</p>
          </div>
        )}

        {question ? (
          <>
            <QuestionCard question={question} total={session.progress?.planned} mode={session.mode} />
            <Card>
              <AnswerEditor value={draft.text} onChange={changeText} onSubmit={() => submit(false)} disabled={Boolean(busy)} code={code} error={answerError} />
              <div className="mt-4 flex flex-col-reverse gap-2 sm:flex-row sm:items-center sm:justify-between">
                {confirm === "skip" ? (
                  <div className="flex flex-wrap items-center gap-2 text-sm">
                    <span className="text-slate-600">Skip this question? It scores 0.</span>
                    <button type="button" onClick={() => submit(true)} disabled={Boolean(busy)} className={secondaryButton}>
                      {busy === "skip" ? <Loader2 size={16} className="animate-spin" aria-hidden="true" /> : <SkipForward size={16} aria-hidden="true" />} Yes, skip
                    </button>
                    <button type="button" onClick={() => setConfirm(null)} className="px-2 font-semibold text-slate-500 hover:text-slate-700">Cancel</button>
                  </div>
                ) : (
                  <button type="button" onClick={() => setConfirm("skip")} disabled={Boolean(busy)} className={secondaryButton}>
                    <SkipForward size={16} aria-hidden="true" /> Skip question
                  </button>
                )}
                <button type="button" onClick={() => submit(false)} disabled={Boolean(busy)} className={primaryButton}>
                  {busy === "answer" ? <Loader2 size={16} className="animate-spin" aria-hidden="true" /> : <Send size={16} aria-hidden="true" />}
                  {busy === "answer" ? "Evaluating your answer…" : "Submit answer"}
                </button>
              </div>
            </Card>
          </>
        ) : (
          <Card>
            <div className="flex flex-col items-center px-4 py-8 text-center">
              <span className="grid h-14 w-14 place-items-center rounded-full bg-emerald-50 text-emerald-600"><CheckCircle2 size={28} aria-hidden="true" /></span>
              <h2 className="mt-4 text-xl font-semibold text-slate-900">All questions done</h2>
              <p className="mt-1 max-w-md text-sm text-slate-500">
                You answered {session.progress?.answered ?? 0} and skipped {session.progress?.skipped ?? 0}. Finish the interview to see your scores, what you missed and what to study next.
              </p>
              <button type="button" onClick={complete} disabled={Boolean(busy)} className={`${accentButton} mt-6`}>
                {busy === "complete" ? <Loader2 size={17} className="animate-spin" aria-hidden="true" /> : <Flag size={17} aria-hidden="true" />}
                {busy === "complete" ? "Preparing your report…" : "Finish and see report"}
              </button>
            </div>
          </Card>
        )}
      </div>

      <div role="complementary" aria-label="Interview progress" className="space-y-4 lg:sticky lg:top-3 lg:self-start">
        <Card>
          <p className="text-xs font-semibold uppercase tracking-wider text-slate-500">{MODE_INFO[session.mode]?.title ?? session.mode} interview</p>
          <p className="mt-1 text-sm font-semibold text-slate-800">{session.jobRole}</p>
          <p className="text-xs text-slate-500">{session.difficulty}{session.technologies?.length ? ` · ${session.technologies.join(", ")}` : ""}</p>
          <div className="mt-4"><InterviewProgress progress={session.progress} currentSequence={question?.sequence} /></div>
          <div className="mt-4 flex flex-col gap-2">
            {question && <InterviewTimer since={question.askedAt} label="This question" />}
            <InterviewTimer since={session.startedAt} label="Total time" />
          </div>
        </Card>

        {previous.length > 0 && (
          <Card title="Answered so far">
            <ol className="space-y-2">
              {previous.map((q) => (
                <li key={q.question.id} className="flex items-start gap-2 text-sm">
                  <span className="mt-0.5 text-xs font-bold text-slate-400">{q.question.sequence}.</span>
                  <span className="min-w-0 flex-1 truncate text-slate-700" title={q.question.text}>
                    {q.question.isFollowUp && <span className="mr-1 text-xs font-semibold text-[#9a5a08]">Follow-up:</span>}
                    {q.question.text}
                  </span>
                  <span className={`shrink-0 text-xs font-semibold ${q.isSkipped ? "text-slate-400" : "text-emerald-600"}`}>{q.isSkipped ? "Skipped" : "Done"}</span>
                </li>
              ))}
            </ol>
          </Card>
        )}

        {question && (
          <Card>
            {confirm === "end" ? (
              <div className="space-y-3 text-sm">
                <p className="text-slate-700">End now? {unanswered} unanswered {unanswered === 1 ? "question counts" : "questions count"} as 0 in your report.</p>
                <div className="flex gap-2">
                  <button type="button" onClick={complete} disabled={Boolean(busy)} className={primaryButton}>
                    {busy === "complete" && <Loader2 size={16} className="animate-spin" aria-hidden="true" />} End interview
                  </button>
                  <button type="button" onClick={() => setConfirm(null)} className={secondaryButton}>Keep going</button>
                </div>
              </div>
            ) : (
              <button type="button" onClick={() => setConfirm("end")} disabled={Boolean(busy)} className="inline-flex items-center gap-2 text-sm font-semibold text-slate-600 hover:text-red-700">
                <Flag size={15} aria-hidden="true" /> End interview early
              </button>
            )}
          </Card>
        )}
        <PracticeNote />
      </div>
    </div>
  );
}
