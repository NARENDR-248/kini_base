import { Link } from "react-router-dom";
import { ChevronLeft, ChevronRight } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";
import "./listPageKit.css";

/**
 * Shared pieces of the Super Admin list screens (Leads, Organizations, Organization Approvals):
 * page header, status tabs, column headers and pager, so every list looks and behaves the same.
 * Wrap the page in <ListPage> so the scoped styles apply.
 */
export function ListPage({ children }) {
  return <div className="sal-page space-y-5 p-2 sm:p-3 lg:p-6">{children}</div>;
}

/**
 * `crumbs` (optional): the pages between "Super Admin" and this one, e.g. [{ label: "Support Tickets", to: "/super-admin/support" }].
 * `current` (optional): the last breadcrumb, when it should differ from the title (e.g. a ticket number).
 */
export function ListPageHeader({ title, subtitle, actions, crumbs = [], current }) {
  const trail = [{ label: "Super Admin", to: ROUTES.SUPER_ADMIN.DASHBOARD }, ...crumbs];
  return (
    <header className="flex flex-wrap items-start justify-between gap-4">
      {/* At least 20rem (or the full width) so the actions wrap below on a phone instead of squeezing the title. */}
      <div className="min-w-[min(100%,20rem)] flex-1">
        <nav aria-label="Breadcrumb" className="flex flex-wrap items-center gap-2 text-sm font-medium text-slate-600 dark:text-slate-300">
          {trail.map((c) => (
            <span key={c.label} className="inline-flex items-center gap-2">
              <Link to={c.to} className="hover:text-slate-900 dark:hover:text-white">{c.label}</Link>
              <ChevronRight className="h-3.5 w-3.5 text-slate-400" aria-hidden="true" />
            </span>
          ))}
          <span aria-current="page" className="min-w-0 truncate text-slate-900 dark:text-white">{current ?? title}</span>
        </nav>
        <h1 className="mt-2 flex items-start gap-3 break-words text-3xl font-extrabold tracking-tight text-[#0B1F4D] dark:text-white">
          <span aria-hidden="true" className="mt-0.5 h-8 w-1.5 shrink-0 rounded-full bg-orange-500" />
          <span className="min-w-0">{title}</span>
        </h1>
        {subtitle && <p className="mt-1.5 text-[15px] text-slate-600 dark:text-slate-300">{subtitle}</p>}
      </div>
      {actions && <div className="flex flex-wrap gap-2">{actions}</div>}
    </header>
  );
}

/** Outlined header button (Refresh, Export…). Pass `primary` for the one filled orange action. */
export function HeaderButton({ primary = false, className = "", children, ...props }) {
  const look = primary
    ? "border-orange-500 bg-orange-500 text-white hover:bg-orange-600"
    : "border-slate-300 bg-white text-[#0B1F4D] hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-white";
  return (
    <button type="button" {...props}
      className={`inline-flex items-center gap-2 rounded-2xl border px-4 py-2.5 text-sm font-bold shadow-sm transition disabled:opacity-50 ${look} ${className}`}>
      {children}
    </button>
  );
}

/**
 * Status tabs. The selected one is a filled navy tab. `count` is optional; `showCount` decides when
 * a count appears (default: always when given). `highlight` makes a non-zero count orange.
 */
