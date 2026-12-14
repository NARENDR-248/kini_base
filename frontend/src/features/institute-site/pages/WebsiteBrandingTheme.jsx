import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import toast from "react-hot-toast";
import { Check, CheckCircle2, Copy, Eye, ImagePlus, Lock, Monitor, RotateCcw, ShieldAlert, Smartphone, Sparkles, Tablet, Undo2, XCircle } from "lucide-react";
import PageHeader from "@shared/components/PageHeader";
import { Card, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { lifecycleError } from "@shared/services/organizationLifecycleApi";
import { organizationWebsiteThemeApi } from "@shared/services/instituteSiteApi";
import { resolvePhotoUrl } from "@shared/services/profilePhotoService";
import { contrastReport, derivePalette, normalizeHex, TOKEN_LABELS, TOKENS } from "../theme/themeEngine";
import { extractLogoColors, suggestSeeds } from "../theme/logoPalette";
import { DEVICES, FONT_FAMILIES } from "../theme/themeStyle";
import { loadFonts } from "../theme/themeFonts";
import ThemePreview from "../theme/ThemePreview";

const DEFAULT_THEME = { mode: "default" };
const DEFAULT_TYPE = { combo: null, headingFont: "poppins", bodyFont: "inter", headingWeight: 700, bodyWeight: 400, baseSize: 16, scale: 1.25, lineHeight: 1.6, letterSpacing: 0 };
const SEEDS = [["primary", "Primary"], ["secondary", "Secondary"], ["accent", "Accent"]];
const TOKEN_GROUPS = [
  ["Brand", ["primary", "primaryHover", "primaryLight", "secondary", "accent", "accentLight"]],
  ["Surfaces", ["background", "surface", "surfaceSecondary", "border", "headerBackground", "footerBackground"]],
  ["Text & actions", ["textPrimary", "textSecondary", "linkColor", "buttonBackground", "buttonHover", "buttonText"]],
];
const SCALE_LABELS = { 1.125: "Compact (1.125)", 1.2: "Balanced (1.2)", 1.25: "Template (1.25)", 1.333: "Bold (1.333)" };
const input = "w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950";
const btn = "inline-flex items-center gap-2 rounded-xl border bg-white px-3 py-2.5 text-sm font-bold disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900";

const clean = (theme) => JSON.stringify(theme ?? DEFAULT_THEME);
const withPalette = (theme) => ({ ...theme, mode: "custom", colors: derivePalette(theme.seeds.primary, theme.seeds.secondary, theme.seeds.accent) });

function Locked({ children = "Included in higher plans" }) {
  return <span className="inline-flex items-center gap-1 rounded-full bg-slate-100 px-2 py-0.5 text-[11px] font-semibold text-slate-500 dark:bg-slate-800"><Lock className="h-3 w-3" /> {children}</span>;
}

function Swatch({ hex, size = "h-9 w-9", selected, onClick, label }) {
  const Tag = onClick ? "button" : "span";
  return (
    <Tag type={onClick ? "button" : undefined} onClick={onClick} title={label ?? hex} aria-label={label ?? hex} aria-pressed={onClick ? Boolean(selected) : undefined}
      className={`relative inline-grid ${size} shrink-0 place-items-center rounded-xl border border-black/10 ${selected ? "ring-2 ring-[#F59E0B] ring-offset-2 dark:ring-offset-slate-900" : ""}`}
      style={{ background: hex }}>
      {selected && <Check className="h-4 w-4 drop-shadow" style={{ color: "#fff", filter: "drop-shadow(0 0 1px #000)" }} />}
    </Tag>
  );
}

/** A colour row: swatch, hex (copy / edit / restore when allowed). */
function TokenRow({ token, value, derived, editable, error, onChange, onRestore }) {
  const [draft, setDraft] = useState(value);
  const [shown, setShown] = useState(value);
  if (shown !== value) { setShown(value); setDraft(value); }   // a new value from outside replaces the typed text
  const commit = () => { const hex = normalizeHex(draft); if (hex) onChange(hex); else setDraft(value); };
  const copy = () => navigator.clipboard?.writeText(value).then(() => toast.success(`${value} copied`), () => toast.error("Couldn't copy."));
  return (
    <div className="flex items-center gap-2.5 rounded-xl border border-slate-200 p-2 dark:border-slate-700">
      {editable ? (
        <label className="relative h-9 w-9 shrink-0 cursor-pointer overflow-hidden rounded-xl border border-black/10" style={{ background: value }}>
          <input type="color" value={value} onChange={(e) => onChange(e.target.value.toUpperCase())} aria-label={`${TOKEN_LABELS[token]} colour picker`} className="absolute inset-0 cursor-pointer opacity-0" />
        </label>
      ) : <Swatch hex={value} />}
      <div className="min-w-0 flex-1">
        <p className="truncate text-xs font-semibold text-slate-600 dark:text-slate-300">{TOKEN_LABELS[token]}</p>
        {editable
          ? <input value={draft} onChange={(e) => setDraft(e.target.value)} onBlur={commit} onKeyDown={(e) => e.key === "Enter" && commit()} aria-label={`${TOKEN_LABELS[token]} hex`} maxLength={7}
              className={`mt-0.5 w-full rounded-md border px-1.5 py-0.5 font-mono text-xs uppercase ${error ? "border-rose-400" : "border-transparent hover:border-slate-300 focus:border-slate-400"} bg-transparent outline-none`} />
          : <p className="font-mono text-xs uppercase text-slate-500">{value}</p>}
        {error && <p className="mt-0.5 text-[11px] font-medium text-rose-600">{error}</p>}
      </div>
      <button type="button" onClick={copy} className="rounded-lg p-1.5 text-slate-500 hover:bg-slate-100 dark:hover:bg-slate-800" aria-label={`Copy ${TOKEN_LABELS[token]} hex`}><Copy className="h-3.5 w-3.5" /></button>
      {editable && derived && value !== derived && (
        <button type="button" onClick={onRestore} className="rounded-lg p-1.5 text-slate-500 hover:bg-slate-100 dark:hover:bg-slate-800" aria-label={`Restore ${TOKEN_LABELS[token]} to ${derived}`} title={`Restore ${derived}`}><Undo2 className="h-3.5 w-3.5" /></button>
      )}
    </div>
  );
}

function Range({ label, value, min, max, step, unit = "", disabled, onChange, format = (x) => x }) {
  return (
    <label className="block text-sm">
      <span className="flex justify-between font-medium"><span>{label}</span><span className="font-mono text-xs text-slate-500">{format(value)}{unit}</span></span>
      <input type="range" min={min} max={max} step={step} value={value} disabled={disabled} onChange={(e) => onChange(Number(e.target.value))} className="mt-1 w-full accent-[#F59E0B] disabled:opacity-50" />
    </label>
  );
}

/**
 * Website Management → Branding & Theme. Colours come from the logo (read in this browser only), can be
 * previewed on desktop / tablet / mobile, saved as a draft and published separately from website content.
 * What can be edited depends on the plan; the server enforces it again.
 */
export default function WebsiteBrandingTheme() {
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [theme, setTheme] = useState(DEFAULT_THEME);
  const [extracted, setExtracted] = useState({ busy: false, colors: [], error: "", source: "" });
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState("");
  const [device, setDevice] = useState("desktop");
  const fileRef = useRef(null);

  const apply = (data) => { setState({ loading: false, error: "", data }); setTheme(data.draft ?? DEFAULT_THEME); setErrors({}); };
  const load = useCallback(() => organizationWebsiteThemeApi.get().then(apply,
    (e) => setState({ loading: false, error: lifecycleError(e, "Branding settings could not be loaded.").message, data: null })), []);
  useEffect(() => { load(); }, [load]);

  const logoSrc = state.data?.logoUrl ? resolvePhotoUrl(state.data.logoUrl) : "";

  const extract = useCallback(async (source, label) => {
    setExtracted((x) => ({ ...x, busy: true, error: "" }));
    try {
      const colors = await extractLogoColors(source);
      setExtracted({ busy: false, colors, error: colors.length ? "" : "No colours were found in this image.", source: label });
      return colors;
    } catch (e) {
      setExtracted({ busy: false, colors: [], error: e.message, source: label });
      return [];
    }
  }, []);

  // Read the saved logo's colours once (in this browser; nothing is uploaded for this).
  useEffect(() => {
    if (!logoSrc) return undefined;
    let alive = true;
    extractLogoColors(logoSrc).then(
      (colors) => alive && setExtracted({ busy: false, colors, error: colors.length ? "" : "No colours were found in your logo.", source: "Your logo" }),
      (e) => alive && setExtracted({ busy: false, colors: [], error: e.message, source: "Your logo" }));
    return () => { alive = false; };
  }, [logoSrc]);

  // Load every registry font once so the font pickers show real samples.
  useEffect(() => {
    const reg = state.data?.registry;
    if (reg) loadFonts([...reg.headingFonts.map((f) => [f.id, [600]]), ...reg.bodyFonts.map((f) => [f.id, [400]])]);
  }, [state.data?.registry]);

  const d = state.data;
  const canEdit = Boolean(d?.canEditPalette);
  const custom = theme.mode !== "default" && theme.colors;
  const derived = useMemo(() => (custom ? derivePalette(theme.seeds?.primary, theme.seeds?.secondary, theme.seeds?.accent) : null), [custom, theme.seeds]);
  const report = useMemo(() => (custom ? contrastReport(theme.colors) : []), [custom, theme.colors]);
  const failing = report.filter((r) => !r.ok);
  const dirty = d ? clean(theme) !== clean(d.draft) : false;
  const logoHexes = extracted.colors.map((c) => c.hex);

  const applyLogoTheme = (colors = extracted.colors) => {
    const seeds = suggestSeeds(colors);
    setTheme((t) => withPalette({ ...t, source: "logo", preset: null, seeds, logoPalette: colors.map((c) => c.hex), typography: t.mode === "default" ? null : t.typography }));
    setErrors({});
  };

  const setSeed = (key, hex) => setTheme((t) => {
    const seeds = { ...(t.seeds ?? {}), [key]: hex };
    const next = derivePalette(seeds.primary, seeds.secondary, seeds.accent);
    // Keep the colours the admin changed by hand (Professional and up); everything else follows the new seeds.
    const old = t.colors && t.seeds ? derivePalette(t.seeds.primary, t.seeds.secondary, t.seeds.accent) : {};
    const kept = canEdit && t.colors ? Object.fromEntries(TOKENS.filter((k) => t.colors[k] !== old[k]).map((k) => [k, t.colors[k]])) : {};
    return { ...t, mode: "custom", source: canEdit && !logoHexes.includes(hex) ? "manual" : (t.source ?? "logo"), seeds, colors: { ...next, ...kept }, logoPalette: t.logoPalette?.length ? t.logoPalette : logoHexes };
  });

  const setToken = (key, hex) => setTheme((t) => {
    const colors = { ...t.colors, [key]: hex };
    const base = derivePalette(t.seeds?.primary, t.seeds?.secondary, t.seeds?.accent);
    const generated = TOKENS.every((k) => colors[k] === base[k]);
    return { ...t, colors, source: generated ? (t.preset ? "preset" : t.source === "manual" ? "logo" : t.source) : "manual" };
  });
  const setType = (patch) => setTheme((t) => ({ ...t, typography: { ...(t.typography ?? DEFAULT_TYPE), ...patch } }));

  const applyPreset = (p) => setTheme((t) => withPalette({
    ...t, source: "preset", preset: p.id, seeds: { primary: p.primary, secondary: p.secondary, accent: p.accent },
    typography: { ...DEFAULT_TYPE, combo: p.combo, ...comboFonts(d, p.combo) },
  }));

  const run = async (key, action, success) => {
    setBusy(key);
    try {
      apply(await action());
      if (success) toast.success(success);
    } catch (e) {
      const { message, fieldErrors } = lifecycleError(e, "The theme could not be saved.");
      setErrors(fieldErrors || {});
      toast.error(message);
    } finally {
      setBusy("");
    }
  };

  const payload = () => (theme.mode === "default" ? DEFAULT_THEME : {
    mode: "custom", source: theme.source ?? "logo", preset: theme.preset ?? null, seeds: theme.seeds,
    logoPalette: theme.logoPalette ?? [], colors: canEdit ? theme.colors : {}, typography: theme.typography ?? null,
    radius: d?.canUseExtendedControls && Number.isFinite(theme.radius) ? theme.radius : null,
  });
  const save = () => run("save", () => organizationWebsiteThemeApi.saveDraft(payload(), d.version), "Theme draft saved. Visitors see it after you publish.");
  const publish = () => run("publish", () => organizationWebsiteThemeApi.publish(d.version), "Theme published to your website.");
  const restoreDefault = () => {
    if (!window.confirm("Go back to your template's own colours and fonts? This changes the draft; visitors see it after you publish.")) return;
    run("default", () => organizationWebsiteThemeApi.restoreDefault(d.version), "Draft restored to the template's default look.");
  };
  const resetToLogo = async () => {
    const colors = extracted.colors.length ? extracted.colors : logoSrc ? await extract(logoSrc, "Your logo") : [];
    if (!colors.length) { toast.error("Upload a logo first, then extract its colours."); return; }
    applyLogoTheme(colors);
    toast.success("Colours reset to your logo. Save the draft to keep them.");
  };
  const onFile = async (e) => {
    const file = e.target.files?.[0];
    e.target.value = "";
    if (!file) return;
    if (!/^image\/(png|jpe?g|webp|gif|svg\+xml)$/.test(file.type)) { toast.error("Choose a PNG, JPG, WEBP, GIF or SVG image."); return; }
    if (file.size > 5 * 1024 * 1024) { toast.error("Use an image under 5 MB."); return; }
    const colors = await extract(file, file.name);
    if (colors.length) applyLogoTheme(colors);
  };

  if (state.loading) return <div className="p-4"><LoadingPanel text="Loading branding…" /></div>;
  if (state.error) return <div className="p-4"><ErrorPanel message={state.error} onRetry={load} /></div>;

  const reg = d.registry;
  const t = theme.typography;
  const canPublish = !dirty && !busy && d.draft && (d.hasUnpublishedChanges || !d.published);
  const tierName = { basic: "Basic", professional: "Professional", enterprise: "Enterprise" }[d.tier];

  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <PageHeader title="Branding & Theme" subtitle="Colours and fonts for your public website, built from your logo. Saved as a draft until you publish."
        actions={<div className="flex flex-wrap gap-2">
          <a href="/organization/website/preview" target="_blank" rel="noopener noreferrer" className={btn}><Eye className="h-4 w-4" /> Full draft preview</a>
          <button type="button" onClick={save} disabled={!dirty || Boolean(busy) || failing.length > 0} title={failing.length ? "Fix the contrast problems first" : ""} className={btn}>{busy === "save" ? "Saving…" : "Save Draft"}</button>
          <button type="button" onClick={publish} disabled={!canPublish} title={dirty ? "Save your changes first" : ""}
            className="rounded-xl bg-[#F59E0B] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">{busy === "publish" ? "Publishing…" : "Publish Theme"}</button>
        </div>} />

      <div className={`flex flex-wrap items-start gap-2 rounded-2xl px-4 py-3 text-sm ${d.published && !d.hasUnpublishedChanges && !dirty ? "bg-emerald-50 text-emerald-800 dark:bg-emerald-500/10 dark:text-emerald-300" : "bg-amber-50 text-amber-900 dark:bg-amber-500/10 dark:text-amber-200"}`}>
        {d.published && !d.hasUnpublishedChanges && !dirty ? <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0" /> : <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0" />}
        <span className="flex-1">
          {d.published ? (d.published.mode === "default" ? "Visitors see your template's default look." : "Your custom theme is live.") : "No theme published yet; visitors see your template's default look."}
          {d.hasUnpublishedChanges && " You have a saved draft that isn't published."}
          {dirty && " You have unsaved changes."}
          {d.websiteStatus !== "Published" && " Your website itself isn't published yet."}
        </span>
        <span className="rounded-full bg-white/70 px-2.5 py-0.5 text-xs font-bold dark:bg-black/20">{tierName} plan</span>
      </div>

      <div className="grid gap-3 xl:grid-cols-[minmax(0,1fr)_minmax(0,1.05fr)]">
        <div className="min-w-0 space-y-3">
          <Card title="Logo colours" description="Colours are read from your logo in this browser; the image isn't sent anywhere for this.">
            <div className="flex flex-wrap items-center gap-4">
              <div className="grid h-20 w-20 shrink-0 place-items-center overflow-hidden rounded-2xl border border-slate-200 bg-[repeating-conic-gradient(#f1f5f9_0_25%,#fff_0_50%)] bg-[length:16px_16px] dark:border-slate-700">
                {logoSrc ? <img src={logoSrc} alt="Your logo" className="max-h-16 max-w-16 object-contain" /> : <ImagePlus className="h-6 w-6 text-slate-400" />}
              </div>
              <div className="min-w-0 flex-1 space-y-2">
                <div className="flex flex-wrap gap-2">
                  {extracted.busy ? <span className="text-sm text-slate-500">Reading colours…</span>
                    : extracted.colors.map((c) => <Swatch key={c.hex} hex={c.hex} label={`${c.hex} · ${Math.round(c.share * 100)}%`} />)}
                </div>
                {extracted.error && <p className="text-xs font-medium text-rose-600">{extracted.error}</p>}
                {!logoSrc && !extracted.colors.length && <p className="text-xs text-slate-500">No logo yet. Add one in Settings, or try an image here.</p>}
                <div className="flex flex-wrap gap-2">
                  <button type="button" onClick={() => fileRef.current?.click()} className={btn}><ImagePlus className="h-4 w-4" /> Try another image</button>
                  <input ref={fileRef} type="file" accept="image/png,image/jpeg,image/webp,image/gif,image/svg+xml" className="hidden" onChange={onFile} />
                  <button type="button" disabled={!extracted.colors.length} onClick={() => applyLogoTheme()} className="inline-flex items-center gap-2 rounded-xl bg-slate-900 px-3 py-2.5 text-sm font-bold text-white disabled:opacity-50 dark:bg-white dark:text-slate-900"><Sparkles className="h-4 w-4" /> Generate theme from logo</button>
                </div>
              </div>
            </div>
          </Card>

          {custom ? (
            <>
              <Card title="Main colours" description={canEdit ? "Pick from your logo or choose any colour. The rest of the palette follows these." : "Your plan builds the palette from your logo's colours."}>
                <div className="space-y-3">
                  {SEEDS.map(([key, label]) => (
                    <div key={key} className="flex flex-wrap items-center gap-3">
                      <span className="w-20 text-sm font-semibold">{label}</span>
                      <div className="flex flex-wrap gap-2">
                        {(theme.logoPalette?.length ? theme.logoPalette : logoHexes).map((hex) => (
                          <Swatch key={hex} hex={hex} size="h-8 w-8" selected={theme.seeds?.[key] === hex} onClick={() => setSeed(key, hex)} label={`${label}: ${hex}`} />
                        ))}
                      </div>
                      {canEdit ? (
                        <label className="ml-auto inline-flex items-center gap-2 text-xs text-slate-500">
                          <span className="relative h-8 w-8 overflow-hidden rounded-lg border border-black/10" style={{ background: theme.seeds?.[key] }}>
                            <input type="color" value={theme.seeds?.[key] ?? "#000000"} onChange={(e) => setSeed(key, e.target.value.toUpperCase())} aria-label={`${label} colour`} className="absolute inset-0 cursor-pointer opacity-0" />
                          </span>
                          <span className="font-mono uppercase">{theme.seeds?.[key]}</span>
                        </label>
                      ) : <span className="ml-auto font-mono text-xs uppercase text-slate-500">{theme.seeds?.[key]}</span>}
                      {errors[`seeds.${key}`] && <p className="w-full text-xs font-medium text-rose-600">{errors[`seeds.${key}`]}</p>}
                    </div>
                  ))}
                </div>
              </Card>

              <Card title="Palette" description={canEdit ? "Every colour used on your site. Click a swatch or hex to edit; ↺ restores the generated value." : "Generated from your logo and checked for readability."}
                action={canEdit ? null : <Locked>Editing on Professional</Locked>}>
                <div className="space-y-4">
                  {TOKEN_GROUPS.map(([group, keys]) => (
                    <div key={group}>
                      <p className="mb-2 text-xs font-bold uppercase tracking-wider text-slate-400">{group}</p>
                      <div className="grid gap-2 sm:grid-cols-2">
                        {keys.map((k) => (
                          <TokenRow key={k} token={k} value={theme.colors[k]} derived={derived?.[k]} editable={canEdit} error={errors[`colors.${k}`]}
                            onChange={(hex) => setToken(k, hex)} onRestore={() => setToken(k, derived[k])} />
                        ))}
                      </div>
                    </div>
                  ))}
                </div>
              </Card>

              <Card title="Readability (WCAG AA)" description="Text needs at least 4.5:1 contrast. Generated palettes always pass; edited colours are checked here and on the server.">
                <ul className="grid gap-1.5 sm:grid-cols-2">
                  {report.map((r) => (
                    <li key={r.label} className={`flex items-center gap-2 rounded-lg px-2.5 py-1.5 text-xs ${r.ok ? "bg-emerald-50 text-emerald-800 dark:bg-emerald-500/10 dark:text-emerald-300" : "bg-rose-50 text-rose-700 dark:bg-rose-500/10 dark:text-rose-300"}`}>
                      {r.ok ? <CheckCircle2 className="h-3.5 w-3.5 shrink-0" /> : <XCircle className="h-3.5 w-3.5 shrink-0" />}
                      <span className="grid h-5 w-8 shrink-0 place-items-center rounded text-[10px] font-bold" style={{ background: r.bg, color: r.fg }}>Aa</span>
                      <span className="min-w-0 flex-1 truncate">{r.label}</span>
                      <span className="font-mono">{r.ratio.toFixed(1)}:1</span>
                    </li>
                  ))}
                </ul>
              </Card>

              <Card title="Typography" description="Fonts for headings and text across your website."
                action={d.canEditTypography ? null : <Locked>Custom fonts on Professional</Locked>}>
                <div className="space-y-4">
                  <div role="radiogroup" aria-label="Font combination" className="grid gap-2 sm:grid-cols-2">
                    <button type="button" role="radio" aria-checked={!t} onClick={() => setTheme((x) => ({ ...x, typography: null }))}
                      className={`rounded-xl border p-3 text-left ${!t ? "border-[#F59E0B] ring-2 ring-[#F59E0B]/30" : "border-slate-200 dark:border-slate-700"}`}>
                      <span className="block text-sm font-bold">Template fonts</span>
                      <span className="block text-xs text-slate-500">Keep your design's own typefaces</span>
                    </button>
                    {reg.combos.map((c) => {
                      const on = t?.combo === c.id;
                      return (
                        <button key={c.id} type="button" role="radio" aria-checked={on} onClick={() => setType({ ...DEFAULT_TYPE, ...(d.canEditTypography ? pick(t) : {}), combo: c.id, headingFont: c.headingFont, bodyFont: c.bodyFont })}
                          className={`rounded-xl border p-3 text-left ${on ? "border-[#F59E0B] ring-2 ring-[#F59E0B]/30" : "border-slate-200 dark:border-slate-700"}`}>
                          <span className="block text-base font-semibold" style={{ fontFamily: `'${FONT_FAMILIES[c.headingFont]}'` }}>{FONT_FAMILIES[c.headingFont]}</span>
                          <span className="block text-xs text-slate-500" style={{ fontFamily: `'${FONT_FAMILIES[c.bodyFont]}'` }}>with {FONT_FAMILIES[c.bodyFont]} for body text</span>
                        </button>
                      );
                    })}
                  </div>
                  {errors["typography.combo"] && <p className="text-xs font-medium text-rose-600">{errors["typography.combo"]}</p>}

                  {d.canEditTypography && t && (
                    <div className="grid gap-4 rounded-xl border border-slate-200 p-3 sm:grid-cols-2 dark:border-slate-700">
                      <label className="block text-sm font-medium">Heading font
                        <select value={t.headingFont} onChange={(e) => setType({ headingFont: e.target.value, combo: null, headingWeight: fit(reg.headingFonts, e.target.value, t.headingWeight) })} className={`${input} mt-1`}>
                          {reg.headingFonts.map((f) => <option key={f.id} value={f.id}>{f.family}</option>)}
                        </select>
                      </label>
                      <label className="block text-sm font-medium">Body font
                        <select value={t.bodyFont} onChange={(e) => setType({ bodyFont: e.target.value, combo: null, bodyWeight: fit(reg.bodyFonts, e.target.value, t.bodyWeight) })} className={`${input} mt-1`}>
                          {reg.bodyFonts.map((f) => <option key={f.id} value={f.id}>{f.family}</option>)}
                        </select>
                      </label>
                      <label className="block text-sm font-medium">Heading weight
                        <select value={t.headingWeight} onChange={(e) => setType({ headingWeight: Number(e.target.value) })} className={`${input} mt-1`}>
                          {weights(reg.headingFonts, t.headingFont).map((w) => <option key={w} value={w}>{w}</option>)}
                        </select>
                      </label>
                      <label className="block text-sm font-medium">Body weight
                        <select value={t.bodyWeight} onChange={(e) => setType({ bodyWeight: Number(e.target.value) })} className={`${input} mt-1`}>
                          {weights(reg.bodyFonts, t.bodyFont).map((w) => <option key={w} value={w}>{w}</option>)}
                        </select>
                      </label>
                      <label className="block text-sm font-medium">Heading scale
                        <select value={t.scale} onChange={(e) => setType({ scale: Number(e.target.value) })} className={`${input} mt-1`}>
                          {reg.scales.map((s) => <option key={s} value={s}>{SCALE_LABELS[s] ?? s}</option>)}
                        </select>
                      </label>
                      <Range label="Body size" value={t.baseSize} min={14} max={18} step={0.5} unit="px" onChange={(baseSize) => setType({ baseSize })} />
                      <Range label="Line height" value={t.lineHeight} min={1.3} max={1.9} step={0.05} onChange={(lineHeight) => setType({ lineHeight })} format={(x) => x.toFixed(2)} />
                      <Range label="Heading letter spacing" value={t.letterSpacing} min={-0.02} max={0.05} step={0.005} unit="em" onChange={(letterSpacing) => setType({ letterSpacing })} format={(x) => x.toFixed(3)} />
                      {Object.entries(errors).filter(([k]) => k.startsWith("typography.") && k !== "typography.combo").map(([k, m]) => <p key={k} className="text-xs font-medium text-rose-600 sm:col-span-2">{m}</p>)}
                    </div>
                  )}
                </div>
              </Card>

              <Card title="Presets & extended controls" description="Ready-made palettes and corner style." action={d.canUsePresets ? null : <Locked>Enterprise</Locked>}>
                {d.canUsePresets ? (
                  <div className="space-y-4">
                    <div className="grid gap-2 sm:grid-cols-3 xl:grid-cols-5">
                      {reg.presets.map((p) => (
                        <button key={p.id} type="button" onClick={() => applyPreset(p)} aria-pressed={theme.preset === p.id}
                          className={`rounded-xl border p-2.5 text-left ${theme.preset === p.id ? "border-[#F59E0B] ring-2 ring-[#F59E0B]/30" : "border-slate-200 dark:border-slate-700"}`}>
                          <span className="flex gap-1">{[p.primary, p.secondary, p.accent].map((c) => <span key={c} className="h-5 flex-1 rounded" style={{ background: c }} />)}</span>
                          <span className="mt-1.5 block text-xs font-bold">{p.name}</span>
                        </button>
                      ))}
                    </div>
                    <Range label="Corner radius (buttons & cards)" value={Number.isFinite(theme.radius) ? theme.radius : 12} min={0} max={24} step={1} unit="px" onChange={(radius) => setTheme((x) => ({ ...x, radius }))} />
                    {Number.isFinite(theme.radius) && <button type="button" onClick={() => setTheme((x) => ({ ...x, radius: null }))} className="text-xs font-semibold text-slate-500 underline">Use the template's corners</button>}
                    {errors.preset && <p className="text-xs font-medium text-rose-600">{errors.preset}</p>}
                    {errors.radius && <p className="text-xs font-medium text-rose-600">{errors.radius}</p>}
                  </div>
                ) : <p className="text-sm text-slate-500">Theme presets and corner radius are part of the Enterprise plan.</p>}
              </Card>
            </>
          ) : (
            <Card title="Your template's default look" description="Your website uses the colours and fonts of its design. Generate a theme from your logo to make it yours.">
              <button type="button" disabled={!extracted.colors.length} onClick={() => applyLogoTheme()} className="inline-flex items-center gap-2 rounded-xl bg-[#F59E0B] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50"><Sparkles className="h-4 w-4" /> Generate theme from logo</button>
            </Card>
          )}

          <Card title="Reset" description="These change the draft only. Publish to show the result to visitors.">
            <div className="flex flex-wrap gap-2">
              <button type="button" onClick={resetToLogo} disabled={Boolean(busy)} className={btn}><RotateCcw className="h-4 w-4" /> Reset to Logo-Based Theme</button>
              <button type="button" onClick={restoreDefault} disabled={Boolean(busy) || (d.draft?.mode === "default" && !dirty)} className={`${btn} text-rose-600`}><Undo2 className="h-4 w-4" /> Restore Default Theme</button>
            </div>
          </Card>
        </div>

        <div className="min-w-0">
          <div className="space-y-3 xl:sticky xl:top-4">
            <Card title="Live preview" description={custom ? "Your unsaved changes, on a sample page." : "Your template's default colours."}
              action={
                <div role="radiogroup" aria-label="Preview device" className="inline-flex rounded-xl border border-slate-200 p-0.5 dark:border-slate-700">
                  {[["desktop", Monitor], ["tablet", Tablet], ["mobile", Smartphone]].map(([id, Icon]) => (
                    <button key={id} type="button" role="radio" aria-checked={device === id} onClick={() => setDevice(id)} aria-label={DEVICES[id].label} title={DEVICES[id].label}
                      className={`rounded-lg p-1.5 ${device === id ? "bg-slate-900 text-white dark:bg-white dark:text-slate-900" : "text-slate-500"}`}><Icon className="h-4 w-4" /></button>
                  ))}
                </div>
              }>
              <div className="rounded-xl bg-slate-100 p-3 dark:bg-slate-950">
                <ThemePreview theme={custom ? theme : null} device={device} logoUrl={logoSrc} name={d.organizationName || "Your Institute"} />
              </div>
            </Card>
          </div>
        </div>
      </div>
    </div>
  );
}

function weights(list, id) { return list.find((f) => f.id === id)?.weights ?? [400]; }
function fit(list, id, current) { const w = weights(list, id); return w.includes(current) ? current : w.reduce((a, b) => (Math.abs(b - current) < Math.abs(a - current) ? b : a)); }
function pick(t) { if (!t) return {}; const { headingWeight, bodyWeight, baseSize, scale, lineHeight, letterSpacing } = t; return { headingWeight, bodyWeight, baseSize, scale, lineHeight, letterSpacing }; }
function comboFonts(d, comboId) { const c = d?.registry?.combos.find((x) => x.id === comboId); return c ? { headingFont: c.headingFont, bodyFont: c.bodyFont } : {}; }
