import { useMemo, useState } from "react";
import { DndContext, PointerSensor, useDraggable, useDroppable, useSensor, useSensors } from "@dnd-kit/core";
import { CalendarClock, CalendarDays, ChevronLeft, ChevronRight, History, MapPin, Video, X, XCircle, PlayCircle } from "lucide-react";
import { WEEK_DAYS, calendarRange, formatTime, fromMinutes, isoDate, moduleColor, plusMinutes, toMinutes } from "../utils/planning";
import { availableIntervals } from "../utils/availability";
import { Card, CardHeader } from "./PlanningUi";
import { ScheduleHistory } from "./ScheduleDialogs";

const HOUR_PX = 40;
const SNAP = 15;
const VIEWS = [["day", "Day"], ["week", "Week"], ["month", "Month"]];
const dayInfo = (date) => WEEK_DAYS.find((d) => d.day === date.getDay());

/**
 * The mentor's classes on top of their availability: free time is white, unavailable time hatched, breaks
 * amber, institute holidays rose. Classes are coloured by module. Click an empty time to schedule a class there;
 * drag a scheduled class to move it (the move is confirmed, with a reason, before anything changes).
 */
export default function WeekCalendar({
  view, onView, anchor, onPrev, onNext, onToday, data, availability, loading, error, courseId,
  canSchedule, onSlotClick, onMove, onReschedule, onCancel, onOpenClass,
}) {
  const [selected, setSelected] = useState(null);
  const { days } = calendarRange(view, anchor);
  const classes = useMemo(() => data?.classes ?? [], [data]);
  const holidays = data?.holidays ?? [];

  const first = days[0];
  const last = days[days.length - 1];
  const rangeLabel = view === "month"
    ? anchor.toLocaleDateString(undefined, { month: "long", year: "numeric" })
    : view === "day"
      ? first.toLocaleDateString(undefined, { weekday: "long", day: "numeric", month: "long", year: "numeric" })
      : `${first.toLocaleDateString(undefined, { day: "numeric", month: "short" })} – ${last.toLocaleDateString(undefined, { day: "numeric", month: "short", year: "numeric" })}`;

  // Look the selected class up in the current data, so it stays in step after a move or cancellation.
  const selectedCls = selected ? classes.find((c) => c.liveClassId === selected) ?? null : null;

  return (
    <Card className="flex min-h-0 flex-col">
      <CardHeader Icon={CalendarDays} title="Class Schedule" subtitle={rangeLabel}
        action={(
          <div className="flex flex-wrap items-center justify-end gap-1">
            <div role="group" aria-label="Calendar view" className="flex rounded-lg bg-slate-100 p-0.5">
              {VIEWS.map(([id, text]) => (
                <button key={id} type="button" aria-pressed={view === id} onClick={() => onView(id)}
                  className={`h-7 rounded-md px-2 text-[12px] font-semibold ${view === id ? "bg-white text-[#08788B] shadow-sm" : "text-slate-600 hover:text-slate-900"}`}>{text}</button>
              ))}
            </div>
            <button type="button" onClick={onToday} className="h-8 rounded-lg border border-[#E2E8F0] px-2.5 text-[12px] font-semibold text-slate-700 hover:bg-slate-50">Today</button>
            <button type="button" aria-label="Previous" onClick={onPrev} className="grid h-8 w-8 place-items-center rounded-lg border border-[#E2E8F0] text-slate-600 hover:bg-slate-50"><ChevronLeft className="h-4 w-4" /></button>
            <button type="button" aria-label="Next" onClick={onNext} className="grid h-8 w-8 place-items-center rounded-lg border border-[#E2E8F0] text-slate-600 hover:bg-slate-50"><ChevronRight className="h-4 w-4" /></button>
          </div>
        )} />

      <div className="flex flex-wrap items-center gap-x-3 gap-y-1 px-4 pb-2 text-[11px] text-[#64748B]">
        <Legend swatch="bg-white border border-[#E2E8F0]" label="Free time" />
        <Legend swatch="planning-hatch border border-[#E2E8F0]" label="Unavailable" />
        <Legend swatch="bg-amber-100" label="Break" />
        <Legend swatch="bg-rose-100" label="Holiday" />
        {!availability?.hasWeeklyPattern && <span className="text-amber-700">Set your free time to see availability here.</span>}
        {canSchedule && view !== "month" && <span className="ml-auto hidden text-slate-400 2xl:inline">Click a time to schedule · drag a class to move it</span>}
      </div>

      {error ? (
        <p role="alert" className="mx-4 mb-4 rounded-lg bg-rose-50 px-3 py-2 text-[13px] text-rose-700">{error}</p>
      ) : view === "month" ? (
        <MonthGrid days={days} anchor={anchor} classes={classes} holidays={holidays} courseId={courseId} loading={loading}
          onPickDay={(date) => onView("day", date)} onSelect={(c) => setSelected(c.liveClassId)} />
      ) : (
        <TimeGrid days={days} classes={classes} holidays={holidays} availability={availability} courseId={courseId} loading={loading}
          canSchedule={canSchedule} onSlotClick={onSlotClick} onMove={onMove} onSelect={(c) => setSelected(c.liveClassId)} />
      )}

      {selectedCls && (
        <ClassDetails cls={selectedCls} onClose={() => setSelected(null)}
          onReschedule={() => onReschedule(selectedCls)} onCancel={() => onCancel(selectedCls)}
          onOpenClass={onOpenClass ? () => onOpenClass(selectedCls) : undefined} />
      )}
    </Card>
  );
}

