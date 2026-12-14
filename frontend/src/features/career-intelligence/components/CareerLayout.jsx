import { useEffect } from "react";
import { NavLink, Outlet } from "react-router-dom";
import { AlertTriangle, BarChart3, Compass, GraduationCap, RefreshCw, Sparkles, Target } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import { CAREER_BRAND } from "../constants/careerOptions";
import { useCareerProfile } from "../hooks/useCareerProfile";

const TABS = [
  { to: ROUTES.STUDENT.CAREER_INTELLIGENCE, label: "Overview", Icon: Compass, end: true },
  { to: ROUTES.STUDENT.CAREER_PROFILE, label: "Profile", Icon: GraduationCap },
  { to: ROUTES.STUDENT.CAREER_SKILLS, label: "Skills", Icon: Sparkles },
  { to: ROUTES.STUDENT.CAREER_PREFERENCES, label: "Preferences", Icon: Target },
  { to: ROUTES.STUDENT.CAREER_COMPLETION, label: "Completion", Icon: BarChart3 },
];

function Skeleton() {
  return (
    <div className="space-y-4" aria-busy="true" aria-live="polite">
      <span className="sr-only">Loading your career profile…</span>
      <div className="h-44 animate-pulse rounded-2xl bg-slate-200/70" />
      <div className="grid gap-4 md:grid-cols-3">
        {[0, 1, 2].map((i) => <div key={i} className="h-32 animate-pulse rounded-2xl bg-slate-200/60" />)}
      </div>
    </div>
  );
}

/**
 * Shell of AI Career Intelligence: loads the signed-in student's career profile and completion once
 * per visit, shows the section tabs, and renders the active screen (or a loading / error state).
 */
export default function CareerLayout() {
  const { status, error, reload, completion } = useCareerProfile();

  useEffect(() => {
    reload();
  }, [reload]);

  return (
    <main className="ksl-page min-h-full w-full bg-[var(--ci-bg)] px-2 py-2 font-[Sora,sans-serif] sm:px-3" style={CAREER_BRAND} data-ui="career-intelligence">
      <div className="mx-auto max-w-6xl">
        <nav aria-label="Career Intelligence" className="mb-4 overflow-x-auto rounded-2xl border border-slate-200/80 bg-white p-1.5 [scrollbar-width:none]">
          <ul className="flex min-w-max gap-1">
            {TABS.map(({ to, label, Icon, end }) => (
              <li key={to}>
                <NavLink
                  to={to}
                  end={end}
                  className={({ isActive }) =>
                    `inline-flex items-center gap-2 rounded-xl px-3.5 py-2 text-sm font-semibold transition ${
                      isActive ? "bg-[var(--ci-primary)] text-white shadow-sm" : "text-slate-600 hover:bg-slate-100 hover:text-[var(--ci-primary)]"
                    }`
                  }
                >
                  <Icon size={16} aria-hidden="true" />
                  {label}
                  {label === "Completion" && status === "ready" && completion && (
                    <span className="rounded-md bg-[#F39924]/15 px-1.5 text-[11px] font-bold text-[#9a5a08]">{completion.percent}%</span>
                  )}
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>

        {status === "error" ? (
          <div role="alert" className="flex flex-col items-center rounded-2xl border border-red-200 bg-white px-6 py-14 text-center">
            <span className="grid h-12 w-12 place-items-center rounded-full bg-red-50 text-red-600"><AlertTriangle aria-hidden="true" /></span>
            <h2 className="mt-4 text-lg font-semibold text-slate-800">We couldn&apos;t load your career profile</h2>
            <p className="mt-1 max-w-md text-sm text-slate-500">{error?.message}</p>
            <button type="button" onClick={reload} className="mt-5 inline-flex items-center gap-2 rounded-xl bg-[var(--ci-primary)] px-5 py-2.5 text-sm font-semibold text-white hover:bg-[#0f3150]">
              <RefreshCw size={16} aria-hidden="true" /> Try again
            </button>
          </div>
        ) : status !== "ready" ? (
          <Skeleton />
        ) : (
          <Outlet />
        )}
      </div>
    </main>
  );
}
