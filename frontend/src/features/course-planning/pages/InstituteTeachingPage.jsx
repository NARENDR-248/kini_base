import { useState } from "react";
import { useNavigate } from "react-router-dom";
import { CalendarPlus, Settings2 } from "lucide-react";
import Modal from "@shared/components/Modal";
import usePermission from "@shared/hooks/usePermission";
import { ROUTES } from "@shared/constants/routeConstants";
import { CurriculumProgressCard } from "@features/organization/components/dashboard/CurriculumProgressCard";
import { coursePlanningApi } from "../services/coursePlanningApi";
import { teachingApi } from "../services/teachingApi";
import { useLoad } from "../utils/teaching";
import { addDays, formatHours, isoDate, startOfWeek } from "../utils/planning";
import { SelectField } from "../components/PlanningUi";
import { ClassroomDialog } from "../components/ClassroomPanel";
import { CancelClassDialog, RescheduleDialog, ScheduleClassDialog } from "../components/ScheduleDialogs";
import InstituteReview from "../components/InstituteReview";
import { InstituteAvailability, InstituteClasses, InstituteWorkload, TeachingRulesDialog } from "../components/InstituteReports";

const TABS = [
  { id: "classes", label: "Classes" },
  { id: "workload", label: "Mentor workload" },
  { id: "review", label: "Reviews" },
  { id: "availability", label: "Availability" },
  { id: "progress", label: "Syllabus progress" },
];

const thisMonth = () => {
  const now = new Date();
  return { from: isoDate(new Date(now.getFullYear(), now.getMonth(), 1)), to: isoDate(new Date(now.getFullYear(), now.getMonth() + 1, 0)) };
};
const PRESETS = [
  ["This week", () => { const s = startOfWeek(new Date()); return { from: isoDate(s), to: isoDate(addDays(s, 6)) }; }],
  ["This month", thisMonth],
  ["Last month", () => { const n = new Date(); return { from: isoDate(new Date(n.getFullYear(), n.getMonth() - 1, 1)), to: isoDate(new Date(n.getFullYear(), n.getMonth(), 0)) }; }],
];

const ALL = { all: true };
const loadContext = () => coursePlanningApi.context();
const loadQueue = () => teachingApi.reviewQueue();

