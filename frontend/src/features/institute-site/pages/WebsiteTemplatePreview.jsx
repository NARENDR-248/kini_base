import { Suspense, useEffect } from "react";
import { Link, useParams } from "react-router-dom";
import { ROUTES } from "@shared/constants/routeConstants";
import { SAMPLE_SITE } from "../sampleSite";
import { WEBSITE_TEMPLATES } from "../templates";

/**
 * Full-screen preview of an institute website template with SAMPLE content (opened from registration).
 * It never loads any real institute's data; the institute's own site is built from its data after approval.
 */
export default function WebsiteTemplatePreview() {
  const { templateId } = useParams();
  const entry = WEBSITE_TEMPLATES[templateId];

  useEffect(() => {
    const previous = document.title;
    document.title = entry ? `Preview: ${entry.name} · Kini EduHub` : "Template not found · Kini EduHub";
    return () => { document.title = previous; };
  }, [entry]);

  if (!entry) {
    return (
      <main className="grid min-h-screen place-items-center bg-slate-50 p-6 text-center">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">This website design doesn&apos;t exist</h1>
          <Link to={ROUTES.AUTH.REGISTER_INSTITUTE} className="mt-4 inline-block font-semibold text-blue-600 hover:underline">Back to registration</Link>
        </div>
      </main>
    );
  }

  const { Component, name } = entry;
  return (
    <div className="min-h-screen bg-white">
      <div role="note" className="relative z-50 flex flex-wrap items-center gap-x-4 gap-y-1 bg-[#102f5b] px-4 py-2.5 text-sm text-white shadow">
        <span className="rounded bg-[#ff790f] px-2 py-0.5 text-xs font-bold uppercase tracking-wider">Preview</span>
        <span><strong>{name}</strong> with sample content. Your own logo, courses, batches and contact details appear here after your institute is approved.</span>
        <button type="button" onClick={() => window.close()} className="ml-auto rounded border border-white/30 px-3 py-1 text-xs font-semibold hover:bg-white/10">Close preview</button>
      </div>
      <Suspense fallback={<p className="p-10 text-center text-slate-500">Loading preview…</p>}>
        <Component site={SAMPLE_SITE} links={null} />
      </Suspense>
    </div>
  );
}