export function ListTabs({ label, tabs, value, onChange, className = "" }) {
  return (
    // Phones scroll the tabs sideways; from lg up they wrap, so no tab is ever hidden off the edge.
    <div role="tablist" aria-label={label} className={`flex gap-2 overflow-x-auto lg:flex-wrap lg:overflow-visible ${className}`}>
      {tabs.map((tab) => {
        const active = value === tab.value;
        const showCount = tab.count !== undefined && tab.count !== null && (tab.showCount ?? true);
        const hot = active || (tab.highlight && tab.count > 0);
        return (
          <button key={tab.value || "all"} type="button" role="tab" aria-selected={active} onClick={() => onChange(tab.value)}
            className={`inline-flex shrink-0 items-center gap-2 whitespace-nowrap rounded-t-lg px-5 py-2.5 text-[15px] font-bold transition ${active ? "bg-[#0B1F4D] text-white" : "text-[#0B1F4D] hover:bg-slate-50 dark:text-slate-200 dark:hover:bg-slate-800"}`}>
            {tab.label}
            {showCount && (
              // Sized in em from its own text, not the spacing scale, so the pill never gets shorter than the number.
              <span className={`inline-flex h-[1.8em] min-w-[1.8em] items-center justify-center rounded-full px-[0.55em] text-[11px] font-bold leading-none tabular-nums ${hot ? "bg-orange-500 text-white" : "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300"}`}>{tab.count}</span>
            )}
          </button>
        );
      })}
    </div>
  );
}

/** Light grey header band; each column has an icon and its own colour. */
export function ColumnHeader({ label, Icon, tone = "text-slate-700 dark:text-slate-200", align = "left" }) {
  const justify = align === "right" ? "justify-end" : align === "center" ? "justify-center" : "";
  const text = align === "right" ? "text-right" : align === "center" ? "text-center" : "text-left";
  return (
    <th scope="col" className={`whitespace-nowrap px-5 py-4 text-sm font-bold uppercase tracking-wide ${tone} ${text}`}>
      <span className={`flex items-center gap-2 ${justify}`}>{Icon && <Icon className="h-4 w-4 shrink-0" aria-hidden="true" />}{label}</span>
    </th>
  );
}

/**
 * The table wrapper. Not ".overflow-x-auto > table": the global dashboard table card and header colours
 * would repaint this design. `data-table-header="plain"` opts out of the global pastel header pills.
 */
export function ListTable({ minWidth = 960, head, children }) {
  return (
    <div style={{ overflowX: "auto" }}>
      {/* minWidth is the width the columns need at full-size text; it shrinks with the density text token
          (as the text inside does), so on a laptop the table fits instead of hiding its last columns. */}
      <table data-table-header="plain" className="w-full text-left text-[15px]" style={{ minWidth: `calc(${minWidth}px * var(--ui-text, 1))` }}>
        <thead className="bg-slate-100/80 dark:bg-slate-800/60"><tr>{head}</tr></thead>
        <tbody className="divide-y divide-slate-100 dark:divide-slate-800">{children}</tbody>
      </table>
    </div>
  );
}

/** "Showing 1–20 of 45 …" with previous / page numbers / next as square buttons. */
/** `pageSizes` + `onPageSize` (optional) add an "N / page" picker next to the page numbers. */
export function ListPager({ page, pageSize, total, loading, onPage, noun = "", pageSizes, onPageSize }) {
  if (!total) return null;
  const pages = Math.max(1, Math.ceil(total / pageSize));
  const start = Math.max(1, Math.min(page - 2, pages - 4));
  const numbers = Array.from({ length: Math.min(5, pages) }, (_, i) => start + i);
  const square = "grid h-10 w-10 place-items-center rounded-lg border text-sm font-bold transition disabled:opacity-40";
  const idle = "border-slate-300 bg-white text-slate-700 hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200";
  return (
    <footer className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 px-4 py-4 text-[15px] dark:border-slate-800">
      <span className="text-slate-700 dark:text-slate-300">Showing {(page - 1) * pageSize + 1}–{Math.min(page * pageSize, total)} of {total}{noun ? ` ${noun}` : ""}</span>
      <nav aria-label="Pages" className="flex items-center gap-2">
        <button type="button" aria-label="Previous page" onClick={() => onPage(page - 1)} disabled={page <= 1 || loading} className={`${square} ${idle}`}><ChevronLeft className="h-4 w-4" /></button>
        {numbers.map((n) => (
          <button key={n} type="button" aria-current={n === page ? "page" : undefined} onClick={() => onPage(n)} disabled={loading && n !== page}
            className={`${square} ${n === page ? "border-[#0B1F4D] bg-[#0B1F4D] text-white" : idle}`}>{n}</button>
        ))}
        <button type="button" aria-label="Next page" onClick={() => onPage(page + 1)} disabled={page >= pages || loading} className={`${square} ${idle}`}><ChevronRight className="h-4 w-4" /></button>
        {pageSizes && onPageSize && (
          <label className="ml-2">
            <span className="sr-only">Rows per page</span>
            <select value={pageSize} onChange={(e) => onPageSize(Number(e.target.value))}
              className="h-10 rounded-lg border border-slate-300 bg-white px-3 text-sm font-bold text-slate-700 outline-none focus:border-blue-500 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200">
              {pageSizes.map((n) => <option key={n} value={n}>{n} / page</option>)}
            </select>
          </label>
        )}
      </nav>
    </footer>
  );
}

