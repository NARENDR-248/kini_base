import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { MemoryRouter, Route, Routes, useLocation } from "react-router-dom";
import InterviewLayout from "../../src/features/ai-interview-coach/components/InterviewLayout";
import InterviewDashboard from "../../src/features/ai-interview-coach/pages/InterviewDashboard";
import InterviewSetup from "../../src/features/ai-interview-coach/pages/InterviewSetup";
import ActiveInterview from "../../src/features/ai-interview-coach/pages/ActiveInterview";
import InterviewReport from "../../src/features/ai-interview-coach/pages/InterviewReport";
import InterviewHistory from "../../src/features/ai-interview-coach/pages/InterviewHistory";
import { summarizeSessions, countWords, formatClock, trendStats, dimensionBasis } from "../../src/features/ai-interview-coach/utils/interview";
import interviewService from "../../src/shared/services/interviewService";

vi.mock("../../src/shared/services/interviewService", () => {
  const svc = { options: vi.fn(), start: vi.fn(), history: vi.fn(), get: vi.fn(), answer: vi.fn(), complete: vi.fn(), report: vi.fn(), progress: vi.fn(), recommendations: vi.fn() };
  return { default: svc, interviewService: svc };
});

// Shapes below are the real API payloads (camelCase DTOs from /api/v1/interviews).
const OPTIONS = {
  modes: [{ value: "Technical", questions: 60 }, { value: "Coding", questions: 12 }, { value: "HR", questions: 9 }, { value: "Project", questions: 9 }],
  jobRoles: [{ value: "React Developer", questions: 60 }, { value: "JavaScript Developer", questions: 40 }],
  technologies: [{ value: "React Hooks", questions: 7 }, { value: "Git", questions: 6 }],
  difficulties: [{ value: "Advanced", questions: 30 }, { value: "Beginner", questions: 30 }, { value: "Intermediate", questions: 30 }],
  minQuestions: 3, maxQuestions: 10, defaultQuestions: 5,
};
const progress = (answered, skipped, planned = 3) => ({ asked: Math.min(planned, answered + skipped + 1), answered, skipped, planned, remaining: planned - answered - skipped });
const summary = (id, status, score, extra = {}) => ({
  id, mode: "Technical", jobRole: "React Developer", difficulty: "Beginner", technologies: ["React Hooks"], status,
  startedAt: "2026-12-05T10:00:00", completedAt: status === "Completed" ? "2026-12-05T10:20:00" : null,
  overallScore: score, completionStatus: status === "Completed" ? "Complete" : null, progress: progress(status === "Completed" ? 3 : 1, 0), ...extra,
});
const Q = (id, sequence, text) => ({ id, sequence, text, category: "Fundamentals", technology: "React Hooks", difficulty: "Beginner", isFollowUp: false, askedAt: "2026-12-05T10:00:00" });
const session = (overrides = {}) => ({
  ...summary(1, "InProgress", null), progress: progress(0, 0), currentQuestion: Q(11, 1, "How does useState work?"),
  questions: [{ question: Q(11, 1, "How does useState work?"), answer: null, isSkipped: false, isAnswered: false }], canComplete: true, ...overrides,
});
const apiError = (status, code, message, data) => Object.assign(new Error(message), { isAxiosError: true, response: { status, data: { success: false, code, message, errors: {}, data } } });

function Where() {
  return <p data-testid="location">{useLocation().pathname}</p>;
}
const renderAt = (path) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <Routes>
        <Route path="/student/interview-coach" element={<InterviewLayout />}>
          <Route index element={<InterviewDashboard />} />
          <Route path="new" element={<InterviewSetup />} />
          <Route path="history" element={<InterviewHistory />} />
          <Route path="session/:sessionId" element={<ActiveInterview />} />
          <Route path="session/:sessionId/report" element={<InterviewReport />} />
        </Route>
      </Routes>
      <Where />
    </MemoryRouter>,
  );

beforeEach(() => {
  vi.clearAllMocks();
  sessionStorage.clear();
  interviewService.recommendations.mockResolvedValue([]);
});
afterEach(cleanup);

// ── Helpers ──────────────────────────────────────────────────────────────────────────────────────

it("summarises only completed, scored sessions and finds the one in progress", () => {
  const s = summarizeSessions([summary(3, "InProgress", null), summary(2, "Completed", 80), summary(1, "Completed", 41)]);
  expect(s).toMatchObject({ completed: 2, average: 60.5, best: 80, inProgress: { id: 3 }, latest: { id: 2 } });
  expect(summarizeSessions([])).toMatchObject({ completed: 0, average: null, best: null, inProgress: null });
  expect(countWords("useState returns [value, setValue] — e.g. a counter")).toBe(7);
  expect(formatClock(65)).toBe("1:05");
  expect(formatClock(3725)).toBe("1:02:05");
});

