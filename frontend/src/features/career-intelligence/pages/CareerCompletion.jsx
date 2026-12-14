import { Link } from "react-router-dom";
import { ArrowRight, CheckCircle2, Circle, Clock3 } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import { Card, CompletionRing, ProgressBar } from "../components/CareerUi";
import { useCareerProfile } from "../hooks/useCareerProfile";

// Which screen fixes each completion section.
const SECTION_ROUTE = {
  education: ROUTES.STUDENT.CAREER_PROFILE,
  experience: ROUTES.STUDENT.CAREER_PROFILE,
  portfolio: ROUTES.STUDENT.CAREER_PROFILE,
  skills: ROUTES.STUDENT.CAREER_SKILLS,
  preferences: ROUTES.STUDENT.CAREER_PREFERENCES,
};

const when = (iso) => (iso ? new Date(iso).toLocaleString("en-IN", { dateStyle: "medium", timeStyle: "short" }) : null);

/** Profile completion dashboard: overall score, per-section progress and the next steps (from the server). */
export default function CareerCompletion() {
  const { completion } = useCareerProfile();
  if (!completion) return null;
  const { percent, earned, max, sections, nextSteps, hasProfile, updatedAt } = completion;
  const done = sections.reduce((n, s) => n + s.items.filter((i) => i.done).length, 0);
  const total = sections.reduce((n, s) => n + s.items.length, 0);

  return (
    <div className="space-y-5">
      <div className="grid gap-5 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)]">
        <Card className="flex flex-col items-center text-center">
          <CompletionRing value={percent} size={168} stroke={14} />
          <h2 className="mt-4 text-lg font-semibold text-[var(--ci-primary)]">
            {!hasProfile ? "Let's build your profile" : percent === 100 ? "Your profile is complete" : percent >= 70 ? "Almost there" : "Good start, keep going"}
          </h2>
          <p className="mt-1 text-sm text-slate-500">{earned} of {max} points · {done} of {total} items done</p>
          {updatedAt && (
            <p className="mt-3 inline-flex items-center gap-1.5 text-xs text-slate-400"><Clock3 size={13} aria-hidden="true" /> Last saved {when(updatedAt)}</p>
          )}
        </Card>

        <Card title="Next steps" description={nextSteps.length ? "The items that add the most to your profile come first." : undefined}>
          {nextSteps.length === 0 ? (
            <p className="flex items-center gap-2 rounded-xl bg-emerald-50 px-4 py-3 text-sm font-medium text-emerald-700">
              <CheckCircle2 size={18} aria-hidden="true" /> Every item is complete.
            </p>
          ) : (
            <ol className="space-y-2">
              {sections
                .flatMap((s) => s.items.filter((i) => !i.done).map((i) => ({ ...i, section: s.key })))
                .sort((a, b) => nextSteps.indexOf(a.label) - nextSteps.indexOf(b.label))
                .slice(0, 5)
                .map((item) => (
                  <li key={item.key}>
                    <Link to={SECTION_ROUTE[item.section]} className="group flex items-center gap-3 rounded-xl border border-slate-200 px-4 py-3 transition hover:border-[var(--ci-accent)] hover:bg-[#F39924]/5">
                      <Circle size={18} className="shrink-0 text-slate-300" aria-hidden="true" />
                      <span className="flex-1 text-sm font-medium text-slate-700">{item.label}</span>
                      <span className="rounded-md bg-[#F39924]/15 px-2 py-0.5 text-xs font-bold text-[#9a5a08]">+{max ? Math.round((item.points * 100) / max) : 0}%</span>
                      <ArrowRight size={16} className="text-slate-400 transition group-hover:translate-x-0.5 group-hover:text-[var(--ci-primary)]" aria-hidden="true" />
                    </Link>
                  </li>
                ))}
            </ol>
          )}
        </Card>
      </div>

      <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
        {sections.map((s) => (
          <Card key={s.key} title={s.title} action={<span className="text-sm font-bold text-[var(--ci-primary)]">{s.percent}%</span>}>
            <ProgressBar value={s.percent} label={`${s.title} ${s.percent}% complete`} tone={s.percent === 100 ? "primary" : "accent"} />
            <ul className="mt-4 space-y-2">
              {s.items.map((i) => (
                <li key={i.key} className="flex items-center gap-2 text-sm">
                  {i.done ? <CheckCircle2 size={16} className="shrink-0 text-emerald-500" aria-hidden="true" /> : <Circle size={16} className="shrink-0 text-slate-300" aria-hidden="true" />}
                  <span className={i.done ? "text-slate-500 line-through decoration-slate-300" : "text-slate-700"}>{i.label}</span>
                  <span className="sr-only">{i.done ? "(done)" : "(to do)"}</span>
                </li>
              ))}
            </ul>
            {s.percent < 100 && (
              <Link to={SECTION_ROUTE[s.key]} className="mt-4 inline-flex items-center gap-1 text-sm font-semibold text-[#c9760f] hover:gap-2">
                Complete this section <ArrowRight size={15} aria-hidden="true" />
              </Link>
            )}
          </Card>
        ))}
      </div>
    </div>
  );
}
