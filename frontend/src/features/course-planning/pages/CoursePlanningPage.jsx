import { useCallback, useEffect, useMemo, useState } from "react";
import { Link } from "react-router-dom";
import toast from "react-hot-toast";
import { AlertTriangle, ChevronRight, Eye, Loader2, Save } from "lucide-react";
import Modal from "@shared/components/Modal";
import usePermission from "@shared/hooks/usePermission";
import { ROUTES } from "@shared/constants/routeConstants";
import { coursePlanningApi } from "../services/coursePlanningApi";
import { MODULE_STATUS, addDays, calendarRange, formatHours, formatTime, isoDate, plusMinutes, shiftAnchor } from "../utils/planning";
import { fromAvailabilityDraft, toAvailabilityDraft } from "../utils/availability";
import SyllabusPanel from "../components/SyllabusPanel";
import WeekCalendar from "../components/WeekCalendar";
import AvailabilityPanel from "../components/AvailabilityPanel";
import PlanSummaryPanel from "../components/PlanSummaryPanel";
import ScheduledClassesList from "../components/ScheduledClassesList";
import { ActiveClassBanner, ClassroomDialog } from "../components/ClassroomPanel";
import TeachingHoursPanel from "../components/TeachingHoursPanel";
import { CancelClassDialog, RescheduleDialog, ScheduleClassDialog } from "../components/ScheduleDialogs";
import "../course-planning.css";

const TABS = [
  { id: "syllabus", label: "Syllabus & Modules" },
  { id: "schedule", label: "Class Schedule" },
  { id: "availability", label: "My Availability" },
  { id: "classes", label: "Scheduled Classes" },
  { id: "hours", label: "Teaching Hours" },
];

// ── Syllabus draft <-> API ────────────────────────────────────────────────────────────────────

const toDraft = (syllabus) => ({
  description: syllabus?.description ?? "",
  modules: [...(syllabus?.modules ?? [])].sort((a, b) => a.moduleNumber - b.moduleNumber).map((m) => ({
    key: `m${m.moduleId}`,
    moduleId: m.moduleId,
    moduleName: m.moduleName,
    description: m.description ?? "",
    estimatedDurationMinutes: m.estimatedDurationMinutes ?? null,
    plannedClassCount: m.plannedClassCount ?? null,
    topics: [...(m.topics ?? [])].sort((a, b) => a.topicNumber - b.topicNumber).map((t) => ({
      key: `t${t.topicId}`,
      topicId: t.topicId,
      topicName: t.topicName,
      description: t.description ?? "",
      isMandatory: t.isMandatory ?? true,
      lessons: t.lessons ?? [],
    })),
  })),
});

// Numbers follow the on-screen order; existing rows are matched by id, so reordering keeps classes and progress.
const toPayload = (draft) => ({
  description: draft.description ?? "",
  modules: draft.modules.map((m, i) => ({
    moduleId: m.moduleId ?? null,
    moduleNumber: i + 1,
    moduleName: m.moduleName.trim(),
    description: m.description ?? "",
    estimatedDurationMinutes: m.estimatedDurationMinutes ?? null,
    plannedClassCount: m.plannedClassCount ? Number(m.plannedClassCount) : 0,
    topics: m.topics.map((t, j) => ({
      topicId: t.topicId ?? null,
      topicNumber: j + 1,
      topicName: t.topicName.trim(),
      description: t.description ?? "",
      isMandatory: t.isMandatory,
      lessons: (t.lessons ?? []).map((l) => ({ lessonId: l.lessonId, lessonNumber: l.lessonNumber, lessonName: l.lessonName, description: l.description ?? "" })),
    })),
  })),
});

const EMPTY_DRAFT = { description: "", modules: [] };
const sameJson = (a, b) => JSON.stringify(a) === JSON.stringify(b);

/**
 * Course Planning & Class Scheduling (Phase A): module-wise syllabus, weekly free time and the plan summary for
 * the selected course and batch. Every figure comes from the server.
 */