// ── Dashboard ────────────────────────────────────────────────────────────────────────────────────

it("dashboard: a new student sees an empty record and a way to start", async () => {
  interviewService.history.mockResolvedValue({ items: [], page: 1, pageSize: 50, total: 0 });
  renderAt("/student/interview-coach");
  expect(await screen.findByText("No interviews yet")).toBeInTheDocument();
  expect(screen.getByRole("link", { name: /Start an interview/ })).toHaveAttribute("href", "/student/interview-coach/new");
  expect(interviewService.history).toHaveBeenCalledWith({ page: 1, pageSize: 50 });
});

it("dashboard: shows real averages and offers to resume the interview in progress", async () => {
  interviewService.history.mockResolvedValue({ items: [summary(3, "InProgress", null), summary(2, "Completed", 80), summary(1, "Completed", 41)], page: 1, pageSize: 50, total: 3 });
  renderAt("/student/interview-coach");
  expect(await screen.findByRole("link", { name: /Resume interview/ })).toHaveAttribute("href", "/student/interview-coach/session/3");
  const record = screen.getByRole("region", { name: "Your practice record" });
  expect(within(record).getByText("60.5")).toBeInTheDocument();
  expect(within(record).getByText("80")).toBeInTheDocument();
  expect(screen.getAllByRole("link", { name: /View report for Technical interview/ })[0]).toHaveAttribute("href", "/student/interview-coach/session/2/report");
});

// ── Setup ────────────────────────────────────────────────────────────────────────────────────────

it("setup: builds choices from the API, requires a role, and starts without sending any student id", async () => {
  interviewService.options.mockResolvedValue(OPTIONS);
  interviewService.history.mockResolvedValue({ items: [], page: 1, pageSize: 5, total: 0 });
  interviewService.start.mockResolvedValue(session({ id: 42 }));
  interviewService.get.mockResolvedValue(session({ id: 42 }));
  renderAt("/student/interview-coach/new");

  const modes = await screen.findByRole("radiogroup", { name: "Interview mode" });
  expect(within(modes).getAllByRole("radio").map((r) => r.textContent)).toEqual([
    expect.stringContaining("60 questions"), expect.stringContaining("12 questions"), expect.stringContaining("9 questions"), expect.stringContaining("9 questions"),
  ]);
  expect(within(screen.getByRole("radiogroup", { name: "Difficulty" })).getAllByRole("radio").map((r) => r.textContent)).toEqual([
    expect.stringMatching(/^Beginner/), expect.stringMatching(/^Intermediate/), expect.stringMatching(/^Advanced/),
  ]);

  fireEvent.click(screen.getByRole("button", { name: "Start interview" }));
  expect(await screen.findByText("Choose the job role you're preparing for.")).toBeInTheDocument();
  expect(interviewService.start).not.toHaveBeenCalled();

  fireEvent.change(screen.getByLabelText(/Job role/), { target: { value: "React Developer" } });
  fireEvent.click(screen.getByRole("radio", { name: /^Intermediate/ }));
  fireEvent.click(screen.getByRole("button", { name: /React Hooks/ }));
  fireEvent.change(screen.getByLabelText("Questions"), { target: { value: "4" } });
  fireEvent.click(screen.getByRole("button", { name: "Start interview" }));

  await waitFor(() => expect(screen.getByTestId("location")).toHaveTextContent("/student/interview-coach/session/42"));
  expect(interviewService.start).toHaveBeenCalledWith({ mode: "Technical", jobRole: "React Developer", difficulty: "Intermediate", technologies: ["React Hooks"], questionCount: 4, adaptiveFollowUps: true });
});

it("setup: HR interviews ignore technologies, and a server conflict is explained", async () => {
  interviewService.options.mockResolvedValue(OPTIONS);
  interviewService.history.mockResolvedValue({ items: [], page: 1, pageSize: 5, total: 0 });
  interviewService.start.mockRejectedValue(apiError(409, "NOT_ENOUGH_QUESTIONS", "There aren't enough Beginner HR questions for React Developer yet. Try another combination."));
  renderAt("/student/interview-coach/new");

  fireEvent.click(await screen.findByRole("button", { name: /React Hooks/ }));
  fireEvent.click(screen.getByRole("radio", { name: /HR & behavioural/ }));
  expect(screen.getByRole("button", { name: /React Hooks/ })).toBeDisabled();
  fireEvent.change(screen.getByLabelText(/Job role/), { target: { value: "React Developer" } });
  fireEvent.click(screen.getByRole("button", { name: "Start interview" }));

  expect(await screen.findByRole("alert")).toHaveTextContent("There aren't enough Beginner HR questions");
  expect(interviewService.start).toHaveBeenCalledWith(expect.objectContaining({ mode: "HR", technologies: [] }));
});