function Legend({ swatch, label }) {
  return <span className="inline-flex items-center gap-1"><span className={`h-2.5 w-3.5 rounded-sm ${swatch}`} aria-hidden="true" />{label}</span>;
}

// ── Day / week ───────────────────────────────────────────────────────────────────────────────

function TimeGrid({ days, classes, holidays, availability, courseId, loading, canSchedule, onSlotClick, onMove, onSelect }) {
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 6 } }));
  const todayIso = isoDate(new Date());

  // Visible hours: 8:00–20:00, stretched to fit any availability or class outside that range.
  const [startHour, endHour] = useMemo(() => {
    let lo = 8 * 60, hi = 20 * 60;
    for (const d of availability?.days ?? []) for (const s of d.slots) { lo = Math.min(lo, toMinutes(s.start)); hi = Math.max(hi, toMinutes(s.end)); }
    for (const c of classes) { lo = Math.min(lo, toMinutes(c.start)); hi = Math.max(hi, toMinutes(c.end)); }
    return [Math.floor(lo / 60), Math.min(24, Math.ceil(hi / 60))];
  }, [availability, classes]);
  const hours = Array.from({ length: endHour - startHour }, (_, i) => startHour + i);
  const top = (hhmm) => ((toMinutes(hhmm) - startHour * 60) / 60) * HOUR_PX;
  const hasPattern = Boolean(availability?.hasWeeklyPattern);
  const single = days.length === 1;
  const cols = single ? "grid-cols-[2.5rem_minmax(0,1fr)]" : "grid-cols-[2.5rem_repeat(7,minmax(0,1fr))]";

  const dragEnd = ({ active, over, delta }) => {
    const cls = active?.data?.current?.cls;
    if (!cls || !over) return;
    const minutes = Math.round(((delta.y / HOUR_PX) * 60) / SNAP) * SNAP;
    const date = String(over.id);
    if (date === cls.date && minutes === 0) return;
    const duration = toMinutes(cls.end) - toMinutes(cls.start);
    const start = plusMinutes(cls.start, minutes);
    onMove(cls, { date, start, end: plusMinutes(start, duration) });
  };

  return (
    <div className="relative min-h-0 flex-1 overflow-auto px-4 pb-4">
      <DndContext sensors={sensors} onDragEnd={dragEnd}>
        <div className={single ? "" : "min-w-[460px]"}>
          <div className={`sticky top-0 z-10 grid ${cols} bg-white`}>
            <span />
            {days.map((date) => {
              const iso = isoDate(date);
              const isToday = iso === todayIso;
              return (
                <div key={iso} className={`border-b border-[#E2E8F0] py-1.5 text-center ${isToday ? "text-[#08788B]" : "text-[#0F172A]"}`}>
                  <p className="text-[11px] font-semibold uppercase text-[#64748B]">{single ? dayInfo(date).label : dayInfo(date).short}</p>
                  <p className={`mx-auto grid h-6 w-6 place-items-center rounded-full text-[13px] font-bold ${isToday ? "bg-[#08788B] text-white" : ""}`}>{date.getDate()}</p>
                </div>
              );
            })}
          </div>

          <div className={`relative grid ${cols}`}>
            <div>
              {hours.map((h) => (
                <div key={h} style={{ height: HOUR_PX }} className="-translate-y-1.5 pr-1.5 text-right text-[10px] text-slate-400">{formatTime(`${h}:00`).replace(":00", "")}</div>
              ))}
            </div>
            {days.map((date) => (
              <DayColumn key={isoDate(date)} date={date} hours={hours} startHour={startHour} top={top} hasPattern={hasPattern}
                availability={availability} holidays={holidays} courseId={courseId} canSchedule={canSchedule}
                classes={classes.filter((c) => c.date === isoDate(date))} onSlotClick={onSlotClick} onSelect={onSelect} />
            ))}
          </div>
        </div>
      </DndContext>
      {loading && <div className="pointer-events-none absolute inset-0 grid place-items-center bg-white/50 text-[12px] text-slate-500">Loading…</div>}
    </div>
  );
}

