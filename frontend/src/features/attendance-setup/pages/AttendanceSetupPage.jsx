import { useCallback, useEffect, useState } from "react";
import { useSearchParams } from "react-router-dom";
import { CalendarDays, CalendarOff, Clock4, Users } from "lucide-react";
import PageHeader from "@shared/components/PageHeader";
import KPI from "@/components/common/KPI";
import { useAuth } from "@shared/hooks/useAuth";
import { normalizeRole } from "@shared/constants/roles";
import useHrPermissions from "@features/hr/hooks/useHrPermissions";
import { attendanceSetupApi } from "@shared/services/attendanceSetupApi";
import ShiftsTab from "../components/ShiftsTab";
import StaffTab from "../components/StaffTab";
import HolidaysTab from "../components/HolidaysTab";
import WeeklyOffsTab from "../components/WeeklyOffsTab";
import PolicyTab from "../components/PolicyTab";
import CalendarTab from "../components/CalendarTab";
import DevicesTab from "../components/DevicesTab";

const TABS = [
  { value: "shifts", label: "Shifts" },
  { value: "staff", label: "Staff assignments" },
  { value: "holidays", label: "Holidays" },
  { value: "weekly-offs", label: "Weekly offs" },
  { value: "calendar", label: "Calendar preview" },
  { value: "policy", label: "Policy" },
  { value: "devices", label: "Devices" },
];

/**
 * HRMS Phase 1, Step 3: staff attendance setup (shifts, assignments, holidays, weekly offs, policy).
 * Used by the institute admin (Operations) and by HR with the Shifts permission. The server enforces every
 * permission; the buttons shown here only follow it.
 */
export default function AttendanceSetupPage({ defaultTab = "shifts" }) {
  const { user, role } = useAuth();
  const hr = useHrPermissions();
  const isAdmin = role === "org-admin" || normalizeRole(user?.userRole ?? user?.role ?? role) === "org-admin";
  const perms = isAdmin
    ? { add: true, edit: true, delete: true }
    : { add: hr.can("shifts", "add"), edit: hr.can("shifts", "edit"), delete: hr.can("shifts", "delete") };

  const [params, setParams] = useSearchParams();
  const tab = TABS.some((t) => t.value === params.get("tab")) ? params.get("tab") : defaultTab;
  const setTab = (value) => setParams((p) => { const next = new URLSearchParams(p); next.set("tab", value); return next; }, { replace: true });

  const [overview, setOverview] = useState(null);
  const [version, setVersion] = useState(0);
  const loadOverview = useCallback(() => attendanceSetupApi.overview().then(setOverview, () => setOverview(null)), []);
  useEffect(() => { loadOverview(); }, [loadOverview, version]);
  const changed = () => setVersion((v) => v + 1);

  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <PageHeader title="Staff Attendance Setup" subtitle="Shifts, holidays and weekly offs decide which days staff are expected to work and for how long." />

      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <KPI label="Default shift" value={overview?.defaultShift ?? (overview ? "Not set" : "—")} icon={Clock4} accent="blue" loading={!overview}
          description={overview ? `${overview.activeShifts} active shift${overview.activeShifts === 1 ? "" : "s"}` : ""} onClick={() => setTab("shifts")} />
        <KPI label="Staff on default shift" value={overview ? `${overview.staffOnDefaultShift} / ${overview.staff}` : "—"} icon={Users} accent="teal" loading={!overview}
          description="Everyone else has an assigned shift" onClick={() => setTab("staff")} />
        <KPI label="Holidays this year" value={overview?.holidaysThisYear ?? "—"} icon={CalendarDays} accent="green" loading={!overview}
          description="All types" onClick={() => setTab("holidays")} />
        <KPI label="Weekly off" value={overview?.defaultWeeklyOff ?? (overview ? "Not set" : "—")} icon={CalendarOff} accent="orange" loading={!overview}
          description="Default pattern" onClick={() => setTab("weekly-offs")} />
      </div>

      <div role="tablist" aria-label="Attendance setup" className="flex gap-1 overflow-x-auto rounded-xl bg-slate-100 p-1 dark:bg-slate-800">
        {TABS.map((t) => (
          <button key={t.value} type="button" role="tab" aria-selected={tab === t.value} onClick={() => setTab(t.value)}
            className={`shrink-0 rounded-lg px-3.5 py-2 text-sm font-bold transition ${tab === t.value ? "bg-white text-slate-900 shadow-sm dark:bg-slate-950 dark:text-white" : "text-slate-600 hover:text-slate-900 dark:text-slate-300"}`}>
            {t.label}
          </button>
        ))}
      </div>

      <div role="tabpanel">
        {tab === "shifts" && <ShiftsTab perms={perms} onChanged={changed} />}
        {tab === "staff" && <StaffTab perms={perms} onChanged={changed} />}
        {tab === "holidays" && <HolidaysTab perms={perms} departments={overview?.departments ?? []} onChanged={changed} />}
        {tab === "weekly-offs" && <WeeklyOffsTab perms={perms} onChanged={changed} />}
        {tab === "calendar" && <CalendarTab refreshKey={version} />}
        {tab === "policy" && <PolicyTab />}
        {tab === "devices" && <DevicesTab perms={perms} />}
      </div>
    </div>
  );
}
