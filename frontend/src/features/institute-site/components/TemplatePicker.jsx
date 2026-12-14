import { CheckCircle2, ExternalLink, Info, Lock } from "lucide-react";
import { websiteTemplatePreviewPath } from "../templates";

/**
 * "Choose Your Default Landing Page" on /register-institute. Shows the backend's list for the chosen plan:
 * designs the plan includes can be selected; the others say which plan unlocks them. One selection only.
 */
export default function TemplatePicker({ data, loading, error, value, onChange, notice, fieldError }) {
  return (
    <section aria-labelledby="tpl-h" className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900">
      <h2 id="tpl-h" className="text-base font-bold text-[#0B1F4D] dark:text-white">Choose Your Default Landing Page</h2>
      <p className="mt-1 text-sm text-slate-500">Select a website design for your institute. You can customize your website after registration.</p>

      {notice && (
        <p role="status" className="mt-3 flex items-start gap-2 rounded-xl bg-amber-50 px-3 py-2 text-sm text-amber-900 dark:bg-amber-500/10 dark:text-amber-200">
          <Info className="mt-0.5 h-4 w-4 shrink-0" />{notice}
        </p>
      )}

      {error ? (
        <p className="mt-4 text-sm text-rose-600">{error}</p>
      ) : loading && !data ? (
        <p className="mt-4 text-sm text-slate-500">Loading website designs…</p>
      ) : (
        <div role="radiogroup" aria-labelledby="tpl-h" className="mt-4 grid gap-4 sm:grid-cols-2">
          {(data?.templates ?? []).map((t) => {
            const selected = value === t.id;
            const recommended = t.id === data?.defaultTemplate;
            return (
              <div key={t.id}
                className={`flex flex-col overflow-hidden rounded-xl border transition ${selected
                  ? "border-[#F59E0B] ring-2 ring-[#F59E0B]/40"
                  : t.available ? "border-slate-200 hover:border-slate-300 dark:border-slate-700" : "border-slate-200 opacity-75 dark:border-slate-700"}`}>
                <div className="relative aspect-[16/10] bg-slate-100 dark:bg-slate-800">
                  <img src={t.previewImage} alt={`${t.name} website design preview`} width="640" height="400" loading="lazy" className="h-full w-full object-cover object-top" />
                  {recommended && <span className="absolute left-2 top-2 rounded-full bg-[#0B1F4D] px-2.5 py-0.5 text-[11px] font-bold text-white">Recommended</span>}
                  {selected && <span className="absolute right-2 top-2 inline-flex items-center gap-1 rounded-full bg-[#F59E0B] px-2.5 py-0.5 text-[11px] font-bold text-white"><CheckCircle2 className="h-3.5 w-3.5" /> Selected</span>}
                  {!t.available && <span className="absolute inset-0 grid place-items-center bg-white/55 dark:bg-slate-900/55"><Lock className="h-6 w-6 text-slate-600" aria-hidden="true" /></span>}
                </div>
                <div className="flex flex-1 flex-col p-4">
                  <p className="font-bold text-slate-900 dark:text-white">{t.name}</p>
                  <p className="mt-1 text-xs text-slate-500">{t.description}</p>
                  {!t.available && <p className="mt-2 text-xs font-semibold text-amber-700 dark:text-amber-300">{t.availableOn ? `Available on ${t.availableOn}` : "Not available on any plan right now"}</p>}
                  <div className="mt-auto flex flex-wrap gap-2 pt-4">
                    <a href={websiteTemplatePreviewPath(t.id)} target="_blank" rel="noopener noreferrer"
                      className="inline-flex items-center gap-1.5 rounded-lg border px-3 py-2 text-xs font-bold text-slate-700 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-200 dark:hover:bg-slate-800">
                      Preview website <ExternalLink className="h-3.5 w-3.5" />
                    </a>
                    <button type="button" role="radio" aria-checked={selected} disabled={!t.available} onClick={() => onChange(t.id)}
                      className={`rounded-lg px-3 py-2 text-xs font-bold transition disabled:cursor-not-allowed disabled:opacity-50 ${selected
                        ? "bg-[#F59E0B] text-white"
                        : "bg-[#0B1F4D] text-white hover:bg-[#13306e]"}`}>
                      {selected ? "Selected" : "Select template"}
                    </button>
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      )}
      {fieldError && <p className="mt-2 text-xs font-medium text-rose-600">{fieldError}</p>}
    </section>
  );
}
