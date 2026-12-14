/**
 * Derived, read-only views of an institute's REAL courses for the Modern Academy template:
 * career tracks, technologies, levels and durations are worked out from course titles,
 * descriptions, levels and durations. Nothing is added that the courses don't say.
 */

/** Career tracks. A track is shown only when at least one course matches it. */
export const TRACKS = [
  { id: "full-stack", title: "Full Stack Development", category: "dev", match: /full\s*-?\s*stack|mern|mean\b|web\s+development/i,
    text: "Build complete web applications, from the user interface to the server and database." },
  { id: "frontend", title: "Frontend Development", category: "dev", match: /react|angular|vue|front\s*-?end|ui\s+development/i,
    text: "Create fast, accessible interfaces with modern JavaScript frameworks." },
  { id: "python", title: "Python Programming", category: "dev", match: /python|django|flask/i,
    text: "Write clean Python for web back-ends, automation and data work." },
  { id: "java", title: "Java Development", category: "dev", match: /\bjava\b(?!\s*script)|spring/i,
    text: "Build robust server applications with Java and its ecosystem." },
  { id: "dotnet", title: ".NET Development", category: "dev", match: /\.net\b|c#|asp\.net/i,
    text: "Develop web APIs and business applications on the Microsoft stack." },
  { id: "testing", title: "Software Testing", category: "dev", match: /testing|selenium|\bqa\b|quality\s+assurance/i,
    text: "Plan, automate and run tests that keep software reliable." },
  { id: "data-ai", title: "Data & Artificial Intelligence", category: "data", match: /\bdata\b|sql|analytics|machine\s+learning|\bai\b|artificial\s+intelligence|power\s*bi|tableau|deep\s+learning/i,
    text: "Turn data into decisions with analytics, SQL and machine learning." },
  { id: "devops", title: "DevOps & Cloud", category: "infra", match: /devops|aws|azure|cloud|docker|kubernetes|gcp/i,
    text: "Automate delivery and run applications reliably in the cloud." },
  { id: "cyber", title: "Cybersecurity", category: "infra", match: /cyber|security|ethical\s+hacking|penetration/i,
    text: "Protect systems and data, and learn how attacks are found and stopped." },
];

export const CATEGORIES = [
  { id: "dev", title: "Technology & Development", text: "Web, application and software development programs." },
  { id: "data", title: "Data & Artificial Intelligence", text: "Analytics, databases and machine learning programs." },
  { id: "infra", title: "Infrastructure & Cloud", text: "Cloud, DevOps and security programs." },
];

/** Technology names looked for in a course's title and description (shown as tags only when present). */
const TECH = [
  ["React", /\breact\b/i], ["Angular", /angular/i], ["Vue", /\bvue\b/i], ["Node.js", /node(\.js)?\b/i], ["JavaScript", /javascript|\bjs\b/i],
  ["TypeScript", /typescript/i], ["HTML & CSS", /\bhtml\b|\bcss\b/i], ["Python", /python/i], ["Django", /django/i], ["Java", /\bjava\b(?!\s*script)/i],
  ["Spring Boot", /spring/i], [".NET", /\.net\b/i], ["C#", /c#/i], ["SQL", /\bsql\b/i], ["MongoDB", /mongo/i], ["AWS", /\baws\b/i],
  ["Azure", /azure/i], ["Docker", /docker/i], ["Kubernetes", /kubernetes|k8s/i], ["Power BI", /power\s*bi/i], ["Selenium", /selenium/i],
  ["Machine Learning", /machine\s+learning/i], ["Git", /\bgit\b/i],
];

const textOf = (c) => `${c.title} ${c.description || ""}`;

export const technologies = (course, max = 4) => TECH.filter(([, re]) => re.test(textOf(course))).map(([name]) => name).slice(0, max);

export const tracksOf = (course) => TRACKS.filter((t) => t.match.test(textOf(course))).map((t) => t.id);

/** "Beginner to job-ready" → beginner. Unknown levels stay null. */
export const levelOf = (course) => {
  const l = (course.level || "").toLowerCase();
  if (/advanc|expert|professional/.test(l)) return "advanced";
  if (/intermediate|medium/.test(l)) return "intermediate";
  if (/begin|basic|fundamental|foundation|entry/.test(l)) return "beginner";
  return null;
};

export const LEVELS = [
  { id: "beginner", title: "Beginner", text: "Start with the fundamentals. No prior experience needed." },
  { id: "intermediate", title: "Intermediate", text: "Already know the basics? Strengthen and extend your skills." },
  { id: "advanced", title: "Advanced", text: "Go deeper and build specialised, in-demand expertise." },
];

/** "24 weeks", "3 months", "45 days", "6 Months" → weeks; null when it can't be read. */
export const weeksOf = (duration) => {
  const m = /(\d+(?:\.\d+)?)\s*(week|wk|month|mon|day|year|yr)/i.exec(duration || "");
  if (!m) return null;
  const n = Number(m[1]);
  const unit = m[2].toLowerCase();
  if (unit.startsWith("w")) return n;
  if (unit.startsWith("mon")) return n * 4.33;
  if (unit.startsWith("d")) return n / 7;
  return n * 52;
};

export const weeksText = (weeks) => {
  if (!weeks) return null;
  if (weeks >= 8) { const months = Math.round(weeks / 4.33); return `about ${months} month${months === 1 ? "" : "s"}`; }
  const w = Math.round(weeks);
  return `about ${w} week${w === 1 ? "" : "s"}`;
};

/** "10 weeks" or "10–24 weeks" across a set of courses, using their own duration text when they agree. */
export const durationRange = (courses) => {
  const weeks = courses.map((c) => weeksOf(c.duration)).filter(Boolean);
  if (weeks.length === 0) return null;
  const lo = Math.min(...weeks), hi = Math.max(...weeks);
  if (lo === hi) return courses.find((c) => weeksOf(c.duration) === lo)?.duration ?? weeksText(lo);
  const months = (w) => Math.round(w / 4.33);
  if (lo >= 8 && months(lo) !== months(hi)) return `${months(lo)}–${months(hi)} months`;
  if (hi < 8) return `${Math.round(lo)}–${Math.round(hi)} weeks`;
  return `${weeksText(lo).replace("about ", "")} – ${weeksText(hi).replace("about ", "")}`;
};

/** The tracks that real courses support, each with its courses and technologies. */
export const buildTracks = (courses) => TRACKS
  .map((t) => {
    const list = courses.filter((c) => t.match.test(textOf(c)));
    const tech = [...new Set(list.flatMap((c) => technologies(c, 6)))].slice(0, 5);
    return { ...t, courses: list, tech, duration: durationRange(list) };
  })
  .filter((t) => t.courses.length > 0);

/** Courses that fit a roadmap choice, easiest first. Relaxes the level when nothing matches exactly. */
export const roadmapCourses = (courses, { track, level }) => {
  const order = { beginner: 0, intermediate: 1, advanced: 2 };
  const inTrack = track ? courses.filter((c) => tracksOf(c).includes(track)) : courses;
  const exact = level ? inTrack.filter((c) => levelOf(c) === level) : inTrack;
  const pool = exact.length > 0 ? exact : inTrack;
  const sorted = [...pool].sort((a, b) => (order[levelOf(a)] ?? 1) - (order[levelOf(b)] ?? 1));
  return { list: sorted.slice(0, 3), relaxed: Boolean(level) && exact.length === 0 && pool.length > 0 };
};
