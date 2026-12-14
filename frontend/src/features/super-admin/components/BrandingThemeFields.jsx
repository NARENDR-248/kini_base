import { useEffect, useState } from "react";
import { AlertTriangle, Bell, Check, Loader2, Sparkles, Wand2 } from "lucide-react";
import { contrast, extractLogoColors, isHex, suggestTheme, themeVariables } from "@shared/theme/platformTheme";

const FIELDS = [
  { key: "primaryColor", title: "Primary colour", hint: "Active menu, buttons, links", required: true },
  { key: "secondaryColor", title: "Secondary colour", hint: "Sidebar background, selected tabs", required: true },
  { key: "accentColor", title: "Accent colour", hint: "Header accent, highlights" },
  { key: "backgroundColor", title: "Background colour", hint: "Page behind the cards" },
];
const SUGGESTION_KEYS = FIELDS.map((f) => f.key);

/** Where the colours apply, and what the preview shows. The defaults are the Super Admin layout's. */
const SUPER_ADMIN_TARGET = {
  applyKey: "applyToSuperAdmin",
  applyTitle: "Apply these colours to the Super Admin layout",
  applyHint: "Sidebar, header, buttons, tabs and links for platform staff. Institute portals and websites keep their own branding.",
  preview: {
    section: "Platform",
    items: ["Dashboard", "Organizations", "Platform Payments", "Support Tickets", "Settings"],
    active: "Settings",
    crumb: "Settings › Platform Settings",
    tabs: ["General", "Branding", "Payment"],
    activeTab: "Branding",
    avatar: "SA",
    body: "Platform-wide configuration.",
  },
};

/**
 * Reads the logo's colours whenever the logo changes. `logoSrc` is a blob URL for a newly picked logo or the
 * saved logo's URL. Calls `onSuggest(theme)` for a newly picked logo so the colours follow it automatically.
 */