it("setup: an interview already in progress blocks starting another and links to it", async () => {
  interviewService.options.mockResolvedValue(OPTIONS);
  interviewService.history.mockResolvedValue({ items: [summary(9, "InProgress", null)], page: 1, pageSize: 5, total: 1 });
  renderAt("/student/interview-coach/new");
  expect(await screen.findByText(/You already have an interview in progress/)).toBeInTheDocument();
  expect(screen.getByRole("link", { name: /Resume/ })).toHaveAttribute("href", "/student/interview-coach/session/9");
  expect(screen.getByRole("button", { name: "Start interview" })).toBeDisabled();
});

// ── Active interview ─────────────────────────────────────────────────────────────────────────────

it("active: requires an answer, submits it, moves on, confirms skips, then finishes", async () => {
  interviewService.get.mockResolvedValue(session());
  interviewService.answer
    .mockResolvedValueOnce({ questionId: 11, isSkipped: false, nextQuestion: Q(12, 2, "What is useEffect for?"), progress: progress(1, 0), allQuestionsAnswered: false })
    .mockResolvedValueOnce({ questionId: 12, isSkipped: true, nextQuestion: null, progress: { asked: 2, answered: 1, skipped: 1, planned: 2, remaining: 0 }, allQuestionsAnswered: true });
  interviewService.complete.mockResolvedValue({ sessionId: 1 });
  interviewService.report.mockResolvedValue(REPORT);
  renderAt("/student/interview-coach/session/1");

  expect(await screen.findByRole("heading", { name: "How does useState work?" })).toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "Submit answer" }));
  expect(await screen.findByText("Write an answer, or skip this question.")).toBeInTheDocument();
  expect(interviewService.answer).not.toHaveBeenCalled();

  fireEvent.change(screen.getByLabelText("Your answer"), { target: { value: "useState returns the value and a setter." } });
  expect(screen.getByText(/7 words/)).toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "Submit answer" }));

  expect(await screen.findByRole("heading", { name: "What is useEffect for?" })).toBeInTheDocument();
  expect(interviewService.answer).toHaveBeenLastCalledWith(1, expect.objectContaining({ questionId: 11, answer: "useState returns the value and a setter.", skip: false }));
  expect(screen.getByLabelText("Your answer")).toHaveValue("");

  fireEvent.click(screen.getByRole("button", { name: "Skip question" }));
  expect(interviewService.answer).toHaveBeenCalledTimes(1);
  fireEvent.click(screen.getByRole("button", { name: "Yes, skip" }));

  fireEvent.click(await screen.findByRole("button", { name: "Finish and see report" }));
  expect(interviewService.answer).toHaveBeenLastCalledWith(1, expect.objectContaining({ questionId: 12, answer: null, skip: true }));
  await waitFor(() => expect(screen.getByTestId("location")).toHaveTextContent("/student/interview-coach/session/1/report"));
  expect(interviewService.complete).toHaveBeenCalledWith(1);
});

it("active: keeps the draft across a reload and reloads the interview when the server says it moved on", async () => {
  sessionStorage.setItem("kini.interview.draft.1.11", "my unsaved draft");
  interviewService.get.mockResolvedValue(session());
  interviewService.answer.mockRejectedValue(apiError(409, "ALREADY_ANSWERED", "This question has already been answered."));
  renderAt("/student/interview-coach/session/1");

  expect(await screen.findByLabelText("Your answer")).toHaveValue("my unsaved draft");
  fireEvent.click(screen.getByRole("button", { name: "Submit answer" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("already been answered. The interview has been reloaded");
  await waitFor(() => expect(interviewService.get).toHaveBeenCalledTimes(2));
});

it("active: a finished interview opens its report", async () => {
  interviewService.get.mockResolvedValue(session({ status: "Completed", currentQuestion: null }));
  interviewService.report.mockResolvedValue(REPORT);
  renderAt("/student/interview-coach/session/1");
  await waitFor(() => expect(screen.getByTestId("location")).toHaveTextContent("/student/interview-coach/session/1/report"));
});

it("active: someone else's or a missing interview shows not found", async () => {
  interviewService.get.mockRejectedValue(apiError(404, "SESSION_NOT_FOUND", "Interview not found."));
  renderAt("/student/interview-coach/session/999");
  expect(await screen.findByRole("heading", { name: "Interview not found" })).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: /Try again/ })).not.toBeInTheDocument();
});

// ── Report ───────────────────────────────────────────────────────────────────────────────────────

