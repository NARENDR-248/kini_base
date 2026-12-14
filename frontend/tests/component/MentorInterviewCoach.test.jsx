import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import MentorInterviewStudents from "../../src/features/ai-interview-coach/mentor/MentorInterviewStudents";
import MentorInterviewStudent from "../../src/features/ai-interview-coach/mentor/MentorInterviewStudent";
import MentorInterviewReview from "../../src/features/ai-interview-coach/mentor/MentorInterviewReview";
import mentorInterviewService from "../../src/shared/services/mentorInterviewService";

vi.mock("../../src/shared/services/mentorInterviewService", () => {
  const svc = { students: vi.fn(), studentSessions: vi.fn(), studentProgress: vi.fn(), session: vi.fn(), report: vi.fn(), review: vi.fn(), saveReview: vi.fn() };
  return { default: svc, mentorInterviewService: svc };
});

// Shapes are the real API payloads (camelCase DTOs from /api/v1/mentor/interviews).
const student = (studentId, name, extra = {}) => ({
  studentId, name, batchName: "React Batch A", sessions: 3, completed: 2, latestScore: 62.5, averageScore: 55,
  lastInterviewAt: "2026-12-05T10:20:00", scoreChange: 15, awaitingReview: 1, ...extra,
});
const STUDENTS = [student(15, "Ravi Kumar"), student(16, "Meera Iyer", { completed: 1, latestScore: 40, scoreChange: null, awaitingReview: 0 })];
const dims = [
  { key: "technicalAccuracy", label: "Technical accuracy", score: 50, basis: "rubric", questions: 3 },
  { key: "problemSolving", label: "Problem solving", score: null, basis: "questions", questions: 0 },
  { key: "explanationQuality", label: "Explanation quality", score: 40, basis: "rubric", questions: 3 },
  { key: "practicalUnderstanding", label: "Practical understanding", score: 30, basis: "rubric", questions: 3 },
];
const PROGRESS = {
  totalCompleted: 2,
  sessions: [
    { sessionId: 3, completedAt: "2026-12-04T10:00:00", mode: "Technical", jobRole: "React Developer", difficulty: "Beginner", overallScore: 47.5, rubricAverage: 47.5, aiAverage: null, dimensions: dims },
    { sessionId: 4, completedAt: "2026-12-05T10:00:00", mode: "Technical", jobRole: "React Developer", difficulty: "Beginner", overallScore: 62.5, rubricAverage: 62.5, aiAverage: null, dimensions: dims },
  ],
  dimensionAverages: dims,
  areas: [{ area: "React Hooks", score: 41, questions: 4 }],
  recurringMissingConcepts: [{ concept: "dependency array", count: 2 }],
  disclaimer: "Practice feedback, not a validated measure of employability.",
};
const sessionSummary = (id, status, score, extra = {}) => ({
  id, mode: "Technical", jobRole: "React Developer", difficulty: "Beginner", technologies: ["React Hooks"], status,
  startedAt: "2026-12-05T10:00:00", completedAt: status === "Completed" ? "2026-12-05T10:20:00" : null, overallScore: score,
  progress: { asked: 3, answered: 3, skipped: 0, planned: 3, remaining: 0 }, reviewedByMe: false, hasMyComment: false, hasMyRecommendation: false, ...extra,
});
const REVIEW = { sessionId: 4, studentId: 15, studentName: "Ravi Kumar", comment: null, isReviewed: false, recommendedMode: null, recommendedDifficulty: null, recommendedTopic: null, createdAt: null, updatedAt: null };
const REPORT = {
  sessionId: 4, mode: "Technical", jobRole: "React Developer", difficulty: "Beginner", technologies: ["React Hooks"],
  startedAt: "2026-12-05T10:00:00", completedAt: "2026-12-05T10:20:00", overallScore: 62.5, rubricAverage: 62.5, aiAverage: null,
  completionStatus: "Complete", questionsAsked: 1, questionsAnswered: 1, questionsSkipped: 0, totalQuestions: 1,
  areaScores: [{ area: "React Hooks", score: 62.5, questions: 1 }], strengths: ["state"], improvementAreas: ["dependency array"],
  recommendedTopics: ["useEffect"], dimensions: dims, mentorFeedback: [], disclaimer: "Practice feedback only.",
  questions: [{
    question: { id: 11, sequence: 1, text: "How does useEffect work?", category: "Fundamentals", technology: "React Hooks", difficulty: "Beginner", isFollowUp: false },
    answer: "It runs after render.", isSkipped: false, isAnswered: true,
    evaluation: { status: "RubricOnly", rubricScore: 62.5, aiScore: null, finalScore: 62.5, coveredConcepts: ["side effects"], missingConcepts: ["dependency array"], criteria: [], feedback: null, modelAnswer: null },
  }],
};
const apiError = (status, code, message, errors = {}) => Object.assign(new Error(message), { isAxiosError: true, response: { status, data: { success: false, code, message, errors, data: null } } });

