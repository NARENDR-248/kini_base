import { LIMITS, TIMEFRAMES, WORK_MODES } from "../constants/careerOptions";

// Shapes and checks for the career profile. The server is the authority (same rules, same field keys
// such as "projects[0].title"); these checks only give instant feedback before saving.

export const emptyProfile = () => ({
  education: "",
  qualification: "",
  college: "",
  graduationYear: "",
  experienceYears: "",
  currentRole: "",
  technicalSkills: [],
  programmingLanguages: [],
  frameworks: [],
  tools: [],
  projects: [],
  certifications: [],
  goals: [],
  preferredTechnologies: [],
  preferredLocations: [],
  workMode: "",
  expectedSalaryMin: "",
  expectedSalaryMax: "",
  salaryCurrency: "INR",
  careerInterests: [],
});

const str = (v) => (v === null || v === undefined ? "" : String(v));
const list = (v) => (Array.isArray(v) ? v : []);

/** Server profile (or null) → form draft. */
export const toDraft = (profile) => {
  if (!profile) return emptyProfile();
  return {
    ...emptyProfile(),
    education: str(profile.education),
    qualification: str(profile.qualification),
    college: str(profile.college),
    graduationYear: str(profile.graduationYear),
    experienceYears: str(profile.experienceYears),
    currentRole: str(profile.currentRole),
    technicalSkills: list(profile.technicalSkills),
    programmingLanguages: list(profile.programmingLanguages),
    frameworks: list(profile.frameworks),
    tools: list(profile.tools),
    projects: list(profile.projects).map((p) => ({ title: str(p.title), description: str(p.description), technologies: list(p.technologies), link: str(p.link) })),
    certifications: list(profile.certifications).map((c) => ({ name: str(c.name), issuer: str(c.issuer), year: str(c.year), credentialUrl: str(c.credentialUrl) })),
    goals: list(profile.goals).map((g) => ({ id: g.id ?? null, targetRole: str(g.targetRole), timeframe: str(g.timeframe), notes: str(g.notes), isPrimary: Boolean(g.isPrimary) })),
    preferredTechnologies: list(profile.preferredTechnologies),
    preferredLocations: list(profile.preferredLocations),
    workMode: str(profile.workMode),
    expectedSalaryMin: str(profile.expectedSalaryMin),
    expectedSalaryMax: str(profile.expectedSalaryMax),
    salaryCurrency: profile.salaryCurrency || "INR",
    careerInterests: list(profile.careerInterests),
  };
};

const text = (v) => {
  const t = str(v).trim();
  return t === "" ? null : t;
};
const num = (v) => {
  const t = str(v).trim();
  if (t === "") return null;
  const n = Number(t);
  return Number.isFinite(n) ? n : NaN;
};

/** Form draft → request body for POST/PUT (the whole profile; PUT replaces it). */
export const toInput = (d) => ({
  education: text(d.education),
  qualification: text(d.qualification),
  college: text(d.college),
  graduationYear: num(d.graduationYear),
  experienceYears: num(d.experienceYears),
  currentRole: text(d.currentRole),
  technicalSkills: d.technicalSkills,
  programmingLanguages: d.programmingLanguages,
  frameworks: d.frameworks,
  tools: d.tools,
  projects: d.projects.map((p) => ({ title: text(p.title), description: text(p.description), technologies: p.technologies, link: text(p.link) })),
  certifications: d.certifications.map((c) => ({ name: text(c.name), issuer: text(c.issuer), year: num(c.year), credentialUrl: text(c.credentialUrl) })),
  goals: d.goals.map((g) => ({ id: g.id ?? null, targetRole: text(g.targetRole), timeframe: text(g.timeframe), notes: text(g.notes), isPrimary: Boolean(g.isPrimary) })),
  preferredTechnologies: d.preferredTechnologies,
  preferredLocations: d.preferredLocations,
  workMode: text(d.workMode),
  expectedSalaryMin: num(d.expectedSalaryMin),
  expectedSalaryMax: num(d.expectedSalaryMax),
  salaryCurrency: text(d.salaryCurrency) ?? "INR",
  careerInterests: d.careerInterests,
});

const isUrl = (v) => {
  try {
    const u = new URL(v);
    return u.protocol === "https:" || u.protocol === "http:";
  } catch {
    return false;
  }
};

const tooLong = (errors, key, value, max) => {
  if (str(value).trim().length > max) errors[key] = `Use ${max} characters or fewer.`;
};

