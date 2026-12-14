import { useEffect, useState } from "react";
import { CheckCircle2, Globe, Loader2, XCircle } from "lucide-react";
import { siteAddressApi } from "@shared/services/instituteSiteApi";
import { addressProblem } from "../siteAddress";

/**
 * Phase 6D (decision D3): the institute's website address, chosen at registration. Suggested from the
 * institute name until the owner edits it; availability is checked as they type (the server checks again
 * on submit, including reserved words). The website itself stays unpublished until the institute publishes it.
 */
export default function WebsiteAddressField({ value, onChange, error }) {
  // The last answer from the server, kept with the address it was for; anything else is "checking".
  const [checked, setChecked] = useState({ address: "", result: null });
  const local = value ? addressProblem(value) : null;

  useEffect(() => {
    if (!value || addressProblem(value)) return undefined;
    let alive = true;
    const timer = setTimeout(() => {
      siteAddressApi.check(value).then(
        (result) => { if (alive) setChecked({ address: value, result }); },
        () => { if (alive) setChecked({ address: value, result: { available: null } }); });   // the server checks again on submit
    }, 400);
    return () => { alive = false; clearTimeout(timer); };
  }, [value]);

  const result = checked.address === value ? checked.result : null;
  const status = !value ? null : local ? { tone: "bad", text: local }
    : !result ? { tone: "busy", text: "Checking…" }
    : result.available === true ? { tone: "good", text: "Available" }
    : result.available === false ? { tone: "bad", text: result.message || "Not available." }
    : null;
  const shown = error && !(status?.tone === "good") ? { tone: "bad", text: error } : status;
  const origin = typeof window === "undefined" ? "" : window.location.host;

  return (
    <section aria-labelledby="addr-h" className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900">
      <h2 id="addr-h" className="text-base font-bold text-[#0B1F4D] dark:text-white">Your website address</h2>
      <p className="mt-1 text-sm text-slate-500">Where students will find your institute. It goes live only after your institute is approved and you publish your website.</p>

      <label className="mt-4 flex items-stretch overflow-hidden rounded-xl border border-slate-300 bg-white text-sm focus-within:border-blue-500 focus-within:ring-2 focus-within:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950">
        <span className="flex items-center gap-1.5 border-r border-slate-200 bg-slate-50 px-3 text-slate-500 dark:border-slate-700 dark:bg-slate-900">
          <Globe className="h-4 w-4 shrink-0" aria-hidden="true" /><span><span className="hidden sm:inline">{origin}</span>/institute/</span>
        </span>
        <input value={value} maxLength={30} autoComplete="off" spellCheck={false} aria-label="Website address" aria-invalid={shown?.tone === "bad"}
          aria-describedby="addr-status" placeholder="your-institute"
          onChange={(e) => onChange(e.target.value.toLowerCase().replace(/\s+/g, "-"))}
          className="min-w-0 flex-1 bg-transparent px-3 py-2.5 font-medium outline-none" />
      </label>

      <div id="addr-status" aria-live="polite" className="mt-2 min-h-5 text-xs font-medium">
        {shown?.tone === "good" && <span className="inline-flex items-center gap-1 text-emerald-600"><CheckCircle2 className="h-3.5 w-3.5" /> {shown.text}</span>}
        {shown?.tone === "busy" && <span className="inline-flex items-center gap-1 text-slate-500"><Loader2 className="h-3.5 w-3.5 animate-spin" /> {shown.text}</span>}
        {shown?.tone === "bad" && <span className="inline-flex items-center gap-1 text-rose-600"><XCircle className="h-3.5 w-3.5" /> {shown.text}</span>}
        {result?.available === false && result.suggestion && (
          <button type="button" onClick={() => onChange(result.suggestion)} className="ml-2 font-semibold text-blue-600 hover:underline">Use {result.suggestion}</button>
        )}
      </div>
      <p className="mt-1 text-xs text-slate-500">3 to 30 lowercase letters, numbers or hyphens. To change it later, contact Kini EduHub support; the old address will keep working.</p>
    </section>
  );
}
