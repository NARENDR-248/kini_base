import { useCallback, useId, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { AlertCircle, Check, Loader2, PlayCircle, Rocket } from "lucide-react";
import interviewService from "@shared/services/interviewService";
import { describeRequestError } from "@shared/services/requestErrors";
import { useInterviewData } from "../hooks/useInterviewData";
import InterviewModeCard from "../components/InterviewModeCard";
import DifficultySelector from "../components/DifficultySelector";
import { Card, ErrorBlock, LoadingBlock, PracticeNote, primaryButton } from "../components/InterviewUi";
import { DIFFICULTY_ORDER, MAX_TECHNOLOGIES, MODE_INFO, MODE_ORDER, usesTechnologies } from "../constants/interviewOptions";
import { sessionPath } from "../utils/paths";

/** Mirrors the backend limit: about one follow-up for every three planned questions. */
const followUpLimit = (count) => Math.max(1, Math.floor(count / 3));

const byOrder = (order) => (a, b) => (order.indexOf(a) === -1 ? 99 : order.indexOf(a)) - (order.indexOf(b) === -1 ? 99 : order.indexOf(b));

/** Set up a new interview from what the question bank actually offers (modes, roles, technologies, counts). */
export default function InterviewSetup() {
  const load = useCallback(
    () => Promise.all([interviewService.options(), interviewService.history({ page: 1, pageSize: 5 })]).then(([options, history]) => ({
      options,
      inProgress: (history?.items ?? []).find((s) => s.status === "InProgress") ?? null,
    })),
    [],
  );
  const { status, data, error, reload } = useInterviewData(load);

  if (status === "loading") return <LoadingBlock label="Loading interview options…" />;
  if (status === "error") return <ErrorBlock title="We couldn't load the interview options" message={error?.message} onRetry={reload} />;
  if (!data.options?.modes?.length)
    return <ErrorBlock title="No interview questions are available yet" message="Your institute's question bank is empty. Please check back later." onRetry={reload} />;
  return <SetupForm options={data.options} inProgress={data.inProgress} />;
}

/**
 * A mentor's recommendation arrives as ?mode=&difficulty=&topic= . Only values the question bank offers are used;
 * a topic that matches a technology selects it, any other topic is shown as a note.
 */
function prefill(params, { modes, difficulties, technologies }) {
  const mode = modes.find((m) => m === params.get("mode")) ?? null;
  const difficulty = difficulties.find((d) => d === params.get("difficulty")) ?? null;
  const topic = (params.get("topic") ?? "").trim().slice(0, 120);
  const technology = topic && (!mode || usesTechnologies(mode)) ? technologies.find((t) => t.toLowerCase() === topic.toLowerCase()) ?? null : null;
  return { mode, difficulty, technology, topic: mode ? topic : "", recommended: Boolean(mode) };
}

function SetupForm({ options, inProgress }) {
  const navigate = useNavigate();
  const ids = { role: useId(), count: useId(), techs: useId(), adaptive: useId() };
  const modes = options.modes.map((m) => m.value).sort(byOrder(MODE_ORDER));
  const modeCount = Object.fromEntries(options.modes.map((m) => [m.value, m.questions]));
  const difficulties = options.difficulties.map((d) => d.value).sort(byOrder(DIFFICULTY_ORDER));
  const roles = options.jobRoles.map((r) => r.value).sort((a, b) => a.localeCompare(b));
  const technologies = options.technologies.map((t) => t.value).sort((a, b) => a.localeCompare(b));
  const [params] = useSearchParams();
  const pre = prefill(params, { modes, difficulties, technologies });

  const [form, setForm] = useState({
    mode: pre.mode ?? modes[0],
    jobRole: "",
    difficulty: pre.difficulty ?? difficulties[0],
    technologies: pre.technology ? [pre.technology] : [],
    questionCount: options.defaultQuestions,
    adaptiveFollowUps: true,
  });
  const [errors, setErrors] = useState({});
  const [problem, setProblem] = useState(null);
  const [saving, setSaving] = useState(false);
  const set = (patch) => {
    setForm((f) => ({ ...f, ...patch }));
    setErrors((e) => Object.fromEntries(Object.entries(e).filter(([k]) => !(k in patch))));
    setProblem(null);
  };
  const toggleTech = (t) =>
    set({ technologies: form.technologies.includes(t) ? form.technologies.filter((x) => x !== t) : [...form.technologies, t].slice(0, MAX_TECHNOLOGIES) });

  const techsApply = usesTechnologies(form.mode);

  const start = async () => {
    const local = {};
    if (!form.jobRole) local.jobRole = "Choose the job role you're preparing for.";
    if (Object.keys(local).length) return setErrors(local);
    setSaving(true);
    setProblem(null);
    try {
      const session = await interviewService.start({ ...form, technologies: techsApply ? form.technologies : [] });
      navigate(sessionPath(session.id));
    } catch (err) {
      const info = describeRequestError(err, "We couldn't start the interview.");
      setErrors(info.fieldErrors);
      setProblem({ ...info, sessionId: err?.response?.data?.data?.sessionId });
      setSaving(false);
    }
  };

  const blocked = Boolean(inProgress);
  return (
    <div className="grid gap-5 lg:grid-cols-[1fr_320px]">
      <div className="space-y-5">
        {blocked && <InProgressNotice id={inProgress.id} />}
        {pre.recommended && (
          <p role="status" className="rounded-2xl border border-[#133B5D]/15 bg-[#133B5D]/[0.04] px-5 py-3 text-sm text-slate-700">
            <span className="font-semibold text-slate-900">Set up from your mentor&apos;s recommendation.</span>{" "}
            {pre.topic && !pre.technology ? `Focus your answers on: ${pre.topic}. ` : ""}You can change any option before starting.
          </p>
        )}

        <Card title="Interview mode" description="What kind of interview do you want to practise?">
          <div role="radiogroup" aria-label="Interview mode" className="grid gap-3 sm:grid-cols-2">
            {modes.map((m) => (
              <InterviewModeCard key={m} mode={m} questions={modeCount[m]} selected={form.mode === m} onSelect={(mode) => set({ mode })} />
            ))}
          </div>
        </Card>

        <Card title="Role and level">
          <div className="space-y-5">
            <div>
              <label htmlFor={ids.role} className="mb-1.5 block text-sm font-medium text-slate-700">
                Job role <span className="text-[var(--ci-accent)]">*</span>
              </label>
              <select
                id={ids.role}
                value={form.jobRole}
                onChange={(e) => set({ jobRole: e.target.value })}
                aria-invalid={Boolean(errors.jobRole) || undefined}
                aria-describedby={errors.jobRole ? `${ids.role}-error` : undefined}
                className={`w-full rounded-xl border bg-white px-3.5 py-2.5 text-sm text-slate-800 outline-none focus:border-[var(--ci-primary)] focus:ring-4 focus:ring-[#133B5D]/10 ${errors.jobRole ? "border-red-400" : "border-slate-200"}`}
              >
                <option value="">Select a role…</option>
                {roles.map((r) => <option key={r} value={r}>{r}</option>)}
              </select>
              {errors.jobRole && <p id={`${ids.role}-error`} className="mt-1.5 text-xs font-medium text-red-600">{errors.jobRole}</p>}
            </div>
            <DifficultySelector value={form.difficulty} onChange={(difficulty) => set({ difficulty })} options={difficulties} error={errors.difficulty} />
          </div>
        </Card>

        <Card
          title="Technologies"
          description={techsApply ? "Focus on specific technologies, or leave all unselected for a mix." : `${MODE_INFO[form.mode]?.title ?? form.mode} questions aren't tied to a technology.`}
          action={techsApply && form.technologies.length > 0 && (
            <button type="button" onClick={() => set({ technologies: [] })} className="text-sm font-semibold text-[var(--ci-primary)] hover:underline">Clear</button>
          )}
        >
          <div role="group" aria-labelledby={ids.techs} className={`flex flex-wrap gap-2 ${techsApply ? "" : "pointer-events-none opacity-40"}`}>
            <span id={ids.techs} className="sr-only">Technologies</span>
            {technologies.map((t) => {
              const on = form.technologies.includes(t);
              return (
                <button
                  key={t}
                  type="button"
                  aria-pressed={on}
                  disabled={!techsApply}
                  onClick={() => toggleTech(t)}
                  className={`inline-flex items-center gap-1.5 rounded-full border px-3.5 py-1.5 text-sm font-medium transition ${
                    on ? "border-[var(--ci-primary)] bg-[var(--ci-primary)] text-white" : "border-slate-200 bg-white text-slate-600 hover:border-slate-300"
                  }`}
                >
                  {on && <Check size={14} aria-hidden="true" />} {t}
                </button>
              );
            })}
          </div>
          {errors.technologies && <p className="mt-2 text-xs font-medium text-red-600">{errors.technologies}</p>}
        </Card>
      </div>

      <div role="complementary" aria-label="Interview summary" className="lg:sticky lg:top-3 lg:self-start">
        <Card title="Your interview">
          <dl className="space-y-2.5 text-sm">
            <Row term="Mode" value={MODE_INFO[form.mode]?.title ?? form.mode} />
            <Row term="Role" value={form.jobRole || "Not chosen"} muted={!form.jobRole} />
            <Row term="Difficulty" value={form.difficulty} />
            <Row term="Technologies" value={!techsApply ? "Not applicable" : form.technologies.length ? form.technologies.join(", ") : "Mixed"} />
          </dl>

          <div className="mt-5">
            <div className="mb-1.5 flex items-baseline justify-between">
              <label htmlFor={ids.count} className="text-sm font-medium text-slate-700">Questions</label>
              <output htmlFor={ids.count} className="text-lg font-bold text-[var(--ci-primary)]">{form.questionCount}</output>
            </div>
            <input
              id={ids.count}
              type="range"
              min={options.minQuestions}
              max={options.maxQuestions}
              value={form.questionCount}
              onChange={(e) => set({ questionCount: Number(e.target.value) })}
              className="w-full accent-[var(--ci-primary)]"
            />
            <div className="flex justify-between text-[11px] text-slate-400"><span>{options.minQuestions}</span><span>{options.maxQuestions}</span></div>
            {errors.questionCount && <p className="mt-1 text-xs font-medium text-red-600">{errors.questionCount}</p>}
          </div>

          <div className="mt-5 flex items-start justify-between gap-3 rounded-xl border border-slate-200 px-3.5 py-3">
            <div>
              <label htmlFor={ids.adaptive} className="text-sm font-medium text-slate-700">Adaptive follow-up questions</label>
              <p id={`${ids.adaptive}-hint`} className="mt-0.5 text-xs text-slate-500">
                When an answer is partly right, the coach asks a short follow-up on what was missing (up to {followUpLimit(form.questionCount)}).
              </p>
            </div>
            <button
              id={ids.adaptive}
              type="button"
              role="switch"
              aria-checked={form.adaptiveFollowUps}
              aria-describedby={`${ids.adaptive}-hint`}
              onClick={() => set({ adaptiveFollowUps: !form.adaptiveFollowUps })}
              className={`relative mt-0.5 inline-flex h-6 w-11 shrink-0 items-center rounded-full transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--ci-primary)] focus-visible:ring-offset-2 ${form.adaptiveFollowUps ? "bg-[var(--ci-primary)]" : "bg-slate-300"}`}
            >
              <span aria-hidden="true" className={`inline-block h-5 w-5 rounded-full bg-white shadow transition-transform ${form.adaptiveFollowUps ? "translate-x-5" : "translate-x-0.5"}`} />
            </button>
          </div>

          {problem && (
            <div role="alert" className="mt-4 flex gap-2 rounded-xl border border-red-200 bg-red-50 px-3.5 py-3 text-sm text-red-700">
              <AlertCircle size={16} className="mt-0.5 shrink-0" aria-hidden="true" />
              <div>
                <p>{problem.message}</p>
                {problem.code === "SESSION_IN_PROGRESS" && problem.sessionId && (
                  <Link to={sessionPath(problem.sessionId)} className="mt-1 inline-block font-semibold underline">Resume it</Link>
                )}
              </div>
            </div>
          )}

          <button type="button" onClick={start} disabled={saving || blocked} className={`${primaryButton} mt-5 w-full`}>
            {saving ? <Loader2 size={17} className="animate-spin" aria-hidden="true" /> : <Rocket size={17} aria-hidden="true" />}
            {saving ? "Starting…" : "Start interview"}
          </button>
          <div className="mt-4"><PracticeNote /></div>
        </Card>
      </div>
    </div>
  );
}

function InProgressNotice({ id }) {
  return (
    <div className="flex flex-col gap-3 rounded-2xl border border-[#F39924]/40 bg-[#F39924]/10 px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
      <p className="text-sm text-[#6b3f05]"><span className="font-semibold">You already have an interview in progress.</span> Finish or end it before starting another.</p>
      <Link to={sessionPath(id)} className="inline-flex items-center gap-1.5 text-sm font-semibold text-[var(--ci-primary)] hover:underline">
        <PlayCircle size={16} aria-hidden="true" /> Resume
      </Link>
    </div>
  );
}

function Row({ term, value, muted }) {
  return (
    <div className="flex justify-between gap-3">
      <dt className="text-slate-500">{term}</dt>
      <dd className={`text-right font-medium ${muted ? "text-slate-400" : "text-slate-800"}`}>{value}</dd>
    </div>
  );
}