const REPORT = {
  sessionId: 1, mode: "Technical", jobRole: "React Developer", difficulty: "Beginner", startedAt: "2026-12-05T10:00:00", completedAt: "2026-12-05T10:12:30",
  overallScore: 35.56, rubricAverage: 35.56, aiAverage: null, questionsAsked: 3, questionsAnswered: 2, questionsSkipped: 1, questionsPlanned: 3, completionStatus: "Partial",
  areaScores: [{ area: "JavaScript ES6+", score: 50, questions: 2 }, { area: "React Hooks", score: 6.67, questions: 1 }],
  strongAreas: [], weakAreas: ["React Hooks"], missingConcepts: ["Functional update"], recommendedTopics: ["React Hooks", "Functional update"],
  questions: [{
    question: Q(1, 1, "What is the difference between == and ===?"), answer: "=== is strict equality with no coercion.", isSkipped: false, isAnswered: true,
    evaluation: { status: "RubricOnly", rubricScore: 100, aiScore: null, finalScore: 100, criteria: [{ key: "conceptCoverage", label: "Concept coverage", score: 100, weight: 0.7 }], matchedConcepts: ["Type coercion"], missingConcepts: [], feedback: "You covered: Type coercion.", scoringVersion: "rubric-v1" },
    expectedConcepts: ["Type coercion"], referenceExplanation: "=== compares value and type without conversion.",
  }],
  scoringVersion: "rubric-v1;final-40r-60ai", disclaimer: "These are practice scores, not a validated measure of employability.", generatedAt: "2026-12-05T10:12:30",
};

it("report: shows the overall score, areas, feedback and a per-question breakdown with the model explanation", async () => {
  interviewService.report.mockResolvedValue(REPORT);
  renderAt("/student/interview-coach/session/1/report");

  expect(await screen.findByRole("img", { name: "Overall score: 35.6 out of 100 (Needs practice)" })).toBeInTheDocument();
  expect(screen.getByText("Partially answered")).toBeInTheDocument();
  expect(screen.getByText("Not used")).toBeInTheDocument();
  expect(screen.getByText(/took 12:30/)).toBeInTheDocument();
  expect(screen.getByRole("progressbar", { name: "React Hooks: 6.7 out of 100" })).toBeInTheDocument();
  expect(screen.getByText("These are practice scores, not a validated measure of employability.")).toBeInTheDocument();

  const toggle = screen.getByRole("button", { name: /What is the difference between == and ===/ });
  expect(screen.queryByText("=== compares value and type without conversion.")).not.toBeInTheDocument();
  fireEvent.click(toggle);
  expect(toggle).toHaveAttribute("aria-expanded", "true");
  expect(screen.getByText("=== compares value and type without conversion.")).toBeInTheDocument();
  expect(screen.getByText("Scored by the rubric only (100).")).toBeInTheDocument();
});

it("report: an unfinished interview links back to it", async () => {
  interviewService.report.mockRejectedValue(apiError(409, "SESSION_NOT_COMPLETED", "Finish the interview to see its report."));
  renderAt("/student/interview-coach/session/5/report");
  expect(await screen.findByRole("link", { name: /Continue the interview/ })).toHaveAttribute("href", "/student/interview-coach/session/5");
});

// ── History ──────────────────────────────────────────────────────────────────────────────────────

it("history: pages through the student's interviews", async () => {
  interviewService.progress.mockResolvedValue({ totalCompleted: 0, sessions: [], dimensionAverages: [], areas: [], recurringMissingConcepts: [], disclaimer: "" });
  interviewService.history
    .mockResolvedValueOnce({ items: [summary(12, "Completed", 72)], page: 1, pageSize: 10, total: 11 })
    .mockResolvedValueOnce({ items: [summary(1, "InProgress", null)], page: 2, pageSize: 10, total: 11 });
  renderAt("/student/interview-coach/history");

  expect(await screen.findByText("Page 1 of 2")).toBeInTheDocument();
  expect(screen.getAllByRole("link", { name: /View report for/ })[0]).toHaveAttribute("href", "/student/interview-coach/session/12/report");
  fireEvent.click(screen.getByRole("button", { name: /Next/ }));
  expect(await screen.findByText("Page 2 of 2")).toBeInTheDocument();
  expect(interviewService.history).toHaveBeenLastCalledWith({ page: 2, pageSize: 10 });
  expect(screen.getAllByRole("link", { name: /Resume/ })[0]).toHaveAttribute("href", "/student/interview-coach/session/1");
});

