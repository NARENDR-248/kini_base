import { NavLink, Outlet } from "react-router-dom";
import { History, LayoutDashboard, PlusCircle } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import { INTERVIEW_BRAND } from "../constants/interviewOptions";

const TABS = [
  { to: ROUTES.STUDENT.INTERVIEW_COACH, label: "Overview", Icon: LayoutDashboard, end: true },
  { to: ROUTES.STUDENT.INTERVIEW_SETUP, label: "New interview", Icon: PlusCircle },
  { to: ROUTES.STUDENT.INTERVIEW_HISTORY, label: "History", Icon: History },
];


/** Shell of the AI Interview Coach: section tabs and the active screen. Each screen loads its own data. */
export default function InterviewLayout() {
  return (
    <main className="ksl-page min-h-full w-full bg-[var(--ci-bg)] px-2 py-2 font-[Sora,sans-serif] sm:px-3" style={INTERVIEW_BRAND} data-ui="interview-coach">
      <div className="mx-auto max-w-6xl">
        <nav aria-label="Interview Coach" className="mb-4 overflow-x-auto rounded-2xl border border-slate-200/80 bg-white p-1.5 [scrollbar-width:none]">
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
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>
        <Outlet />
      </div>
    </main>
  );
}
