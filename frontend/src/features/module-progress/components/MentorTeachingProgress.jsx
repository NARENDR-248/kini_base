import { useCallback, useEffect, useState } from "react";
import PropTypes from "prop-types";
import toast from "react-hot-toast";
import { AlertTriangle, ClipboardCheck, RefreshCw } from "lucide-react";
import ProgressBar from "./ProgressBar";
import ClassReportDialog from "./ClassReportDialog";
import { moduleProgressApi, formatPercent } from "../services/moduleProgressApi";

const formatDate = (value) => {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "" : date.toLocaleDateString(undefined, { day: "numeric", month: "short" });
};

function Metric({ label, value }) {
  return (
    <div className="rounded-xl border border-slate-100 bg-slate-50/70 px-3 py-2 dark:border-slate-800 dark:bg-slate-800/50">
      <p className="text-lg font-extrabold tabular-nums text-slate-900 dark:text-white">{value}</p>
      <p className="text-[11px] font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400">{label}</p>
    </div>
  );
}
Metric.propTypes = { label: PropTypes.string.isRequired, value: PropTypes.oneOfType([PropTypes.string, PropTypes.number]).isRequired };

// Teaching progress for the signed-in mentor, from GET /api/v1/progress/me. The server
// counts only the modules assigned to this mentor in the batches' approved syllabus
// versions; revision classes never move these numbers. Pending reports are classes
// that have ended without a completion report.
export default function MentorTeachingProgress({ onReported }) {
  const [state, setState] = useState({ status: "loading", data: null, error: null });
  const [attempt, setAttempt] = useState(0);
  const [reportClassId, setReportClassId] = useState(null);

  const reload = useCallback(() => {
    setState((current) => ({ ...current, status: current.data ? "refreshing" : "loading", error: null }));
    setAttempt((value) => value + 1);
  }, []);

  useEffect(() => {
    let active = true;
    moduleProgressApi.mine()
      .then((data) => { if (active) setState({ status: "ready", data, error: null }); })
      .catch((error) => { if (active) setState({ status: "error", data: null, error }); });
    return () => { active = false; };
  }, [attempt]);

  if (state.status === "loading") {
    return <div className="m-3 h-28 animate-pulse rounded-xl bg-slate-100 dark:bg-slate-800" role="status" aria-label="Loading teaching progress" />;
  }
  if (state.status === "error") {
    return (
      <div role="alert" className="m-3 flex items-center justify-between gap-3 rounded-xl border border-rose-200 bg-rose-50/70 px-3 py-2.5 text-xs font-medium text-rose-700 dark:border-rose-900 dark:bg-rose-950/30 dark:text-rose-300">
        <span className="flex items-center gap-2"><AlertTriangle className="h-4 w-4 shrink-0" />{state.error?.message || "Teaching progress is unavailable."}</span>
        <button type="button" onClick={reload} className="inline-flex shrink-0 items-center gap-1 rounded-lg border border-rose-200 bg-white px-2.5 py-1.5 font-bold text-rose-700 hover:bg-rose-100">
          <RefreshCw className="h-3.5 w-3.5" />Retry
        </button>
      </div>
    );
  }

  const data = state.data ?? {};
  const batches = Array.isArray(data.batches) ? data.batches : [];
  const pending = Array.isArray(data.pendingReports) ? data.pendingReports : [];

  return (
    <div className="space-y-3 p-3" aria-busy={state.status === "refreshing" || undefined}>
      {!data.assignedModules ? (
        <p className="rounded-xl border border-dashed border-slate-200 px-3 py-4 text-center text-sm text-slate-500 dark:border-slate-700 dark:text-slate-400">
          No syllabus modules are assigned to you yet. Your organization assigns modules per batch.
        </p>
      ) : (
        <>
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
            <Metric label="My progress" value={data.mentorProgress?.hasModules ? formatPercent(data.mentorProgress.percentage) : "—"} />
            <Metric label="Completed" value={`${data.completedModules ?? 0}/${data.assignedModules ?? 0}`} />
            <Metric label="In progress" value={data.inProgressModules ?? 0} />
            <Metric label="Not started" value={data.pendingModules ?? 0} />
          </div>
          <ul className="space-y-2" aria-label="Progress by batch">
            {batches.map((batch) => (
              <li key={batch.batchId} className="rounded-xl border border-slate-100 px-3 py-2 dark:border-slate-800">
                <div className="mb-1 flex flex-wrap items-baseline justify-between gap-x-2 text-xs">
                  <span className="font-bold text-slate-800 dark:text-slate-100">{batch.batchName}</span>
                  <span className="text-slate-500 dark:text-slate-400">{batch.courseName}</span>
                </div>
                <p className="mb-0.5 text-[11px] text-slate-500 dark:text-slate-400">My modules ({batch.myModules?.completed ?? 0}/{batch.myModules?.total ?? 0})</p>
                <ProgressBar value={batch.myModules} label={`${batch.batchName}: my modules`} tone="orange" />
                <p className="mb-0.5 mt-1.5 text-[11px] text-slate-500 dark:text-slate-400">Whole curriculum ({batch.curriculumProgress?.completed ?? 0}/{batch.curriculumProgress?.total ?? 0})</p>
                <ProgressBar value={batch.curriculumProgress} label={`${batch.batchName}: curriculum`} />
              </li>
            ))}
          </ul>
        </>
      )}

      <div>
        <h3 className="mb-1.5 flex items-center gap-1.5 text-xs font-bold uppercase tracking-wide text-slate-600 dark:text-slate-300">
          <ClipboardCheck className="h-4 w-4" />Pending class reports ({pending.length})
        </h3>
        {pending.length ? (
          <ul className="divide-y divide-slate-100 rounded-xl border border-slate-100 dark:divide-slate-800 dark:border-slate-800">
            {pending.map((item) => (
              <li key={item.liveClassId} className="flex items-center justify-between gap-2 px-3 py-2">
                <div className="min-w-0">
                  <p className="truncate text-sm font-semibold text-slate-800 dark:text-slate-100">{item.classTitle}</p>
                  <p className="truncate text-xs text-slate-500 dark:text-slate-400">
                    {[item.batchName, item.moduleName, item.classType === "Revision" ? "Revision" : "", formatDate(item.scheduledDate)].filter(Boolean).join(" · ")}
                  </p>
                </div>
                <button type="button" onClick={() => setReportClassId(item.liveClassId)} className="shrink-0 rounded-lg bg-[#f97316] px-3 py-1.5 text-xs font-bold text-white hover:bg-[#ea580c]">
                  Report
                </button>
              </li>
            ))}
          </ul>
        ) : <p className="text-xs text-slate-500 dark:text-slate-400">Every finished class has a report.</p>}
      </div>

      <ClassReportDialog
        open={reportClassId != null}
        liveClassId={reportClassId}
        onClose={() => setReportClassId(null)}
        onSubmitted={() => { toast.success("Class report submitted"); setReportClassId(null); reload(); onReported?.(); }}
      />
    </div>
  );
}

MentorTeachingProgress.propTypes = { onReported: PropTypes.func };