const renderAt = (path) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <Routes>
        <Route path="/mentor/interview-coach" element={<MentorInterviewStudents />} />
        <Route path="/mentor/interview-coach/students/:studentId" element={<MentorInterviewStudent />} />
        <Route path="/mentor/interview-coach/sessions/:sessionId" element={<MentorInterviewReview />} />
      </Routes>
    </MemoryRouter>,
  );

beforeEach(() => vi.clearAllMocks());
afterEach(cleanup);

// ── Students list ────────────────────────────────────────────────────────────────────────────────

it("students: totals come from the API, students awaiting review come first, and search filters", async () => {
  mentorInterviewService.students.mockResolvedValue([STUDENTS[1], STUDENTS[0]]);
  renderAt("/mentor/interview-coach");
  await screen.findByRole("heading", { name: "Interview Coach" });
  const tile = (term) => screen.getByText(term).closest("div").querySelector("dd").textContent;
  expect(tile("Assigned students")).toBe("2");
  expect(tile("Completed interviews")).toBe("3");
  expect(tile("Awaiting your review")).toBe("1");
  expect(tile("Average latest score")).toBe("51.3");   // (62.5 + 40) / 2 = 51.25

  const links = screen.getAllByRole("link", { name: /Open .*'s interviews/ });
  expect(links[0]).toHaveAccessibleName("Open Ravi Kumar's interviews");   // awaiting review sorts first
  expect(links[0]).toHaveAttribute("href", "/mentor/interview-coach/students/15");

  fireEvent.change(screen.getByLabelText("Search students"), { target: { value: "meera" } });
  expect(screen.queryAllByRole("link", { name: "Open Ravi Kumar's interviews" })).toHaveLength(0);
  expect(screen.getAllByRole("link", { name: "Open Meera Iyer's interviews" }).length).toBeGreaterThan(0);
});

it("students: a mentor with no assigned students sees an empty state, and a load failure is shown", async () => {
  mentorInterviewService.students.mockResolvedValue([]);
  renderAt("/mentor/interview-coach");
  await screen.findByRole("heading", { name: "Interview Coach" });
  expect(screen.getByText("Assigned students").closest("div").querySelector("dd").textContent).toBe("0");
  cleanup();

  mentorInterviewService.students.mockRejectedValue(apiError(500, "SERVER_ERROR", "Something failed."));
  renderAt("/mentor/interview-coach");
  expect(await screen.findByText("We couldn't load your students' interviews")).toBeInTheDocument();
});

// ── One student ──────────────────────────────────────────────────────────────────────────────────

it("student: shows progress and the interview list with review state and links", async () => {
  mentorInterviewService.students.mockResolvedValue(STUDENTS);
  mentorInterviewService.studentProgress.mockResolvedValue(PROGRESS);
  mentorInterviewService.studentSessions.mockResolvedValue({
    page: 1, pageSize: 10, total: 2,
    items: [sessionSummary(5, "InProgress", null), sessionSummary(4, "Completed", 62.5, { reviewedByMe: true, hasMyComment: true })],
  });
  renderAt("/mentor/interview-coach/students/15");
  expect(await screen.findByRole("heading", { name: "Ravi Kumar", level: 1 })).toBeInTheDocument();
  expect(mentorInterviewService.studentProgress).toHaveBeenCalledWith("15", { limit: 20 });
  await waitFor(() => expect(mentorInterviewService.studentSessions).toHaveBeenCalledWith("15", expect.objectContaining({ page: 1 })));
  const review = await screen.findByRole("link", { name: /Review the Technical interview/ });
  expect(review).toHaveAttribute("href", "/mentor/interview-coach/sessions/4");
  expect(screen.getByRole("link", { name: /View the Technical interview/ })).toHaveAttribute("href", "/mentor/interview-coach/sessions/5");
  expect(screen.getAllByText(/dependency array/).length).toBeGreaterThan(0);
});

it("student: a student who isn't assigned to this mentor is refused", async () => {
  mentorInterviewService.students.mockResolvedValue(STUDENTS);
  mentorInterviewService.studentProgress.mockRejectedValue(apiError(403, "STUDENT_NOT_ASSIGNED", "This student isn't assigned to you."));
  renderAt("/mentor/interview-coach/students/99");
  expect(await screen.findByText("This student isn't assigned to you")).toBeInTheDocument();
  expect(mentorInterviewService.studentSessions).not.toHaveBeenCalled();
  cleanup();

  // A student in another institute is stopped by the tenant check with a plain 404.
  mentorInterviewService.studentProgress.mockRejectedValue(apiError(404, undefined, "Not found."));
  renderAt("/mentor/interview-coach/students/19");
  expect(await screen.findByText("This student isn't assigned to you")).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: /try again/i })).not.toBeInTheDocument();
});

