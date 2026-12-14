import { BarChart3, Info } from "lucide-react";
import { formatHours } from "../utils/planning";
import { Card, CardHeader, ProgressRing } from "./PlanningUi";

/**
 * Plan summary for the selected course (and batch). Scheduling progress and course completion are shown apart:
 * scheduling counts sessions with a schedule or a held class; completion counts modules completed by class reports.
 */
export default function PlanSummaryPanel({ summary, loading, error, batchSelected, unsaved }) {
  return (
    <Card>
      <CardHeader Icon={BarChart3} title="Plan Summary" subtitle={summary ? [summary.courseName, summary.batchName].filter(Boolean).join(" · ") : undefined} />
      <div className="px-4 pb-4">
        {loading ? (
          <div className="space-y-2">{[0, 1, 2].map((i) => <div key={i} className="h-8 animate-pulse rounded-lg bg-slate-100" />)}</div>
        ) : error ? (
          <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[13px] text-rose-700">{error}</p>
        ) : !summary ? (
          <p className="text-[13px] text-[#64748B]">Choose a course to see its plan.</p>
        ) : (
          <>
            <div className="grid grid-cols-2 gap-2">
              <Ring label="Course completion" value={summary.completionPercentage} color="#08788B"
                hint={batchSelected ? `${summary.completedModules} of ${summary.totalModules} modules` : "Choose a batch"} />
              <Ring label="Classes scheduled" value={summary.schedulingPercentage} color="#6366F1"
                hint={summary.totalPlannedClasses ? `of ${summary.totalPlannedClasses} planned` : "Set planned classes"} />
            </div>
            <dl className="mt-3 divide-y divide-[#E2E8F0] text-[13px]">
              <Row label="Total modules" value={summary.totalModules} />
              <Row label="Planned classes" value={summary.totalPlannedClasses}
                note={summary.modulesWithoutPlan ? `${summary.modulesWithoutPlan} module${summary.modulesWithoutPlan === 1 ? "" : "s"} without a plan` : undefined} />
              <Row label="Scheduled classes" value={summary.scheduledClasses} />
              <Row label="Completed classes" value={summary.completedClasses} />
              <Row label="Remaining unscheduled" value={summary.remainingUnscheduledClasses} strong />
              <Row label="Estimated teaching" value={formatHours(summary.estimatedMinutes)} />
              <Row label="Held (scheduled length)" value={formatHours(summary.deliveredMinutes)} />
              <Row label="Verified teaching hours" value={summary.verifiedMinutes == null ? "—" : formatHours(summary.verifiedMinutes)}
                note="From Start / End Class; flagged sessions count after review" />
            </dl>
            {unsaved && (
              <p className="mt-2 flex items-start gap-1.5 rounded-lg bg-amber-50 px-2.5 py-1.5 text-[12px] text-amber-800">
                <Info className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden="true" />Figures reflect the saved syllabus. Save your changes to update them.
              </p>
            )}
          </>
        )}
      </div>
    </Card>
  );
}

function Ring({ label, value, color, hint }) {
  return (
    <div className="flex items-center gap-2.5 rounded-lg border border-[#E2E8F0] p-2.5">
      <div className="relative grid place-items-center">
        <ProgressRing value={value} size={52} stroke={6} color={color} />
        <span className="absolute text-[12px] font-bold tabular-nums text-[#0F172A]">{value == null ? "—" : `${Math.round(value)}%`}</span>
      </div>
      <div className="min-w-0">
        <p className="text-[12px] font-semibold leading-tight text-[#0F172A]">{label}</p>
        <p className="mt-0.5 text-[11px] leading-tight text-[#64748B]">{hint}</p>
      </div>
    </div>
  );
}

function Row({ label, value, note, strong }) {
  return (
    <div className="flex items-baseline justify-between gap-3 py-1.5">
      <dt className="min-w-0 text-[#64748B]">{label}{note && <span className="block text-[11px] text-slate-400">{note}</span>}</dt>
      <dd className={`shrink-0 tabular-nums ${strong ? "font-bold text-[#08788B]" : "font-semibold text-[#0F172A]"}`}>{value}</dd>
    </div>
  );
}
