import { Card, SaveBar, TagInput } from "../components/CareerUi";
import { LIMITS, SKILL_GROUPS } from "../constants/careerOptions";
import { useCareerForm, useCareerProfile } from "../hooks/useCareerProfile";
import { SKILL_FIELDS } from "../utils/careerProfile";

/** Skills selection: technical skills, languages, frameworks and tools as tags. */
export default function CareerSkills() {
  const { profile } = useCareerProfile();
  const { draft, update, errors, dirty, saving, save, discard } = useCareerForm(SKILL_FIELDS);
  const total = SKILL_FIELDS.reduce((n, k) => n + draft[k].length, 0);

  return (
    <div className="space-y-5">
      <Card title="Your skills" description="Pick from the suggestions or type your own. Press Enter to add each one.">
        <div className="flex flex-wrap gap-2" aria-label="Skill summary">
          {SKILL_GROUPS.map((g) => (
            <span key={g.key} className="rounded-full bg-[var(--ci-bg)] px-3 py-1.5 text-xs font-semibold text-[var(--ci-primary)]">
              {g.title}: {draft[g.key].length}
            </span>
          ))}
          <span className="rounded-full bg-[#F39924]/15 px-3 py-1.5 text-xs font-bold text-[#9a5a08]">{total} in total</span>
        </div>
      </Card>

      <div className="grid gap-5 lg:grid-cols-2">
        {SKILL_GROUPS.map((g) => (
          <Card key={g.key}>
            <TagInput
              label={g.title}
              hint={g.hint}
              values={draft[g.key]}
              onChange={(values) => update({ [g.key]: values })}
              suggestions={g.suggestions}
              max={LIMITS.tags}
              maxLength={LIMITS.tagLength}
              error={errors[g.key]}
            />
          </Card>
        ))}
      </div>

      <SaveBar dirty={dirty} saving={saving} onSave={save} onDiscard={discard} isNew={!profile} />
    </div>
  );
}
