import { useState } from "react";
import PropTypes from "prop-types";
import { CartesianGrid, Line, LineChart, Tooltip, XAxis, YAxis } from "recharts";
import { useElementWidth } from "../hooks/useElementWidth";
import { formatDate, formatDateTime, formatScore, parseUtc } from "../utils/interview";

const INK = "#133B5D";          // the brand primary (--ci-primary); one series, so one hue
const GRID = "#E2E8F0";
const AXIS_TEXT = "#64748B";
const HEIGHT = 240;

/**
 * Overall score of each completed interview, oldest to newest, on a fixed 0-100 scale.
 * One series: the card title names it, so there is no legend. Hover or keyboard focus shows a crosshair readout;
 * the same numbers are always available in the table view.
 */
export default function ScoreTrendChart({ points }) {
  const [view, setView] = useState("chart");
  const [ref, width] = useElementWidth();
  const data = points.map((p, i) => ({ ...p, n: i + 1, score: Number(p.overallScore) }));
  const last = data.length - 1;
  const tickLabels = axisLabels(data);

  return (
    <div>
      <div className="mb-3 flex justify-end">
        <div role="group" aria-label="Show scores as" className="inline-flex rounded-lg border border-slate-200 p-0.5 text-xs font-semibold">
          {["chart", "table"].map((v) => (
            <button
              key={v}
              type="button"
              aria-pressed={view === v}
              onClick={() => setView(v)}
              className={`rounded-md px-2.5 py-1 capitalize ${view === v ? "bg-[var(--ci-primary)] text-white" : "text-slate-600 hover:bg-slate-100"}`}
            >
              {v}
            </button>
          ))}
        </div>
      </div>

      {view === "chart" ? (
        <div ref={ref} className="w-full" role="img" aria-label={summary(data)}>
          {data.length === 1 && <p className="mb-2 text-xs text-slate-500">Your trend line appears after your second completed interview.</p>}
          <LineChart width={width} height={HEIGHT} data={data} margin={{ top: 16, right: 36, bottom: 4, left: -12 }}>
            <CartesianGrid vertical={false} stroke={GRID} strokeWidth={1} />
            <XAxis
              dataKey="n"
              tickFormatter={(n) => tickLabels[n - 1] ?? ""}
              tick={{ fill: AXIS_TEXT, fontSize: 12 }}
              tickLine={false}
              axisLine={{ stroke: GRID }}
              interval="preserveStartEnd"
              minTickGap={24}
              padding={{ left: 12, right: 12 }}
            />
            <YAxis domain={[0, 100]} ticks={[0, 25, 50, 75, 100]} tick={{ fill: AXIS_TEXT, fontSize: 12 }} tickLine={false} axisLine={false} width={44} />
            <Tooltip content={<Readout />} cursor={{ stroke: "#94A3B8", strokeWidth: 1 }} isAnimationActive={false} />
            <Line
              type="linear"
              dataKey="score"
              name="Overall score"
              stroke={INK}
              strokeWidth={2}
              strokeLinejoin="round"
              strokeLinecap="round"
              isAnimationActive={false}
              dot={{ r: 4, fill: INK, stroke: "#fff", strokeWidth: 2 }}
              activeDot={{ r: 6, fill: INK, stroke: "#fff", strokeWidth: 2 }}
              label={(props) => (props.index === last ? <EndLabel {...props} /> : null)}
            />
          </LineChart>
        </div>
      ) : (
        <ScoreTable data={data} />
      )}
    </div>
  );
}

function Readout({ active, payload }) {
  if (!active || !payload?.length) return null;
  const p = payload[0].payload;
  return (
    <div className="rounded-lg border border-slate-200 bg-white px-3 py-2 text-xs shadow-md">
      <p className="flex items-center gap-2">
        <span aria-hidden="true" className="inline-block h-0.5 w-3 rounded" style={{ background: INK }} />
        <span className="text-sm font-bold text-slate-900">{formatScore(p.score)}</span>
        <span className="text-slate-500">overall</span>
      </p>
      <p className="mt-1 font-medium text-slate-700">{p.mode} · {p.jobRole} · {p.difficulty}</p>
      <p className="text-slate-500">{formatDateTime(p.completedAt)}{p.aiAverage === null || p.aiAverage === undefined ? " · rubric only" : ""}</p>
    </div>
  );
}

function EndLabel({ x, y, value }) {
  if (x === undefined || y === undefined) return null;
  return (
    <text x={x + 9} y={y} dy={4} fill="#0F172A" fontSize={12} fontWeight={700}>{formatScore(value)}</text>
  );
}

function ScoreTable({ data }) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-left text-sm">
        <caption className="sr-only">Overall score of each completed interview, oldest first</caption>
        <thead>
          <tr className="border-b border-slate-200 text-xs uppercase tracking-wider text-slate-500">
            <th scope="col" className="py-2 pr-4 font-semibold">Completed</th>
            <th scope="col" className="py-2 pr-4 font-semibold">Interview</th>
            <th scope="col" className="py-2 pr-4 text-right font-semibold">Overall</th>
            <th scope="col" className="py-2 pr-4 text-right font-semibold">Rubric</th>
            <th scope="col" className="py-2 text-right font-semibold">AI</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100">
          {data.map((p) => (
            <tr key={p.sessionId}>
              <td className="whitespace-nowrap py-2 pr-4 text-slate-600">{formatDateTime(p.completedAt)}</td>
              <td className="py-2 pr-4 text-slate-700">{p.mode} · {p.jobRole} · {p.difficulty}</td>
              <td className="py-2 pr-4 text-right font-semibold text-slate-900">{formatScore(p.score)}</td>
              <td className="py-2 pr-4 text-right text-slate-600">{formatScore(Number(p.rubricAverage))}</td>
              <td className="py-2 text-right text-slate-600">{p.aiAverage === null || p.aiAverage === undefined ? "—" : formatScore(Number(p.aiAverage))}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

const shortDate = (value) => {
  const label = formatDate(value);
  return label === "—" ? "" : label.replace(/,? \d{4}$/, "");
};

/** Axis labels: the date, plus the time when two interviews share a date (otherwise the ticks would repeat). */
const axisLabels = (data) => {
  const dates = data.map((p) => shortDate(p.completedAt));
  return data.map((p, i) => {
    if (dates.filter((d) => d === dates[i]).length < 2) return dates[i];
    const d = parseUtc(p.completedAt);
    return d ? `${dates[i]}, ${d.toLocaleTimeString(undefined, { hour: "numeric", minute: "2-digit" })}` : dates[i];
  });
};

const summary = (data) => {
  if (data.length === 0) return "No completed interviews yet.";
  const first = data[0].score;
  const latest = data[data.length - 1].score;
  return `Overall score across ${data.length} completed ${data.length === 1 ? "interview" : "interviews"}: from ${formatScore(first)} to ${formatScore(latest)} out of 100.`;
};

const point = PropTypes.shape({
  sessionId: PropTypes.number.isRequired,
  completedAt: PropTypes.string,
  mode: PropTypes.string,
  jobRole: PropTypes.string,
  difficulty: PropTypes.string,
  overallScore: PropTypes.number,
  rubricAverage: PropTypes.number,
  aiAverage: PropTypes.number,
});
ScoreTrendChart.propTypes = { points: PropTypes.arrayOf(point).isRequired };
Readout.propTypes = { active: PropTypes.bool, payload: PropTypes.array };
EndLabel.propTypes = { x: PropTypes.number, y: PropTypes.number, value: PropTypes.number };
ScoreTable.propTypes = { data: PropTypes.array.isRequired };
