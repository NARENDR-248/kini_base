import { useId } from "react";
import { Building2, Globe2, Laptop, Plus, Shuffle, Star, Target, Trash2 } from "lucide-react";
import { Card, Field, SaveBar, TagInput } from "../components/CareerUi";
import {
  CURRENCIES, INTEREST_SUGGESTIONS, LIMITS, LOCATION_SUGGESTIONS, ROLE_SUGGESTIONS, TECH_SUGGESTIONS, TIMEFRAMES, WORK_MODES,
} from "../constants/careerOptions";
import { useCareerForm, useCareerProfile } from "../hooks/useCareerProfile";
import { PREFERENCE_FIELDS } from "../utils/careerProfile";

const MODE_ICONS = { Remote: Globe2, Onsite: Building2, Hybrid: Shuffle, Flexible: Laptop };

/** Career preferences: target roles (goal cards), technologies, location, work mode, salary and interests. */
export default function CareerPreferences() {
  const { profile } = useCareerProfile();
  const { draft, update, errors, dirty, saving, save, discard } = useCareerForm(PREFERENCE_FIELDS);
  const rolesListId = useId();

  const setGoal = (index, patch) => update((d) => ({ goals: d.goals.map((g, i) => (i === index ? { ...g, ...patch } : g)) }));
  const makePrimary = (index) => update((d) => ({ goals: d.goals.map((g, i) => ({ ...g, isPrimary: i === index })) }));
  const removeGoal = (index) =>
    update((d) => {
      const goals = d.goals.filter((_, i) => i !== index);
      if (goals.length && !goals.some((g) => g.isPrimary)) goals[0] = { ...goals[0], isPrimary: true };
      return { goals };
    });
  const addGoal = () => update((d) => ({ goals: [...d.goals, { id: null, targetRole: "", timeframe: "", notes: "", isPrimary: d.goals.length === 0 }] }));

  return (
    <div className="space-y-5">
      <Card
        title="Career goals"
        description="The job roles you're aiming for. Mark one as your primary target role."
        action={
          <button type="button" onClick={addGoal} disabled={draft.goals.length >= LIMITS.goals} className="inline-flex items-center gap-1.5 rounded-xl border border-[var(--ci-primary)]/20 px-3.5 py-2 text-sm font-semibold text-[var(--ci-primary)] transition hover:bg-[#133B5D]/5 disabled:cursor-not-allowed disabled:opacity-50">
            <Plus size={16} aria-hidden="true" /> Add goal
          </button>
        }
      >
        {errors.goals && <p role="alert" className="mb-3 text-xs font-medium text-red-600">{errors.goals}</p>}
        <datalist id={rolesListId}>{ROLE_SUGGESTIONS.map((r) => <option key={r} value={r} />)}</datalist>
        {draft.goals.length === 0 ? (
          <button type="button" onClick={addGoal} className="flex w-full flex-col items-center rounded-xl border border-dashed border-slate-300 px-6 py-10 text-center transition hover:border-[var(--ci-accent)] hover:bg-[#F39924]/5">
            <Target className="text-slate-300" size={32} aria-hidden="true" />
            <span className="mt-3 text-sm font-semibold text-slate-700">Add your first target role</span>
            <span className="mt-1 text-sm text-slate-500">For example Full Stack Developer or Data Analyst.</span>
          </button>
        ) : (
          <div className="grid gap-4 md:grid-cols-2">
            {draft.goals.map((g, i) => (
              <div key={g.id ?? `new-${i}`} className={`rounded-2xl border-2 p-4 transition ${g.isPrimary ? "border-[var(--ci-primary)] bg-[#133B5D]/[0.03]" : "border-slate-200 bg-white"}`}>
                <div className="mb-3 flex items-center justify-between gap-2">
                  <button
                    type="button"
                    onClick={() => makePrimary(i)}
                    aria-pressed={g.isPrimary}
                    className={`inline-flex items-center gap-1.5 rounded-full px-3 py-1 text-xs font-bold transition ${g.isPrimary ? "bg-[var(--ci-accent)] text-[#3b2200]" : "bg-slate-100 text-slate-600 hover:bg-[#F39924]/15"}`}
                  >
                    <Star size={12} aria-hidden="true" /> {g.isPrimary ? "Primary goal" : "Make primary"}
                  </button>
                  <button type="button" onClick={() => removeGoal(i)} aria-label={`Remove goal ${g.targetRole || i + 1}`} className="grid h-8 w-8 place-items-center rounded-lg text-slate-400 hover:bg-red-50 hover:text-red-600">
                    <Trash2 size={15} aria-hidden="true" />
                  </button>
                </div>
                <div className="space-y-3">
                  <Field label="Target job role" required error={errors[`goals[${i}].targetRole`]}>
                    {(p) => <input {...p} list={rolesListId} value={g.targetRole} onChange={(e) => setGoal(i, { targetRole: e.target.value })} maxLength={120} placeholder="Full Stack Developer" />}
                  </Field>
                  <Field label="Timeframe" error={errors[`goals[${i}].timeframe`]}>
                    {(p) => (
                      <select {...p} value={g.timeframe} onChange={(e) => setGoal(i, { timeframe: e.target.value })}>
                        <option value="">When do you want this role?</option>
                        {TIMEFRAMES.map((t) => <option key={t} value={t}>{t}</option>)}
                      </select>
                    )}
                  </Field>
                  <Field label="Notes" error={errors[`goals[${i}].notes`]}>
                    {(p) => <textarea {...p} rows={2} value={g.notes} onChange={(e) => setGoal(i, { notes: e.target.value })} maxLength={500} placeholder="Why this role, companies you like…" />}
                  </Field>
                </div>
              </div>
            ))}
          </div>
        )}
      </Card>

      <div className="grid gap-5 lg:grid-cols-2">
        <Card>
          <TagInput label="Preferred technologies" hint="The stacks you want to work with." values={draft.preferredTechnologies} onChange={(v) => update({ preferredTechnologies: v })} suggestions={TECH_SUGGESTIONS} max={LIMITS.tags} error={errors.preferredTechnologies} />
        </Card>
        <Card>
          <TagInput label="Preferred job locations" hint="Cities you'd work in." values={draft.preferredLocations} onChange={(v) => update({ preferredLocations: v })} suggestions={LOCATION_SUGGESTIONS} max={LIMITS.locations} error={errors.preferredLocations} />
        </Card>
      </div>

      <Card title="Work mode" description="Remote, on-site or a mix.">
        <div role="radiogroup" aria-label="Work mode" className="grid grid-cols-2 gap-3 md:grid-cols-4">
          {WORK_MODES.map(({ value, label, hint }) => {
            const Icon = MODE_ICONS[value];
            const on = draft.workMode === value;
            return (
              <button
                key={value}
                type="button"
                role="radio"
                aria-checked={on}
                onClick={() => update({ workMode: on ? "" : value })}
                className={`rounded-2xl border-2 p-4 text-left transition ${on ? "border-[var(--ci-primary)] bg-[#133B5D]/[0.04]" : "border-slate-200 hover:border-slate-300"}`}
              >
                <Icon size={20} className={on ? "text-[var(--ci-accent)]" : "text-slate-400"} aria-hidden="true" />
                <span className="mt-2 block text-sm font-semibold text-[var(--ci-primary)]">{label}</span>
                <span className="block text-xs text-slate-500">{hint}</span>
              </button>
            );
          })}
        </div>
        {errors.workMode && <p className="mt-2 text-xs font-medium text-red-600">{errors.workMode}</p>}
      </Card>

      <div className="grid gap-5 lg:grid-cols-2">
        <Card title="Expected salary" description="Yearly, before tax. Leave blank if you're not sure.">
          <div className="grid grid-cols-[96px_1fr_1fr] gap-3">
            <Field label="Currency" error={errors.salaryCurrency}>
              {(p) => (
                <select {...p} value={draft.salaryCurrency} onChange={(e) => update({ salaryCurrency: e.target.value })}>
                  {CURRENCIES.map((c) => <option key={c} value={c}>{c}</option>)}
                </select>
              )}
            </Field>
            <Field label="Minimum" error={errors.expectedSalaryMin}>
              {(p) => <input {...p} type="number" inputMode="numeric" min={0} step={10000} value={draft.expectedSalaryMin} onChange={(e) => update({ expectedSalaryMin: e.target.value })} placeholder="400000" />}
            </Field>
            <Field label="Maximum" error={errors.expectedSalaryMax}>
              {(p) => <input {...p} type="number" inputMode="numeric" min={0} step={10000} value={draft.expectedSalaryMax} onChange={(e) => update({ expectedSalaryMax: e.target.value })} placeholder="600000" />}
            </Field>
          </div>
        </Card>
        <Card>
          <TagInput label="Career interests" hint="Areas and kinds of work that excite you." values={draft.careerInterests} onChange={(v) => update({ careerInterests: v })} suggestions={INTEREST_SUGGESTIONS} max={LIMITS.tags} error={errors.careerInterests} />
        </Card>
      </div>

      <SaveBar dirty={dirty} saving={saving} onSave={save} onDiscard={discard} isNew={!profile} />
    </div>
  );
}
