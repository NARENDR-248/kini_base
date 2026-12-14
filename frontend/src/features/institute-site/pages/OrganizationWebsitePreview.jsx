import { Suspense, useEffect, useMemo, useState } from "react";
import { lifecycleError } from "@shared/services/organizationLifecycleApi";
import { organizationWebsiteApi } from "@shared/services/instituteSiteApi";
import { WEBSITE_TEMPLATES } from "../templates";
import { toTemplateSite, useSiteHead } from "../siteData";
import ThemedSite from "../theme/ThemedSite";

/**
 * The signed-in Institute Admin's DRAFT website, full screen, exactly as visitors would see it after
 * publishing. Only this institute's data (the server takes the institute from the token).
 */
export default function OrganizationWebsitePreview() {
  const [state, setState] = useState({ data: null, error: "" });

  useEffect(() => {
    let alive = true;
    organizationWebsiteApi.preview().then(
      (data) => alive && setState({ data, error: "" }),
      (e) => alive && setState({ data: null, error: lifecycleError(e, "The preview could not be loaded.").message }));
    return () => { alive = false; };
  }, []);

  const site = useMemo(() => (state.data?.site ? toTemplateSite(state.data.site) : null), [state.data]);
  const head = useMemo(() => site && { ...site, seo: { ...site.seo, title: `Draft: ${site.seo.title}` } }, [site]);
  useSiteHead(head);

  if (state.error) return <p className="grid min-h-screen place-items-center p-6 text-center text-rose-600">{state.error}</p>;
  if (!site) return <p className="grid min-h-screen place-items-center text-slate-500">Loading preview…</p>;
  const { Component } = WEBSITE_TEMPLATES[state.data.site.template] ?? WEBSITE_TEMPLATES["modern-academy"];
  return (
    // --site-top: templates with a sticky header sit just below this bar.
    <div className="min-h-screen bg-white [--site-top:2.75rem]">
      <div role="note" className="sticky top-0 z-50 flex h-11 items-center gap-3 bg-[#202C63] px-4 text-[13px] text-white">
        <span className="shrink-0 rounded-md bg-[#F5B91B] px-2 py-0.5 text-[11px] font-bold uppercase tracking-wider text-[#202C63]">Draft preview</span>
        <span className="min-w-0 truncate text-white/80">Only you can see this. Publish from the Website page to show it to visitors.</span>
        <button type="button" onClick={() => window.close()} className="ml-auto shrink-0 rounded-md border border-white/25 px-2.5 py-1 text-xs font-semibold hover:bg-white/10">Close preview</button>
      </div>
      <Suspense fallback={<p className="p-10 text-center text-slate-500">Loading preview…</p>}>
        <ThemedSite theme={state.data.site.theme}><Component site={site} links={null} /></ThemedSite>
      </Suspense>
    </div>
  );
}
