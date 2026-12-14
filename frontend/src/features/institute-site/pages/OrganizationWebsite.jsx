import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { CheckCircle2, ExternalLink, Eye, Globe, ImagePlus, Inbox, Lock, ShieldAlert, Trash2, UploadCloud } from "lucide-react";
import PageHeader from "@shared/components/PageHeader";
import { Card, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { lifecycleError } from "@shared/services/organizationLifecycleApi";
import { organizationWebsiteApi } from "@shared/services/instituteSiteApi";
import { resolvePhotoUrl } from "@shared/services/profilePhotoService";
import { MentorsCard, TestimonialsCard } from "../components/WebsitePeoplePanels";
import { ContactUsCard, GetInTouchCard } from "../components/WebsiteContactCards";
import { contactForm } from "../websiteContactForm";

const toForm = (d) => ({
  template: d.draft.template ?? "",
  tagline: d.draft.tagline ?? "",
  about: d.draft.about ?? "",
  showBatches: d.draft.showBatches !== false,
  showHowToJoin: d.draft.showHowToJoin !== false,
  showPhone: d.draft.showPhone !== false,
  showEmail: d.draft.showEmail !== false,
  showAddress: d.draft.showAddress !== false,
  seoTitle: d.draft.seoTitle ?? "",
  seoDescription: d.draft.seoDescription ?? "",
  ...contactForm(d.draft),
});

const input = "w-full rounded-xl border border-slate-300 px-3 py-2.5 text-sm dark:border-slate-700 dark:bg-slate-950";

function Toggle({ label, checked, onChange }) {
  return (
    <label className="flex cursor-pointer items-center justify-between gap-3 rounded-xl border border-slate-200 px-4 py-3 text-sm dark:border-slate-700">
      <span className="font-medium">{label}</span>
      <input type="checkbox" checked={checked} onChange={(e) => onChange(e.target.checked)} className="h-5 w-5 accent-[#0B1F4D]" />
    </label>
  );
}

function Count({ value, max }) {
  return <span className={`text-xs ${value.length > max ? "text-rose-600" : "text-slate-400"}`}>{value.length}/{max}</span>;
}

/**
 * Institute Admin → Website (Phase 6C). Edits change a draft; "Preview draft" shows it; "Publish" makes it
 * what visitors see. Plan features decide the designs, the banner and the search settings (checked on the server).
 */
export default function OrganizationWebsite() {
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [form, setForm] = useState(null);
  const [errors, setErrors] = useState({});
  const [slug, setSlug] = useState("");
  const [busy, setBusy] = useState("");

  const apply = (data) => { setState({ loading: false, error: "", data }); setForm(toForm(data)); setErrors({}); };
  const load = useCallback(() => organizationWebsiteApi.get().then(apply,
    (e) => setState({ loading: false, error: lifecycleError(e, "Website settings could not be loaded.").message, data: null })), []);
  useEffect(() => { load(); }, [load]);

  const run = async (key, action, success) => {
    setBusy(key);
    try {
      apply(await action());
      if (success) toast.success(success);
      return true;
    } catch (e) {
      const { message, fieldErrors } = lifecycleError(e, "The change could not be saved.");
      setErrors(fieldErrors || {});
      toast.error(message);
      return false;
    } finally {
      setBusy("");
    }
  };

  if (state.loading) return <div className="p-4"><LoadingPanel text="Loading your website…" /></div>;
  if (state.error) return <div className="p-4"><ErrorPanel message={state.error} onRetry={load} /></div>;
  const d = state.data;
  const set = (key) => (value) => setForm((f) => ({ ...f, [key]: value }));
  const dirty = JSON.stringify(form) !== JSON.stringify(toForm(d));
  const url = d.slug ? `${window.location.origin}/institute/${d.slug}` : null;
  const save = () => run("save", () => organizationWebsiteApi.saveDraft({ ...form, concurrencyStamp: d.concurrencyStamp }), "Draft saved. Publish to show it to visitors.");

  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <PageHeader title="Website" subtitle="Your institute's public website. Changes are saved as a draft until you publish."
        actions={<div className="flex flex-wrap gap-2">
          <a href="/organization/website/enquiries" className="inline-flex items-center gap-2 rounded-xl border bg-white px-3 py-2.5 text-sm font-bold dark:border-slate-700 dark:bg-slate-900"><Inbox className="h-4 w-4" /> Enquiries</a>
          <a href="/organization/website/preview" target="_blank" rel="noopener noreferrer" title={dirty ? "The preview shows your last saved draft. Save to include your latest changes." : "Opens your saved draft"} className="inline-flex items-center gap-2 rounded-xl border bg-white px-3 py-2.5 text-sm font-bold dark:border-slate-700 dark:bg-slate-900"><Eye className="h-4 w-4" /> Preview draft</a>
          {d.status === "Published" && <button type="button" disabled={Boolean(busy)} onClick={() => run("unpublish", organizationWebsiteApi.unpublish, "Website unpublished. Visitors no longer see it.")} className="rounded-xl border bg-white px-3 py-2.5 text-sm font-bold text-rose-600 disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900">Unpublish</button>}
          <button type="button" disabled={Boolean(busy) || dirty || !d.slug || d.status === "Offline"} title={dirty ? "Save your changes first" : !d.slug ? "Choose a website address first" : ""}
            onClick={() => run("publish", organizationWebsiteApi.publish, "Website published.")}
            className="rounded-xl bg-[#F59E0B] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">{busy === "publish" ? "Publishing…" : d.status === "Published" ? "Publish changes" : "Publish website"}</button>
        </div>} />

      <div className={`flex flex-wrap items-start gap-2 rounded-2xl px-4 py-3 text-sm ${d.live ? "bg-emerald-50 text-emerald-800 dark:bg-emerald-500/10 dark:text-emerald-300" : "bg-amber-50 text-amber-900 dark:bg-amber-500/10 dark:text-amber-200"}`}>
        {d.live ? <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0" /> : <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0" />}
        <span className="flex-1">
          {d.live ? <>Live at <a href={url} target="_blank" rel="noopener noreferrer" className="font-semibold underline">{url}</a>.</> : d.notLiveReason}
          {d.hasUnpublishedChanges && " You have saved changes that aren't published yet."}
          {dirty && " You have unsaved changes: save the draft to see them in the preview."}
        </span>
      </div>

      <Card title="Website address" description={d.slug ? "Your address is set. To change it, ask Kini EduHub support; the old address will keep working." : "Choose it once: 3 to 30 lowercase letters, numbers or hyphens."}>
        {d.slug ? (
          <p className="flex items-center gap-2 text-sm"><Globe className="h-4 w-4 text-slate-500" /> <span className="font-mono">/institute/{d.slug}</span>
            {url && <a href={url} target="_blank" rel="noopener noreferrer" className="text-blue-600"><ExternalLink className="h-4 w-4" /></a>}</p>
        ) : (
          <form className="flex flex-wrap items-start gap-2" onSubmit={(e) => { e.preventDefault(); run("slug", () => organizationWebsiteApi.setAddress(slug), "Website address saved."); }}>
            <label className="flex min-w-[260px] flex-1 items-center rounded-xl border border-slate-300 bg-white text-sm dark:border-slate-700 dark:bg-slate-950">
              <span className="border-r border-slate-200 px-3 py-2.5 text-slate-500 dark:border-slate-700">/institute/</span>
              <input value={slug} onChange={(e) => setSlug(e.target.value.toLowerCase())} maxLength={30} aria-label="Website address" className="min-w-0 flex-1 bg-transparent px-3 py-2.5 outline-none" placeholder="your-institute" />
            </label>
            <button type="submit" disabled={Boolean(busy) || slug.trim().length < 3} className="rounded-xl bg-slate-900 px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50 dark:bg-white dark:text-slate-900">Save address</button>
            {errors.slug && <p className="w-full text-xs font-medium text-rose-600">{errors.slug}</p>}
          </form>
        )}
      </Card>

      <Card title="Design" description="Designs your plan includes can be selected. The change shows to visitors after you publish.">
        <div role="radiogroup" aria-label="Website design" className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
          {d.templates.map((t) => {
            const selected = form.template === t.id;
            return (
              <button key={t.id} type="button" role="radio" aria-checked={selected} disabled={!t.available} onClick={() => set("template")(t.id)}
                className={`overflow-hidden rounded-xl border text-left transition disabled:cursor-not-allowed ${selected ? "border-[#F59E0B] ring-2 ring-[#F59E0B]/40" : "border-slate-200 hover:border-slate-300 dark:border-slate-700"} ${t.available ? "" : "opacity-60"}`}>
                <span className="relative block aspect-[16/10] bg-slate-100">
                  <img src={t.previewImage} alt="" width="640" height="400" loading="lazy" className="h-full w-full object-cover object-top" />
                  {!t.available && <span className="absolute inset-0 grid place-items-center bg-white/50"><Lock className="h-5 w-5 text-slate-600" /></span>}
                  {selected && <span aria-hidden="true" className="absolute right-2 top-2 inline-flex items-center gap-1 rounded-full bg-[#F59E0B] px-2.5 py-0.5 text-[11px] font-bold text-white"><CheckCircle2 className="h-3.5 w-3.5" aria-hidden="true" /> Selected</span>}
                </span>
                <span className="block p-3">
                  <span className="block text-sm font-bold">{t.name}</span>
                  <span className="block text-xs text-slate-500">{t.available ? t.description : "Not included in your plan"}</span>
                </span>
              </button>
            );
          })}
        </div>
        {errors.template && <p className="mt-2 text-xs font-medium text-rose-600">{errors.template}</p>}
      </Card>

      <Card title="Content" description="Shown on your website. Your courses, fees and batches come from your course and batch settings.">
        <div className="space-y-4">
          <label className="block text-sm">
            <span className="mb-1 flex justify-between font-bold">Headline <Count value={form.tagline} max={120} /></span>
            <input value={form.tagline} onChange={(e) => set("tagline")(e.target.value)} className={input} placeholder="e.g. Job-ready software skills in Mysuru" />
            {errors.tagline && <span className="text-xs text-rose-600">{errors.tagline}</span>}
          </label>
          <label className="block text-sm">
            <span className="mb-1 flex justify-between font-bold">About your institute <Count value={form.about} max={1500} /></span>
            <textarea value={form.about} onChange={(e) => set("about")(e.target.value)} rows={4} className={input} placeholder="Who you teach, how you teach, what makes you different." />
            {errors.about && <span className="text-xs text-rose-600">{errors.about}</span>}
          </label>
          <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
            <Toggle label="Show upcoming batches" checked={form.showBatches} onChange={set("showBatches")} />
            <Toggle label="Show “How to join”" checked={form.showHowToJoin} onChange={set("showHowToJoin")} />
            <Toggle label="Show phone number" checked={form.showPhone} onChange={set("showPhone")} />
            <Toggle label="Show email address" checked={form.showEmail} onChange={set("showEmail")} />
            <Toggle label="Show address" checked={form.showAddress} onChange={set("showAddress")} />
          </div>
        </div>
      </Card>

      <GetInTouchCard form={form} set={set} errors={errors} />
      <ContactUsCard form={form} set={set} errors={errors} />

      <Card title="Banner image" description={d.canUseBanner ? "A wide photo for the top of your website (PNG, JPG or WebP, up to 3 MB). The Tech Academy design doesn't use one." : "Included in plans with advanced website customization."}>
        {d.canUseBanner ? (
          <div className="flex flex-wrap items-center gap-4">
            {d.draft.bannerUrl
              ? <img src={resolvePhotoUrl(d.draft.bannerUrl)} alt="Your banner" className="h-24 w-44 rounded-xl object-cover" />
              : <span className="grid h-24 w-44 place-items-center rounded-xl bg-slate-100 text-slate-400 dark:bg-slate-800"><ImagePlus className="h-6 w-6" /></span>}
            <label className="inline-flex cursor-pointer items-center gap-2 rounded-xl border px-3 py-2.5 text-sm font-bold dark:border-slate-700">
              <UploadCloud className="h-4 w-4" /> {busy === "banner" ? "Uploading…" : d.draft.bannerUrl ? "Replace banner" : "Upload banner"}
              <input type="file" accept="image/png,image/jpeg,image/webp" className="sr-only" disabled={Boolean(busy)}
                onChange={(e) => { const file = e.target.files?.[0]; e.target.value = ""; if (file) run("banner", () => organizationWebsiteApi.uploadBanner(file), "Banner uploaded to your draft."); }} />
            </label>
            {d.draft.bannerUrl && <button type="button" disabled={Boolean(busy)} onClick={() => run("banner", organizationWebsiteApi.removeBanner, "Banner removed from your draft.")} className="inline-flex items-center gap-1.5 text-sm font-bold text-rose-600"><Trash2 className="h-4 w-4" /> Remove</button>}
            {errors.banner && <p className="w-full text-xs text-rose-600">{errors.banner}</p>}
          </div>
        ) : <p className="flex items-center gap-2 text-sm text-slate-500"><Lock className="h-4 w-4" /> Not included in your current plan.</p>}
      </Card>

      <Card title="Search engines" description={d.canUseSeo ? "How your website appears in search results." : "Included in plans with full website customization."}>
        {d.canUseSeo ? (
          <div className="grid gap-4 md:grid-cols-2">
            <label className="block text-sm"><span className="mb-1 flex justify-between font-bold">Page title <Count value={form.seoTitle} max={70} /></span>
              <input value={form.seoTitle} onChange={(e) => set("seoTitle")(e.target.value)} className={input} />{errors.seoTitle && <span className="text-xs text-rose-600">{errors.seoTitle}</span>}</label>
            <label className="block text-sm"><span className="mb-1 flex justify-between font-bold">Description <Count value={form.seoDescription} max={160} /></span>
              <input value={form.seoDescription} onChange={(e) => set("seoDescription")(e.target.value)} className={input} />{errors.seoDescription && <span className="text-xs text-rose-600">{errors.seoDescription}</span>}</label>
          </div>
        ) : <p className="flex items-center gap-2 text-sm text-slate-500"><Lock className="h-4 w-4" /> Not included in your current plan.</p>}
      </Card>

      <div className="sticky bottom-0 z-10 flex justify-end gap-2 rounded-2xl border border-slate-200 bg-white/95 p-3 backdrop-blur dark:border-slate-800 dark:bg-slate-900/95">
        <button type="button" disabled={!dirty || Boolean(busy)} onClick={() => setForm(toForm(d))} className="rounded-xl border px-4 py-2.5 text-sm font-bold disabled:opacity-50 dark:border-slate-700">Discard</button>
        <button type="button" disabled={!dirty || Boolean(busy)} onClick={save} className="rounded-xl bg-[#0B1F4D] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">{busy === "save" ? "Saving…" : "Save draft"}</button>
      </div>

      <div className="pt-3">
        <h2 className="text-lg font-bold text-slate-900 dark:text-white">People on your website</h2>
        <p className="text-sm text-slate-500">These save straight away and show on your published website, like your courses and batches.</p>
      </div>
      <TestimonialsCard />
      <MentorsCard />
    </div>
  );
}