function useLogoPalette(logoSrc, isNewLogo, onSuggest) {
  const [result, setResult] = useState({ src: "", status: "idle", colors: [], suggestion: null });

  useEffect(() => {
    if (!logoSrc) return undefined;
    let alive = true;
    // Saved logos come from the API origin: a distinct URL avoids reusing a cached non-CORS copy.
    const src = isNewLogo ? logoSrc : `${logoSrc}${logoSrc.includes("?") ? "&" : "?"}palette=1`;
    Promise.resolve()
      .then(() => { if (alive) setResult({ src: logoSrc, status: "loading", colors: [], suggestion: null }); })
      .then(() => extractLogoColors(src))
      .then((colors) => {
        if (!alive) return;
        const suggestion = suggestTheme(colors);
        setResult({ src: logoSrc, status: suggestion ? "done" : "empty", colors, suggestion });
        if (suggestion && isNewLogo) onSuggest(suggestion);
      }, () => { if (alive) setResult({ src: logoSrc, status: "error", colors: [], suggestion: null }); });
    return () => { alive = false; };
    // onSuggest is a fresh closure every render; the logo is what matters.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [logoSrc, isNewLogo]);

  return logoSrc && result.src === logoSrc ? result : { status: logoSrc ? "loading" : "idle", colors: [], suggestion: null };
}

/** Branding colours: suggestions from the logo, manual overrides, contrast checks and a layout preview. */
export default function BrandingThemeFields({ form, setForm, canManage, logoSrc, isNewLogo, err, classes, target = SUPER_ADMIN_TARGET }) {
  const applySuggestion = (theme) => setForm((f) => ({ ...f, ...theme, [target.applyKey]: true }));
  const palette = useLogoPalette(logoSrc, isNewLogo, applySuggestion);
  const set = (k, v) => setForm((f) => ({ ...f, [k]: v }));
  const matchesSuggestion = palette.suggestion && SUGGESTION_KEYS.every((k) => String(form[k] ?? "").toUpperCase() === palette.suggestion[k]);

  return (
    <div className="space-y-5 sm:col-span-2">
      <section aria-label="Colours from the logo" className="rounded-2xl border border-slate-200 bg-slate-50/70 p-4 dark:border-slate-700 dark:bg-slate-800/40">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <p className="flex items-center gap-2 text-sm font-bold text-[#0B1F4D] dark:text-white"><Sparkles className="h-4 w-4 text-violet-500" aria-hidden="true" /> Colours from the logo</p>
          {canManage && palette.suggestion && (
            matchesSuggestion
              ? <span className="inline-flex items-center gap-1.5 text-xs font-semibold text-emerald-700 dark:text-emerald-300"><Check className="h-4 w-4" aria-hidden="true" /> Using the suggested colours</span>
              : <button type="button" onClick={() => applySuggestion(palette.suggestion)} className="inline-flex h-9 items-center gap-2 rounded-xl border border-slate-300 bg-white px-3 text-sm font-bold text-[#0B1F4D] hover:border-slate-400 dark:border-slate-600 dark:bg-slate-900 dark:text-white"><Wand2 className="h-4 w-4" aria-hidden="true" /> Use suggested colours</button>
          )}
        </div>
        <div className="mt-3" aria-live="polite">
          {palette.status === "idle" && <p className="text-xs text-slate-500">Upload a logo to get colour suggestions. You can still pick colours by hand below.</p>}
          {palette.status === "loading" && <p className="flex items-center gap-2 text-xs text-slate-500"><Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> Reading the logo's colours…</p>}
          {palette.status === "error" && <p className="flex items-center gap-2 text-xs text-amber-700 dark:text-amber-300"><AlertTriangle className="h-4 w-4" aria-hidden="true" /> The logo's colours couldn't be read. Pick the colours by hand below.</p>}
          {palette.status === "empty" && <p className="text-xs text-slate-500">This logo has no usable colours (it's white or transparent). Pick the colours by hand below.</p>}
          {palette.status === "done" && (
            <div className="space-y-3">
              <div>
                <p className="mb-1.5 text-[11px] font-bold uppercase tracking-wide text-slate-500">Dominant colours</p>
                <ul className="flex flex-wrap gap-2">
                  {palette.colors.map((c) => (
                    <li key={c.hex} className="flex items-center gap-2 rounded-lg border border-slate-200 bg-white py-1 pl-1 pr-2.5 text-xs font-semibold text-slate-700 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200">
                      <span className="h-6 w-6 rounded-md border border-black/10" style={{ background: c.hex }} aria-hidden="true" />{c.hex}<span className="font-normal text-slate-400">{Math.round(c.share * 100)}%</span>
                    </li>
                  ))}
                </ul>
              </div>
              <div>
                <p className="mb-1.5 text-[11px] font-bold uppercase tracking-wide text-slate-500">Suggested theme</p>
                <ul className="grid gap-2 sm:grid-cols-4">
                  {FIELDS.map((f) => (
                    <li key={f.key} className="flex items-center gap-2 rounded-lg border border-slate-200 bg-white p-1.5 text-xs dark:border-slate-700 dark:bg-slate-900">
                      <span className="h-8 w-8 shrink-0 rounded-md border border-black/10" style={{ background: palette.suggestion[f.key] }} aria-hidden="true" />
                      <span><span className="block font-bold text-slate-700 dark:text-slate-200">{f.title.replace(" colour", "")}</span><span className="text-slate-500">{palette.suggestion[f.key]}</span></span>
                    </li>
                  ))}
                </ul>
              </div>
            </div>
          )}
        </div>
      </section>

      <div className="grid gap-4 sm:grid-cols-2">
        {FIELDS.map((f) => <ColourField key={f.key} field={f} value={form[f.key] ?? ""} onChange={(v) => set(f.key, v)} disabled={!canManage} err={err} classes={classes} />)}
      </div>

      <label className="flex items-start gap-3 rounded-xl border border-slate-200 p-3 text-sm dark:border-slate-700">
        <input type="checkbox" className="mt-0.5 h-4 w-4" disabled={!canManage} checked={Boolean(form[target.applyKey])} onChange={(e) => set(target.applyKey, e.target.checked)} />
        <span><span className="font-bold text-[#0B1F4D] dark:text-white">{target.applyTitle}</span>
          <span className="mt-0.5 block text-xs text-slate-500">{target.applyHint}</span></span>
      </label>

      <ThemePreview form={form} logoSrc={logoSrc} applied={Boolean(form[target.applyKey])} preview={target.preview} />
    </div>
  );
}

function ContrastBadge({ bg }) {
  if (!isHex(bg)) return null;
  const white = contrast(bg, "#FFFFFF");
  const dark = contrast(bg, "#0F172A");
  const text = white >= dark ? "#FFFFFF" : "#0F172A";
  const ratio = Math.max(white, dark);
  return (
    <span className="inline-flex shrink-0 items-center gap-1.5 text-[11px] font-semibold text-slate-500" title="Text colour chosen automatically for contrast">
      <span className="grid h-6 w-8 place-items-center rounded-md border border-black/10 text-[11px] font-bold" style={{ background: bg, color: text }}>Aa</span>
      {ratio.toFixed(1)}:1 {ratio >= 4.5 ? "" : <span className="text-amber-600">low</span>}
    </span>
  );
}

function ColourField({ field, value, onChange, disabled, err, classes }) {
  const valid = isHex(value);
  return (
    <label className="block text-sm">
      <span className={classes.label}>{field.title}{field.required ? " *" : ""}</span>
      <span className="flex items-center gap-2">
        <input type="color" disabled={disabled} value={valid ? value.toLowerCase() : "#ffffff"} onChange={(e) => onChange(e.target.value.toUpperCase())}
          className="h-11 w-14 shrink-0 cursor-pointer rounded-xl border border-slate-300 bg-white p-1 dark:border-slate-700" aria-label={`${field.title} picker`} />
        <input value={value} disabled={disabled} onChange={(e) => onChange(e.target.value.trim())} className={classes.input} maxLength={7}
          placeholder={field.required ? "#000000" : "Optional"} aria-invalid={value !== "" && !valid} />
        <ContrastBadge bg={value} />
      </span>
      <span className="mt-1 block text-xs text-slate-500">{field.hint}</span>
      {value !== "" && !valid ? <span className="mt-1 block text-xs text-rose-600">Use a 6-digit hex colour like #1F96B5.</span> : err(field.key)}
    </label>
  );
}

/** A small, self-contained copy of the portal's sidebar and header in the chosen colours. */
function ThemePreview({ form, logoSrc, applied, preview }) {
  const vars = themeVariables(form);
  if (!vars) {
    return <p className="rounded-xl border border-dashed border-slate-300 p-4 text-sm text-slate-500 dark:border-slate-700">Enter valid primary and secondary colours to see the preview.</p>;
  }
  const v = (name) => `var(${name})`;
  return (
    <figure aria-label="Theme preview" className="overflow-hidden rounded-2xl border border-slate-200 shadow-sm dark:border-slate-700" style={vars}>
      <figcaption className="border-b border-slate-200 bg-white px-4 py-2 text-[11px] font-bold uppercase tracking-wide text-slate-500 dark:border-slate-700 dark:bg-slate-900">
        Preview{applied ? "" : " (not applied: the switch above is off)"}
      </figcaption>
      <div className="flex min-h-[300px]">
        <div className="hidden w-[190px] shrink-0 flex-col sm:flex" style={{ background: v("--pb-sidebar"), color: v("--pb-on-sidebar") }}>
          <div className="grid h-16 place-items-center border-b bg-white px-3" style={{ borderColor: v("--pb-sidebar-border") }}>
            {logoSrc ? <img src={logoSrc} alt="" className="max-h-11 max-w-full object-contain" /> : <span className="text-sm font-extrabold text-slate-700">Your logo</span>}
          </div>
          <p className="px-5 pb-1 pt-4 text-[10px] font-bold uppercase tracking-[0.16em]">{preview.section}</p>
          <ul className="space-y-1 px-2.5">
            {preview.items.map((label) => {
              const active = label === preview.active;
              return (
                <li key={label} className="rounded-lg px-3 py-2 text-[13px] font-semibold"
                  style={active ? { background: v("--pb-active"), color: v("--pb-on-active") } : { color: v("--pb-on-sidebar-muted") }}>{label}</li>
              );
            })}
          </ul>
        </div>
        <div className="flex min-w-0 flex-1 flex-col" style={{ background: v("--pb-background") }}>
          <div className="flex h-14 items-center justify-between gap-3 bg-white px-4" style={{ boxShadow: `inset 0 -3px 0 ${vars["--pb-accent"]}` }}>
            <span className="truncate text-sm font-semibold text-slate-600">{preview.crumb}</span>
            <span className="flex items-center gap-3">
              <Bell className="h-4 w-4 text-slate-500" aria-hidden="true" />
              <span className="grid h-8 w-8 place-items-center rounded-full border-2 text-xs font-bold" style={{ background: v("--pb-accent"), color: v("--pb-on-accent"), borderColor: v("--pb-secondary") }}>{preview.avatar}</span>
            </span>
          </div>
          <div className="space-y-4 p-4">
            <div className="flex flex-wrap gap-1.5 rounded-xl bg-white p-1.5">
              {preview.tabs.map((t) => (
                <span key={t} className="rounded-lg px-3 py-1.5 text-xs font-bold"
                  style={t === preview.activeTab ? { background: v("--pb-secondary"), color: v("--pb-on-secondary") } : { color: "#0B1F4D" }}>{t}</span>
              ))}
            </div>
            <div className="rounded-xl bg-white p-4 text-sm text-slate-600">
              <p>{preview.body} <span className="font-semibold underline underline-offset-2" style={{ color: v("--pb-link") }}>View audit log</span></p>
              <span className="mt-3 inline-flex rounded-xl px-4 py-2 text-sm font-bold" style={{ background: v("--pb-primary"), color: v("--pb-on-primary") }}>Save</span>
            </div>
          </div>
        </div>
      </div>
    </figure>
  );
}