it("report: an AI-scored answer shows both criteria groups, how the final score was made, and the coach feedback", async () => {
  const scored = {
    ...REPORT.questions[0],
    evaluation: {
      status: "Scored", rubricScore: 60, aiScore: 82.5, finalScore: 73.5, scoringVersion: "rubric-v1;final-40r-60ai",
      criteria: [
        { key: "conceptCoverage", label: "Concept coverage", score: 50, weight: 0.7, group: "rubric" },
        { key: "ai.accuracy", label: "Accuracy", score: 90, weight: 0.4, group: "ai" },
        { key: "ai.depth", label: "Practical depth", score: 70, weight: 0.15, group: "ai" },
      ],
      matchedConcepts: ["Type coercion"], missingConcepts: ["Examples"], feedback: "Clear definition. Add a null == undefined example.",
    },
  };
  interviewService.report.mockResolvedValue({ ...REPORT, aiAverage: 82.5, questions: [scored] });
  renderAt("/student/interview-coach/session/1/report");

  fireEvent.click(await screen.findByRole("button", { name: /What is the difference between == and ===/ }));
  expect(screen.getByRole("progressbar", { name: "Rubric – Concept coverage: 50 out of 100" })).toBeInTheDocument();
  expect(screen.getByRole("progressbar", { name: "AI evaluation – Accuracy: 90 out of 100" })).toBeInTheDocument();
  expect(screen.getByText("Final 73.5 = 40% rubric (60) + 60% AI evaluation (82.5).")).toBeInTheDocument();
  expect(screen.getByText(/Coach feedback \(AI\)/)).toBeInTheDocument();
  expect(screen.getByText("Clear definition. Add a null == undefined example.")).toBeInTheDocument();
  expect(screen.getAllByText("82.5").length).toBeGreaterThan(0);
});

it("report: an answer whose AI evaluation failed says the rubric score stands", async () => {
  const failed = { ...REPORT.questions[0], evaluation: { ...REPORT.questions[0].evaluation, status: "AiUnavailable" } };
  interviewService.report.mockResolvedValue({ ...REPORT, questions: [failed] });
  renderAt("/student/interview-coach/session/1/report");
  expect(await screen.findByText("Unavailable")).toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: /What is the difference between == and ===/ }));
  expect(screen.getByText("The AI evaluation was unavailable for this answer, so the final score is the rubric score (100).")).toBeInTheDocument();
});

// ── Adaptive follow-ups (Phase 6) ────────────────────────────────────────────────────────────────

it("setup: adaptive follow-ups are on by default, show their limit, and can be turned off", async () => {
  interviewService.options.mockResolvedValue(OPTIONS);
  interviewService.history.mockResolvedValue({ items: [], page: 1, pageSize: 5, total: 0 });
  interviewService.start.mockResolvedValue(session({ id: 43 }));
  interviewService.get.mockResolvedValue(session({ id: 43 }));
  renderAt("/student/interview-coach/new");

  const toggle = await screen.findByRole("switch", { name: "Adaptive follow-up questions" });
  expect(toggle).toHaveAttribute("aria-checked", "true");
  expect(screen.getByText(/up to 1\)/)).toBeInTheDocument();
  fireEvent.change(screen.getByLabelText("Questions"), { target: { value: "9" } });
  expect(screen.getByText(/up to 3\)/)).toBeInTheDocument();

  fireEvent.click(toggle);
  expect(toggle).toHaveAttribute("aria-checked", "false");
  fireEvent.change(screen.getByLabelText(/Job role/), { target: { value: "React Developer" } });
  fireEvent.click(screen.getByRole("button", { name: "Start interview" }));
  await waitFor(() => expect(interviewService.start).toHaveBeenCalledWith(expect.objectContaining({ questionCount: 9, adaptiveFollowUps: false })));
});

it("active: a follow-up arrives after a partly-right answer and is labelled as one", async () => {
  interviewService.get.mockResolvedValue(session());
  const followUp = { ...Q(13, 2, "Let's go one step deeper: where does the functional update fit into this?"), isFollowUp: true, parentQuestionId: 11 };
  interviewService.answer.mockResolvedValueOnce({ questionId: 11, isSkipped: false, nextQuestion: followUp, progress: { asked: 2, answered: 1, skipped: 0, planned: 4, remaining: 3 }, allQuestionsAnswered: false });
  renderAt("/student/interview-coach/session/1");

  fireEvent.change(await screen.findByLabelText("Your answer"), { target: { value: "useState returns the value and a setter." } });
  fireEvent.click(screen.getByRole("button", { name: "Submit answer" }));

  expect(await screen.findByRole("heading", { name: followUp.text })).toBeInTheDocument();
  expect(screen.getByText("Follow-up")).toBeInTheDocument();
  expect(screen.getByText(/A follow-up on your previous answer/)).toBeInTheDocument();
  expect(screen.getByText("Question 2 of 4")).toBeInTheDocument();
});

it("report: a follow-up is nested under its question and counted in the totals", async () => {
  const parent = REPORT.questions[0];
  const followUp = {
    ...parent,
    question: { ...Q(2, 2, "What happens when you compare null and undefined?"), isFollowUp: true, parentQuestionId: 1 },
    answer: "null == undefined is true, but === is false.",
  };
  interviewService.report.mockResolvedValue({ ...REPORT, questionsAsked: 4, questionsAnswered: 3, questions: [parent, followUp] });
  renderAt("/student/interview-coach/session/1/report");

  expect(await screen.findByText("Follow-up to question 1")).toBeInTheDocument();
  expect(screen.getByText("3 / 4")).toBeInTheDocument();   // 3 planned + 1 follow-up
  expect(screen.getByText(/1 follow-up question$/)).toBeInTheDocument();
});

