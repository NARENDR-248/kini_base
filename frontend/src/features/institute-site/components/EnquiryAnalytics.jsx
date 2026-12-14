import { useEffect, useState } from "react";
import { AlarmClock, ChevronDown, GraduationCap, UserRoundX } from "lucide-react";
import { Card } from "@shared/components/billing/BillingUi";

const ENQUIRY_RANGES = [
  { value: "30d", label: "30 days" },
  { value: "90d", label: "90 days" },
  { value: "12m", label: "12 months" },
  { value: "all", label: "All time" },
];
const rateText = (r) => (r == null ? "—" : `${Number(r).toLocaleString("en-IN", { maximumFractionDigits: 1 })}%`);

/**
 * Phase 7H: enquiry figures for the chosen period (enquiries received in it, in their current state).
 * Staff see their own assigned enquiries; the institute admin also gets a per-staff breakdown.
 */
export default function EnquiryAnalytics({ api, refreshKey }) {
  const [range, setRange] = useState("30d");
  const [state, setState] = useState({ key: null, data: null, error: false });
  const key = `${range}|${refreshKey}`;

  useEffect(() => {
    if (!api.analytics) return undefined;
    let alive = true;
    api.analytics(range).then((data) => alive && setState({ key, data, error: false }), () => alive && setState({ key, data: null, error: true }));
    return () => { alive = false; };
  }, [api, key, range]);

  if (!api.analytics) return null;
  const a = state.data;
  const loading = state.key !== key;
  const tiles = [
    ["Total enquiries", a?.total, "text-slate-900 dark:text-white"],
    ["New", a?.new, "text-blue-700 dark:text-blue-300"],
    ["In progress", a?.inProgress, "text-amber-700 dark:text-amber-300"],
    ["Resolved", a?.resolved, "text-emerald-700 dark:text-emerald-300"],
    ["Converted", a?.converted, "text-emerald-700 dark:text-emerald-300"],
  ];

  return (
    <Card>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="text-base font-bold text-slate-900 dark:text-white">Overview</h2>
        <div role="radiogroup" aria-label="Period" className="inline-flex rounded-xl border border-slate-200 p-0.5 dark:border-slate-700">
          {ENQUIRY_RANGES.map((r) => (
            <button key={r.value} type="button" role="radio" aria-checked={range === r.value} onClick={() => setRange(r.value)}
              className={`rounded-[10px] px-3 py-1.5 text-xs font-bold transition ${range === r.value ? "bg-[#0B1F4D] text-white" : "text-slate-600 hover:bg-slate-50 dark:text-slate-300 dark:hover:bg-slate-800"}`}>
              {r.label}
            </button>
          ))}
        </div>
      </div>

      {state.error && !loading ? (
        <p className="mt-3 text-sm text-rose-700">Figures could not be loaded.</p>
      ) : (
        <div aria-busy={loading} className={`mt-3 grid grid-cols-2 gap-2 sm:grid-cols-3 xl:grid-cols-6 ${loading ? "opacity-60" : ""}`}>
          {tiles.map(([label, value, tone]) => (
            <div key={label} className="rounded-xl border border-slate-200 px-3 py-2.5 dark:border-slate-700">
              <p className="text-xs font-semibold text-slate-500 dark:text-slate-400">{label}</p>
              <p className={`mt-0.5 text-2xl font-extrabold tabular-nums ${tone}`}>{value ?? "—"}</p>
            </div>
          ))}
          <div className="rounded-xl border border-emerald-200 bg-emerald-50/60 px-3 py-2.5 dark:border-emerald-500/30 dark:bg-emerald-500/10">
            <p className="text-xs font-semibold text-emerald-800 dark:text-emerald-200">Conversion rate</p>
            <p className="mt-0.5 text-2xl font-extrabold tabular-nums text-emerald-800 dark:text-emerald-200">{rateText(a?.conversionRate)}</p>
            <div className="mt-1.5 h-1.5 overflow-hidden rounded-full bg-emerald-100 dark:bg-emerald-900/40" aria-hidden="true">
              <div className="h-full rounded-full bg-emerald-600" style={{ width: `${Math.min(100, a?.conversionRate ?? 0)}%` }} />
            </div>
          </div>
        </div>
      )}

      {a && (
        <p className="mt-3 flex flex-wrap gap-x-4 gap-y-1 text-xs text-slate-600 dark:text-slate-300">
          <span className="inline-flex items-center gap-1"><GraduationCap className="h-3.5 w-3.5" aria-hidden="true" />{a.inAdmission} in admission</span>
          {a.byAssignee && <span className="inline-flex items-center gap-1"><UserRoundX className="h-3.5 w-3.5" aria-hidden="true" />{a.unassigned} unassigned</span>}
          <span className={`inline-flex items-center gap-1 ${a.overdueFollowUps ? "font-bold text-rose-700" : ""}`}><AlarmClock className="h-3.5 w-3.5" aria-hidden="true" />{a.overdueFollowUps} overdue follow-up{a.overdueFollowUps === 1 ? "" : "s"} now</span>
          <span className="text-slate-500">Conversion rate = converted ÷ enquiries received in the period.</span>
        </p>
      )}

      {a?.byAssignee?.length > 0 && (
        <details className="group mt-3 rounded-xl border border-slate-200 dark:border-slate-700">
          <summary className="flex cursor-pointer list-none items-center justify-between px-3 py-2 text-sm font-bold text-slate-800 dark:text-slate-100">
            By staff member
            <ChevronDown className="h-4 w-4 transition group-open:rotate-180" aria-hidden="true" />
          </summary>
          <div className="overflow-x-auto border-t border-slate-200 dark:border-slate-700">
            <table className="w-full min-w-[520px] text-sm">
              <thead>
                <tr className="text-left text-xs text-slate-500">
                  <th className="px-3 py-2 font-semibold">Staff member</th>
                  {["Enquiries", "Open", "Resolved", "Converted", "Conversion"].map((h) => <th key={h} className="px-3 py-2 text-right font-semibold">{h}</th>)}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                {a.byAssignee.map((s) => (
                  <tr key={s.employeeId ?? "none"}>
                    <td className={`px-3 py-2 font-semibold ${s.employeeId == null ? "text-slate-500" : ""}`}>{s.name}</td>
                    {[s.assigned, s.open, s.resolved, s.converted].map((v, i) => <td key={i} className="px-3 py-2 text-right tabular-nums">{v}</td>)}
                    <td className="px-3 py-2 text-right font-bold tabular-nums">{rateText(s.conversionRate)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </details>
      )}
    </Card>
  );
}