/** Field errors for the whole draft, keyed like the server's ({} when valid). */
export const validateProfile = (d, now = new Date()) => {
  const errors = {};
  const year = now.getFullYear();

  tooLong(errors, "education", d.education, 100);
  tooLong(errors, "qualification", d.qualification, 150);
  tooLong(errors, "college", d.college, 200);
  tooLong(errors, "currentRole", d.currentRole, 120);

  const gy = num(d.graduationYear);
  if (gy !== null && (!Number.isInteger(gy) || gy < 1950 || gy > year + 6)) errors.graduationYear = `Enter a graduation year between 1950 and ${year + 6}.`;
  const exp = num(d.experienceYears);
  if (exp !== null && (Number.isNaN(exp) || exp < 0 || exp > 50)) errors.experienceYears = "Experience must be between 0 and 50 years.";

  d.projects.forEach((p, i) => {
    if (!text(p.title)) errors[`projects[${i}].title`] = "Enter the project title.";
    else tooLong(errors, `projects[${i}].title`, p.title, 120);
    tooLong(errors, `projects[${i}].description`, p.description, 1000);
    if (text(p.link) && !isUrl(text(p.link))) errors[`projects[${i}].link`] = "Enter a full link starting with https://";
  });
  if (d.projects.length > LIMITS.projects) errors.projects = `Add up to ${LIMITS.projects} projects.`;

  d.certifications.forEach((c, i) => {
    if (!text(c.name)) errors[`certifications[${i}].name`] = "Enter the certification name.";
    const cy = num(c.year);
    if (cy !== null && (!Number.isInteger(cy) || cy < 1980 || cy > year + 1)) errors[`certifications[${i}].year`] = `Enter a year between 1980 and ${year + 1}.`;
    if (text(c.credentialUrl) && !isUrl(text(c.credentialUrl))) errors[`certifications[${i}].credentialUrl`] = "Enter a full link starting with https://";
  });
  if (d.certifications.length > LIMITS.certifications) errors.certifications = `Add up to ${LIMITS.certifications} certifications.`;

  const roles = new Set();
  d.goals.forEach((g, i) => {
    const role = text(g.targetRole);
    if (!role) errors[`goals[${i}].targetRole`] = "Enter the target job role.";
    else if (roles.has(role.toLowerCase())) errors.goals = `"${role}" is listed more than once.`;
    else roles.add(role.toLowerCase());
    if (text(g.timeframe) && !TIMEFRAMES.includes(g.timeframe)) errors[`goals[${i}].timeframe`] = "Choose a timeframe from the list.";
  });
  if (d.goals.length > LIMITS.goals) errors.goals = `Add up to ${LIMITS.goals} career goals.`;
  if (d.goals.filter((g) => g.isPrimary).length > 1) errors.goals = "Only one career goal can be your primary target role.";

  if (text(d.workMode) && !WORK_MODES.some((m) => m.value === d.workMode)) errors.workMode = "Choose Remote, Onsite, Hybrid or Flexible.";
  const smin = num(d.expectedSalaryMin);
  const smax = num(d.expectedSalaryMax);
  if (smin !== null && (Number.isNaN(smin) || smin < 0)) errors.expectedSalaryMin = "Enter a valid minimum salary.";
  if (smax !== null && (Number.isNaN(smax) || smax < 0)) errors.expectedSalaryMax = "Enter a valid maximum salary.";
  if (smin !== null && smax !== null && !errors.expectedSalaryMin && !errors.expectedSalaryMax && smin > smax)
    errors.expectedSalaryMax = "Maximum salary can't be less than the minimum.";

  return errors;
};

/** Keeps only the errors for the fields a screen edits, so one screen isn't blocked by another's fields. */
export const errorsFor = (errors, fields) =>
  Object.fromEntries(Object.entries(errors).filter(([key]) => fields.some((f) => key === f || key.startsWith(`${f}[`))));

export const PROFILE_FIELDS = ["education", "qualification", "college", "graduationYear", "experienceYears", "currentRole", "projects", "certifications"];
export const SKILL_FIELDS = ["technicalSkills", "programmingLanguages", "frameworks", "tools"];
export const PREFERENCE_FIELDS = ["goals", "preferredTechnologies", "preferredLocations", "workMode", "expectedSalaryMin", "expectedSalaryMax", "salaryCurrency", "careerInterests"];
