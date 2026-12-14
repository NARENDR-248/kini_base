import { useEffect, useState } from "react";
import { Loader2 } from "lucide-react";
import Modal from "@shared/components/Modal";
import assessmentService from "../../services/assessmentService";
import { getApiErrorMessage } from "@shared/services/apiServices";

/**
 * Phase 7J: the institute's exam report: per exam, attempts, completion, submissions by the timer or the
 * violation limit, and how many attempts need review or were flagged. Only this institute's exams.
 */
export default function ExamSecurityReport({ open, onClose }) {
  const [data, setData] = useState(null);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!open) return undefined;
    let alive = true;
    assessmentService.getExamSecurityReport().then(
      (d) => { if (alive) { setData(d); setError(""); } },
      (e) => alive && setError(getApiErrorMessage(e, "The report could not be loaded.")));
    return () => { alive = false; };
  }, [open]);

  const tiles = data ? [
    ["Exams", data.assessments], ["Attempts", data.attempts], ["Submitted", data.submitted], ["In progress", data.inProgress],
    ["Completion", data.completionRate == null ? "—" : `${data.completionRate}%`], ["Need review", data.needsReview], ["Flagged", data.flagged],
  ] : [];

  return (
    <Modal open={open} onClose={onClose} size="xl" compact title="Exam security report" description="Attempt and review activity for your institute's exams.">
      {error ? <p className="rounded-xl bg-rose-50 px-4 py-3 text-sm text-rose-700">{error}</p>
        : !data ? <div className="grid place-items-center p-10"><Loader2 className="h-6 w-6 animate-spin text-slate-400" /></div> : (
          <div className="space-y-3">
            <dl className="grid grid-cols-2 gap-2.5 sm:grid-cols-4 lg:grid-cols-7">
              {tiles.map(([label, value]) => (
                <div key={label} className="flex min-h-[64px] flex-col justify-center rounded-xl border border-slate-200 px-3 py-2 dark:border-slate-700">
                  <dt className="text-xs font-semibold text-slate-500">{label}</dt>
                  <dd className="mt-0.5 text-lg font-bold leading-tight tabular-nums">{value}</dd>
                </div>
              ))}
            </dl>
            {data.rows.length === 0 ? <p className="py-8 text-center text-sm text-slate-500">No exams yet.</p> : (
              <div className="max-h-[52dvh] overflow-auto rounded-xl border border-slate-200 dark:border-slate-700">
                <table className="w-full min-w-[860px] text-left text-sm">
                  <thead className="sticky top-0 z-10 bg-slate-50 text-xs font-bold uppercase tracking-wide text-slate-500 dark:bg-slate-800">
                    <tr>{["Exam", "Attempts", "Submitted", "By timer", "By violation limit", "Passed", "Avg. %", "Suspicious events", "Need review", "Flagged"].map((h) => <th key={h} className="whitespace-nowrap px-3 py-2.5">{h}</th>)}</tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                    {data.rows.map((r) => (
                      <tr key={r.assessmentId}>
                        <td className="h-[42px] px-3 py-1.5"><p className="font-bold">{r.title}</p>{r.batchName && <p className="text-xs text-slate-500">{r.batchName}</p>}</td>
                        <td className="h-[42px] px-3 py-1.5 tabular-nums">{r.attempts}{r.inProgress > 0 && <span className="text-xs text-blue-600"> ({r.inProgress} live)</span>}</td>
                        <td className="h-[42px] px-3 py-1.5 tabular-nums">{r.submitted}</td>
                        <td className="h-[42px] px-3 py-1.5 tabular-nums">{r.timerSubmitted}</td>
                        <td className="h-[42px] px-3 py-1.5 tabular-nums">{r.violationSubmitted}</td>
                        <td className="h-[42px] px-3 py-1.5 tabular-nums">{r.passed}</td>
                        <td className="h-[42px] px-3 py-1.5 tabular-nums">{r.averagePercentage ?? "—"}</td>
                        <td className="h-[42px] px-3 py-1.5 tabular-nums">{r.suspiciousEvents}</td>
                        <td className="h-[42px] px-3 py-1.5 tabular-nums">{r.needsReview}</td>
                        <td className="h-[42px] px-3 py-1.5 tabular-nums">{r.flagged}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        )}
    </Modal>
  );
}