// ── Report dimensions and history charts (Phase 7) ───────────────────────────────────────────────

const dims = (accuracy, solving, explanation, practical, basis = "rubric") => [
  { key: "technicalAccuracy", label: "Technical accuracy", description: "", score: accuracy, questions: 3, basis },
  { key: "problemSolving", label: "Problem solving", description: "", score: solving, questions: solving === null ? 0 : 1, basis: "questions" },
  { key: "explanationQuality", label: "Explanation quality", description: "", score: explanation, questions: 3, basis },
  { key: "practicalUnderstanding", label: "Practical understanding", description: "", score: practical, questions: 3, basis },
];
const point = (sessionId, completedAt, overallScore, mode = "Technical", dimensions = dims(50, null, 40, 30)) => ({
  sessionId, completedAt, mode, jobRole: "React Developer", difficulty: "Beginner", overallScore, rubricAverage: overallScore, aiAverage: null,
  completionStatus: "Complete", questions: 3, dimensions,
});
const PROGRESS = {
  totalCompleted: 3,
  sessions: [
    point(4, "2026-12-01T10:00:00", 40),
    point(5, "2026-12-03T10:00:00", 55.5, "HR", dims(60, null, 50, 40)),
    point(6, "2026-12-05T10:00:00", 72, "Technical", dims(80, 70, 65, 45, "mixed")),
  ],
  dimensionAverages: dims(63.33, 70, 51.67, 38.33),
  areas: [{ area: "React Hooks", score: 31.5, questions: 4, sessions: 2 }, { area: "React.js", score: 68, questions: 5, sessions: 3 }],
  recurringMissingConcepts: [{ concept: "Dependency array", times: 3, sessions: 2 }],
  disclaimer: "These are practice scores, not a validated measure of job readiness or employability.",
};

it("trendStats and dimensionBasis describe the numbers honestly", () => {
  expect(trendStats([])).toEqual({ count: 0, latest: null, best: null, average: null, change: null });
  expect(trendStats(PROGRESS.sessions)).toEqual({ count: 3, latest: 72, best: 72, average: 55.83, change: 16.5 });
  expect(trendStats([PROGRESS.sessions[0]]).change).toBeNull();
  expect(dimensionBasis({ score: null, basis: "questions", questions: 0 })).toBe("Not tested in this interview");
  expect(dimensionBasis({ score: 70, basis: "questions", questions: 1 })).toBe("From 1 problem-solving question");
  expect(dimensionBasis({ score: 70, basis: "ai" })).toBe("From the AI evaluation");
  expect(dimensionBasis({ score: 70, basis: "mixed" })).toBe("From the AI evaluation and the rubric");
});

it("history: progress charts show the score trend, a table view, a mode filter, latest dimensions, weak areas and missed concepts", async () => {
  interviewService.progress.mockResolvedValue(PROGRESS);
  interviewService.history.mockResolvedValue({ items: [summary(6, "Completed", 72)], page: 1, pageSize: 10, total: 3 });
  renderAt("/student/interview-coach/history");

  expect(await screen.findByRole("heading", { name: "Your progress" })).toBeInTheDocument();
  expect(interviewService.progress).toHaveBeenCalledWith({ limit: 20 });
  const tiles = screen.getByText("Latest score").closest("dl");
  expect(within(tiles).getByText("Latest score").nextSibling).toHaveTextContent("72");
  expect(within(tiles).getByText("Best score").nextSibling).toHaveTextContent("72");
  expect(within(tiles).getByText("Average").nextSibling).toHaveTextContent("55.8");
  expect(within(tiles).getByText("Change since previous").nextSibling).toHaveTextContent("+16.5");

  // The chart is summarised for screen readers, and the table view lists every point.
  expect(screen.getByRole("img", { name: "Overall score across 3 completed interviews: from 40 to 72 out of 100." })).toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "table" }));
  const table = screen.getByRole("table", { name: /Overall score of each completed interview/ });
  expect(within(table).getAllByRole("row")).toHaveLength(4);
  expect(within(table).getAllByText("55.5")).toHaveLength(2);   // overall and rubric (no AI)

  // Filtering by mode recalculates the numbers.
  fireEvent.click(screen.getByRole("button", { name: "Technical" }));
  expect(screen.getByRole("button", { name: "Technical" })).toHaveAttribute("aria-pressed", "true");
  expect(within(tiles).getByText("Average").nextSibling).toHaveTextContent("56");
  expect(within(screen.getByRole("table", { name: /Overall score/ })).getAllByRole("row")).toHaveLength(3);

  // Latest interview's dimensions with the change since the one before; untested dimensions say so.
  expect(screen.getByRole("progressbar", { name: "Technical accuracy: 80 out of 100" })).toBeInTheDocument();
  expect(screen.getByText("+20")).toBeInTheDocument();
  expect(screen.getByText("From 1 problem-solving question")).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "View report" })).toHaveAttribute("href", "/student/interview-coach/session/6/report");
  expect(screen.getByRole("progressbar", { name: "React Hooks: 31.5 out of 100" })).toBeInTheDocument();
  expect(screen.getByText("Dependency array")).toBeInTheDocument();
  expect(screen.getByText(/missed in 2 interviews/)).toBeInTheDocument();
  expect(screen.getByText(PROGRESS.disclaimer)).toBeInTheDocument();
});