export default function CoursePlanningPage() {
  const { can, isLoading: permissionsLoading } = usePermission();
  const canEditSyllabus = !permissionsLoading && can("courses", "edit");

  const [tab, setTab] = useState("syllabus");
  const [context, setContext] = useState({ loading: true, error: "", data: null });
  const [courseId, setCourseId] = useState(null);
  const [batchId, setBatchId] = useState(null);

  // Each loaded result remembers the request key it answers; "loading" means the current key has no answer yet.
  const [syllabus, setSyllabus] = useState({ key: null, error: "", baseline: EMPTY_DRAFT });
  const [draft, setDraft] = useState(EMPTY_DRAFT);
  const [summaryNonce, setSummaryNonce] = useState(0);
  const [summaryRes, setSummaryRes] = useState({ key: null, error: "", data: null });

  const [availability, setAvailability] = useState({ loading: true, error: "", data: null });
  const [availDraft, setAvailDraft] = useState(() => toAvailabilityDraft(null));
  const [availBaseline, setAvailBaseline] = useState(() => toAvailabilityDraft(null));

  const [calendarView, setCalendarView] = useState("week");
  const [anchor, setAnchor] = useState(() => { const d = new Date(); d.setHours(0, 0, 0, 0); return d; });
  const [calendarNonce, setCalendarNonce] = useState(0);
  const [scheduling, setScheduling] = useState(null); // initial values for the schedule dialog
  const [moving, setMoving] = useState(null); // { cls, target }
  const [cancelling, setCancelling] = useState(null);
  const [openClassId, setOpenClassId] = useState(null);
  const [calendarRes, setCalendarRes] = useState({ key: null, error: "", data: null });
  const [upcomingRes, setUpcomingRes] = useState({ key: null, error: "", data: null });

  const [saving, setSaving] = useState(false);
  const [conflictPrompt, setConflictPrompt] = useState(null);
  const [planOpen, setPlanOpen] = useState(false);

  const courses = useMemo(() => context.data?.courses ?? [], [context.data]);
  const canEditAvailability = Boolean(context.data?.canEditAvailability);

  // ── Loading ────────────────────────────────────────────────────────────────────────────────

  useEffect(() => {
    let active = true;
    coursePlanningApi.context().then((data) => {
      if (!active) return;
      setContext({ loading: false, error: "", data });
      const first = data.courses.find((c) => c.batches.length) ?? data.courses[0];
      setCourseId(first?.courseId ?? null);
      setBatchId(first?.batches.find((b) => b.status === "Active")?.batchId ?? first?.batches[0]?.batchId ?? null);
    }, (e) => active && setContext({ loading: false, error: e.message, data: null }));
    return () => { active = false; };
  }, []);

  const applyAvailability = useCallback((data) => {
    const next = toAvailabilityDraft(data);
    setAvailability({ loading: false, error: "", data });
    setAvailDraft(next);
    setAvailBaseline(next);
  }, []);

  useEffect(() => {
    coursePlanningApi.availability().then(applyAvailability, (e) => setAvailability({ loading: false, error: e.message, data: null }));
  }, [applyAvailability]);

  useEffect(() => {
    if (!courseId) return undefined;
    let active = true;
    coursePlanningApi.syllabus(courseId).then(
      (data) => { if (!active) return; const d = toDraft(data); setSyllabus({ key: courseId, error: "", baseline: d }); setDraft(d); },
      (e) => {
        if (!active) return;
        // 404 = the course has no syllabus yet.
        if (e.status === 404) { setSyllabus({ key: courseId, error: "", baseline: EMPTY_DRAFT }); setDraft(EMPTY_DRAFT); }
        else setSyllabus({ key: courseId, error: e.message, baseline: EMPTY_DRAFT });
      });
    return () => { active = false; };
  }, [courseId]);

  const summaryKey = courseId ? `${courseId}:${batchId ?? ""}:${summaryNonce}` : null;
  useEffect(() => {
    if (!summaryKey) return undefined;
    let active = true;
    coursePlanningApi.summary(courseId, batchId).then(
      (data) => active && setSummaryRes({ key: summaryKey, error: "", data }),
      (e) => active && setSummaryRes({ key: summaryKey, error: e.message, data: null }));
    return () => { active = false; };
  }, [summaryKey, courseId, batchId]);

  const range = calendarRange(calendarView, anchor);
  const calendarKey = !context.loading && !context.error ? `${isoDate(range.from)}|${isoDate(range.to)}|${calendarNonce}` : null;
  useEffect(() => {
    if (!calendarKey) return undefined;
    let active = true;
    const [from, to] = calendarKey.split("|");
    coursePlanningApi.calendar({ from, to }).then(
      (data) => active && setCalendarRes({ key: calendarKey, error: "", data }),
      (e) => active && setCalendarRes({ key: calendarKey, error: e.message, data: null }));
    return () => { active = false; };
  }, [calendarKey]);

  // Refetched each time the tab is opened.
  const [upcomingOpenCount, setUpcomingOpenCount] = useState(0);
  const upcomingKey = tab === "classes" ? upcomingOpenCount : null;
  useEffect(() => {
    if (upcomingKey == null) return undefined;
    let active = true;
    const today = new Date();
    coursePlanningApi.calendar({ from: isoDate(addDays(today, -7)), to: isoDate(addDays(today, 42)) }).then(
      (data) => active && setUpcomingRes({ key: upcomingKey, error: "", data }),
      (e) => active && setUpcomingRes({ key: upcomingKey, error: e.message, data: null }));
    return () => { active = false; };
  }, [upcomingKey]);

  const syllabusLoading = Boolean(courseId) && syllabus.key !== courseId;
  const summary = { loading: Boolean(summaryKey) && summaryRes.key !== summaryKey, error: summaryRes.error, data: summaryRes.data };
  const calendar = { loading: Boolean(calendarKey) && calendarRes.key !== calendarKey, error: calendarRes.error, data: calendarRes.data };
  const upcoming = { loading: upcomingKey != null && upcomingRes.key !== upcomingKey, error: upcomingRes.error, data: upcomingRes.data };

  // ── Dirty state and saving ─────────────────────────────────────────────────────────────────

  const syllabusDirty = Boolean(courseId) && !sameJson(toPayload(draft), toPayload(syllabus.baseline));
  const availabilityDirty = !sameJson(fromAvailabilityDraft(availDraft), fromAvailabilityDraft(availBaseline));
  const dirty = syllabusDirty || availabilityDirty;

  useEffect(() => {
    if (!dirty) return undefined;
    const warn = (e) => { e.preventDefault(); e.returnValue = ""; };
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

  const saveAvailability = async (acknowledgeConflicts = false) => {
    try {
      const data = await coursePlanningApi.saveAvailability(fromAvailabilityDraft(availDraft), { acknowledgeConflicts });
      applyAvailability(data);
      toast.success(data.conflicts?.length ? "Availability saved. Some classes need rescheduling." : "Availability saved");
      return true;
    } catch (e) {
      if (e.code === "AVAILABILITY_CONFLICTS") {
        setConflictPrompt({ message: e.message, conflicts: e.details ?? [] });
        return false;
      }
      toast.error(e.message);
      return false;
    }
  };

  const saveSyllabus = async () => {
    const payload = toPayload(draft);
    if (payload.modules.length === 0) { toast.error("A syllabus needs at least one module."); return false; }
    const blank = payload.modules.find((m) => !m.moduleName || m.topics.some((t) => !t.topicName));
    if (blank) { toast.error("Every module and topic needs a name."); return false; }
    try {
      const data = await coursePlanningApi.saveSyllabus(courseId, payload);
      const d = toDraft(data);
      setSyllabus({ key: courseId, error: "", baseline: d });
      setDraft(d);
      toast.success("Syllabus saved");
      setSummaryNonce((n) => n + 1);
      return true;
    } catch (e) {
      toast.error(e.status === 403 ? "You can view this syllabus but not change it." : e.message);
      return false;
    }
  };

  const saveAll = async () => {
    if (saving || !dirty) return;
    setSaving(true);
    try {
      if (syllabusDirty) await saveSyllabus();
      if (availabilityDirty) await saveAvailability();
    } finally {
      setSaving(false);
    }
  };

  const confirmConflicts = async () => {
    setSaving(true);
    try {
      if (await saveAvailability(true)) setConflictPrompt(null);
    } finally {
      setSaving(false);
    }
  };

  const addException = async (exception, acknowledgeConflicts = false) => {
    try {
      applyAvailability(await coursePlanningApi.addException({ ...exception, acknowledgeConflicts }));
      toast.success("Exception added");
    } catch (e) {
      if (e.code === "AVAILABILITY_CONFLICTS" && !acknowledgeConflicts) {
        // Leave over scheduled classes is allowed, but only knowingly: the classes are kept and listed for rescheduling.
        if (window.confirm(`${e.message}\n\nAdd the exception anyway?`)) return addException(exception, true);
        return;
      }
      throw e;
    }
  };

  const removeException = async (id) => {
    try {
      applyAvailability(await coursePlanningApi.removeException(id));
      toast.success("Exception removed");
    } catch (e) {
      toast.error(e.message);
    }
  };

  const changeCourse = (id) => {
    if (syllabusDirty && !window.confirm("Discard your unsaved syllabus changes?")) return;
    setCourseId(id);
    const course = courses.find((c) => c.courseId === id);
    setBatchId(course?.batches.find((b) => b.status === "Active")?.batchId ?? course?.batches[0]?.batchId ?? null);
  };

  const summaryByModule = useMemo(
    () => new Map((summary.data?.modules ?? []).map((m) => [m.moduleId, m])),
    [summary.data],
  );

  const isAdmin = context.data?.actorKind === "OrganizationAdmin";
  const canSchedule = !permissionsLoading && can("live-classes", "add") && Boolean(courseId);
  const course = courses.find((c) => c.courseId === courseId) ?? null;
  // After any schedule change: reload the calendar, the class list and the plan summary.
  const refreshSchedule = () => {
    setCalendarNonce((n) => n + 1);
    setSummaryNonce((n) => n + 1);
    setUpcomingOpenCount((n) => n + 1);
  };
  const addClass = (module) => setScheduling({ batchId, moduleId: module?.moduleId ?? null, date: isoDate(addDays(new Date(), 1)), start: "10:00" });
  const scheduleAt = (date, start) => setScheduling({ batchId, date, start, end: plusMinutes(start, 60) });
  const changeView = (view, date) => { setCalendarView(view); if (date) setAnchor(date); };

  // ── Render ─────────────────────────────────────────────────────────────────────────────────

  const syllabusPanel = (
    <SyllabusPanel courses={courses} courseId={courseId} onCourse={changeCourse} batchId={batchId} onBatch={setBatchId}
      draft={draft} onDraft={setDraft} summaryByModule={summaryByModule} readOnly={!canEditSyllabus}
      loading={context.loading || syllabusLoading} error={context.error || syllabus.error} onAddClass={addClass} />
  );
  const calendarPanel = (
    <WeekCalendar view={calendarView} onView={changeView} anchor={anchor}
      onPrev={() => setAnchor((a) => shiftAnchor(calendarView, a, -1))} onNext={() => setAnchor((a) => shiftAnchor(calendarView, a, 1))}
      onToday={() => { const d = new Date(); d.setHours(0, 0, 0, 0); setAnchor(d); }} data={calendar.data} availability={availability.data}
      loading={calendar.loading} error={calendar.error} courseId={courseId} canSchedule={canSchedule} onSlotClick={scheduleAt}
      onMove={(cls, target) => setMoving({ cls, target })} onReschedule={(cls) => setMoving({ cls, target: null })} onCancel={setCancelling}
      onOpenClass={(cls) => setOpenClassId(cls.liveClassId)} />
  );
  const summaryPanel = (
    <PlanSummaryPanel summary={summary.data} loading={summary.loading} error={summary.error} batchSelected={Boolean(batchId)} unsaved={syllabusDirty} />
  );

  return (
    <div className="min-h-full bg-[#F5F8FA] px-4 py-4 text-[#0F172A] sm:px-5 lg:px-6">
      <nav aria-label="Breadcrumb" className="mb-1 flex items-center gap-1 text-[12px] text-[#64748B]">
        <Link to={ROUTES.MENTOR.DASHBOARD} className="hover:text-[#08788B]">Mentor</Link>
        <ChevronRight className="h-3 w-3" aria-hidden="true" />
        <span className="font-medium text-[#0F172A]">Course Planning &amp; Scheduling</span>
      </nav>
      <ActiveClassBanner refreshKey={calendarNonce} onOpen={setOpenClassId} />

      <header className="mb-3 flex flex-wrap items-end justify-between gap-3">
        <div className="min-w-0">
          <h1 className="text-[22px] font-bold leading-tight sm:text-[24px]">Course Planning &amp; Class Scheduling</h1>
          <p className="mt-0.5 text-[13px] text-[#64748B]">Manage course syllabus, plan classes and set mentor availability.</p>
        </div>
        <div className="flex items-center gap-2">
          <button type="button" onClick={() => setPlanOpen(true)} disabled={!summary.data}
            className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#08788B] bg-white px-3.5 text-[13px] font-semibold text-[#08788B] hover:bg-[#E6F4F6] disabled:opacity-50">
            <Eye className="h-4 w-4" aria-hidden="true" />View Course Plan
          </button>
          <button type="button" onClick={saveAll} disabled={!dirty || saving}
            className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#08788B] px-3.5 text-[13px] font-semibold text-white shadow-sm hover:bg-[#066575] disabled:opacity-50">
            {saving ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Save className="h-4 w-4" aria-hidden="true" />}
            Save Changes{dirty ? " •" : ""}
          </button>
        </div>
      </header>

      <div role="tablist" aria-label="Course planning sections" className="mb-4 flex gap-1 overflow-x-auto overflow-y-hidden border-b border-[#E2E8F0] [scrollbar-width:none] [&::-webkit-scrollbar]:hidden">
        {TABS.map((t) => (
          <button key={t.id} type="button" role="tab" aria-selected={tab === t.id} onClick={() => { if (t.id === "classes" && tab !== "classes") setUpcomingOpenCount((n) => n + 1); setTab(t.id); }}
            className={`-mb-px shrink-0 border-b-2 px-3 py-2 text-[13px] font-semibold transition ${tab === t.id ? "border-[#08788B] text-[#08788B]" : "border-transparent text-[#64748B] hover:text-[#0F172A]"}`}>
            {t.label}
            {t.id === "availability" && availabilityDirty && <span className="ml-1 text-amber-600" aria-label="unsaved changes">•</span>}
          </button>
        ))}
      </div>

      {context.error && !context.loading && (
        <p role="alert" className="mb-4 rounded-xl bg-rose-50 px-4 py-3 text-[13px] text-rose-700">{context.error}</p>
      )}

      {tab === "syllabus" && (
        <div className="grid items-start gap-4 lg:grid-cols-2 xl:grid-cols-[minmax(0,28fr)_minmax(0,46fr)_minmax(0,26fr)]">
          <div className="xl:sticky xl:top-4 xl:flex xl:max-h-[calc(100dvh-6rem)] xl:flex-col [&>section]:xl:min-h-0 [&>section]:xl:flex-1">{syllabusPanel}</div>
          <div className="min-w-0">{calendarPanel}</div>
          <div className="space-y-4 lg:col-span-2 xl:col-span-1">
            <div className="grid gap-4 lg:grid-cols-2 xl:grid-cols-1">
              <AvailabilityPanel compact draft={availBaseline} availability={availability.data} loading={availability.loading} error={availability.error}
                onEdit={() => setTab("availability")} />
              {summaryPanel}
            </div>
          </div>
        </div>
      )}

      {tab === "hours" && <TeachingHoursPanel refreshKey={calendarNonce} onOpenClass={setOpenClassId} />}

      {tab === "schedule" && (
        <div className="grid items-start gap-4 xl:grid-cols-[minmax(0,1fr)_minmax(0,22rem)]">
          {calendarPanel}
          {summaryPanel}
        </div>
      )}

      {tab === "availability" && (
        <AvailabilityPanel draft={availDraft} onDraft={setAvailDraft} availability={availability.data} loading={availability.loading} error={availability.error}
          canEdit={canEditAvailability} saving={saving} onSave={() => { setSaving(true); saveAvailability().finally(() => setSaving(false)); }}
          onAddException={addException} onRemoveException={removeException} />
      )}

      {tab === "classes" && <ScheduledClassesList data={upcoming.data} loading={upcoming.loading} error={upcoming.error} courseId={courseId} />}

      <Modal open={Boolean(conflictPrompt)} onClose={() => !saving && setConflictPrompt(null)} compact size="md" title="Classes outside the new availability"
        description="These classes stay scheduled; nothing is cancelled. Save anyway and reschedule them, or adjust your availability."
        footer={<div className="flex justify-end gap-2">
          <button type="button" onClick={() => setConflictPrompt(null)} disabled={saving} className="h-9 rounded-lg border border-slate-300 px-4 text-[13px] font-semibold">Keep editing</button>
          <button type="button" onClick={confirmConflicts} disabled={saving} className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#08788B] px-4 text-[13px] font-semibold text-white">
            {saving && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />}Save anyway
          </button>
        </div>}>
        <p className="mb-2 flex items-start gap-2 text-[13px] text-amber-800"><AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true" />{conflictPrompt?.message}</p>
        <ul className="max-h-60 divide-y divide-[#E2E8F0] overflow-y-auto rounded-xl border border-[#E2E8F0] text-[13px]">
          {(conflictPrompt?.conflicts ?? []).map((c) => (
            <li key={c.liveClassId} className="px-3 py-2">
              <p className="font-semibold">{c.classTitle}</p>
              <p className="text-[12px] text-[#64748B]">{c.date} · {formatTime(c.start)}–{formatTime(c.end)} · {c.batchName}</p>
            </li>
          ))}
        </ul>
      </Modal>

      <ScheduleClassDialog open={Boolean(scheduling)} onClose={() => setScheduling(null)} course={course} initial={scheduling}
        isAdmin={isAdmin} onScheduled={refreshSchedule} />
      <RescheduleDialog cls={moving?.cls} target={moving?.target} isAdmin={isAdmin} onClose={() => setMoving(null)} onDone={refreshSchedule} />
      <CancelClassDialog cls={cancelling} onClose={() => setCancelling(null)} onDone={refreshSchedule} />
      <ClassroomDialog canCorrect liveClassId={openClassId} onClose={() => setOpenClassId(null)} onChanged={refreshSchedule} />

      <Modal open={planOpen} onClose={() => setPlanOpen(false)} compact size="lg"
        title={summary.data ? `Course plan · ${summary.data.courseName}` : "Course plan"}
        description={summary.data?.batchName ? `Batch ${summary.data.batchName}${summary.data.syllabusVersionNumber ? ` · syllabus v${summary.data.syllabusVersionNumber}` : ""}` : "All batches"}>
        <ol className="space-y-3">
          {(summary.data?.modules ?? []).map((m) => (
            <li key={m.moduleId} className="rounded-xl border border-[#E2E8F0] p-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <p className="text-[14px] font-semibold">{m.sequence}. {m.moduleName}</p>
                <span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${MODULE_STATUS[m.status]?.cls}`}>{MODULE_STATUS[m.status]?.label}</span>
              </div>
              <p className="mt-0.5 text-[12px] text-[#64748B]">
                {m.completedClasses}/{m.plannedClasses ?? "–"} classes held · {m.scheduledClasses} scheduled · estimate {m.estimatedMinutes ? formatHours(m.estimatedMinutes) : "—"}
              </p>
              {m.topics.length > 0 && (
                <ul className="mt-1.5 grid gap-x-4 gap-y-0.5 text-[12px] sm:grid-cols-2">
                  {m.topics.map((t) => <li key={t.topicId} className={t.covered ? "text-emerald-700" : "text-slate-600"}>{t.covered ? "✓" : "○"} {t.topicName}{t.isMandatory ? "" : " (optional)"}</li>)}
                </ul>
              )}
            </li>
          ))}
          {summary.data && summary.data.modules.length === 0 && <li className="text-[13px] text-[#64748B]">No modules yet.</li>}
        </ol>
      </Modal>
    </div>
  );
}