function DayColumn({ date, hours, startHour, top, hasPattern, availability, holidays, courseId, canSchedule, classes, onSlotClick, onSelect }) {
  const iso = isoDate(date);
  const { setNodeRef, isOver } = useDroppable({ id: iso });
  const holiday = holidays.find((h) => h.startDate <= iso && iso <= h.endDate);
  const free = hasPattern ? availableIntervals(date, availability) : [];
  const breaks = (availability?.days?.find((x) => x.dayOfWeek === date.getDay())?.slots ?? []).filter((s) => s.kind === "Break");
  const info = dayInfo(date);

  const pick = (e) => {
    const rect = e.currentTarget.getBoundingClientRect();
    const minutes = startHour * 60 + Math.floor((((e.clientY - rect.top) / HOUR_PX) * 60) / 30) * 30;
    onSlotClick(iso, fromMinutes(Math.min(minutes, 23 * 60)));
  };

  return (
    <div ref={setNodeRef} className={`relative border-l border-[#E2E8F0] ${hasPattern ? "planning-hatch" : ""} ${isOver ? "ring-2 ring-inset ring-[#08788B]/40" : ""}`}
      style={{ height: hours.length * HOUR_PX }}>
      {/* Background layer: clicking an empty time schedules a class there (keyboard users get the button below). */}
      {canSchedule && <div role="presentation" onClick={pick} className="absolute inset-0 z-0 cursor-copy" />}
      {hours.map((h) => <div key={h} style={{ top: (h - startHour) * HOUR_PX }} className="pointer-events-none absolute inset-x-0 border-t border-slate-100" />)}
      {free.map(([s, e]) => (
        <div key={`${s}-${e}`} style={{ top: top(s), height: top(e) - top(s) }} className="pointer-events-none absolute inset-x-0 bg-white" />
      ))}
      {breaks.map((b) => (
        <div key={`b-${b.start}`} style={{ top: top(b.start), height: top(b.end) - top(b.start) }} className="pointer-events-none absolute inset-x-0 bg-amber-100/80" />
      ))}
      {holiday && (
        <div className="pointer-events-none absolute inset-0 bg-rose-50/90">
          <p className="m-1 rounded bg-rose-100 px-1 py-0.5 text-[10px] font-semibold text-rose-700">{holiday.title}</p>
        </div>
      )}
      {canSchedule && (
        <button type="button" onClick={() => onSlotClick(iso, free[0]?.[0] ?? "10:00")}
          className="sr-only focus:not-sr-only focus:absolute focus:inset-x-0.5 focus:top-0.5 focus:z-30 focus:rounded focus:bg-[#08788B] focus:px-1 focus:text-[10px] focus:font-semibold focus:text-white">
          Schedule a class on {info.label} {iso}
        </button>
      )}
      {classes.map((c) => <ClassBlock key={c.liveClassId} cls={c} top={top} dimmed={Boolean(courseId && c.courseId !== courseId)} onSelect={onSelect} />)}
    </div>
  );
}

