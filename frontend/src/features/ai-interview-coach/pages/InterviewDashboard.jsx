import { useCallback } from "react";
import { Link } from "react-router-dom";
import { ArrowRight, Award, CalendarClock, ClipboardList, Gauge, MessageSquareText, PlayCircle, Sparkles } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import interviewService from "@shared/services/interviewService";
import { useInterviewData } from "../hooks/useInterviewData";
import { formatDate, formatScore, statusLabel, statusTone, summarizeSessions } from "../utils/interview";
import { reportPath, sessionPath } from "../utils/paths";
import { MentorRecommendationsCard } from "../components/MentorFeedback";
import { Badge, Card, ErrorBlock, LoadingBlock, PracticeNote, ScoreChip, accentButton } from "../components/InterviewUi";

const HISTORY_SAMPLE = 50; // the API's maximum page size

const STEPS = [
  { Icon: ClipboardList, title: "Choose your interview", body: "Pick a mode, the role you're preparing for, a difficulty and the technologies to focus on." },
  { Icon: MessageSquareText, title: "Answer in your own words", body: "One question at a time. Explain clearly and add an example; skip if you're stuck." },
  { Icon: Gauge, title: "Review your report", body: "See what you covered, what you missed, a model explanation and what to study next." },
];

/** Interview Coach home: the student's practice record, any interview in progress, and recent sessions. */
export default function InterviewDashboard() {
  const load = useCallback(
    () => Promise.all([interviewService.history({ page: 1, pageSize: HISTORY_SAMPLE }), interviewService.recommendations()])
      .then(([history, recommendations]) => ({ ...history, recommendations: recommendations ?? [] })),
    [],
  );
  const { status, data, error, reload } = useInterviewData(load);

  if (status === "loading") return <LoadingBlock label="Loading your interviews…" />;
  if (status === "error") return <ErrorBlock title="We couldn't load your interviews" message={error?.message} onRetry={reload} />;

  const items = data?.items ?? [];
  const total = data?.total ?? items.length;
  const stats = summarizeSessions(items);
  const recent = items.slice(0, 5);

  return (
    <div className="space-y-5">
      <section data-surface="dark" className="relative overflow-hidden rounded-3xl bg-[var(--ci-primary)] px-6 py-7 text-white sm:px-8 sm:py-9">
        <div className="pointer-events-none absolute -right-16 -top-20 h-64 w-64 rounded-full bg-[var(--ci-accent)]/20 blur-2xl" aria-hidden="true" />
        <div className="pointer-events-none absolute -bottom-24 right-40 h-56 w-56 rounded-full bg-[rgba(255,255,255,0.05)]" aria-hidden="true" />
        <div className="relative flex flex-col gap-6 lg:flex-row lg:items-end lg:justify-between">
          <div className="max-w-xl">
            <p className="inline-flex items-center gap-2 rounded-full bg-[rgba(255,255,255,0.1)] px-3 py-1 text-xs font-semibold text-white/90">
              <Sparkles size={13} aria-hidden="true" /> AI Interview Coach
            </p>
            <h1 className="mt-4 text-2xl font-bold leading-tight sm:text-3xl">Practise interviews. Get specific feedback.</h1>
            <p className="mt-2 text-sm leading-relaxed text-white/75">
              Technical, coding, HR and project questions for frontend and JavaScript roles, scored question by question so you know exactly what to work on.
            </p>
          </div>
          {stats.inProgress ? (
            <Link to={sessionPath(stats.inProgress.id)} className={accentButton}>
              <PlayCircle size={18} aria-hidden="true" /> Resume interview
            </Link>
          ) : (
            <Link to={ROUTES.STUDENT.INTERVIEW_SETUP} className={accentButton}>
              Start an interview <ArrowRight size={17} aria-hidden="true" />
            </Link>
          )}
        </div>
      </section>

      {stats.inProgress && (
        <div className="flex flex-col gap-3 rounded-2xl border border-[#F39924]/40 bg-[#F39924]/10 px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
          <p className="text-sm text-[#6b3f05]">
            <span className="font-semibold">You have an interview in progress</span> — {stats.inProgress.mode}, {stats.inProgress.jobRole}, {stats.inProgress.difficulty}.{" "}
            {stats.inProgress.progress.answered + stats.inProgress.progress.skipped} of {stats.inProgress.progress.planned} questions done.
          </p>
          <Link to={sessionPath(stats.inProgress.id)} className="text-sm font-semibold text-[var(--ci-primary)] underline-offset-4 hover:underline">Continue</Link>
        </div>
      )}

      <section aria-label="Your practice record" className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <Stat Icon={ClipboardList} label="Completed interviews" value={String(stats.completed)} />
        <Stat Icon={Gauge} label="Average score" value={formatScore(stats.average)} suffix={stats.average !== null ? "/ 100" : ""} />
        <Stat Icon={Award} label="Best score" value={formatScore(stats.best)} suffix={stats.best !== null ? "/ 100" : ""} />
        <Stat Icon={CalendarClock} label="Last completed" value={stats.latest ? formatDate(stats.latest.completedAt) : "—"} />
      </section>
      {total > items.length && <p className="-mt-2 text-xs text-slate-500">Figures use your {items.length} most recent interviews.</p>}

      <MentorRecommendationsCard items={data?.recommendations} />

      <div className="grid gap-5 lg:grid-cols-[1.4fr_1fr]">
        <Card
          title="Recent interviews"
          action={total > 0 && <Link to={ROUTES.STUDENT.INTERVIEW_HISTORY} className="text-sm font-semibold text-[var(--ci-primary)] hover:underline">View all</Link>}
        >
          {recent.length === 0 ? (
            <div className="rounded-xl border border-dashed border-slate-200 px-5 py-10 text-center">
              <p className="text-sm font-semibold text-slate-700">No interviews yet</p>
              <p className="mt-1 text-sm text-slate-500">Your first practice interview takes about 10 minutes.</p>
              <Link to={ROUTES.STUDENT.INTERVIEW_SETUP} className="mt-4 inline-flex text-sm font-semibold text-[var(--ci-primary)] hover:underline">Set one up</Link>
            </div>
          ) : (
            <ul className="divide-y divide-slate-100">
              {recent.map((s) => (
                <li key={s.id} className="flex flex-wrap items-center justify-between gap-3 py-3 first:pt-0 last:pb-0">
                  <div className="min-w-0">
                    <p className="truncate text-sm font-semibold text-slate-800">{s.mode} · {s.jobRole}</p>
                    <p className="mt-0.5 text-xs text-slate-500">{s.difficulty} · {formatDate(s.completedAt || s.startedAt)}</p>
                  </div>
                  <div className="flex items-center gap-3">
                    {s.status === "Completed" ? <ScoreChip score={Number(s.overallScore)} /> : <Badge tone={statusTone(s.status)}>{statusLabel(s.status)}</Badge>}
                    <Link
                      to={s.status === "Completed" ? reportPath(s.id) : sessionPath(s.id)}
                      className="text-sm font-semibold text-[var(--ci-primary)] hover:underline"
                      aria-label={`${s.status === "Completed" ? "View report for" : "Resume"} ${s.mode} interview from ${formatDate(s.startedAt)}`}
                    >
                      {s.status === "Completed" ? "Report" : "Resume"}
                    </Link>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </Card>

        <Card title="How it works">
          <ol className="space-y-4">
            {STEPS.map(({ Icon, title, body }, i) => (
              <li key={title} className="flex gap-3">
                <span className="grid h-9 w-9 shrink-0 place-items-center rounded-xl bg-[#133B5D]/[0.07] text-[var(--ci-primary)]"><Icon size={17} aria-hidden="true" /></span>
                <div>
                  <p className="text-sm font-semibold text-slate-800">{i + 1}. {title}</p>
                  <p className="mt-0.5 text-xs leading-relaxed text-slate-500">{body}</p>
                </div>
              </li>
            ))}
          </ol>
          <div className="mt-5"><PracticeNote /></div>
        </Card>
      </div>
    </div>
  );
}

function Stat({ Icon, label, value, suffix }) {
  return (
    <div className="rounded-2xl border border-slate-200/80 bg-white p-4 shadow-[0_1px_2px_rgba(15,23,42,0.04)]">
      <div className="flex items-center gap-2 text-xs font-medium text-slate-500">
        <Icon size={15} className="text-[var(--ci-accent)]" aria-hidden="true" /> {label}
      </div>
      <p className="mt-2 text-2xl font-bold text-[var(--ci-primary)]">
        {value} {suffix && <span className="text-sm font-medium text-slate-400">{suffix}</span>}
      </p>
    </div>
  );
}
