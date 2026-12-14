import { useCallback, useId, useState } from "react";
import PropTypes from "prop-types";
import { Link, useParams } from "react-router-dom";
import { ArrowLeft, CheckCircle2, Loader2, Lock, Save } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import mentorInterviewService from "@shared/services/mentorInterviewService";
import { describeRequestError } from "@shared/services/requestErrors";
import { useInterviewData } from "../hooks/useInterviewData";
import ReportView from "../components/ReportView";
import { Card, ErrorBlock, LoadingBlock, primaryButton, secondaryButton } from "../components/InterviewUi";
import { DIFFICULTY_ORDER, MODE_INFO, MODE_ORDER } from "../constants/interviewOptions";
import { formatDateTime } from "../utils/interview";
import { mentorStudentPath } from "../utils/paths";
import MentorInterviewShell from "./MentorInterviewShell";

const MAX_COMMENT = 4000;
const MAX_TOPIC = 120;

/** Mentor view of one interview: the full report (with the AI feedback) and the mentor's own review. */
export default function MentorInterviewReview() {
  return (
    <MentorInterviewShell>
      <MentorInterviewReviewPage />
    </MentorInterviewShell>
  );
}

function MentorInterviewReviewPage() {
  const { sessionId } = useParams();
  const load = useCallback(async () => {
    // The review call also tells us whose interview this is (and fails if the student isn't assigned to this mentor).
    const review = await mentorInterviewService.review(sessionId);
    try {
      return { review, report: await mentorInterviewService.report(sessionId), session: null };
    } catch (err) {
      if (describeRequestError(err).code !== "SESSION_NOT_COMPLETED") throw err;
      return { review, report: null, session: await mentorInterviewService.session(sessionId) };
    }
  }, [sessionId]);
  const { status, data, error, reload } = useInterviewData(load);

  if (status === "loading") return <LoadingBlock label="Loading the interview…" rows={4} />;
  if (status === "error")
    return (
      <ErrorBlock
        title={error?.status === 404 ? "Interview not found" : "We couldn't load this interview"}
        message={error?.status === 404 ? "It doesn't exist or belongs to a student who isn't assigned to you." : error?.message}
        onRetry={error?.status === 404 ? undefined : reload}
      >
        <Link to={ROUTES.MENTOR.INTERVIEW_COACH} className={secondaryButton}><ArrowLeft size={16} aria-hidden="true" /> All students</Link>
      </ErrorBlock>
    );

  const { review, report, session } = data;
  return (
    <div className="space-y-5">
      <header>
        <Link to={mentorStudentPath(review.studentId)} className="inline-flex items-center gap-1 text-sm font-semibold text-[var(--ci-primary)] hover:underline">
          <ArrowLeft size={15} aria-hidden="true" /> {review.studentName || "Student"}
        </Link>
        <h1 className="mt-2 text-2xl font-bold text-[var(--ci-primary)]">Interview review</h1>
        <p className="text-sm text-slate-500">{review.studentName}{report ? ` · finished ${formatDateTime(report.completedAt)}` : ""}</p>
      </header>

      {report ? (
        <ReportView report={report} audience="mentor">
          <ReviewForm sessionId={sessionId} initial={review} />
        </ReportView>
      ) : (
        <Card title="This interview isn't finished yet">
          <p className="text-sm text-slate-600">
            {review.studentName || "The student"} has answered {session?.progress?.answered ?? 0} and skipped {session?.progress?.skipped ?? 0} of {session?.progress?.planned ?? 0} questions.
            You can review it, comment and recommend a next interview once it is finished.
          </p>
        </Card>
      )}
    </div>
  );
}

const emptyToNull = (v) => (v && v.trim() ? v.trim() : null);

