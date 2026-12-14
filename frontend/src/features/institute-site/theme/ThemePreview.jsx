import { useEffect, useMemo } from "react";
import { ArrowRight, BookOpen, Clock, Menu, Star } from "lucide-react";
import { DEVICES, TEMPLATE_COLORS, themeAttributes, themeVariables } from "./themeStyle";
import { loadThemeFonts } from "./themeFonts";
import "./site-theme.css";

const v = (token) => `var(--site-${token.replace(/[A-Z]/g, (c) => `-${c.toLowerCase()}`)})`;

/**
 * A small sample page (header, hero buttons, course card, footer) drawn with the theme's tokens. It reflows
 * with container queries, so the Tablet / Mobile frames show the real narrow layout (no scaling).
 */
export default function ThemePreview({ theme, device = "desktop", name = "Your Institute", logoUrl = "" }) {
  const previewTheme = useMemo(() => (theme && theme.mode !== "default" && theme.colors
    ? theme : { mode: "custom", colors: TEMPLATE_COLORS, typography: null }), [theme]);
  const style = useMemo(() => themeVariables(previewTheme), [previewTheme]);
  const attrs = useMemo(() => themeAttributes(previewTheme), [previewTheme]);
  useEffect(() => { loadThemeFonts(previewTheme.typography); }, [previewTheme]);
  const initials = name.split(/\s+/).map((w) => w[0]).join("").slice(0, 2).toUpperCase();

  return (
    <div className="mx-auto overflow-hidden rounded-2xl border border-slate-200 shadow-sm transition-[max-width] duration-300 dark:border-slate-700"
      style={{ maxWidth: DEVICES[device]?.width ?? "100%" }} data-testid="theme-preview" data-device={device}>
      <div className="site-theme" style={style} {...attrs}>
        <div className="@container" style={{ background: v("background"), color: v("textPrimary") }}>
          <header className="flex items-center gap-3 px-4 py-3 text-white" style={{ background: v("headerBackground") }}>
            {logoUrl
              ? <img src={logoUrl} alt="" className="h-8 w-auto rounded-md bg-white p-0.5" />
              : <span className="grid h-8 w-8 place-items-center rounded-lg text-xs font-bold" style={{ background: v("buttonBackground"), color: v("buttonText") }}>{initials}</span>}
            <span className="truncate text-sm font-semibold">{name}</span>
            <nav className="ml-auto hidden gap-5 text-sm text-white/80 @xl:flex"><span>Courses</span><span>About</span><span>Contact</span></nav>
            <span className="ml-auto hidden rounded-lg px-3 py-1.5 text-xs font-semibold @md:inline-block @xl:ml-0" style={{ background: v("buttonBackground"), color: v("buttonText") }}>Enroll now</span>
            <Menu className="h-5 w-5 @xl:hidden" aria-hidden="true" />
          </header>

          <section className="px-5 py-8 @xl:px-8 @xl:py-10">
            <p className="text-xs font-semibold uppercase tracking-widest" style={{ color: v("linkColor") }}>Admissions open</p>
            <h2 className="mt-2 max-w-xl text-2xl font-bold @xl:text-4xl">Learn job-ready skills with {name}</h2>
            <p className="mt-3 max-w-lg text-sm" style={{ color: v("textSecondary") }}>Small batches, real projects and mentors who answer your questions.</p>
            <div className="mt-5 flex flex-wrap gap-2.5">
              <span className="inline-flex items-center gap-1.5 rounded-xl px-4 py-2.5 text-sm font-semibold" style={{ background: v("buttonBackground"), color: v("buttonText") }}>Explore courses <ArrowRight className="h-4 w-4" /></span>
              <span className="inline-flex items-center rounded-xl px-4 py-2.5 text-sm font-semibold text-white" style={{ background: v("primary") }}>Talk to us</span>
              <span className="inline-flex items-center rounded-xl border px-4 py-2.5 text-sm font-semibold" style={{ borderColor: v("border"), background: v("surface"), color: v("linkColor") }}>Hover: <span className="ml-1.5 inline-block h-3 w-6 rounded" style={{ background: v("buttonHover") }} /></span>
            </div>
          </section>

          <section className="grid gap-3 px-5 pb-8 @xl:grid-cols-2 @xl:px-8">
            {[["Full Stack Web Development", "6 months", "₹45,000"], ["Data Analytics with Python", "4 months", "₹32,000"]].map(([title, length, fee], i) => (
              <article key={title} className={`rounded-xl border p-4 ${i === 1 ? "hidden @xl:block" : ""}`} style={{ background: v("surface"), borderColor: v("border") }}>
                <span className="inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-[11px] font-semibold" style={{ background: v("primaryLight"), color: v("linkColor") }}><BookOpen className="h-3 w-3" /> Course</span>
                <h3 className="mt-2 text-base font-semibold">{title}</h3>
                <p className="mt-1 flex items-center gap-3 text-xs" style={{ color: v("textSecondary") }}>
                  <span className="inline-flex items-center gap-1"><Clock className="h-3 w-3" /> {length}</span>
                  <span className="inline-flex items-center gap-1"><Star className="h-3 w-3" style={{ color: v("accent") }} /> 4.8</span>
                </p>
                <div className="mt-3 flex items-center justify-between rounded-lg px-3 py-2" style={{ background: v("surfaceSecondary") }}>
                  <span className="text-sm font-bold">{fee}</span>
                  <span className="text-xs font-semibold underline" style={{ color: v("linkColor") }}>View details</span>
                </div>
              </article>
            ))}
          </section>

          <footer className="px-5 py-5 text-xs text-white/80 @xl:px-8" style={{ background: v("footerBackground") }}>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="font-semibold text-white">{name}</span>
              <span style={{ color: v("accentLight") }}>admissions@example.com</span>
            </div>
          </footer>
        </div>
      </div>
    </div>
  );
}