it("history: progress charts fail on their own without hiding the interview list", async () => {
  interviewService.progress.mockRejectedValueOnce(apiError(500, "SERVER_ERROR", "Something went wrong."));
  interviewService.history.mockResolvedValue({ items: [summary(6, "Completed", 72)], page: 1, pageSize: 10, total: 1 });
  renderAt("/student/interview-coach/history");
  expect(await screen.findByText("We couldn't load your progress charts")).toBeInTheDocument();
  expect(await screen.findByText("Interview history")).toBeInTheDocument();
  interviewService.progress.mockResolvedValueOnce(PROGRESS);
  fireEvent.click(screen.getByRole("button", { name: /Try again/ }));
  expect(await screen.findByRole("heading", { name: "Your progress" })).toBeInTheDocument();
});

it("report: shows the four skill dimensions and what each is based on", async () => {
  interviewService.report.mockResolvedValue({ ...REPORT, dimensions: dims(62.5, null, 48, 30, "mixed") });
  renderAt("/student/interview-coach/session/1/report");
  expect(await screen.findByRole("heading", { name: "Skill dimensions" })).toBeInTheDocument();
  expect(screen.getByRole("progressbar", { name: "Technical accuracy: 62.5 out of 100" })).toBeInTheDocument();
  expect(screen.getByRole("progressbar", { name: "Problem solving: not tested" })).toBeInTheDocument();
  expect(screen.getByText("Not tested in this interview")).toBeInTheDocument();
  expect(screen.getAllByText("From the AI evaluation and the rubric")).toHaveLength(3);
  fireEvent.click(screen.getByRole("button", { name: /What is the difference between == and ===/ }));
  expect(screen.getByText("Suggested answer")).toBeInTheDocument();
});

// ── Mentor feedback seen by the student (Phase 8) ───────────────────────────────────────────────

const RECOMMENDATION = {
  sessionId: 7, mentorName: "Asha Rao", isReviewed: true,
  recommendedMode: "HR", recommendedDifficulty: "Intermediate", recommendedTopic: null, updatedAt: "2026-12-06T08:00:00",
};

it("report: shows who reviewed it and the recommended interview, and never a mentor comment", async () => {
  interviewService.report.mockResolvedValue({ ...REPORT, mentorFeedback: [RECOMMENDATION, { ...RECOMMENDATION, mentorName: "Ben Lee", recommendedMode: null, recommendedDifficulty: null }] });
  renderAt("/student/interview-coach/session/7/report");
  const panel = (await screen.findByRole("heading", { name: "Mentor review" })).closest("section");
  expect(within(panel).getByText("Asha Rao")).toBeInTheDocument();
  expect(within(panel).getByText("Ben Lee")).toBeInTheDocument();
  expect(within(panel).getAllByText(/Reviewed by/)).toHaveLength(2);
  expect(within(panel).getByText(/HR & behavioural interview · Intermediate/)).toBeInTheDocument();
  expect(within(panel).getByRole("link", { name: /Start this interview/ })).toHaveAttribute("href", "/student/interview-coach/new?mode=HR&difficulty=Intermediate");
});

it("report: no mentor feedback, no mentor panel", async () => {
  interviewService.report.mockResolvedValue({ ...REPORT, mentorFeedback: [] });
  renderAt("/student/interview-coach/session/7/report");
  await screen.findAllByText(/What is the difference between == and ===/);
  expect(screen.queryByRole("heading", { name: "Mentor review" })).not.toBeInTheDocument();
});