// ── Review ───────────────────────────────────────────────────────────────────────────────────────

it("review: shows the report with the AI feedback and saves a private comment, recommendation and reviewed flag", async () => {
  mentorInterviewService.review.mockResolvedValue(REVIEW);
  mentorInterviewService.report.mockResolvedValue(REPORT);
  mentorInterviewService.saveReview.mockImplementation(async (_id, body) => ({ ...REVIEW, ...body, updatedAt: "2026-12-06T09:00:00" }));
  renderAt("/mentor/interview-coach/sessions/4");

  expect(await screen.findByRole("heading", { name: "Interview review" })).toBeInTheDocument();
  expect(screen.getAllByText(/How does useEffect work\?/).length).toBeGreaterThan(0);

  fireEvent.change(screen.getByLabelText(/Private comment/), { target: { value: "  Revise the dependency array.  " } });
  fireEvent.change(screen.getByLabelText("Mode"), { target: { value: "Technical" } });
  fireEvent.change(screen.getByLabelText("Difficulty"), { target: { value: "Intermediate" } });
  fireEvent.change(screen.getByLabelText("Focus topic"), { target: { value: "React Hooks" } });
  fireEvent.click(screen.getByLabelText(/Mark the feedback as reviewed/));
  fireEvent.click(screen.getByRole("button", { name: "Save review" }));

  await waitFor(() => expect(mentorInterviewService.saveReview).toHaveBeenCalledWith("4", {
    comment: "Revise the dependency array.", isReviewed: true, recommendedMode: "Technical", recommendedDifficulty: "Intermediate", recommendedTopic: "React Hooks",
  }));
  expect(await screen.findByText("Saved")).toBeInTheDocument();
  expect(screen.getByLabelText(/Private comment/)).toHaveValue("Revise the dependency array.");
});

it("review: a difficulty without a mode is caught before saving, and server field errors are shown", async () => {
  mentorInterviewService.review.mockResolvedValue(REVIEW);
  mentorInterviewService.report.mockResolvedValue(REPORT);
  renderAt("/mentor/interview-coach/sessions/4");
  await screen.findByRole("heading", { name: "Interview review" });

  fireEvent.change(screen.getByLabelText("Difficulty"), { target: { value: "Advanced" } });
  fireEvent.click(screen.getByRole("button", { name: "Save review" }));
  expect(await screen.findByText("Choose the interview mode you recommend.")).toBeInTheDocument();
  expect(mentorInterviewService.saveReview).not.toHaveBeenCalled();

  mentorInterviewService.saveReview.mockRejectedValue(apiError(400, "VALIDATION_FAILED", "Check the review.", { recommendedTopic: "Use 120 characters or fewer." }));
  fireEvent.change(screen.getByLabelText("Mode"), { target: { value: "Technical" } });
  fireEvent.click(screen.getByRole("button", { name: "Save review" }));
  expect(await screen.findByText("Use 120 characters or fewer.")).toBeInTheDocument();
  expect(screen.getByRole("alert")).toHaveTextContent("Check the review.");
  expect(screen.queryByText("Saved")).not.toBeInTheDocument();
});

it("review: an unfinished interview can't be reviewed yet; an unassigned one is not found", async () => {
  mentorInterviewService.review.mockResolvedValue(REVIEW);
  mentorInterviewService.report.mockRejectedValue(apiError(409, "SESSION_NOT_COMPLETED", "This interview isn't finished yet."));
  mentorInterviewService.session.mockResolvedValue({ ...sessionSummary(4, "InProgress", null), progress: { asked: 2, answered: 1, skipped: 0, planned: 3, remaining: 2 } });
  renderAt("/mentor/interview-coach/sessions/4");
  const card = (await screen.findByRole("heading", { name: "This interview isn't finished yet" })).closest("section");
  expect(within(card).getByText(/answered 1 and skipped 0 of 3 questions/)).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Save review" })).not.toBeInTheDocument();
  cleanup();

  mentorInterviewService.review.mockRejectedValue(apiError(404, "NOT_FOUND", "Interview session not found."));
  renderAt("/mentor/interview-coach/sessions/77");
  expect(await screen.findByText("Interview not found")).toBeInTheDocument();
  expect(mentorInterviewService.report).toHaveBeenCalledTimes(1);   // only from the first render
});
