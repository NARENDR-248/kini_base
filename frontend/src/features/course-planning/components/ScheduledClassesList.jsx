import { CalendarClock } from "lucide-react";
import { formatTime, moduleColor } from "../utils/planning";
import { Card, CardHeader, EmptyState } from "./PlanningUi";

const STATUS_CLS = {
  Scheduled: "bg-sky-50 text-sky-700",
  Live: "bg-amber-50 text-amber-700",
  Completed: "bg-emerald-50 text-emerald-700",
  Cancelled: "bg-slate-100 text-slate-500",
};

/** Upcoming and recent classes for the mentor, grouped by date (from the planning calendar endpoint). */
export default function ScheduledClassesList({ data, loading, error, courseId }) {
  const classes = (data?.classes ?? []).filter((c) => !courseId || c.courseId === courseId);
  const byDate = classes.reduce((acc, c) => { (acc[c.date] ||= []).push(c); return acc; }, {});
  const dates = Object.keys(byDate).sort();

  return (
    <Card>
      <CardHeader Icon={CalendarClock} title="Scheduled Classes" subtitle={data ? `${data.from} to ${data.to}` : undefined} />
      <div className="px-4 pb-4">
        {loading ? (
          <div className="space-y-2">{[0, 1, 2, 3].map((i) => <div key={i} className="h-12 animate-pulse rounded-lg bg-slate-100" />)}</div>
        ) : error ? (
          <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[13px] text-rose-700">{error}</p>
        ) : dates.length === 0 ? (
          <EmptyState title="No classes in this period" text="Classes you schedule for this course appear here." />
        ) : (
          <div className="space-y-4">
            {dates.map((date) => (
              <section key={date}>
                <h3 className="mb-1.5 text-[12px] font-semibold uppercase tracking-wide text-[#64748B]">
                  {new Date(`${date}T00:00:00`).toLocaleDateString(undefined, { weekday: "long", day: "numeric", month: "short" })}
                </h3>
                <ul className="divide-y divide-[#E2E8F0] rounded-xl border border-[#E2E8F0]">
                  {byDate[date].map((c) => {
                    const color = moduleColor(c.moduleNumber);
                    return (
                      <li key={c.liveClassId} className="flex items-center gap-3 px-3 py-2">
                        <span className="h-9 w-1 shrink-0 rounded-full" style={{ background: color.border }} aria-hidden="true" />
                        <div className="w-24 shrink-0 text-[12px] tabular-nums text-[#0F172A]">{formatTime(c.start)}<span className="block text-[#64748B]">{formatTime(c.end)}</span></div>
                        <div className="min-w-0 flex-1">
                          <p className="truncate text-[13px] font-semibold text-[#0F172A]" title={c.classTitle}>{c.classTitle}</p>
                          <p className="truncate text-[12px] text-[#64748B]">{c.batchName} · {c.moduleNumber ? `M${c.moduleNumber} ` : ""}{c.moduleName ?? ""}{c.topicName ? ` · ${c.topicName}` : ""}</p>
                        </div>
                        <span className={`shrink-0 rounded-full px-2 py-0.5 text-[11px] font-semibold ${STATUS_CLS[c.status] ?? "bg-slate-100 text-slate-600"}`}>
                          {c.status === "Live" ? "In progress" : c.status}
                        </span>
                      </li>
                    );
                  })}
                </ul>
              </section>
            ))}
          </div>
        )}
      </div>
    </Card>
  );
}
