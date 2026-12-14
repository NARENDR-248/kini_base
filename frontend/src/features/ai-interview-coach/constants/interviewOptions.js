import { Code2, FolderKanban, Handshake, Layers } from "lucide-react";

// Kini brand for the Interview Coach screens (same tokens as Career Intelligence).
export const INTERVIEW_BRAND = {
  "--ci-primary": "#133B5D",
  "--ci-accent": "#F39924",
  "--ci-bg": "#F4F7FB",
};

/** Describes each interview mode. Which modes exist (and how many questions each has) comes from the API. */
export const MODE_INFO = {
  Technical: { title: "Technical", Icon: Layers, blurb: "Concepts, debugging and real-world scenarios in the technologies you choose." },
  Coding: { title: "Coding", Icon: Code2, blurb: "Write and explain code. Your answer is reviewed against a rubric; the code isn't run." },
  HR: { title: "HR & behavioural", Icon: Handshake, blurb: "Communication, teamwork and ownership. Answer with Situation, Action and Result." },
  Project: { title: "Project", Icon: FolderKanban, blurb: "Talk through what you built: choices, bugs, structure, security and scaling." },
};

export const DIFFICULTY_INFO = {
  Beginner: "Core concepts, explained clearly.",
  Intermediate: "Practical use and common pitfalls.",
  Advanced: "Trade-offs, edge cases and production problems.",
};
export const DIFFICULTY_ORDER = ["Beginner", "Intermediate", "Advanced"];
export const MODE_ORDER = ["Technical", "Coding", "HR", "Project"];

/** Technologies narrow Technical and Coding interviews only (mirrors the backend rule). */
export const usesTechnologies = (mode) => mode === "Technical" || mode === "Coding";

export const MAX_ANSWER_LENGTH = 5000;
export const MAX_TECHNOLOGIES = 10;