function ClassBlock({ cls, top, dimmed, onSelect }) {
  const { attributes, listeners, setNodeRef, transform, isDragging } = useDraggable({ id: `class-${cls.liveClassId}`, data: { cls }, disabled: !cls.canChange });
  const color = moduleColor(cls.moduleNumber);
  const cancelled = cls.status === "Cancelled";
  const height = Math.max(18, top(cls.end) - top(cls.start));
  return (
    <button ref={setNodeRef} type="button" {...listeners} {...attributes} onClick={() => onSelect(cls)}
      aria-label={`${cls.classTitle}, ${formatTime(cls.start)} to ${formatTime(cls.end)}${cls.canChange ? ". Drag to move" : ""}`}
      title={`${cls.classTitle} · ${formatTime(cls.start)}–${formatTime(cls.end)} · ${cls.batchName}`}
      style={{
        top: top(cls.start), height, background: color.bg, borderColor: color.border, color: color.text,
        transform: transform ? `translate3d(${transform.x}px, ${transform.y}px, 0)` : undefined,
      }}
      className={`absolute inset-x-0.5 overflow-hidden rounded-md border-l-[3px] px-1 py-0.5 text-left text-[10px] leading-tight shadow-sm
        ${isDragging ? "z-20 opacity-90 shadow-lg ring-2 ring-[#08788B]" : "z-[1]"} ${cls.canChange ? "cursor-grab active:cursor-grabbing" : "cursor-pointer"}
        ${dimmed ? "opacity-45" : ""} ${cancelled ? "line-through opacity-50" : ""}`}>
      <span className="block truncate font-semibold">{cls.classTitle}</span>
      {height > 28 && <span className="block truncate">{formatTime(cls.start)}{cls.deliveryMode !== "Online" && cls.classroom ? ` · ${cls.classroom}` : ""}</span>}
    </button>
  );
}

// ── Month ────────────────────────────────────────────────────────────────────────────────────

function MonthGrid({ days, anchor, classes, holidays, courseId, loading, onPickDay, onSelect }) {
  const todayIso = isoDate(new Date());
  const month = anchor.getMonth();
  return (
    <div className="relative px-4 pb-4">
      <div className="grid grid-cols-7 border-b border-[#E2E8F0] text-center text-[11px] font-semibold uppercase text-[#64748B]">
        {WEEK_DAYS.map((d) => <span key={d.day} className="py-1.5">{d.short}</span>)}
      </div>
      <div className="grid grid-cols-7 border-l border-[#E2E8F0]">
        {days.map((date) => {
          const iso = isoDate(date);
          const dayClasses = classes.filter((c) => c.date === iso);
          const holiday = holidays.find((h) => h.startDate <= iso && iso <= h.endDate);
          const outside = date.getMonth() !== month;
          return (
            <div key={iso} className={`min-h-[5.5rem] min-w-0 border-b border-r border-[#E2E8F0] p-1 ${holiday ? "bg-rose-50" : outside ? "bg-slate-50/70" : ""}`}>
              <button type="button" onClick={() => onPickDay(date)} aria-label={`Open ${iso}`}
                className={`grid h-6 w-6 place-items-center rounded-full text-[12px] font-semibold ${iso === todayIso ? "bg-[#08788B] text-white hover:bg-[#066575]" : outside ? "text-slate-400 hover:bg-slate-100" : "text-[#0F172A] hover:bg-slate-100"}`}>
                {date.getDate()}
              </button>
              {holiday && <p className="truncate text-[10px] font-semibold text-rose-700">{holiday.title}</p>}
              <div className="mt-0.5 space-y-0.5">
                {dayClasses.slice(0, 3).map((c) => {
                  const color = moduleColor(c.moduleNumber);
                  return (
                    <button key={c.liveClassId} type="button" onClick={() => onSelect(c)} title={`${c.classTitle} · ${formatTime(c.start)}`}
                      style={{ background: color.bg, color: color.text }}
                      className={`block w-full truncate rounded px-1 text-left text-[10px] font-medium ${courseId && c.courseId !== courseId ? "opacity-50" : ""} ${c.status === "Cancelled" ? "line-through opacity-50" : ""}`}>
                      {formatTime(c.start).replace(":00", "")} {c.classTitle}
                    </button>
                  );
                })}
                {dayClasses.length > 3 && (
                  <button type="button" onClick={() => onPickDay(date)} className="text-[10px] font-semibold text-[#08788B]">+{dayClasses.length - 3} more</button>
                )}
              </div>
            </div>
          );
        })}
      </div>
      {loading && <div className="pointer-events-none absolute inset-0 grid place-items-center bg-white/50 text-[12px] text-slate-500">Loading…</div>}
    </div>
  );
}

// ── Details ──────────────────────────────────────────────────────────────────────────────────