function ReviewForm({ sessionId, initial }) {
  const ids = { comment: useId(), reviewed: useId(), mode: useId(), difficulty: useId(), topic: useId() };
  const fromReview = (r) => ({
    comment: r.comment ?? "",
    isReviewed: Boolean(r.isReviewed),
    recommendedMode: r.recommendedMode ?? "",
    recommendedDifficulty: r.recommendedDifficulty ?? "",
    recommendedTopic: r.recommendedTopic ?? "",
  });
  const [saved, setSaved] = useState(initial);
  const [form, setForm] = useState(() => fromReview(initial));
  const [errors, setErrors] = useState({});
  const [problem, setProblem] = useState(null);
  const [saving, setSaving] = useState(false);
  const [justSaved, setJustSaved] = useState(false);
  const dirty = JSON.stringify(form) !== JSON.stringify(fromReview(saved));

  const set = (patch) => {
    setForm((f) => ({ ...f, ...patch }));
    setErrors((e) => Object.fromEntries(Object.entries(e).filter(([k]) => !(k in patch))));
    setProblem(null);
    setJustSaved(false);
  };

  const save = async () => {
    const local = {};
    if (form.comment.length > MAX_COMMENT) local.comment = `Keep the comment under ${MAX_COMMENT} characters.`;
    if (form.recommendedTopic.length > MAX_TOPIC) local.recommendedTopic = `Use ${MAX_TOPIC} characters or fewer.`;
    if (!form.recommendedMode && (form.recommendedDifficulty || form.recommendedTopic.trim())) local.recommendedMode = "Choose the interview mode you recommend.";
    if (Object.keys(local).length) {
      setErrors(local);
      return;
    }
    setSaving(true);
    try {
      const result = await mentorInterviewService.saveReview(sessionId, {
        comment: emptyToNull(form.comment),
        isReviewed: form.isReviewed,
        recommendedMode: form.recommendedMode || null,
        recommendedDifficulty: form.recommendedMode ? form.recommendedDifficulty || null : null,
        recommendedTopic: form.recommendedMode ? emptyToNull(form.recommendedTopic) : null,
      });
      setSaved(result);
      setForm(fromReview(result));
      setJustSaved(true);
    } catch (err) {
      const e = describeRequestError(err);
      setErrors(e.fieldErrors ?? {});
      setProblem(e.message);
    } finally {
      setSaving(false);
    }
  };

  return (
    <Card title="Your review" description="Only you can see your comment. The student sees that you reviewed the interview and any interview you recommend.">
      <div className="space-y-5">
        <div>
          <label htmlFor={ids.comment} className="flex items-center gap-1.5 text-sm font-medium text-slate-700">
            <Lock size={14} aria-hidden="true" /> Private comment
          </label>
          <textarea
            id={ids.comment}
            rows={4}
            value={form.comment}
            onChange={(e) => set({ comment: e.target.value })}
            aria-invalid={Boolean(errors.comment)}
            aria-describedby={`${ids.comment}-count`}
            placeholder="Notes for yourself: what to discuss with the student, patterns you noticed…"
            className="mt-1.5 w-full rounded-xl border border-slate-200 px-3.5 py-2.5 text-sm focus:border-[var(--ci-primary)] focus:outline-none"
          />
          <p id={`${ids.comment}-count`} className="mt-1 text-right text-xs text-slate-400">{form.comment.length} / {MAX_COMMENT}</p>
          {errors.comment && <p className="text-xs font-medium text-red-600">{errors.comment}</p>}
        </div>

        <fieldset>
          <legend className="text-sm font-medium text-slate-700">Recommend another interview <span className="font-normal text-slate-400">(optional)</span></legend>
          <div className="mt-2 grid gap-3 sm:grid-cols-3">
            <div>
              <label htmlFor={ids.mode} className="text-xs font-medium text-slate-500">Mode</label>
              <select id={ids.mode} value={form.recommendedMode} onChange={(e) => set({ recommendedMode: e.target.value })} aria-invalid={Boolean(errors.recommendedMode)}
                className="mt-1 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm focus:border-[var(--ci-primary)] focus:outline-none">
                <option value="">No recommendation</option>
                {MODE_ORDER.map((m) => <option key={m} value={m}>{MODE_INFO[m]?.title ?? m}</option>)}
              </select>
              {errors.recommendedMode && <p className="mt-1 text-xs font-medium text-red-600">{errors.recommendedMode}</p>}
            </div>
            <div>
              <label htmlFor={ids.difficulty} className="text-xs font-medium text-slate-500">Difficulty</label>
              <select id={ids.difficulty} value={form.recommendedDifficulty} onChange={(e) => set({ recommendedDifficulty: e.target.value })} disabled={!form.recommendedMode}
                className="mt-1 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm focus:border-[var(--ci-primary)] focus:outline-none disabled:bg-slate-50 disabled:text-slate-400">
                <option value="">Any</option>
                {DIFFICULTY_ORDER.map((d) => <option key={d} value={d}>{d}</option>)}
              </select>
              {errors.recommendedDifficulty && <p className="mt-1 text-xs font-medium text-red-600">{errors.recommendedDifficulty}</p>}
            </div>
            <div>
              <label htmlFor={ids.topic} className="text-xs font-medium text-slate-500">Focus topic</label>
              <input id={ids.topic} type="text" value={form.recommendedTopic} maxLength={MAX_TOPIC} onChange={(e) => set({ recommendedTopic: e.target.value })} disabled={!form.recommendedMode}
                placeholder="e.g. React Hooks" aria-invalid={Boolean(errors.recommendedTopic)}
                className="mt-1 w-full rounded-xl border border-slate-200 px-3 py-2 text-sm focus:border-[var(--ci-primary)] focus:outline-none disabled:bg-slate-50" />
              {errors.recommendedTopic && <p className="mt-1 text-xs font-medium text-red-600">{errors.recommendedTopic}</p>}
            </div>
          </div>
        </fieldset>

        <label htmlFor={ids.reviewed} className="flex items-start gap-3 rounded-xl border border-slate-200 px-3.5 py-3">
          <input id={ids.reviewed} type="checkbox" checked={form.isReviewed} onChange={(e) => set({ isReviewed: e.target.checked })} className="mt-0.5 h-4 w-4 accent-[var(--ci-primary)]" />
          <span>
            <span className="block text-sm font-medium text-slate-700">Mark the feedback as reviewed</span>
            <span className="block text-xs text-slate-500">The student sees that you have looked at this interview.</span>
          </span>
        </label>

        {problem && <p role="alert" className="rounded-xl border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-700">{problem}</p>}

        <div className="flex flex-wrap items-center justify-end gap-3">
          {justSaved && !dirty && (
            <span role="status" className="inline-flex items-center gap-1 text-sm font-medium text-emerald-700">
              <CheckCircle2 size={16} aria-hidden="true" /> Saved
            </span>
          )}
          {!justSaved && saved.updatedAt && !dirty && <span className="text-xs text-slate-500">Last saved {formatDateTime(saved.updatedAt)}</span>}
          <button type="button" onClick={save} disabled={saving || !dirty} className={primaryButton}>
            {saving ? <Loader2 size={16} className="animate-spin" aria-hidden="true" /> : <Save size={16} aria-hidden="true" />}
            {saving ? "Saving…" : "Save review"}
          </button>
        </div>
      </div>
    </Card>
  );
}

ReviewForm.propTypes = {
  sessionId: PropTypes.string.isRequired,
  initial: PropTypes.shape({
    comment: PropTypes.string,
    isReviewed: PropTypes.bool,
    recommendedMode: PropTypes.string,
    recommendedDifficulty: PropTypes.string,
    recommendedTopic: PropTypes.string,
    updatedAt: PropTypes.string,
  }).isRequired,
};
