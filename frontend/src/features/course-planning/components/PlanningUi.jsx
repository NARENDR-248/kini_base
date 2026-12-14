import { ChevronDown } from "lucide-react";

/** Small building blocks for the course planning page (12px cards, 8px inputs, #08788B accent). */

export function Card({ className = "", children }) {
  return <section className={`rounded-xl border border-[#E2E8F0] bg-white shadow-[0_1px_2px_rgba(15,23,42,0.04)] ${className}`}>{children}</section>;
}

export function CardHeader({ Icon, title, subtitle, action }) {
  return (
    <header className="flex items-center gap-2.5 px-4 pb-3 pt-3.5">
      {Icon && <span className="grid h-8 w-8 shrink-0 place-items-center rounded-lg bg-[#E6F4F6] text-[#08788B]"><Icon className="h-4 w-4" aria-hidden="true" /></span>}
      <div className="min-w-0 flex-1">
        <h2 className="truncate text-[16px] font-bold text-[#0F172A]">{title}</h2>
        {subtitle && <p className="truncate text-[12px] text-[#64748B]">{subtitle}</p>}
      </div>
      {action}
    </header>
  );
}

export function SelectField({ label, value, onChange, disabled, children }) {
  return (
    <label className="block min-w-0">
      <span className="mb-1 block text-[12px] font-semibold text-[#64748B]">{label}</span>
      <span className="relative block">
        <select value={value} onChange={(e) => onChange(e.target.value)} disabled={disabled}
          className="h-9 w-full appearance-none truncate rounded-lg border border-[#E2E8F0] bg-white pl-3 pr-8 text-[13px] text-[#0F172A] outline-none focus:border-[#08788B] focus:ring-2 focus:ring-[#08788B]/15 disabled:bg-slate-50 disabled:text-slate-400">
          {children}
        </select>
        <ChevronDown className="pointer-events-none absolute right-2.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
      </span>
    </label>
  );
}

export function EmptyState({ title, text, action }) {
  return (
    <div className="rounded-xl border border-dashed border-[#E2E8F0] px-4 py-6 text-center">
      <p className="text-[13px] font-semibold text-[#0F172A]">{title}</p>
      {text && <p className="mt-1 text-[12px] text-[#64748B]">{text}</p>}
      {action && <div className="mt-3">{action}</div>}
    </div>
  );
}

export function ProgressRing({ value, size = 64, stroke = 7, color = "#08788B" }) {
  const r = (size - stroke) / 2;
  const c = 2 * Math.PI * r;
  const pct = value == null ? 0 : Math.max(0, Math.min(100, value));
  return (
    <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`} aria-hidden="true" className="shrink-0 -rotate-90">
      <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke="#E2E8F0" strokeWidth={stroke} />
      <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke={color} strokeWidth={stroke} strokeLinecap="round"
        strokeDasharray={c} strokeDashoffset={c - (pct / 100) * c} />
    </svg>
  );
}
