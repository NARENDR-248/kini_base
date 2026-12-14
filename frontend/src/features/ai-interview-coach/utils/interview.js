// Small pure helpers for the Interview Coach screens.
import { MODE_INFO } from "../constants/interviewOptions";

/** Score band used for colours and labels. Practice feedback only, not an employability rating. */
export const scoreBand = (score) => {
  const s = Number(score);
  if (!Number.isFinite(s)) return { key: "none", label: "No score", tone: "slate" };
  if (s >= 70) return { key: "strong", label: "Strong", tone: "emerald" };
  if (s >= 50) return { key: "fair", label: "Developing", tone: "amber" };
  return { key: "weak", label: "Needs practice", tone: "red" };
};

export const formatScore = (score) => {
  const s = Number(score);
  if (score === null || score === undefined || !Number.isFinite(s)) return "—";
  return Number.isInteger(s) ? String(s) : s.toFixed(1);
};

export const countWords = (text) => (String(text || "").match(/[\p{L}\p{N}][\p{L}\p{N}'+#.-]*/gu) || []).length;

/** "4:05" or "1:02:09". */
export const formatClock = (totalSeconds) => {
  const t = Math.max(0, Math.floor(Number(totalSeconds) || 0));
  const h = Math.floor(t / 3600);
  const m = Math.floor((t % 3600) / 60);
  const s = String(t % 60).padStart(2, "0");
  return h ? `${h}:${String(m).padStart(2, "0")}:${s}` : `${m}:${s}`;
};

/** The API sends UTC timestamps; values without a zone are treated as UTC. */
export const parseUtc = (value) => {
  if (!value) return null;
  const s = String(value);
  const d = new Date(/[zZ]|[+-]\d\d:?\d\d$/.test(s) ? s : `${s}Z`);
  return Number.isNaN(d.getTime()) ? null : d;
};

export const formatDateTime = (value) => {
  const d = parseUtc(value);
  return d ? d.toLocaleString(undefined, { day: "numeric", month: "short", year: "numeric", hour: "numeric", minute: "2-digit" }) : "—";
};

export const formatDate = (value) => {
  const d = parseUtc(value);
  return d ? d.toLocaleDateString(undefined, { day: "numeric", month: "short", year: "numeric" }) : "—";
};

/** Summary numbers for the dashboard, from the completed sessions the API returned. */
export const summarizeSessions = (items = []) => {
  const completed = items.filter((s) => s.status === "Completed" && s.overallScore !== null && s.overallScore !== undefined);
  const scores = completed.map((s) => Number(s.overallScore));
  const avg = scores.length ? Math.round((scores.reduce((a, b) => a + b, 0) / scores.length) * 10) / 10 : null;
  return {
    completed: completed.length,
    average: avg,
    best: scores.length ? Math.max(...scores) : null,
    latest: completed[0] ?? null,
    inProgress: items.find((s) => s.status === "InProgress") ?? null,
  };
};

export const draftKey = (sessionId, questionId) => `kini.interview.draft.${sessionId}.${questionId}`;

export const readDraft = (sessionId, questionId) => {
  try {
    return sessionStorage.getItem(draftKey(sessionId, questionId)) ?? "";
  } catch {
    return "";
  }
};

export const writeDraft = (sessionId, questionId, text) => {
  try {
    if (text) sessionStorage.setItem(draftKey(sessionId, questionId), text);
    else sessionStorage.removeItem(draftKey(sessionId, questionId));
  } catch {
    // Storage can be full or disabled (private mode); the draft just isn't kept.
  }
};

export const statusTone = (status) => (status === "Completed" ? "emerald" : status === "InProgress" ? "amber" : "slate");
export const statusLabel = (status) => (status === "InProgress" ? "In progress" : status || "—");

/** One sentence saying how an answer's final score was produced. */
export const scoreExplanation = (e) => {
  const r = formatScore(Number(e?.rubricScore));
  if (e?.status === "Scored" && e.aiScore !== null && e.aiScore !== undefined)
    return `Final ${formatScore(Number(e.finalScore))} = 40% rubric (${r}) + 60% AI evaluation (${formatScore(Number(e.aiScore))}).`;
  if (e?.status === "AiUnavailable") return `The AI evaluation was unavailable for this answer, so the final score is the rubric score (${r}).`;
  return `Scored by the rubric only (${r}).`;
};

/** Where a skill-dimension score came from, in words. */
export function dimensionBasis(d) {
  if (d.score === null || d.score === undefined) return "Not tested in this interview";
  switch (d.basis) {
    case "ai": return "From the AI evaluation";
    case "mixed": return "From the AI evaluation and the rubric";
    case "questions": return `From ${d.questions} problem-solving ${d.questions === 1 ? "question" : "questions"}`;
    default: return "From the rubric";
  }
}

/** Headline numbers for a list of completed interviews (oldest first). */
export function trendStats(points) {
  const scores = (points ?? []).map((p) => Number(p.overallScore)).filter((n) => Number.isFinite(n));
  if (scores.length === 0) return { count: 0, latest: null, best: null, average: null, change: null };
  const latest = scores[scores.length - 1];
  return {
    count: scores.length,
    latest,
    best: Math.max(...scores),
    average: Math.round((scores.reduce((a, b) => a + b, 0) / scores.length) * 100) / 100,
    change: scores.length > 1 ? Math.round((latest - scores[scores.length - 2]) * 100) / 100 : null,
  };
}

/** A mentor's recommendation in words: "HR & behavioural interview · Intermediate · Teamwork". */
export const recommendationLabel = (f) =>
  [`${MODE_INFO[f.recommendedMode]?.title ?? f.recommendedMode} interview`, f.recommendedDifficulty, f.recommendedTopic].filter(Boolean).join(" · ");
