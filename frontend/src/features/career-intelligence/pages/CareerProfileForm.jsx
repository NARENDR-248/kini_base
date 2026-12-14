import { Award, BriefcaseBusiness, FolderGit2, GraduationCap, Plus, Trash2 } from "lucide-react";
import { Card, Field, SaveBar, TagInput } from "../components/CareerUi";
import { EDUCATION_LEVELS, LIMITS } from "../constants/careerOptions";
import { useCareerForm, useCareerProfile } from "../hooks/useCareerProfile";
import { PROFILE_FIELDS } from "../utils/careerProfile";

const thisYear = new Date().getFullYear();
const newProject = () => ({ title: "", description: "", technologies: [], link: "" });
const newCertification = () => ({ name: "", issuer: "", year: "", credentialUrl: "" });

function SectionTitle({ Icon, children }) {
  return (
    <span className="inline-flex items-center gap-2">
      <span className="grid h-8 w-8 place-items-center rounded-lg bg-[#133B5D]/[0.07] text-[var(--ci-primary)]"><Icon size={17} aria-hidden="true" /></span>
      {children}
    </span>
  );
}

const RemoveButton = ({ onClick, label }) => (
  <button type="button" onClick={onClick} aria-label={label} className="grid h-9 w-9 shrink-0 place-items-center rounded-lg text-slate-400 transition hover:bg-red-50 hover:text-red-600">
    <Trash2 size={16} aria-hidden="true" />
  </button>
);

const AddButton = ({ onClick, disabled, children }) => (
  <button type="button" onClick={onClick} disabled={disabled} className="inline-flex items-center gap-1.5 rounded-xl border border-[var(--ci-primary)]/20 px-3.5 py-2 text-sm font-semibold text-[var(--ci-primary)] transition hover:bg-[#133B5D]/5 disabled:cursor-not-allowed disabled:opacity-50">
    <Plus size={16} aria-hidden="true" /> {children}
  </button>
);

