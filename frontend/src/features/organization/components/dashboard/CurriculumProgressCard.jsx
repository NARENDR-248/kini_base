import { useEffect, useState } from "react";
import PropTypes from "prop-types";
import { AlertTriangle, ListChecks } from "lucide-react";
import { moduleProgressApi, formatPercent } from "@features/module-progress/services/moduleProgressApi";
import { EmptyState, Panel, ProgressBar } from "./DashboardPanel";

const pct = (value) => (value == null ? "—" : formatPercent(value));

/**
 * Curriculum progress across the organization's batches, from GET /api/v1/progress/organization.
 * The server averages only batches that have approved syllabus modules; a "—" means no batch
 * has any yet, not 0%.
 */
export function CurriculumProgressCard({ onOpenBatch, onViewAll, limit = 6 }) {
  const [state, setState] = useState({ status: "loading", data: null, error: null });

  useEffect(() => {
    let alive = true;
    moduleProgressApi.organization().then(
      (data) => alive && setState({ status: "ready", data, error: null }),
      (error) => alive && setState({ status: "error", data: null, error }));
    return () => { alive = false; };
  }, []);

  // Users without batch access (403) don't see the card at all.
  if (state.status === "error" && state.error?.status === 403) return null;
  const data = state.data;
  const batches = (data?.courses ?? [])
    .flatMap((course) => (course.batches ?? []).map((batch) => ({ ...batch, courseName: batch.courseName || course.courseName })))
    .filter((batch) => batch.batchStatus !== "Completed" && batch.batchStatus !== "Cancelled")
    .sort((a, b) => Number(a.curriculumProgressPercentage ?? 0) - Number(b.curriculumProgressPercentage ?? 0))
    .slice(0, limit);

  const stats = [
    ["Curriculum", pct(data?.averageCurriculumProgress)],
    ["Students", pct(data?.averageStudentProgress)],
    ["Mentors", pct(data?.averageMentorProgress)],
    ["Active batches", data?.activeBatches ?? "—"],
  ];

  return (
    <Panel icon={ListChecks} tone="green" title="Curriculum Progress" subtitle="Modules delivered per active batch" action={onViewAll ? { label: "View batches", onClick: onViewAll } : undefined}>
      {state.status === "loading" && <div className="h-24 animate-pulse rounded-xl bg-slate-100 dark:bg-slate-800" role="status" aria-label="Loading curriculum progress" />}
      {state.status === "error" && (
        <p role="alert" className="flex items-center gap-2 text-sm text-rose-700"><AlertTriangle className="h-4 w-4 shrink-0" />{state.error?.message || "Curriculum progress is unavailable."}</p>
      )}
      {state.status === "ready" && (
        <>
          <dl className="mb-3 grid grid-cols-2 gap-2 sm:grid-cols-4">
            {stats.map(([label, value]) => (
              <div key={label} className="rounded-lg bg-slate-50 px-3 py-2 dark:bg-slate-800/60">
                <dt className="text-[11px] font-semibold text-slate-500 dark:text-slate-400">{label}</dt>
                <dd className="text-base font-extrabold tabular-nums text-slate-900 dark:text-white">{value}</dd>
              </div>
            ))}
          </dl>
          {batches.length ? (
            <ul className="space-y-2" aria-label="Active batches by curriculum progress">
              {batches.map((batch) => (
                <li key={batch.batchId}>
                  <button type="button" onClick={() => onOpenBatch?.(batch.batchId)} className="grid w-full grid-cols-[minmax(0,1fr)_auto] items-center gap-x-3 gap-y-1 rounded-lg px-2 py-1.5 text-left hover:bg-slate-50 dark:hover:bg-slate-800/60">
                    <span className="min-w-0 truncate text-sm font-semibold text-slate-800 dark:text-slate-100">{batch.batchName}<span className="ml-1 font-normal text-slate-500"> · {batch.courseName}</span></span>
                    <span className="text-xs font-bold tabular-nums text-slate-700 dark:text-slate-200">
                      {batch.curriculumProgress?.hasModules ? `${batch.curriculumProgress.completed}/${batch.curriculumProgress.total}` : "No syllabus"}
                    </span>
                    <span className="col-span-2"><ProgressBar value={batch.curriculumProgressPercentage} tone="green" label={`${batch.batchName}: ${pct(batch.curriculumProgressPercentage)} of curriculum delivered`} /></span>
                  </button>
                </li>
              ))}
            </ul>
          ) : <EmptyState icon={ListChecks} text="No active batches yet." />}
        </>
      )}
    </Panel>
  );
}

CurriculumProgressCard.propTypes = { onOpenBatch: PropTypes.func, onViewAll: PropTypes.func, limit: PropTypes.number };