const PANEL_TONES = {
  violet: "bg-violet-50 text-violet-600 dark:bg-violet-500/15 dark:text-violet-300",
  blue: "bg-blue-50 text-blue-600 dark:bg-blue-500/15 dark:text-blue-300",
  orange: "bg-orange-50 text-orange-600 dark:bg-orange-500/15 dark:text-orange-300",
  green: "bg-emerald-50 text-emerald-600 dark:bg-emerald-500/15 dark:text-emerald-300",
  slate: "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300",
};

/** A content card for detail screens: coloured icon, title, optional description and action. */
export function Panel({ title, description, Icon, tone = "blue", action, className = "", children }) {
  return (
    <section className={`rounded-2xl border border-slate-200/70 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900 ${className}`}>
      {(title || action) && (
        <div className="mb-4 flex flex-wrap items-start justify-between gap-3">
          <div className="flex min-w-0 items-start gap-3">
            {Icon && <span className={`grid h-10 w-10 shrink-0 place-items-center rounded-xl ${PANEL_TONES[tone] ?? PANEL_TONES.blue}`}><Icon className="h-5 w-5" aria-hidden="true" /></span>}
            <div className="min-w-0">
              <h2 className="text-lg font-bold text-[#0B1F4D] dark:text-white">{title}</h2>
              {description && <p className="mt-0.5 text-sm text-slate-600 dark:text-slate-400">{description}</p>}
            </div>
          </div>
          {action}
        </div>
      )}
      {children}
    </section>
  );
}

/** A small uppercase label used above values on detail screens. */
export function FieldLabel({ children }) {
  return <p className="text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">{children}</p>;
}

/** Round outlined icon button for table row actions. `tone` colours the icon. */
export function IconAction({ label, onClick, tone = "text-slate-600 dark:text-slate-300", disabled = false, children }) {
  return (
    <button type="button" title={label} aria-label={label} onClick={onClick} disabled={disabled}
      className={`grid h-9 w-9 place-items-center rounded-full border border-slate-200 bg-white transition hover:border-slate-400 hover:bg-slate-50 disabled:opacity-40 dark:border-slate-700 dark:bg-slate-900 dark:hover:bg-slate-800 ${tone}`}>{children}</button>
  );
}

const DIALOG_BUTTON = {
  outline: "border border-slate-300 bg-white text-[#0B1F4D] hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-white",
  primary: "bg-orange-500 text-white hover:bg-orange-600",
  danger: "bg-rose-600 text-white hover:bg-rose-700",
};

/** Dialog and form button: `variant` is outline (default), primary (orange) or danger (red). */
export function DialogButton({ variant = "outline", className = "", children, ...props }) {
  return (
    <button type="button" {...props}
      className={`inline-flex h-11 items-center justify-center gap-2 rounded-2xl px-4 text-sm font-bold transition disabled:opacity-50 ${DIALOG_BUTTON[variant] ?? DIALOG_BUTTON.outline} ${className}`}>{children}</button>
  );
}