/** Student career profile: education, experience, projects and certifications. */
export default function CareerProfileForm() {
  const { profile } = useCareerProfile();
  const { draft, update, errors, dirty, saving, save, discard } = useCareerForm(PROFILE_FIELDS);

  const setItem = (key, index, patch) => update((d) => ({ [key]: d[key].map((item, i) => (i === index ? { ...item, ...patch } : item)) }));
  const removeItem = (key, index) => update((d) => ({ [key]: d[key].filter((_, i) => i !== index) }));
  const input = (key) => ({ value: draft[key], onChange: (e) => update({ [key]: e.target.value }) });

  return (
    <form
      className="space-y-5"
      noValidate
      onSubmit={(e) => {
        e.preventDefault();
        save();
      }}
    >
      <Card title={<SectionTitle Icon={GraduationCap}>Education</SectionTitle>} description="Your highest education and where you studied.">
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label="Highest education" error={errors.education}>
            {(p) => (
              <select {...p} {...input("education")}>
                <option value="">Select…</option>
                {EDUCATION_LEVELS.map((l) => <option key={l} value={l}>{l}</option>)}
                {draft.education && !EDUCATION_LEVELS.includes(draft.education) && <option value={draft.education}>{draft.education}</option>}
              </select>
            )}
          </Field>
          <Field label="Qualification" hint="Degree and specialisation, e.g. B.Tech, Computer Science" error={errors.qualification}>
            {(p) => <input {...p} {...input("qualification")} maxLength={150} placeholder="B.Tech, Computer Science" />}
          </Field>
          <Field label="College / university" error={errors.college}>
            {(p) => <input {...p} {...input("college")} maxLength={200} placeholder="Your college name" />}
          </Field>
          <Field label="Graduation year" hint="Expected year if you're still studying." error={errors.graduationYear}>
            {(p) => <input {...p} {...input("graduationYear")} type="number" inputMode="numeric" min={1950} max={thisYear + 6} placeholder={String(thisYear)} />}
          </Field>
        </div>
      </Card>

      <Card title={<SectionTitle Icon={BriefcaseBusiness}>Current experience</SectionTitle>} description="Enter 0 if you're a fresher.">
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label="Work experience (years)" error={errors.experienceYears}>
            {(p) => <input {...p} {...input("experienceYears")} type="number" inputMode="decimal" min={0} max={50} step={0.5} placeholder="0" />}
          </Field>
          <Field label="Current role" hint="Optional, e.g. Student or Junior Developer" error={errors.currentRole}>
            {(p) => <input {...p} {...input("currentRole")} maxLength={120} placeholder="Student" />}
          </Field>
        </div>
      </Card>

      <Card
        title={<SectionTitle Icon={FolderGit2}>Projects</SectionTitle>}
        description="Projects show employers what you can build."
        action={<AddButton onClick={() => update((d) => ({ projects: [...d.projects, newProject()] }))} disabled={draft.projects.length >= LIMITS.projects}>Add project</AddButton>}
      >
        {errors.projects && <p className="mb-3 text-xs font-medium text-red-600">{errors.projects}</p>}
        {draft.projects.length === 0 ? (
          <p className="rounded-xl border border-dashed border-slate-300 px-4 py-8 text-center text-sm text-slate-500">No projects added yet.</p>
        ) : (
          <ol className="space-y-4">
            {draft.projects.map((proj, i) => (
              <li key={i} className="rounded-xl border border-slate-200 bg-[var(--ci-bg)]/60 p-4">
                <div className="mb-3 flex items-center justify-between">
                  <p className="text-sm font-semibold text-slate-700">Project {i + 1}</p>
                  <RemoveButton onClick={() => removeItem("projects", i)} label={`Remove project ${i + 1}`} />
                </div>
                <div className="grid gap-4 sm:grid-cols-2">
                  <Field label="Project title" required error={errors[`projects[${i}].title`]}>
                    {(p) => <input {...p} value={proj.title} onChange={(e) => setItem("projects", i, { title: e.target.value })} maxLength={120} />}
                  </Field>
                  <Field label="Link" hint="GitHub or live demo" error={errors[`projects[${i}].link`]}>
                    {(p) => <input {...p} type="url" value={proj.link} onChange={(e) => setItem("projects", i, { link: e.target.value })} placeholder="https://github.com/…" />}
                  </Field>
                  <Field label="Description" className="sm:col-span-2" error={errors[`projects[${i}].description`]} hint={`${proj.description.length}/1000`}>
                    {(p) => <textarea {...p} rows={3} value={proj.description} onChange={(e) => setItem("projects", i, { description: e.target.value })} maxLength={1000} placeholder="What it does and what you built" />}
                  </Field>
                  <div className="sm:col-span-2">
                    <TagInput label="Technologies used" values={proj.technologies} onChange={(technologies) => setItem("projects", i, { technologies })} max={LIMITS.projectTechnologies} error={errors[`projects[${i}].technologies`]} />
                  </div>
                </div>
              </li>
            ))}
          </ol>
        )}
      </Card>

      <Card
        title={<SectionTitle Icon={Award}>Certifications</SectionTitle>}
        action={<AddButton onClick={() => update((d) => ({ certifications: [...d.certifications, newCertification()] }))} disabled={draft.certifications.length >= LIMITS.certifications}>Add certification</AddButton>}
      >
        {errors.certifications && <p className="mb-3 text-xs font-medium text-red-600">{errors.certifications}</p>}
        {draft.certifications.length === 0 ? (
          <p className="rounded-xl border border-dashed border-slate-300 px-4 py-8 text-center text-sm text-slate-500">No certifications added yet.</p>
        ) : (
          <ol className="space-y-3">
            {draft.certifications.map((cert, i) => (
              <li key={i} className="grid gap-3 rounded-xl border border-slate-200 bg-[var(--ci-bg)]/60 p-4 sm:grid-cols-[1.4fr_1fr_110px_1.2fr_auto] sm:items-start">
                <Field label="Certification" required error={errors[`certifications[${i}].name`]}>
                  {(p) => <input {...p} value={cert.name} onChange={(e) => setItem("certifications", i, { name: e.target.value })} maxLength={150} placeholder="AWS Cloud Practitioner" />}
                </Field>
                <Field label="Issuer" error={errors[`certifications[${i}].issuer`]}>
                  {(p) => <input {...p} value={cert.issuer} onChange={(e) => setItem("certifications", i, { issuer: e.target.value })} maxLength={120} placeholder="Amazon" />}
                </Field>
                <Field label="Year" error={errors[`certifications[${i}].year`]}>
                  {(p) => <input {...p} type="number" inputMode="numeric" value={cert.year} onChange={(e) => setItem("certifications", i, { year: e.target.value })} min={1980} max={thisYear + 1} />}
                </Field>
                <Field label="Credential link" error={errors[`certifications[${i}].credentialUrl`]}>
                  {(p) => <input {...p} type="url" value={cert.credentialUrl} onChange={(e) => setItem("certifications", i, { credentialUrl: e.target.value })} placeholder="https://…" />}
                </Field>
                <div className="sm:pt-7">
                  <RemoveButton onClick={() => removeItem("certifications", i)} label={`Remove certification ${i + 1}`} />
                </div>
              </li>
            ))}
          </ol>
        )}
      </Card>

      <SaveBar dirty={dirty} saving={saving} onSave={save} onDiscard={discard} isNew={!profile} />
    </form>
  );
}
