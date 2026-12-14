import { useCallback, useEffect, useState } from "react";
import { AlertTriangle, ArrowRight, Award, BarChart3, BookOpen, CalendarClock, CheckCircle2, Eye, Layers3, RefreshCw, Target, Trophy } from "lucide-react";
import { useNavigate } from "react-router-dom";
import StudentPageBanner from "@features/student/components/StudentPageBanner";
import CourseLogo from "@features/student/components/CourseLogo";
import { STUDENT_BANNERS } from "@features/student/constants/studentBanners";
import { moduleProgressApi, formatPercent, MODULE_STATUS_LABELS } from "@features/module-progress/services/moduleProgressApi";

const PROGRESS_FEATURES = [
  { Icon: BarChart3, title: "Track Progress", text: "See your learning journey", tone: "violet" },
  { Icon: Target, title: "Set Goals", text: "Stay motivated", tone: "orange" },
  { Icon: Trophy, title: "Earn Certificates", text: "Celebrate achievements", tone: "green" },
  { Icon: BookOpen, title: "Build Skills", text: "Grow your future", tone: "blue" },
];

const STATUS_TONE = { Completed: "green", InProgress: "orange", Pending: "blue" };
const clamp = (value) => Math.min(100, Math.max(0, Number(value) || 0));
const formatDate = (value) => {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "" : date.toLocaleDateString(undefined, { weekday: "short", day: "numeric", month: "short" });
};
const formatTime = (value) => (typeof value === "string" ? value.slice(0, 5) : "");