it("dashboard: lists mentor recommendations with a link that prefills the setup", async () => {
  interviewService.history.mockResolvedValue({ items: [], page: 1, pageSize: 50, total: 0 });
  interviewService.recommendations.mockResolvedValue([{ ...RECOMMENDATION, recommendedMode: "Technical", recommendedDifficulty: "Advanced", recommendedTopic: "React Hooks" }]);
  interviewService.options.mockResolvedValue(OPTIONS);
  renderAt("/student/interview-coach");
  const card = (await screen.findByRole("heading", { name: "Recommended by your mentor" })).closest("section");
  fireEvent.click(within(card).getByRole("link", { name: /Start this interview/ }));

  // The setup page picks the recommended mode, difficulty and (matching) technology.
  expect(await screen.findByText(/Set up from your mentor's recommendation/)).toBeInTheDocument();
  expect(screen.getByRole("radio", { name: /Technical/ })).toHaveAttribute("aria-checked", "true");
  expect(screen.getByRole("button", { name: "React Hooks" })).toHaveAttribute("aria-pressed", "true");
  expect(screen.getByText("Advanced", { selector: "dd" })).toBeInTheDocument();
});

it("setup: ignores recommendation values the question bank doesn't offer", async () => {
  interviewService.options.mockResolvedValue(OPTIONS);
  interviewService.history.mockResolvedValue({ items: [], page: 1, pageSize: 5, total: 0 });
  renderAt("/student/interview-coach/new?mode=Hacking&difficulty=Expert&topic=Kubernetes");
  await screen.findByRole("radiogroup", { name: "Interview mode" });
  expect(screen.queryByText(/mentor's recommendation/)).not.toBeInTheDocument();
  expect(screen.getByRole("radio", { name: /Technical/ })).toHaveAttribute("aria-checked", "true");
});

it("dashboard: a failure loading recommendations is shown, not hidden", async () => {
  interviewService.history.mockResolvedValue({ items: [], page: 1, pageSize: 50, total: 0 });
  interviewService.recommendations.mockRejectedValue(new Error("Network Error"));
  renderAt("/student/interview-coach");
  expect(await screen.findByText("We couldn't load your interviews")).toBeInTheDocument();
});

// ── Interruptions, limits and races (Phase 9) ────────────────────────────────────────────────────

const networkDown = () => Object.assign(new Error("Network Error"), { isAxiosError: true, code: "ERR_NETWORK" });

it("active: a dropped connection keeps the typed answer and the same question, and retrying works", async () => {
  interviewService.get.mockResolvedValue(session());
  interviewService.answer
    .mockRejectedValueOnce(networkDown())
    .mockResolvedValueOnce({ questionId: 11, isSkipped: false, nextQuestion: Q(12, 2, "What is useEffect for?"), progress: progress(1, 0), allQuestionsAnswered: false });
  renderAt("/student/interview-coach/session/1");

  fireEvent.change(await screen.findByLabelText("Your answer"), { target: { value: "useState keeps state between renders." } });
  fireEvent.click(screen.getByRole("button", { name: "Submit answer" }));
  expect(await screen.findByRole("alert")).toBeInTheDocument();
  expect(screen.getByRole("heading", { name: "How does useState work?" })).toBeInTheDocument();
  expect(screen.getByLabelText("Your answer")).toHaveValue("useState keeps state between renders.");
  expect(sessionStorage.getItem("kini.interview.draft.1.11")).toBe("useState keeps state between renders.");   // survives a reload too

  fireEvent.click(screen.getByRole("button", { name: "Submit answer" }));
  expect(await screen.findByRole("heading", { name: "What is useEffect for?" })).toBeInTheDocument();
  expect(interviewService.answer).toHaveBeenCalledTimes(2);
  expect(screen.queryByRole("alert")).not.toBeInTheDocument();
});

it("active: the rate limit is explained and the answer is kept", async () => {
  interviewService.get.mockResolvedValue(session());
  interviewService.answer.mockRejectedValue(apiError(429, "RATE_LIMITED", "Too many requests. Please wait a few minutes and try again."));
  renderAt("/student/interview-coach/session/1");

  fireEvent.change(await screen.findByLabelText("Your answer"), { target: { value: "An answer." } });
  fireEvent.click(screen.getByRole("button", { name: "Submit answer" }));
  expect(await screen.findByRole("alert")).toHaveTextContent(/wait a few minutes/i);
  expect(screen.getByLabelText("Your answer")).toHaveValue("An answer.");
});

it("setup: losing a start race to another tab links to the interview that is open", async () => {
  interviewService.options.mockResolvedValue(OPTIONS);
  interviewService.history.mockResolvedValue({ items: [], page: 1, pageSize: 5, total: 0 });
  interviewService.start.mockRejectedValue(apiError(409, "SESSION_IN_PROGRESS", "You already have an interview in progress. Finish it before starting another.", { sessionId: 31 }));
  renderAt("/student/interview-coach/new");

  fireEvent.change(await screen.findByLabelText(/Job role/), { target: { value: "React Developer" } });
  fireEvent.click(screen.getByRole("button", { name: /Start interview/ }));
  expect(await screen.findByText(/already have an interview in progress/)).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Resume it" })).toHaveAttribute("href", "/student/interview-coach/session/31");
});
