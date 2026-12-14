import { useEffect, useState } from "react";
import { Bar, BarChart, CartesianGrid, Legend, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { Card, EmptyPanel } from "@shared/components/billing/BillingUi";
import { formatValue } from "@shared/utils/operationsFormat";

// Categorical palettes validated with the dataviz validator (light and dark surfaces), fixed order.
const PALETTE = {
  light: { series: ["#2F5BD3", "#D97706", "#009B85"], grid: "#E2E8F0", text: "#64748B" },
  dark: { series: ["#5B8CF5", "#D97706", "#1FA08F"], grid: "#1E293B", text: "#94A3B8" },
};

function useDark() {
  const [dark, setDark] = useState(() => document.documentElement.classList.contains("dark"));
  useEffect(() => {
    const observer = new MutationObserver(() => setDark(document.documentElement.classList.contains("dark")));
    observer.observe(document.documentElement, { attributes: true, attributeFilter: ["class"] });
    return () => observer.disconnect();
  }, []);
  return dark;
}

const compact = (format) => (v) => {
  if (format === "percent") return `${v}%`;
  const n = Number(v);
  const s = n >= 100000 ? `${(n / 100000).toFixed(n % 100000 ? 1 : 0)}L` : n >= 1000 ? `${(n / 1000).toFixed(n % 1000 ? 1 : 0)}k` : `${n}`;
  return format === "currency" ? `₹${s}` : s;
};

export function MetricGrid({ metrics }) {
  return (
    <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-4">
      {metrics.map((m) => (
        <div key={m.key} className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <p className="text-xs font-semibold text-slate-500">{m.label}</p>
          <p className="mt-1 text-xl font-extrabold tabular-nums text-slate-900 dark:text-white">{m.value === null ? "Not enough data" : formatValue(m.value, m.format)}</p>
          {m.note && <p className="mt-1 text-[11px] leading-snug text-slate-500">{m.note}</p>}
        </div>
      ))}
    </div>
  );
}

function ChartTooltip({ active, payload, label, format }) {
  if (!active || !payload?.length) return null;
  return (
    <div className="rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs shadow-lg dark:border-slate-700 dark:bg-slate-900">
      <p className="mb-1 font-bold text-slate-900 dark:text-white">{label}</p>
      {payload.map((p) => (
        <p key={p.dataKey} className="flex items-center gap-2 text-slate-600 dark:text-slate-300">
          <span className="h-2 w-2 rounded-sm" style={{ background: p.color }} />{p.name}: <span className="font-semibold text-slate-900 dark:text-white">{formatValue(p.value, format)}</span>
        </p>
      ))}
    </div>
  );
}

/**
 * One chart from the generic report shape: kind bar (columns), hbar (horizontal bars) or line.
 * `frame` (optional) replaces the default Card: a component taking { title, description, children }.
 */
export function ReportChart({ chart, frame: Frame = Card }) {
  const dark = useDark();
  const c = dark ? PALETTE.dark : PALETTE.light;
  const data = chart.points.map((p) => Object.fromEntries([["label", p.label], ...p.values.map((v, i) => [`s${i}`, Number(v)])]));
  const empty = data.length === 0 || data.every((d) => chart.series.every((_, i) => !d[`s${i}`]));
  const axis = { stroke: c.text, fontSize: 11, tickLine: false, axisLine: false };
  const many = chart.series.length > 1;
  const height = chart.kind === "hbar" ? Math.max(180, data.length * 34 + 40) : 260;
  return (
    <Frame title={chart.title} description={chart.note}>
      {empty ? <EmptyPanel title="No data for this period" text="Nothing has been recorded for these filters yet." /> : (
        <div style={{ height }} role="img" aria-label={`${chart.title} chart`}>
          <ResponsiveContainer width="100%" height="100%">
            {chart.kind === "line" ? (
              <LineChart data={data} margin={{ top: 8, right: 12, left: 0, bottom: 0 }}>
                <CartesianGrid stroke={c.grid} vertical={false} />
                <XAxis dataKey="label" {...axis} />
                <YAxis {...axis} width={56} tickFormatter={compact(chart.format)} allowDecimals={false} />
                <Tooltip content={<ChartTooltip format={chart.format} />} />
                {many && <Legend wrapperStyle={{ fontSize: 12 }} />}
                {chart.series.map((s, i) => <Line key={s} type="monotone" dataKey={`s${i}`} name={s} stroke={c.series[i % 3]} strokeWidth={2} dot={{ r: 4 }} activeDot={{ r: 5 }} />)}
              </LineChart>
            ) : chart.kind === "hbar" ? (
              <BarChart data={data} layout="vertical" margin={{ top: 4, right: 16, left: 8, bottom: 0 }} barCategoryGap={8}>
                <CartesianGrid stroke={c.grid} horizontal={false} />
                <XAxis type="number" {...axis} tickFormatter={compact(chart.format)} allowDecimals={false} />
                <YAxis type="category" dataKey="label" {...axis} width={170} tick={{ fontSize: 11, fill: c.text }} />
                <Tooltip content={<ChartTooltip format={chart.format} />} cursor={{ fill: c.grid, opacity: 0.4 }} />
                {many && <Legend wrapperStyle={{ fontSize: 12 }} />}
                {chart.series.map((s, i) => <Bar key={s} dataKey={`s${i}`} name={s} fill={c.series[i % 3]} radius={[0, 4, 4, 0]} maxBarSize={22} />)}
              </BarChart>
            ) : (
              <BarChart data={data} margin={{ top: 8, right: 12, left: 0, bottom: 0 }} barGap={2}>
                <CartesianGrid stroke={c.grid} vertical={false} />
                <XAxis dataKey="label" {...axis} />
                <YAxis {...axis} width={56} tickFormatter={compact(chart.format)} allowDecimals={false} />
                <Tooltip content={<ChartTooltip format={chart.format} />} cursor={{ fill: c.grid, opacity: 0.4 }} />
                {many && <Legend wrapperStyle={{ fontSize: 12 }} />}
                {chart.series.map((s, i) => <Bar key={s} dataKey={`s${i}`} name={s} fill={c.series[i % 3]} radius={[4, 4, 0, 0]} maxBarSize={28} />)}
              </BarChart>
            )}
          </ResponsiveContainer>
        </div>
      )}
      {!empty && (
        <details className="mt-2 text-xs text-slate-500">
          <summary className="cursor-pointer select-none">Show as table</summary>
          <table className="mt-2 w-full text-left">
            <thead><tr><th className="py-1 pr-3">{chart.kind === "hbar" ? "Item" : "Period"}</th>{chart.series.map((s) => <th key={s} className="py-1 pr-3">{s}</th>)}</tr></thead>
            <tbody>{chart.points.map((p) => <tr key={p.label}><td className="py-1 pr-3">{p.label}</td>{p.values.map((v, i) => <td key={i} className="py-1 pr-3 tabular-nums">{formatValue(v, chart.format)}</td>)}</tr>)}</tbody>
          </table>
        </details>
      )}
    </Frame>
  );
}

export function ReportTable({ table }) {
  return (
    <Card title={table.title} description={table.note} className="!p-0 [&>div:first-child]:px-5 [&>div:first-child]:pt-5">
      {table.rows.length === 0 ? <EmptyPanel title="Nothing to show" text="No records match these filters." /> : (
        <div className="overflow-x-auto">
          <table className="w-full min-w-[640px] text-left text-sm">
            <thead className="bg-slate-50 text-[11px] font-bold uppercase tracking-wide text-slate-500 dark:bg-slate-800/60">
              <tr>{table.columns.map((c) => <th key={c.key} className={`px-4 py-3 ${["number", "currency", "percent"].includes(c.format) ? "text-right" : ""}`}>{c.label}</th>)}</tr>
            </thead>
            <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
              {table.rows.map((r, i) => (
                <tr key={i}>
                  {table.columns.map((c) => (
                    <td key={c.key} className={`px-4 py-2.5 ${["number", "currency", "percent"].includes(c.format) ? "text-right tabular-nums" : ""} ${c.key === "flags" && r[c.key] ? "text-amber-700 dark:text-amber-300" : ""}`}>
                      {formatValue(r[c.key], c.format)}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  );
}