// My Progress: everything here comes from GET /api/v1/progress/me, which the server
// works out from the batch's approved syllabus, class completion reports and this
// student's own attendance. A module counts for the student only when it has been
// delivered AND the student attended the classes that covered its mandatory topics.
export default function StudentProgress() {
  const navigate = useNavigate();
  const [state, setState] = useState({ status: "loading", data: null, error: null });

  const [attempt, setAttempt] = useState(0);
  const retry = useCallback(() => {
    setState({ status: "loading", data: null, error: null });
    setAttempt((value) => value + 1);
  }, []);

  useEffect(() => {
    let active = true;
    moduleProgressApi.mine()
      .then((data) => { if (active) setState({ status: "ready", data, error: null }); })
      .catch((error) => { if (active) setState({ status: error?.code === "NO_BATCH" ? "empty" : "error", data: null, error }); });
    return () => { active = false; };
  }, [attempt]);

  const data = state.data;
  const mine = data?.studentProgress;
  const curriculum = data?.curriculumProgress;
  const modules = Array.isArray(data?.modules) ? data.modules : [];
  const upcoming = Array.isArray(data?.upcomingClasses) ? data.upcomingClasses : [];
  const inProgress = modules.filter((module) => module.myStatus === "InProgress").length;

  const summary = data ? [
    { label: "My progress", value: mine?.hasModules ? formatPercent(mine.percentage) : "—", Icon: BarChart3, tone: "blue" },
    { label: "Modules completed", value: mine?.hasModules ? `${mine.completed}/${mine.total}` : "—", Icon: CheckCircle2, tone: "green" },
    { label: "In progress", value: inProgress, Icon: Target, tone: "orange" },
    { label: "Upcoming classes", value: upcoming.length, Icon: CalendarClock, tone: "violet" },
  ] : [];

  return (
    <main className="ksl-page w-full px-2 py-2 sm:px-3">
      <StudentPageBanner
        banner={STUDENT_BANNERS.progress}
        icon={BarChart3}
        eyebrow="Learning Analytics"
        title="My"
        highlight="Progress"
        description={<>Track the modules you have completed in your batch. Attend classes<br className="ksl-hide-sm" /> to complete each module&apos;s required topics.</>}
        features={PROGRESS_FEATURES}
        featuresVariant="divided"
      />
      <div className="ksx-stack">
        {state.status === "loading" && (
          <section className="ksl-card" aria-busy="true">
            <p className="ksx-head__sub" role="status">Loading your progress…</p>
          </section>
        )}

        {state.status === "error" && (
          <section className="ksl-card" role="alert">
            <div className="ksx-empty">
              <span className="ksx-empty__icon"><AlertTriangle /></span>
              <h3>Couldn&apos;t load your progress</h3>
              <p>{state.error?.message}</p>
              <button type="button" className="ksl-btn ksl-btn--orange" onClick={retry}><RefreshCw />Try again</button>
            </div>
          </section>
        )}

        {state.status === "empty" && (
          <section className="ksl-card">
            <div className="ksx-empty">
              <span className="ksx-empty__icon"><Award /></span>
              <h3>You&apos;re not in a batch yet</h3>
              <p>{state.error?.message || "Your progress appears here once your organization adds you to a batch."}</p>
            </div>
          </section>
        )}

        {state.status === "ready" && data && (
          <>
            <div className="ksx-stats">
              {summary.map(({ label, value, Icon, tone }) => (
                <div key={label} className={`ksx-stat ksx-stat--${tone}`}>
                  <span className={`ksx-stat__icon ksl-tone--${tone}`}><Icon /></span>
                  <div className="ksx-stat__body"><p className="ksx-stat__value" style={{ marginTop: 0 }}>{value}</p><p className="ksx-stat__label">{label}</p></div>
                </div>
              ))}
            </div>

            <section className="ksl-card">
              <article className="ksx-progress-row" style={{ borderTop: 0, paddingTop: 0 }}>
                <div className="ksx-progress-row__top">
                  <CourseLogo name={data.courseName} size="sm" />
                  <div style={{ minWidth: 0 }}>
                    <h2 className="ksx-progress-row__name">{data.courseName || "Your course"}</h2>
                    <p className="ksx-progress-row__sub">
                      {[data.batchName, data.syllabusVersionNumber ? `Syllabus v${data.syllabusVersionNumber}` : "No approved syllabus yet"].filter(Boolean).join(" • ")}
                    </p>
                  </div>
                  <div className="ksx-progress-row__pct"><strong>{mine?.hasModules ? formatPercent(mine.percentage) : "—"}</strong><span>{data.isEnrollmentComplete ? "Completed" : "My progress"}</span></div>
                </div>
                <div className="ksx-bar ksx-bar--blue" role="progressbar" aria-label="My course progress" aria-valuenow={clamp(mine?.percentage)} aria-valuemin="0" aria-valuemax="100"><div style={{ width: `${clamp(mine?.percentage)}%` }} /></div>
                <p className="ksx-progress-row__sub" style={{ marginTop: ".5rem" }}>
                  {curriculum?.hasModules
                    ? `Your batch has been taught ${curriculum.completed} of ${curriculum.total} modules (${formatPercent(curriculum.percentage)}). Modules you missed classes for stay open for you.`
                    : "Your batch's syllabus has no modules yet."}
                </p>
                <div className="ksx-progress-row__foot">
                  <span />
                  <button type="button" onClick={() => navigate(data.courseId ? `/student/courses/${data.courseId}` : "/student/courses")} className="ksl-btn ksl-btn--orange"><Eye />Open course <ArrowRight /></button>
                </div>
              </article>
            </section>

            <section className="ksl-card">
              <div className="ksx-head">
                <div className="ksx-head__main">
                  <Layers3 className="ksl-card__title-icon ksl-card__title-icon--orange" style={{ width: "1.8rem", height: "1.8rem" }} />
                  <div><h2 className="ksx-head__title">Modules</h2><p className="ksx-head__sub">Your status for each module of the approved syllabus.</p></div>
                </div>
              </div>
              {modules.length ? (
                <ul className="mt-3 divide-y divide-slate-100 dark:divide-slate-800" aria-label="Module progress">
                  {modules.map((module) => (
                    <li key={module.moduleId} className="flex flex-col gap-2 py-3 sm:flex-row sm:items-center sm:justify-between">
                      <div className="min-w-0">
                        <p className="truncate text-sm font-semibold text-slate-900 dark:text-white">Module {module.sequenceNumber} — {module.moduleName}</p>
                        <p className="text-xs text-slate-500 dark:text-slate-400">
                          {module.requiredTopics ? `${module.coveredTopics} of ${module.requiredTopics} required topics attended` : "No required topics"}
                          {" · "}Batch: {MODULE_STATUS_LABELS[module.deliveryStatus] ?? module.deliveryStatus}
                        </p>
                        {module.missingTopics?.length && module.deliveryStatus !== "Pending" ? (
                          <p className="text-xs text-amber-700 dark:text-amber-400">Missed: {module.missingTopics.join(", ")}</p>
                        ) : null}
                      </div>
                      <span className={`ksl-pill ksl-tone--${STATUS_TONE[module.myStatus] ?? "blue"} shrink-0 self-start rounded-full px-3 py-1 text-xs font-bold sm:self-center`}>
                        {MODULE_STATUS_LABELS[module.myStatus] ?? module.myStatus}
                      </span>
                    </li>
                  ))}
                </ul>
              ) : (
                <div className="ksx-empty" style={{ marginTop: "1rem" }}>
                  <span className="ksx-empty__icon"><Layers3 /></span>
                  <h3>No modules yet</h3>
                  <p>Modules appear here once your course syllabus is approved for your batch.</p>
                </div>
              )}
            </section>

            <section className="ksl-card">
              <div className="ksx-head">
                <div className="ksx-head__main">
                  <CalendarClock className="ksl-card__title-icon ksl-card__title-icon--orange" style={{ width: "1.8rem", height: "1.8rem" }} />
                  <div><h2 className="ksx-head__title">Upcoming classes</h2><p className="ksx-head__sub">Scheduled classes for your batch.</p></div>
                </div>
              </div>
              {upcoming.length ? (
                <ul className="mt-3 divide-y divide-slate-100 dark:divide-slate-800">
                  {upcoming.map((item) => (
                    <li key={item.liveClassId} className="flex flex-col gap-1 py-3 sm:flex-row sm:items-center sm:justify-between">
                      <div className="min-w-0">
                        <p className="truncate text-sm font-semibold text-slate-900 dark:text-white">{item.classTitle}</p>
                        <p className="text-xs text-slate-500 dark:text-slate-400">{item.moduleName}{item.classType === "Revision" ? " · Revision" : ""}</p>
                      </div>
                      <p className="text-xs font-semibold text-slate-600 dark:text-slate-300">{formatDate(item.scheduledDate)} · {formatTime(item.startTime)}–{formatTime(item.endTime)}</p>
                    </li>
                  ))}
                </ul>
              ) : <p className="ksx-head__sub" style={{ marginTop: ".75rem" }}>No upcoming classes scheduled.</p>}
            </section>
          </>
        )}
      </div>
    </main>
  );
}