/** Institute view of teaching: classes, mentor workload, reviews and availability across all mentors. */
export default function InstituteTeachingPage() {
  const navigate = useNavigate();
  const { can, isLoading: permissionsLoading } = usePermission();
  const [tab, setTab] = useState("classes");
  const [filters, setFilters] = useState(() => ({ ...thisMonth(), mentorId: "", courseId: "", batchId: "" }));
  const set = (patch) => setFilters((f) => ({ ...f, ...patch }));

  const context = useLoad(ALL, loadContext);
  const validRange = Boolean(filters.from && filters.to && filters.from <= filters.to);
  const overview = useLoad(validRange ? filters : null, teachingApi.overview);
  const queue = useLoad(tab === "review" ? ALL : null, loadQueue);

  const [openClassId, setOpenClassId] = useState(null);
  const [moving, setMoving] = useState(null);
  const [cancelling, setCancelling] = useState(null);
  const [rulesOpen, setRulesOpen] = useState(false);
  const [choosing, setChoosing] = useState(false);
  const [scheduleCourseId, setScheduleCourseId] = useState(null);

  const courses = context.data?.courses ?? [];
  const schedulable = courses.filter((c) => c.batches.length > 0);
  // Staff without class permissions get no course list; the report still names its mentors.
  const mentors = context.data?.mentors ?? (overview.data?.mentors ?? []).map((m) => ({ mentorId: m.mentorId, name: m.mentorName }));
  const batches = courses.find((c) => String(c.courseId) === filters.courseId)?.batches ?? [];
  const isAdmin = context.data?.actorKind === "OrganizationAdmin";
  const canView = !permissionsLoading && can("live-classes", "view");
  const canAdd = !permissionsLoading && can("live-classes", "add");
  const canChange = !permissionsLoading && can("live-classes", "edit");
  const canReview = !permissionsLoading && can("attendance", "edit");
  const data = overview.data;

  const schedule = () => (filters.courseId && batches.length ? setScheduleCourseId(Number(filters.courseId)) : setChoosing(true));

  return (
    <div className="min-h-full bg-[#F5F8FA] px-4 py-4 text-[#0F172A] sm:px-5 lg:px-6">
      <header className="mb-4 flex flex-wrap items-end justify-between gap-3">
        <div className="min-w-0">
          <h1 className="text-[22px] font-bold leading-tight sm:text-[24px]">Teaching &amp; Workload</h1>
          <p className="mt-0.5 text-[13px] text-[#64748B]">Follow classes, verify teaching hours and see every mentor&apos;s workload.</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {isAdmin && (
            <button type="button" onClick={() => setRulesOpen(true)} className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#08788B] bg-white px-3.5 text-[13px] font-semibold text-[#08788B] hover:bg-[#E6F4F6]">
              <Settings2 className="h-4 w-4" aria-hidden="true" />Teaching rules
            </button>
          )}
          {canAdd && schedulable.length > 0 && (
            <button type="button" onClick={schedule} className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#08788B] px-3.5 text-[13px] font-semibold text-white hover:bg-[#066575]">
              <CalendarPlus className="h-4 w-4" aria-hidden="true" />Schedule class
            </button>
          )}
        </div>
      </header>

      <div role="tablist" aria-label="Teaching sections" className="mb-4 flex gap-1 overflow-x-auto overflow-y-hidden border-b border-[#E2E8F0] [scrollbar-width:none] [&::-webkit-scrollbar]:hidden">
        {TABS.map((t) => (
          <button key={t.id} type="button" role="tab" aria-selected={tab === t.id} onClick={() => setTab(t.id)}
            className={`-mb-px shrink-0 border-b-2 px-3 py-2 text-[13px] font-semibold ${tab === t.id ? "border-[#08788B] text-[#08788B]" : "border-transparent text-[#64748B] hover:text-[#0F172A]"}`}>
            {t.label}{t.id === "review" && data?.pendingReviews > 0 && <span className="ml-1.5 rounded-full bg-amber-100 px-1.5 py-0.5 text-[11px] text-amber-800">{data.pendingReviews}</span>}
          </button>
        ))}
      </div>

      {(tab === "classes" || tab === "workload") && (
        <div className="space-y-4">
          <section aria-label="Filters" className="space-y-3 rounded-xl border border-[#E2E8F0] bg-white p-4">
            <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-5">
              {[["from", "From"], ["to", "To"]].map(([key, text]) => (
                <label key={key} className="block min-w-0 text-[12px] font-semibold text-[#64748B]">{text}
                  <input type="date" value={filters[key]} onChange={(e) => set({ [key]: e.target.value })} className="mt-1 h-9 w-full rounded-lg border border-[#E2E8F0] px-3 text-[13px] text-[#0F172A] outline-none focus:border-[#08788B] focus:ring-2 focus:ring-[#08788B]/15" />
                </label>
              ))}
              <SelectField label="Mentor" value={filters.mentorId} onChange={(mentorId) => set({ mentorId })}>
                <option value="">All mentors</option>
                {mentors.map((m) => <option key={m.mentorId} value={m.mentorId}>{m.name}</option>)}
              </SelectField>
              {!context.error && <SelectField label="Course" value={filters.courseId} onChange={(courseId) => set({ courseId, batchId: "" })}>
                <option value="">All courses</option>
                {courses.map((c) => <option key={c.courseId} value={c.courseId}>{c.courseName}</option>)}
              </SelectField>}
              {!context.error && <SelectField label="Batch" value={filters.batchId} disabled={!filters.courseId} onChange={(batchId) => set({ batchId })}>
                <option value="">{filters.courseId ? "All batches" : "Choose a course first"}</option>
                {batches.map((b) => <option key={b.batchId} value={b.batchId}>{b.batchName}</option>)}
              </SelectField>}
            </div>
            <div className="flex flex-wrap gap-1.5">
              {PRESETS.map(([name, range]) => (
                <button key={name} type="button" onClick={() => set(range())} className="rounded-full bg-slate-100 px-3 py-1 text-[12px] font-semibold text-slate-700 hover:bg-slate-200">{name}</button>
              ))}
            </div>
          </section>

          {!validRange && <p role="alert" className="rounded-xl bg-amber-50 px-4 py-3 text-[13px] text-amber-800">Choose a start date that is not after the end date.</p>}
          {overview.error && <p role="alert" className="rounded-xl bg-rose-50 px-4 py-3 text-[13px] text-rose-700">{overview.error.message}</p>}
          {!data && overview.loading && <div className="space-y-3" role="status" aria-label="Loading classes"><div className="h-16 animate-pulse rounded-xl bg-slate-100" /><div className="h-64 animate-pulse rounded-xl bg-slate-100" /></div>}
          {data && validRange && (
            <div className={`space-y-4 ${overview.loading ? "opacity-60" : ""}`} aria-busy={overview.loading}>
              <dl className="grid grid-cols-3 gap-px overflow-hidden rounded-xl border border-[#E2E8F0] bg-[#E2E8F0] lg:grid-cols-6">
                {[["In progress", data.inProgress], ["Upcoming", data.upcoming], ["Completed", data.completed], ["Missed", data.missed], ["Cancelled", data.cancelled], ["Verified teaching", formatHours(data.verifiedMinutes)]].map(([name, value]) => (
                  <div key={name} className="bg-white px-4 py-3"><dt className="text-[12px] text-[#64748B]">{name}</dt><dd className="text-[18px] font-bold tabular-nums">{value}</dd></div>
                ))}
              </dl>
              {tab === "classes"
                ? <InstituteClasses overview={data} canChange={canChange} onOpen={canView ? (c) => setOpenClassId(c.liveClassId) : undefined} onReschedule={(cls) => setMoving({ cls, target: null })} onCancel={setCancelling} />
                : <InstituteWorkload overview={data} />}
            </div>
          )}
        </div>
      )}

      {tab === "review" && <InstituteReview queue={queue.data} loading={queue.loading} error={queue.error} canReview={canReview} onDecided={() => { queue.reload(); overview.reload(); }} />}
      {tab === "availability" && <InstituteAvailability />}
      {tab === "progress" && <CurriculumProgressCard limit={200} onOpenBatch={isAdmin ? (id) => navigate(ROUTES.ORG_ADMIN.BATCH_DETAILS.replace(":batchId", id)) : undefined} />}

      <Modal open={choosing} onClose={() => setChoosing(false)} compact size="sm" title="Schedule a class" description="Choose the course. The mentor is the one assigned to the batch or module.">
        <ul className="max-h-72 divide-y divide-[#E2E8F0] overflow-y-auto rounded-xl border border-[#E2E8F0]">
          {schedulable.map((c) => (
            <li key={c.courseId}><button type="button" onClick={() => { setChoosing(false); setScheduleCourseId(c.courseId); }} className="w-full px-3 py-2.5 text-left text-[13px] font-semibold hover:bg-slate-50">{c.courseName}<span className="block text-[12px] font-normal text-[#64748B]">{c.batches.length} {c.batches.length === 1 ? "batch" : "batches"}</span></button></li>
          ))}
        </ul>
      </Modal>
      <ScheduleClassDialog open={Boolean(scheduleCourseId)} course={courses.find((c) => c.courseId === scheduleCourseId) ?? null} isAdmin={isAdmin}
        initial={{ batchId: Number(filters.batchId) || undefined, date: isoDate(addDays(new Date(), 1)), start: "10:00" }} onClose={() => setScheduleCourseId(null)} onScheduled={overview.reload} />
      <RescheduleDialog cls={moving?.cls} target={moving?.target} isAdmin={isAdmin} onClose={() => setMoving(null)} onDone={overview.reload} />
      <CancelClassDialog cls={cancelling} onClose={() => setCancelling(null)} onDone={overview.reload} />
      <ClassroomDialog liveClassId={openClassId} onClose={() => setOpenClassId(null)} onChanged={overview.reload} />
      <TeachingRulesDialog open={rulesOpen} onClose={() => setRulesOpen(false)} />
    </div>
  );
}
