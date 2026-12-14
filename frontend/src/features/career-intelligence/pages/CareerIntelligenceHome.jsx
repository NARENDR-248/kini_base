import { Link } from "react-router-dom";
import { ArrowRight, BrainCircuit, CheckCircle2, GraduationCap, Sparkles, Target } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import { Card, CompletionRing, ProgressBar } from "../components/CareerUi";
import GoalCard from "../components/GoalCard";
import { useCareerProfile } from "../hooks/useCareerProfile";

const sum = (sections, keys) => {
  const picked = sections.filter((s) => keys.includes(s.key));
  const max = picked.reduce((n, s) => n + s.max, 0);
  const earned = picked.reduce((n, s) => n + s.earned, 0);
  return max ? Math.floor((earned * 100) / max) : 0;
};

const STEPS = [
  { to: ROUTES.STUDENT.CAREER_PROFILE, title: "Education & experience", text: "Your degree, college, experience, projects and certifications.", Icon: GraduationCap, keys: ["education", "experience", "portfolio"] },
  { to: ROUTES.STUDENT.CAREER_SKILLS, title: "Skills & technologies", text: "Languages, frameworks, tools and the skills you're strongest in.", Icon: Sparkles, keys: ["skills"] },
  { to: ROUTES.STUDENT.CAREER_PREFERENCES, title: "Career preferences", text: "Target roles, technologies, locations, work mode and salary.", Icon: Target, keys: ["preferences"] },
];

