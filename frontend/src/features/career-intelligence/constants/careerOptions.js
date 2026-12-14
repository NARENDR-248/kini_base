// AI Career Intelligence (Phase 1): fixed choices and picker suggestions.
// Suggestions only help the student type faster; anything they type is accepted (the server validates it).

export const CAREER_BRAND = {
  "--ci-primary": "#133B5D",
  "--ci-accent": "#F39924",
  "--ci-bg": "#F4F7FB",
};

export const EDUCATION_LEVELS = [
  "High school",
  "Diploma",
  "Bachelor's degree",
  "Master's degree",
  "Doctorate",
  "Other",
];

export const WORK_MODES = [
  { value: "Remote", label: "Remote", hint: "Work from anywhere" },
  { value: "Onsite", label: "On-site", hint: "At the office every day" },
  { value: "Hybrid", label: "Hybrid", hint: "A mix of both" },
  { value: "Flexible", label: "Flexible", hint: "Open to any" },
];

export const TIMEFRAMES = ["0-6 months", "6-12 months", "1-2 years", "2+ years"];

export const CURRENCIES = ["INR", "USD", "EUR", "GBP", "AED"];

export const LIMITS = {
  tags: 30,
  tagLength: 50,
  locations: 10,
  projects: 10,
  certifications: 15,
  goals: 5,
  projectTechnologies: 15,
};

export const SKILL_GROUPS = [
  {
    key: "technicalSkills",
    title: "Technical skills",
    hint: "Core abilities, e.g. REST APIs or data structures. Add at least 3.",
    suggestions: ["Data Structures", "Algorithms", "REST APIs", "SQL", "System Design", "OOP", "Unit Testing", "Microservices", "Responsive Design", "Data Analysis", "Machine Learning", "Cloud Computing"],
  },
  {
    key: "programmingLanguages",
    title: "Programming languages",
    hint: "Languages you can write code in.",
    suggestions: ["JavaScript", "TypeScript", "Python", "Java", "C#", "C++", "Go", "Kotlin", "PHP", "SQL", "R", "Swift"],
  },
  {
    key: "frameworks",
    title: "Frameworks",
    hint: "Libraries and frameworks you've built with.",
    suggestions: ["React", "Angular", "Vue", "Next.js", "Node.js", "Express", "ASP.NET Core", "Spring Boot", "Django", "Flask", "Tailwind CSS", "TensorFlow"],
  },
  {
    key: "tools",
    title: "Tools & technologies",
    hint: "Platforms, databases and tools you use.",
    suggestions: ["Git", "GitHub", "Docker", "Kubernetes", "AWS", "Azure", "MySQL", "MongoDB", "PostgreSQL", "Postman", "Jira", "Linux"],
  },
];

export const ROLE_SUGGESTIONS = [
  "Full Stack Developer",
  "Frontend Developer",
  "Backend Developer",
  "Data Analyst",
  "Data Scientist",
  "DevOps Engineer",
  "Cloud Engineer",
  "QA Engineer",
  "Cybersecurity Analyst",
  "UI/UX Designer",
];

export const TECH_SUGGESTIONS = [".NET", "Java", "Python", "React", "Angular", "Node.js", "AWS", "Azure", "Data Science", "AI / ML", "DevOps", "Cybersecurity"];

export const LOCATION_SUGGESTIONS = ["Hyderabad", "Bengaluru", "Chennai", "Pune", "Mumbai", "Delhi NCR", "Kolkata", "Remote"];

export const INTEREST_SUGGESTIONS = ["Web development", "Mobile apps", "Data & analytics", "Artificial intelligence", "Cloud & infrastructure", "Product companies", "Startups", "Open source", "Teaching & mentoring"];
