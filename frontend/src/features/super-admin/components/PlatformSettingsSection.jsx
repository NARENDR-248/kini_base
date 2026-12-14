import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { Bell, Clock, Gauge, ImageUp, LifeBuoy, Loader2, Palette, Save, Settings2, Timer, Trash2, Undo2, Wrench, Zap } from "lucide-react";
import { ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { ColumnHeader, ListTable, Panel } from "./ListPageKit";
import { operationsError, platformSettingsApi } from "@shared/services/operationsApi";
import { usePlatformPermissions } from "@shared/hooks/useAccess";
import { duration } from "@shared/utils/operationsFormat";
import { platformLogoUrl, refreshPlatformLogo } from "@shared/hooks/usePlatformLogo";
import { refreshPlatformBranding } from "@shared/hooks/usePlatformTheme";
import BrandingThemeFields from "./BrandingThemeFields";

const LOGO_TYPES = ["image/png", "image/jpeg", "image/webp"]; // what the backend accepts (checked by file signature there)
const LOGO_MAX_BYTES = 2 * 1024 * 1024;

/** Resolves when the file decodes as an image, so a broken file is caught before upload. */
const decodes = (url) => new Promise((resolve) => {
  const img = new Image();
  img.onload = () => resolve(img.naturalWidth > 0 && img.naturalHeight > 0);
  img.onerror = () => resolve(false);
  img.src = url;
});

const DAYS = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
const PRIORITY_TONE = {
  Low: "bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300",
  Medium: "bg-blue-50 text-blue-700 dark:bg-blue-500/15 dark:text-blue-300",
  High: "bg-amber-50 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300",
  Critical: "bg-rose-50 text-rose-700 dark:bg-rose-500/15 dark:text-rose-300",
};
const ZONES = ["Asia/Kolkata", "Asia/Dubai", "Asia/Singapore", "Europe/London", "America/New_York", "UTC"];
const input = "h-11 w-full rounded-xl border border-slate-300 bg-white px-3 text-sm outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 disabled:bg-slate-50 disabled:text-slate-500 dark:border-slate-700 dark:bg-slate-950 dark:disabled:bg-slate-900";
const area = "w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 disabled:bg-slate-50 dark:border-slate-700 dark:bg-slate-950";
const label = "mb-1.5 block text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400";
const small = "h-10 rounded-xl border border-slate-300 bg-white px-2.5 text-sm outline-none focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 disabled:bg-slate-50 dark:border-slate-700 dark:bg-slate-950";

/** One Platform Settings tab. Read-only without settings.manage. */
export default function PlatformSettingsSection({ section }) {
  const [state, setState] = useState({ loading: true, error: "", all: null });
  const [form, setForm] = useState(null);
  const [sla, setSla] = useState(null);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState("");
  // A picked logo (or a removal) waits for Save; null = no logo change pending.
  const [pendingLogo, setPendingLogo] = useState(null); // { file, url } | { remove: true }
  const me = usePlatformPermissions("super-admin");
  const canManage = me.can("settings.manage");

  const apply = useCallback((all) => {
    setState({ loading: false, error: "", all });
    setForm(structuredClone(all[section]));
    setSla(all.slaPolicies.map((p) => ({ ...p })));
  }, [section]);

  const load = useCallback(() => platformSettingsApi.get().then(apply,
    (e) => setState({ loading: false, error: operationsError(e, "Settings could not be loaded.").message, all: null })), [apply]);

  useEffect(() => {
    // Load when the tab opens.
    load();
  }, [load]);

  useEffect(() => () => { if (pendingLogo?.url) URL.revokeObjectURL(pendingLogo.url); }, [pendingLogo]);

  if (state.error) return <Panel><ErrorPanel message={state.error} onRetry={load} /></Panel>;
  if (state.loading || !form) return <LoadingPanel text="Loading settings…" />;

  const set = (k, v) => setForm((f) => ({ ...f, [k]: v }));
  const setNested = (k, kk, v) => setForm((f) => ({ ...f, [k]: { ...f[k], [kk]: v } }));

  const save = async () => {
    setBusy("save");
    setErrors({});
    try {
      let stamp = state.all.stamps?.[section];
      if (section === "branding" && pendingLogo) {
        let all;
        try {
          all = pendingLogo.remove ? await platformSettingsApi.removeLogo() : await platformSettingsApi.uploadLogo(pendingLogo.file);
        } catch (e) {
          throw Object.assign(e ?? {}, { logoStep: true });
        }
        stamp = all.stamps?.branding;
        setPendingLogo(null);
        refreshPlatformLogo().catch(() => {});
      }
      apply(await platformSettingsApi.update(section, form, stamp));
      // Re-theme the Super Admin layout straight away (no reload needed).
      if (section === "branding") refreshPlatformBranding().catch(() => {});
      toast.success("Settings saved");
    } catch (e) {
      const d = operationsError(e, e?.logoStep ? "The logo could not be saved. Nothing was changed." : "The settings could not be saved.");
      setErrors(d.fieldErrors || {});
      toast.error(d.message);
    } finally {
      setBusy("");
    }
  };

  const saveSla = async () => {
    setBusy("sla");
    try {
      const policies = await platformSettingsApi.updateSla(sla);
      setSla(policies);
      toast.success("SLA targets saved. New and reprioritized tickets use them.");
    } catch (e) {
      toast.error(operationsError(e, "The SLA targets could not be saved.").message);
    } finally {
      setBusy("");
    }
  };

  const pickLogo = async (file) => {
    if (!file) return;
    if (!LOGO_TYPES.includes(file.type)) { toast.error("Use a PNG, JPG or WebP image."); return; }
    if (file.size > LOGO_MAX_BYTES) { toast.error("The logo must be 2 MB or smaller."); return; }
    const url = URL.createObjectURL(file);
    if (!(await decodes(url))) { URL.revokeObjectURL(url); toast.error("That file isn't a readable image."); return; }
    setPendingLogo({ file, url });
  };

  const err = (k) => (errors[k] ? <span className="mt-1 block text-xs text-rose-600">{errors[k]}</span> : null);
  const text = (k, title, props = {}) => (
    <label className={`block text-sm ${props.span ? "sm:col-span-2" : ""}`}>
      <span className={label}>{title}</span>
      <input value={form[k] ?? ""} disabled={!canManage} onChange={(e) => set(k, e.target.value)} className={input} {...props.input} />{err(k)}
    </label>
  );
  const check = (k, text, hint) => (
    <label className="flex items-start gap-3 rounded-xl border border-slate-200 p-3 text-sm dark:border-slate-700"><input type="checkbox" className="mt-0.5 h-4 w-4 accent-orange-500" disabled={!canManage} checked={Boolean(form[k])} onChange={(e) => set(k, e.target.checked)} />
      <span><span className="font-bold text-[#0B1F4D] dark:text-white">{text}</span>{hint && <span className="mt-0.5 block text-xs text-slate-500">{hint}</span>}</span></label>
  );
  const saveButton = canManage && (
    <button type="button" onClick={save} disabled={Boolean(busy)} className="inline-flex h-11 items-center gap-2 rounded-2xl bg-orange-500 px-4 text-sm font-bold text-white shadow-sm hover:bg-orange-600 disabled:opacity-60">
      {busy === "save" ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Save
    </button>
  );

  if (section === "general") return (
    <Panel title="General" Icon={Settings2} tone="blue" description="Shown to institutes on the support pages and used for platform emails and reports." action={saveButton}>
      <div className="grid gap-4 sm:grid-cols-2">
        {text("platformName", "Platform name *")}
        {text("supportEmail", "Support email", { input: { type: "email" } })}
        {text("supportPhone", "Support phone")}
        {text("website", "Website", { input: { placeholder: "www.pirnav.com" } })}
        {text("defaultCurrency", "Default currency *", { input: { maxLength: 3 } })}
        <label className="block text-sm"><span className={label}>Default time zone *</span>
          <select value={form.defaultTimeZone} disabled={!canManage} onChange={(e) => set("defaultTimeZone", e.target.value)} className={input}>
            {[...new Set([form.defaultTimeZone, ...ZONES])].map((z) => <option key={z} value={z}>{z}</option>)}</select>{err("defaultTimeZone")}</label>
        <label className="block text-sm sm:col-span-2"><span className={label}>Business address</span>
          <textarea rows={2} maxLength={500} disabled={!canManage} value={form.businessAddress} onChange={(e) => set("businessAddress", e.target.value)} className={area} /></label>
      </div>
    </Panel>
  );

  if (section === "support") return (
    <div className="space-y-5">
      <Panel title="Support desk" Icon={LifeBuoy} tone="violet" description="Ticket categories, defaults and the working calendar used for SLA due times." action={saveButton}>
        <div className="grid gap-4 sm:grid-cols-2">
          <label className="block text-sm sm:col-span-2"><span className={label}>Ticket categories (one per line) *</span>
            <textarea rows={6} disabled={!canManage} value={form.categories.join("\n")} onChange={(e) => set("categories", e.target.value.split("\n"))}
              className={area} />{err("categories")}</label>
          <label className="block text-sm"><span className={label}>Default priority</span>
            <select value={form.defaultPriority} disabled={!canManage} onChange={(e) => set("defaultPriority", e.target.value)} className={input}>
              {["Low", "Medium", "High", "Critical"].map((p) => <option key={p}>{p}</option>)}</select></label>
          <label className="block text-sm"><span className={label}>Maximum attachment size (MB)</span>
            <input type="number" min={1} max={20} disabled={!canManage} value={form.maxAttachmentMb} onChange={(e) => set("maxAttachmentMb", Number(e.target.value))} className={input} />{err("maxAttachmentMb")}</label>
          <label className="block text-sm"><span className={label}>Organizations can reopen resolved tickets for (days)</span>
            <input type="number" min={0} max={90} disabled={!canManage} value={form.organizationReopenDays} onChange={(e) => set("organizationReopenDays", Number(e.target.value))} className={input} /></label>
          <label className="block text-sm"><span className={label}>Mark tickets "at risk" this many minutes before due</span>
            <input type="number" min={0} max={1440} disabled={!canManage} value={form.escalation.warnBeforeDueMinutes} onChange={(e) => setNested("escalation", "warnBeforeDueMinutes", Number(e.target.value))} className={input} /></label>
          <label className="block text-sm"><span className={label}>Notify this platform role when a ticket is overdue</span>
            <input value={form.escalation.notifyRoleOnOverdue} disabled={!canManage} onChange={(e) => setNested("escalation", "notifyRoleOnOverdue", e.target.value.toUpperCase())} className={input} placeholder="PLATFORM_ADMIN" /></label>
          <fieldset className="sm:col-span-2"><legend className={label}>Business hours</legend>
            <div className="flex flex-wrap items-center gap-3">
              {DAYS.map((d, i) => <label key={d} className={`inline-flex h-10 cursor-pointer items-center gap-1.5 rounded-xl border px-3 text-sm font-semibold ${form.businessHours.days.includes(i) ? "border-orange-400 bg-orange-50 text-[#0B1F4D] dark:bg-orange-500/10 dark:text-white" : "border-slate-300 text-slate-600 dark:border-slate-700 dark:text-slate-300"}`}><input type="checkbox" className="h-4 w-4 accent-orange-500" disabled={!canManage} checked={form.businessHours.days.includes(i)}
                onChange={(e) => setNested("businessHours", "days", e.target.checked ? [...form.businessHours.days, i] : form.businessHours.days.filter((x) => x !== i))} />{d}</label>)}
              <input type="time" aria-label="Start" disabled={!canManage} value={form.businessHours.start} onChange={(e) => setNested("businessHours", "start", e.target.value)} className={small} />
              <span className="text-sm font-semibold text-slate-500">to</span>
              <input type="time" aria-label="End" disabled={!canManage} value={form.businessHours.end} onChange={(e) => setNested("businessHours", "end", e.target.value)} className={small} />
              <select aria-label="Time zone" disabled={!canManage} value={form.businessHours.timeZone} onChange={(e) => setNested("businessHours", "timeZone", e.target.value)} className={small}>
                {[...new Set([form.businessHours.timeZone, ...ZONES])].map((z) => <option key={z}>{z}</option>)}</select>
            </div>{err("businessHours")}{err("businessHours.days")}
          </fieldset>
        </div>
      </Panel>
      <Panel title="SLA targets" Icon={Timer} tone="orange" description="Proposed internal targets, not guaranteed service commitments."
        action={canManage && <button type="button" onClick={saveSla} disabled={Boolean(busy)} className="inline-flex h-11 items-center gap-2 rounded-2xl bg-orange-500 px-4 text-sm font-bold text-white shadow-sm hover:bg-orange-600 disabled:opacity-60">{busy === "sla" ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Save targets</button>}>
        <div className="-mx-5 border-y border-slate-100 dark:border-slate-800">
          <ListTable minWidth={720} head={<>
            <ColumnHeader label="Priority" Icon={Gauge} tone="text-[#0B1F4D] dark:text-white" />
            <ColumnHeader label="First response (minutes)" Icon={Zap} tone="text-blue-700 dark:text-blue-300" />
            <ColumnHeader label="Resolution (minutes)" Icon={Clock} tone="text-emerald-700 dark:text-emerald-300" />
            <ColumnHeader label="24×7" Icon={Timer} tone="text-orange-700 dark:text-orange-300" />
          </>}>
            {sla.map((p, i) => (
              <tr key={p.priority}>
                <td className="px-5 py-3"><span className={`rounded-full px-2.5 py-1 text-xs font-bold ${PRIORITY_TONE[p.priority] ?? "bg-slate-100 text-slate-700"}`}>{p.priority}</span></td>
                <td className="px-5 py-3"><span className="flex items-center gap-2"><input type="number" min={5} disabled={!canManage} aria-label={`${p.priority} first response`} value={p.firstResponseMinutes} onChange={(e) => setSla((s) => s.map((x, j) => (j === i ? { ...x, firstResponseMinutes: Number(e.target.value) } : x)))} className={`${small} w-28`} /> <span className="text-xs font-semibold text-slate-500">{duration(p.firstResponseMinutes)}</span></span></td>
                <td className="px-5 py-3"><span className="flex items-center gap-2"><input type="number" min={5} disabled={!canManage} aria-label={`${p.priority} resolution`} value={p.resolutionMinutes} onChange={(e) => setSla((s) => s.map((x, j) => (j === i ? { ...x, resolutionMinutes: Number(e.target.value) } : x)))} className={`${small} w-28`} /> <span className="text-xs font-semibold text-slate-500">{duration(p.resolutionMinutes)}</span></span></td>
                <td className="px-5 py-3"><input type="checkbox" className="h-4 w-4 accent-orange-500" disabled={!canManage} aria-label={`${p.priority} round the clock`} checked={p.roundTheClock} onChange={(e) => setSla((s) => s.map((x, j) => (j === i ? { ...x, roundTheClock: e.target.checked } : x)))} /></td>
              </tr>
            ))}
          </ListTable>
        </div>
        <ul className="mt-4 list-disc space-y-1 rounded-xl bg-slate-50 py-3 pl-8 pr-4 text-xs text-slate-600 dark:bg-slate-800/40 dark:text-slate-300">
          <li>The clock starts when a ticket is created (the resolution clock restarts when it's reopened).</li>
          <li>It pauses while a ticket is "Waiting for organization" and resumes when the organization replies; due times move forward by the paused working time.</li>
          <li>First response stops at the first public reply from support; resolution stops when the ticket is resolved. Only working hours count unless 24×7 is ticked.</li>
        </ul>
      </Panel>
    </div>
  );

  if (section === "notifications") return (
    <Panel title="Notifications" Icon={Bell} tone="green" description="Platform-wide switches. Each person can also turn individual events off in their notification preferences." action={saveButton}>
      <div className="grid gap-3 sm:grid-cols-2">
        {check("inAppEnabled", "In-app notifications", "Bell and notification centre for platform staff and institute admins.")}
        {check("emailEnabled", "Email notifications", "Queued and sent in the background with retries.")}
        {check("supportEmailToAssignee", "Email support staff about tickets", "New tickets, assignments, replies and overdue alerts.")}
        {check("supportEmailToOrganization", "Email institutes about ticket replies", "Sent to the ticket's contact email.")}
        <label className="block max-w-md pt-1 text-sm"><span className={label}>Renewal reminders (days before expiry, comma-separated)</span>
          <input value={form.renewalReminderDays.join(", ")} disabled={!canManage} onChange={(e) => set("renewalReminderDays", e.target.value.split(",").map((x) => Number(x.trim())).filter((x) => x > 0))} className={input} />
          <span className="mt-1 block text-xs text-slate-500">Used by the daily subscription reminder job (email and in-app, once per threshold).</span></label>
      </div>
    </Panel>
  );

  if (section === "branding") return (
    <Panel title="Branding" Icon={Palette} tone="violet" description="Used in the Super Admin layout, exported PDF reports and platform emails. Colours are suggested from the logo; you can change any of them." action={saveButton}>
      <div className="grid gap-4 sm:grid-cols-2">
        <div className="sm:col-span-2">
          <span className={label}>Platform logo</span>
          <div className="flex flex-wrap items-center gap-3">
            <span className="grid h-16 w-[200px] place-items-center overflow-hidden rounded-xl border border-slate-200 bg-white p-1.5 dark:border-slate-700">
              {pendingLogo?.url ? <img src={pendingLogo.url} alt="New platform logo preview" className="h-full w-full object-contain" />
                : state.all.branding.logoPath && !pendingLogo?.remove ? <img src={platformLogoUrl({ hasLogo: true, logoVersion: state.all.stamps?.branding })} alt="Platform logo" className="h-full w-full object-contain" />
                : <span className="px-2 text-center text-xs text-slate-500">No logo. The default PIRNAV logo is used.</span>}
            </span>
            {canManage && <label className="inline-flex h-10 cursor-pointer items-center gap-2 rounded-xl border border-slate-300 bg-white px-3 text-sm font-bold text-[#0B1F4D] hover:border-slate-400 focus-within:ring-2 focus-within:ring-blue-500/30 dark:border-slate-700 dark:bg-slate-900 dark:text-white"><ImageUp className="h-4 w-4" /> {state.all.branding.logoPath || pendingLogo?.url ? "Change" : "Upload"}
              <input type="file" accept={LOGO_TYPES.join(",")} disabled={Boolean(busy)} className="sr-only" onChange={(e) => { pickLogo(e.target.files?.[0]); e.target.value = ""; }} /></label>}
            {canManage && state.all.branding.logoPath && !pendingLogo && <button type="button" onClick={() => setPendingLogo({ remove: true })}
              className="inline-flex h-10 items-center gap-2 rounded-xl border border-rose-200 bg-white px-3 text-sm font-bold text-rose-600 hover:border-rose-300 dark:border-rose-500/40 dark:bg-slate-900"><Trash2 className="h-4 w-4" /> Remove</button>}
            {canManage && pendingLogo && <button type="button" onClick={() => setPendingLogo(null)} disabled={Boolean(busy)}
              className="inline-flex h-10 items-center gap-2 rounded-xl border border-slate-300 bg-white px-3 text-sm font-bold text-slate-700 hover:border-slate-400 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"><Undo2 className="h-4 w-4" /> Discard</button>}
          </div>
          <span className="mt-1.5 block text-xs text-slate-500" aria-live="polite">
            {pendingLogo ? <strong className="font-semibold text-amber-700 dark:text-amber-300">{pendingLogo.remove ? "The logo will be removed" : "Preview only"} — click Save to apply it.</strong>
              : "PNG, JPG or WebP, up to 2 MB. Shown in the Super Admin sidebar, exported PDF reports and platform emails."}
          </span>
        </div>
        <BrandingThemeFields form={form} setForm={setForm} canManage={canManage} err={err} classes={{ label, input }}
          isNewLogo={Boolean(pendingLogo?.url)}
          logoSrc={pendingLogo?.url || (state.all.branding.logoPath && !pendingLogo?.remove ? platformLogoUrl({ hasLogo: true, logoVersion: state.all.stamps?.branding }) : "")} />
        <label className="block text-sm sm:col-span-2"><span className={label}>Footer text</span>
          <input value={form.footerText} maxLength={300} disabled={!canManage} onChange={(e) => set("footerText", e.target.value)} className={input} /></label>
      </div>
    </Panel>
  );

  return (
    <Panel title="Maintenance notice" Icon={Wrench} tone="orange" description="Shows a banner to every signed-in user. It never blocks access; there is no maintenance lockout." action={saveButton}>
      <div className="grid gap-4 sm:grid-cols-2">
        <div className="sm:col-span-2">{check("noticeEnabled", "Show the maintenance notice")}</div>
        <label className="block text-sm sm:col-span-2"><span className={label}>Message</span>
          <textarea rows={3} maxLength={500} disabled={!canManage} value={form.message} onChange={(e) => set("message", e.target.value)} className={area} />{err("message")}</label>
        <label className="block text-sm"><span className={label}>Maintenance starts (shown in the banner)</span>
          <input type="datetime-local" disabled={!canManage} value={form.startsAt ? toLocal(form.startsAt) : ""} onChange={(e) => set("startsAt", e.target.value ? new Date(e.target.value).toISOString() : null)} className={input} /></label>
        <label className="block text-sm"><span className={label}>Hide the banner after</span>
          <input type="datetime-local" disabled={!canManage} value={form.endsAt ? toLocal(form.endsAt) : ""} onChange={(e) => set("endsAt", e.target.value ? new Date(e.target.value).toISOString() : null)} className={input} />{err("endsAt")}</label>
      </div>
    </Panel>
  );
}

function toLocal(iso) {
  const d = new Date(iso);
  return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
}