function ClassDetails({ cls, onClose, onReschedule, onCancel, onOpenClass }) {
  const [showHistory, setShowHistory] = useState(false);
  const color = moduleColor(cls.moduleNumber);
  return (
    <div className="mx-4 mb-4 rounded-xl border border-[#E2E8F0] p-3" style={{ borderLeft: `4px solid ${color.border}` }}>
      <div className="flex items-start gap-2">
        <div className="min-w-0 flex-1">
          <p className="truncate text-[14px] font-bold text-[#0F172A]">{cls.classTitle}</p>
          <p className="text-[12px] text-[#64748B]">{cls.courseName} · {cls.batchName}{cls.seriesId ? " · weekly series" : ""}</p>
        </div>
        <button type="button" aria-label="Close class details" onClick={onClose} className="grid h-7 w-7 place-items-center rounded-lg text-slate-400 hover:bg-slate-100"><X className="h-4 w-4" /></button>
      </div>
      <dl className="mt-2 grid grid-cols-[auto_minmax(0,1fr)] gap-x-3 gap-y-1 text-[12px]">
        <dt className="text-[#64748B]">When</dt><dd className="text-[#0F172A]">{cls.date} · {formatTime(cls.start)}–{formatTime(cls.end)}</dd>
        <dt className="text-[#64748B]">Module</dt><dd className="truncate text-[#0F172A]">{cls.moduleNumber ? `${cls.moduleNumber}. ` : ""}{cls.moduleName ?? "—"}</dd>
        {cls.topicName && <><dt className="text-[#64748B]">Topic</dt><dd className="truncate text-[#0F172A]">{cls.topicName}</dd></>}
        <dt className="text-[#64748B]">Status</dt><dd className="text-[#0F172A]">{cls.status === "Live" ? "In progress" : cls.status}{cls.reportStatus ? ` · ${cls.reportStatus.replace(/([a-z])([A-Z])/g, "$1 $2")}` : ""}{cls.classType === "Revision" ? " · Revision" : ""}</dd>
        <dt className="text-[#64748B]">Mode</dt>
        <dd className="flex flex-wrap items-center gap-x-2 text-[#0F172A]">
          {cls.deliveryMode !== "Offline" && cls.meetingPlatform && <span className="inline-flex items-center gap-1"><Video className="h-3 w-3" aria-hidden="true" />{cls.meetingPlatform}</span>}
          {cls.deliveryMode !== "Online" && <span className="inline-flex items-center gap-1"><MapPin className="h-3 w-3" aria-hidden="true" />{cls.classroom || "In person"}</span>}
        </dd>
      </dl>
      <div className="mt-3 flex flex-wrap gap-1.5">
        {onOpenClass && cls.status !== "Cancelled" && (
          <button type="button" onClick={onOpenClass} className="inline-flex h-8 items-center gap-1 rounded-lg bg-[#08788B] px-2.5 text-[12px] font-semibold text-white hover:bg-[#066575]">
            <PlayCircle className="h-3.5 w-3.5" aria-hidden="true" />{cls.status === "Scheduled" ? "Start class" : cls.status === "Live" ? "Class in progress" : "Class record"}
          </button>
        )}
        {cls.canChange && <>
          <button type="button" onClick={onReschedule} className="inline-flex h-8 items-center gap-1 rounded-lg bg-[#E6F4F6] px-2.5 text-[12px] font-semibold text-[#065F6E] hover:bg-[#d4ecef]">
            <CalendarClock className="h-3.5 w-3.5" aria-hidden="true" />Reschedule
          </button>
          <button type="button" onClick={onCancel} className="inline-flex h-8 items-center gap-1 rounded-lg px-2.5 text-[12px] font-semibold text-rose-700 hover:bg-rose-50">
            <XCircle className="h-3.5 w-3.5" aria-hidden="true" />Cancel class
          </button>
        </>}
        <button type="button" onClick={() => setShowHistory((v) => !v)} aria-expanded={showHistory}
          className="inline-flex h-8 items-center gap-1 rounded-lg px-2.5 text-[12px] font-semibold text-slate-600 hover:bg-slate-100">
          <History className="h-3.5 w-3.5" aria-hidden="true" />{showHistory ? "Hide history" : "Schedule history"}
        </button>
      </div>
      {showHistory && <div className="mt-2 border-t border-[#E2E8F0] pt-2"><ScheduleHistory liveClassId={cls.liveClassId} /></div>}
    </div>
  );
}