/** Career Intelligence landing page: completion at a glance, the three profile steps and the student's goals. */
export default function CareerIntelligenceHome() {
  const { profile, completion } = useCareerProfile();
  const percent = completion?.percent ?? 0;
  const sections = completion?.sections ?? [];
  const next = completion?.nextSteps?.[0];
  const firstOpen = STEPS.find((s) => sum(sections, s.keys) < 100) ?? STEPS[0];
  const skillCount = profile ? ["technicalSkills", "programmingLanguages", "frameworks", "tools"].reduce((n, k) => n + (profile[k]?.length ?? 0), 0) : 0;

  return (
    <div className="space-y-5">
      <section className="relative overflow-hidden rounded-3xl bg-gradient-to-br from-[#133B5D] via-[#164670] to-[#1d5585] p-6 text-white sm:p-8 lg:p-10">
        <span className="pointer-events-none absolute -right-16 -top-20 h-64 w-64 rounded-full bg-[#F39924]/20 blur-3xl" aria-hidden="true" />
        <span className="pointer-events-none absolute -bottom-24 left-1/3 h-56 w-56 rounded-full bg-sky-300/10 blur-3xl" aria-hidden="true" />
        <div className="relative grid items-center gap-8 lg:grid-cols-[1fr_auto]">
          <div className="max-w-2xl">
            <p className="inline-flex items-center gap-2 rounded-full bg-white/10 px-3 py-1 text-xs font-semibold uppercase tracking-wider text-[var(--ci-accent)]">
              <BrainCircuit size={14} aria-hidden="true" /> AI Career Intelligence
            </p>
            <h1 className="mt-4 text-3xl font-bold leading-tight sm:text-4xl">
              Plan your career <span className="text-[var(--ci-accent)]">with clarity</span>
            </h1>
            <p className="mt-3 max-w-xl text-sm leading-relaxed text-white/80 sm:text-base">
              Build your career profile: your education, skills, projects and the roles you&apos;re aiming for. A complete profile is the foundation for personalised career guidance.
            </p>
            <div className="mt-6 flex flex-wrap gap-3">
              <Link to={firstOpen.to} className="inline-flex items-center gap-2 rounded-xl bg-[var(--ci-accent)] px-5 py-3 text-sm font-semibold text-[#2b1800] shadow-lg shadow-black/10 transition hover:brightness-105">
                {profile ? (percent === 100 ? "Review your profile" : "Continue your profile") : "Build your career profile"} <ArrowRight size={16} aria-hidden="true" />
              </Link>
              <Link to={ROUTES.STUDENT.CAREER_COMPLETION} className="inline-flex items-center gap-2 rounded-xl border border-white/25 px-5 py-3 text-sm font-semibold text-white transition hover:bg-white/10">
                View completion
              </Link>
            </div>
          </div>
          <div className="flex items-center gap-5 rounded-2xl bg-white/[0.07] p-5 ring-1 ring-white/10 lg:flex-col lg:p-6">
            <CompletionRing value={percent} light />
            <div className="min-w-0 lg:text-center">
              <p className="text-sm font-semibold">{profile ? "Profile strength" : "No profile yet"}</p>
              <p className="mt-1 max-w-[220px] text-xs text-white/70">{next ? `Next: ${next}` : "Everything is filled in."}</p>
            </div>
          </div>
        </div>
      </section>

      <div className="grid gap-4 md:grid-cols-3">
        {STEPS.map(({ to, title, text, Icon, keys }, i) => {
          const value = sum(sections, keys);
          return (
            <Link key={to} to={to} className="group rounded-2xl border border-slate-200/80 bg-white p-5 transition hover:-translate-y-0.5 hover:border-[var(--ci-primary)]/30 hover:shadow-[0_14px_30px_-18px_rgba(19,59,93,0.45)]">
              <div className="flex items-center justify-between">
                <span className="grid h-11 w-11 place-items-center rounded-xl bg-[#133B5D]/[0.07] text-[var(--ci-primary)]"><Icon size={20} aria-hidden="true" /></span>
                {value === 100 ? (
                  <span className="inline-flex items-center gap-1 text-xs font-semibold text-emerald-600"><CheckCircle2 size={14} aria-hidden="true" /> Done</span>
                ) : (
                  <span className="text-xs font-semibold text-slate-400">Step {i + 1}</span>
                )}
              </div>
              <h2 className="mt-4 font-semibold text-[var(--ci-primary)]">{title}</h2>
              <p className="mt-1 text-sm text-slate-500">{text}</p>
              <div className="mt-4 flex items-center gap-3">
                <ProgressBar value={value} label={`${title} ${value}% complete`} className="flex-1" />
                <span className="text-xs font-bold text-[var(--ci-primary)]">{value}%</span>
              </div>
              <span className="mt-4 inline-flex items-center gap-1 text-sm font-semibold text-[#c9760f] group-hover:gap-2">
                {value === 0 ? "Start" : value === 100 ? "Review" : "Continue"} <ArrowRight size={15} aria-hidden="true" />
              </span>
            </Link>
          );
        })}
      </div>

      <Card
        title="Your career goals"
        description="The roles you're working towards. Your primary goal is highlighted."
        action={<Link to={ROUTES.STUDENT.CAREER_PREFERENCES} className="text-sm font-semibold text-[#c9760f] hover:underline">{profile?.goals?.length ? "Edit goals" : "Add a goal"}</Link>}
      >
        {profile?.goals?.length ? (
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            {profile.goals.map((g) => <GoalCard key={g.id ?? g.targetRole} goal={g} />)}
          </div>
        ) : (
          <div className="rounded-xl border border-dashed border-slate-300 px-6 py-10 text-center">
            <Target className="mx-auto text-slate-300" size={32} aria-hidden="true" />
            <p className="mt-3 text-sm font-medium text-slate-700">No career goals yet</p>
            <p className="mt-1 text-sm text-slate-500">Add the job role you&apos;re aiming for, such as Full Stack Developer.</p>
          </div>
        )}
      </Card>

      {profile && (
        <Card title="Profile snapshot">
          <dl className="grid grid-cols-2 gap-4 sm:grid-cols-4">
            {[
              ["Skills & technologies", skillCount],
              ["Projects", profile.projects?.length ?? 0],
              ["Certifications", profile.certifications?.length ?? 0],
              ["Preferred locations", profile.preferredLocations?.length ?? 0],
            ].map(([label, value]) => (
              <div key={label} className="rounded-xl bg-[var(--ci-bg)] p-4">
                <dt className="text-xs font-medium text-slate-500">{label}</dt>
                <dd className="mt-1 text-2xl font-bold text-[var(--ci-primary)]">{value}</dd>
              </div>
            ))}
          </dl>
        </Card>
      )}
    </div>
  );
}
