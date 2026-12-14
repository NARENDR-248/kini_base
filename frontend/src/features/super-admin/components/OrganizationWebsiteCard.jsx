import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { CheckCircle2, ExternalLink, Globe, ShieldAlert } from "lucide-react";
import { Card, ErrorPanel, Field, LoadingPanel } from "@shared/components/billing/BillingUi";
import { usePlatformPermissions } from "@shared/hooks/useAccess";
import { lifecycleError } from "@shared/services/organizationLifecycleApi";
import { superAdminWebsiteApi } from "@shared/services/instituteSiteApi";
import { WEBSITE_TEMPLATES } from "@features/institute-site/templates";

const templateName = (id) => (id ? WEBSITE_TEMPLATES[id]?.name ?? id : null);

/**
 * Super Admin → Organization → Website: the design chosen at registration, the website address, whether
 * visitors can see it (and why not), and taking a site offline. Publishing is the institute's own step (6C).
 */
export default function OrganizationWebsiteCard({ organizationId }) {
  const me = usePlatformPermissions("super-admin");
  const canEdit = me.can("organizations.edit");
  const canSuspend = me.can("organizations.suspend");
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [slug, setSlug] = useState("");
  const [slugError, setSlugError] = useState("");
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);

  const load = useCallback(() => superAdminWebsiteApi.get(organizationId).then(
    (data) => { setState({ loading: false, error: "", data }); setSlug(data.slug ?? ""); },
    (e) => setState({ loading: false, error: lifecycleError(e, "Website settings could not be loaded.").message, data: null })), [organizationId]);

  useEffect(() => { load(); }, [load]);

  const run = async (action, success) => {
    setBusy(true);
    try {
      const data = await action();
      setState({ loading: false, error: "", data });
      setSlug(data.slug ?? "");
      toast.success(success);
      return true;
    } catch (e) {
      const { message, fieldErrors } = lifecycleError(e, "The change could not be saved.");
      if (fieldErrors?.slug) setSlugError(fieldErrors.slug);
      toast.error(message);
      return false;
    } finally {
      setBusy(false);
    }
  };

  if (state.loading) return <LoadingPanel text="Loading website…" />;
  if (state.error) return <ErrorPanel message={state.error} onRetry={load} />;
  const d = state.data;
  const url = d.slug ? `${window.location.origin}/institute/${d.slug}` : null;
  const fallback = d.templateCode && d.effectiveTemplate && d.templateCode !== d.effectiveTemplate;

  return (
    <div className="space-y-3">
      <Card title="Institute website" description="The design was chosen at registration. The institute publishes its site itself; you can set its address and take it offline.">
        <div className={`mb-4 flex items-start gap-2 rounded-xl px-4 py-3 text-sm ${d.live ? "bg-emerald-50 text-emerald-800 dark:bg-emerald-500/10 dark:text-emerald-300" : "bg-amber-50 text-amber-900 dark:bg-amber-500/10 dark:text-amber-200"}`}>
          {d.live ? <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0" /> : <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0" />}
          <span>{d.live ? "Live: visitors can see this website." : `Not live. ${d.notLiveReason}`}</span>
        </div>
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Field label="Design chosen">{templateName(d.templateCode)}</Field>
          <Field label="Design shown">{templateName(d.effectiveTemplate)}{fallback ? " (plan default; the chosen design isn't in the current plan)" : ""}</Field>
          <Field label="Status">{d.status}</Field>
          <Field label="Address">{url ? <a href={url} target="_blank" rel="noopener noreferrer" className="inline-flex items-center gap-1 text-blue-600 hover:underline">/institute/{d.slug} <ExternalLink className="h-3.5 w-3.5" /></a> : null}</Field>
        </div>
        {d.previousSlugs?.length > 0 && <p className="mt-3 text-xs text-slate-500">Old addresses that redirect here: {d.previousSlugs.map((s) => `/institute/${s}`).join(", ")}</p>}
      </Card>

      {canEdit && (
        <Card title="Website address" description="3 to 30 lowercase letters, numbers or hyphens. Changing it keeps the old address working as a redirect.">
          <form className="flex flex-wrap items-start gap-2" onSubmit={async (e) => { e.preventDefault(); setSlugError(""); await run(() => superAdminWebsiteApi.setAddress(organizationId, slug), "Website address saved."); }}>
            <label className="flex min-w-[260px] flex-1 items-center rounded-xl border border-slate-300 bg-white text-sm dark:border-slate-700 dark:bg-slate-950">
              <span className="flex items-center gap-1.5 border-r border-slate-200 px-3 py-2.5 text-slate-500 dark:border-slate-700"><Globe className="h-4 w-4" />/institute/</span>
              <input value={slug} onChange={(e) => { setSlug(e.target.value.toLowerCase()); setSlugError(""); }} maxLength={30} aria-label="Website address" aria-invalid={Boolean(slugError)}
                className="min-w-0 flex-1 bg-transparent px-3 py-2.5 outline-none" placeholder="your-institute" />
            </label>
            <button type="submit" disabled={busy || !slug.trim() || slug === (d.slug ?? "")} className="rounded-xl bg-slate-900 px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50 dark:bg-white dark:text-slate-900">Save address</button>
            {slugError && <p className="w-full text-xs font-medium text-rose-600">{slugError}</p>}
          </form>
        </Card>
      )}

      {canSuspend && (d.status === "Published" || d.status === "Offline") && (
        <Card title={d.status === "Offline" ? "Website is offline" : "Take website offline"} description={d.status === "Offline" ? "Restoring puts it back the way the institute left it." : "Hides the site from visitors without deleting anything. The reason is kept in the audit log."}>
          {d.status === "Offline" ? (
            <button type="button" disabled={busy} onClick={() => run(() => superAdminWebsiteApi.restore(organizationId), "Website restored.")} className="rounded-xl bg-emerald-600 px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">Restore website</button>
          ) : (
            <form className="flex flex-wrap gap-2" onSubmit={async (e) => { e.preventDefault(); if (await run(() => superAdminWebsiteApi.takeOffline(organizationId, reason), "Website taken offline.")) setReason(""); }}>
              <input value={reason} onChange={(e) => setReason(e.target.value)} maxLength={300} aria-label="Reason" placeholder="Reason (required)"
                className="min-w-[260px] flex-1 rounded-xl border border-slate-300 px-3 py-2.5 text-sm dark:border-slate-700 dark:bg-slate-950" />
              <button type="submit" disabled={busy || !reason.trim()} className="rounded-xl bg-rose-600 px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50">Take offline</button>
            </form>
          )}
        </Card>
      )}
    </div>
  );
}
